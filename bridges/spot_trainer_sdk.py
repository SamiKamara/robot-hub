"""Actual pinned Spot 5.2.0 local-grid/SE2/stand APIs; no GraphNav entitlement.

Native avoidance is left enabled. Local A* supplies bounded observed corridors;
the robot retains its own local avoidance. Feedback AND measured pose establish
arrival. Stationary operator push-ups can explicitly tolerate unknown obstacle
cells while still rejecting detected obstacles and invalid observations.
"""
import math
import time
from spot_bridge import BridgeError, RPC_TIMEOUT, seconds
from spot_preparation import PreparedSpotSDK

TRAINER_READ_TIMEOUT=.7


class TrainerSDK(PreparedSpotSDK):
    def read_snapshot(self):
        if self.startup_deadline is not None or not self.prepared_startup:
            return super().read_snapshot()
        from bosdyn.client.exceptions import RetryableRpcError, TimedOutError

        # The same four live reads share one short budget. A slow E-stop read
        # cannot sit behind the full state RPC timeout or block priority STOP.
        deadline=self.clock()+TRAINER_READ_TIMEOUT
        reads=(('identity',self.id_client.get_id_async),('robot state',self.state_client.get_robot_state_async),
               ('E-stop config',self.estop_client.get_config_async),('E-stop status',self.estop_client.get_status_async))
        pending=[]
        def timed_out(services):
            error=TimedOutError(None,'Spot telemetry snapshot deadline expired.')
            error.telemetry_service=', '.join(services)
            return error
        try:
            for name,read in reads:
                self.check_stop_pending()
                remaining=deadline-self.clock()
                if remaining<=0:
                    raise timed_out([name])
                pending.append((name,read(timeout=min(TRAINER_READ_TIMEOUT,remaining))))
            while not all(future.done() for _,future in pending):
                self.check_stop_pending()
                remaining=deadline-self.clock()
                if remaining<=0:
                    raise timed_out([name for name,future in pending if not future.done()])
                self.stop_requested.wait(min(.01,remaining))
            self.check_stop_pending()
            replies=[]
            for name,future in pending:
                try:
                    replies.append(future.result())
                except RetryableRpcError as error:
                    error.telemetry_service=name
                    raise
            if self.clock()>=deadline:
                raise timed_out(['snapshot deadline'])
            return tuple(replies)
        finally:
            for _,future in pending:
                if not future.done():
                    future.cancel()

    def local_space(self, freshness, *, stationary_pushup=False):
        import numpy as np
        from bosdyn.api import local_grid_pb2
        from bosdyn.client.local_grid import LocalGridClient
        from bosdyn.client.frame_helpers import get_a_tform_b
        self.check_stop_pending()
        client=self.robot.ensure_client(LocalGridClient.default_service_name)
        # Terrain validity and no-step classify ground for foot placement. A
        # stationary push-up instead monitors measured four-foot contact.
        names=('obstacle_distance',) if stationary_pushup else ('obstacle_distance','terrain_valid','no_step')
        rows=client.get_local_grids(names,timeout=RPC_TIMEOUT)
        grids={}
        expires=float('inf')
        for row in rows:
            if row.status!=local_grid_pb2.LocalGridResponse.STATUS_OK:
                raise BridgeError('Fresh local-grid service data is unavailable.')
            g=row.local_grid
            age=self.robot.time_sec()-seconds(g.acquisition_time)
            if (not 0<=age<=freshness or g.local_grid_type_name not in names or
                    row.local_grid_type_name!=g.local_grid_type_name or g.local_grid_type_name in grids):
                raise BridgeError('Local-grid data is stale or mismatched.')
            expires=min(expires,time.monotonic()+freshness-age)
            count=g.extent.num_cells_x*g.extent.num_cells_y
            if (g.extent.num_cells_x<=0 or g.extent.num_cells_y<=0 or
                    not 0<count<=1000000 or not .01<=g.extent.cell_size<=.25):
                raise BridgeError('Invalid local-grid dimensions.')
            dtype={1:'<f4',2:'<f8',3:'i1',4:'u1',5:'<i2',6:'<u2'}.get(g.cell_format)
            if dtype is None:
                raise BridgeError('Unsupported local-grid cell format.')
            data=np.frombuffer(g.data,dtype=dtype)
            if g.encoding==g.ENCODING_RLE:
                counts=np.asarray(g.rle_counts)
                if len(counts)!=len(data) or (counts<0).any() or counts.sum()!=count:
                    raise BridgeError('Invalid local-grid RLE encoding.')
                data=np.repeat(data,counts)
            elif g.encoding!=g.ENCODING_RAW:
                raise BridgeError('Unknown local-grid encoding.')
            if len(data)!=count or len(g.unknown_cells) not in (0,count):
                raise BridgeError('Incomplete local-grid cells.')
            data=data.astype(float)
            if not math.isfinite(g.cell_value_scale) or not math.isfinite(g.cell_value_offset):
                raise BridgeError('Invalid local-grid scale or offset.')
            # The pinned SDK's unpack_grid leaves unscaled payloads unchanged.
            if g.cell_value_scale:
                data=data*g.cell_value_scale+g.cell_value_offset
            transform=get_a_tform_b(g.transforms_snapshot,g.frame_name_local_grid_data,'odom')
            if transform is None:
                raise BridgeError('Local grid cannot be transformed into the fixed odom frame.')
            unknown=np.frombuffer(g.unknown_cells,dtype='u1') if g.unknown_cells else np.zeros(count,dtype='u1')
            if (unknown>1).any():
                raise BridgeError('Invalid local-grid unknown-cell mask.')
            grids[g.local_grid_type_name]=(g,transform,data,unknown)
        if set(grids)!=set(names):
            raise BridgeError('Required local-grid types are missing: '+', '.join(name for name in names if name not in grids)+'.')
        offsets={}
        cache={}
        def observed(x,y,radius):
            self.check_stop_pending()
            observed.reason=''
            observed.unknown_cells=0
            if time.monotonic()>expires:
                observed.reason='Local-grid observation expired; fresh perception is required.'
                return False
            key=(round(x,5),round(y,5),radius)
            if key in cache:
                result,observed.reason,observed.unknown_cells=cache[key]
                return result
            # Vectorized footprint coverage keeps startup/STOP deadlines bounded.
            # Half-cell spacing covers cell intersections; include a half-cell
            # diagonal beyond the radius so corner cells cannot be skipped.
            step=min(g[0].extent.cell_size for g in grids.values())/2
            if radius not in offsets:
                n=math.ceil(radius/step)+1
                xy=np.asarray([(i*step,j*step,0.) for i in range(-n,n+1) for j in range(-n,n+1)
                               if math.hypot(i*step,j*step)<=radius+step*math.sqrt(2)])
                offsets[radius]=xy
            cloud=offsets[radius]+np.asarray([x,y,0.])
            result=True
            for name,(g,t,data,unknown) in grids.items():
                points=t.transform_cloud(cloud)
                indices=np.floor(points[:,:2]/g.extent.cell_size).astype(int)
                ix,iy=indices[:,0],indices[:,1]
                if not ((ix>=0)&(ix<g.extent.num_cells_x)&(iy>=0)&(iy<g.extent.num_cells_y)).all():
                    observed.reason=name+': required footprint extends beyond observed grid.'
                    result=False;break
                index=ix+g.extent.num_cells_x*iy
                is_unknown=unknown[index]!=0
                if stationary_pushup:
                    observed.unknown_cells=int(np.unique(index[is_unknown]).size)
                values=data[index[~is_unknown]] if stationary_pushup else data[index]
                if not stationary_pushup and is_unknown.any():
                    observed.reason=name+': required footprint contains unknown cells.'
                elif not np.isfinite(values).all():
                    observed.reason=name+': required footprint contains invalid values.'
                elif name=='terrain_valid' and not (values>0).all():
                    observed.reason='terrain_valid: required footprint contains invalid terrain.'
                elif name=='no_step' and not (values>0).all():
                    # SDK v5.2.0 create_vtk_no_step_grid marks <=0 unsafe, >0 safe.
                    # Test the decoded values, including signed INT16 scale/offset.
                    observed.reason='no_step: required footprint contains cells not safe to step.'
                elif name=='obstacle_distance' and not (values>=step).all():
                    observed.reason='obstacle_distance: required footprint intersects an obstacle or its boundary.'
                if observed.reason:
                    result=False;break
            cache[key]=(bool(result),observed.reason,observed.unknown_cells)
            return bool(result)
        observed.reason=''
        return observed

    def navigate(self, goal, heading, speed, duration):
        from bosdyn.client.robot_command import RobotCommandBuilder
        from bosdyn.api import geometry_pb2
        from bosdyn.api.spot import robot_command_pb2 as spot_pb
        self.check_stop_pending()
        params=spot_pb.MobilityParams(
            vel_limit=geometry_pb2.SE2VelocityLimit(max_vel=geometry_pb2.SE2Velocity(
                linear=geometry_pb2.Vec2(x=speed,y=speed),angular=.3)),
            stairs_mode=spot_pb.MobilityParams.STAIRS_MODE_PROHIBITED,allow_degraded_perception=False)
        # All supported avoidance-disable flags remain false, including terrain,
        # body and foot avoidance; no strict straight-line or blind retry option.
        for field in params.obstacle_params.DESCRIPTOR.fields:
            if field.name.startswith('disable_') and getattr(params.obstacle_params,field.name):
                raise BridgeError('Native avoidance must remain enabled.')
        command=RobotCommandBuilder.synchro_se2_trajectory_point_command(goal[0],goal[1],heading,'odom',params=params)
        return self.command_client.robot_command(command,end_time_secs=time.time()+duration,timeout=RPC_TIMEOUT)

    def nav_feedback(self, command_id):
        from bosdyn.api import basic_command_pb2
        self.check_stop_pending()
        r=self.command_client.robot_command_feedback(command_id,timeout=TRAINER_READ_TIMEOUT)
        f=r.feedback.synchronized_feedback.mobility_command_feedback
        trajectory=basic_command_pb2.SE2TrajectoryCommand.Feedback
        feedback=f.se2_trajectory_feedback
        stopped=feedback.status==trajectory.STATUS_STOPPED
        blocked=stopped and feedback.final_goal_status==trajectory.FINAL_GOAL_STATUS_BLOCKED
        settled=feedback.body_movement_status==trajectory.BODY_STATUS_SETTLED
        achievable=feedback.final_goal_status==trajectory.FINAL_GOAL_STATUS_ACHIEVABLE
        legacy=(feedback.body_movement_status==trajectory.BODY_STATUS_UNKNOWN and
                feedback.final_goal_status==trajectory.FINAL_GOAL_STATUS_UNKNOWN)
        return {'complete':stopped and (settled and achievable or legacy),
                'blocked':blocked, 'failed':f.status!=basic_command_pb2.RobotCommandFeedbackStatus.STATUS_PROCESSING,
                'status':f'{f.status}/{feedback.status}/{feedback.body_movement_status}/{feedback.final_goal_status}',
                'age_seconds':self.feedback_age(r.header.response_timestamp)}

    def body(self, height, pitch, measured_height, measured_pitch, rate, pitch_rate):
        from bosdyn.client.robot_command import RobotCommandBuilder
        from bosdyn import geometry
        from bosdyn.util import seconds_to_duration
        self.check_stop_pending()
        params=RobotCommandBuilder.mobility_params(body_height=measured_height,
            footprint_R_body=geometry.EulerZXY(pitch=measured_pitch))
        trajectory=params.body_control.base_offset_rt_footprint
        end=trajectory.points.add()
        end.CopyFrom(trajectory.points[0])
        end.pose.position.z=height
        end.pose.rotation.CopyFrom(geometry.EulerZXY(pitch=pitch).to_quaternion())
        duration=max(abs(height-measured_height)/rate,abs(pitch-measured_pitch)/pitch_rate,.2)
        end.time_since_reference.CopyFrom(seconds_to_duration(duration))
        return self.command_client.robot_command(RobotCommandBuilder.synchro_stand_command(params=params),timeout=RPC_TIMEOUT)

    def hold(self,height=0.,pitch=0.):
        from bosdyn.client.robot_command import RobotCommandBuilder
        from bosdyn import geometry
        self.check_stop_pending()
        # A zero-velocity synchronized command preserves balancing; never freeze.
        params=RobotCommandBuilder.mobility_params(body_height=height,footprint_R_body=geometry.EulerZXY(pitch=pitch))
        return self.command_client.robot_command(RobotCommandBuilder.synchro_velocity_command(0,0,0,params=params),
            end_time_secs=time.time()+.5,timeout=RPC_TIMEOUT)
