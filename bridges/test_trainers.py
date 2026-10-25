"""P09 behavioral/SDK tests. No robot endpoints, credentials or physical passes."""
import copy
import json
import math
from pathlib import Path
import unittest
from unittest.mock import Mock
from trainer_profile import digest, validate, admitted, load_wire, ProfileError
from reachy_bridge import Sample, fingerprint
from reachy_trainer import ReachyTrainerBridge, CATALOG
from spot_layout import Layout
from spot_trainer import SpotTrainerBridge
from spot_trainer_sdk import TrainerSDK
from test_spot_bridge import FakeSDK, stand_only_profile

GEN='12345678123456781234567812345678'


class Clock:
    now=1000.
    def __call__(self): return self.now
    def step(self): self.now+=.11


def profile(robot):
    p=json.loads((Path(__file__).parent/('trainer-'+robot+'.example.json')).read_text())
    p.update(operator_trial=True,accepted_actions=[],expected_version='5.2.0' if robot=='spot' else 'reachy1-generation-2023')
    if robot=='reachy':
        for j in p['joints']:
            j.update(minimum=-.5,maximum=.5,rest=0.,span=.1,rate=.02,maximum_delta=.4)
        p.update(allow_stiffness=True,joint_fingerprint=fingerprint({j['name']:i for i,j in enumerate(p['joints'])}))
    p['review_digest']=digest(p)
    return p


class Profiles(unittest.TestCase):
    def test_review_and_per_action_acceptance_are_separate(self):
        p=profile('reachy');validate(p,'reachy')
        p['operator_trial']=False
        self.assertFalse(admitted(p,'elbow-preset'))
        p.update(accepted_digest=digest(p),accepted_actions=['elbow-preset'])
        self.assertTrue(admitted(p,'elbow-preset'));self.assertFalse(admitted(p,'celebrate'))
        p['context']='different room'
        self.assertFalse(admitted(p,'elbow-preset'))
        with self.assertRaises(ProfileError): validate(p,'reachy')

    def test_raw_saved_profile_binds_hardware_and_policy(self):
        p=profile('spot');raw=json.dumps(p);hardware='{"expected_version":"5.2.0"}'
        import hashlib
        wire=dict(configuration_json=raw,hardware_json=hardware,operator_trial=True,
                  review_digest=hashlib.sha256((raw+'\n'+hardware).encode()).hexdigest())
        loaded=load_wire(json.dumps(wire),json.loads(hardware));validate(loaded,'spot')
        with self.assertRaises(ProfileError):load_wire(json.dumps(wire),{})
        wire['configuration_json']=raw+' '
        with self.assertRaises(ProfileError):validate(load_wire(json.dumps(wire),json.loads(hardware)),'spot')


class LayoutTests(unittest.TestCase):
    def setUp(self):self.layout=Layout((10,20,math.pi/2),profile('spot')['stations'])
    def test_initial_heading_and_session_axes_are_fixed(self):
        self.layout.resolve(lambda x,y,r:True)
        left=self.layout.world(self.layout.stations['LEFT']);right=self.layout.world(self.layout.stations['RIGHT'])
        self.assertLess(left[0],10);self.assertGreater(right[0],10)
        self.assertEqual(self.layout.center,(10,20,math.pi/2))
        self.assertEqual(self.layout.local((10,20,-math.pi/2)),(0,0))
    def test_asymmetric_space_shortens_one_side_without_manual_coordinates(self):
        self.layout.resolve(lambda x,y,r:x>9.05)
        self.assertLess(self.layout.stations['LEFT'][1],abs(self.layout.stations['RIGHT'][1]))
    def test_one_missing_side_does_not_fake_center_endpoint(self):
        with self.assertRaises(ProfileError):self.layout.resolve(lambda x,y,r:x>9.5)
        self.assertEqual(self.layout.stations,{'CENTER':(0.,0.)})
    def test_blocked_center_and_unknown_space_refuse(self):
        for observed in (lambda x,y,r:False,lambda x,y,r:math.dist((x,y),(10,20))>.1):
            with self.assertRaises(ProfileError):self.layout.resolve(observed)
    def test_layout_revision_changes_side_only(self):
        self.layout.resolve(lambda x,y,r:True);old=dict(self.layout.stations);rev=self.layout.revision
        self.layout.resolve(lambda x,y,r:x>9.05)
        self.assertGreater(self.layout.revision,rev);self.assertEqual(self.layout.stations['CENTER'],old['CENTER'])
    def test_observed_in_envelope_detour_and_no_outside_shortcut(self):
        l=Layout((0,0,0),profile('spot')['stations'])
        free=lambda x,y,r:not (abs(x)<.15 and .35<y<.65)
        path=l.route((0,0),(0,1.2),free)
        self.assertIsNotNone(path);self.assertTrue(all(l.inside(p) for p in path))
        self.assertIsNone(l.route((0,0),(0,1.2),lambda x,y,r:not (.3<y<.7)))
    def test_recenter_is_explicit_new_layout(self):
        old=self.layout.center;self.layout.resolve(lambda x,y,r:True)
        new=Layout((1,2,0),profile('spot')['stations']);new.resolve(lambda x,y,r:True)
        self.assertEqual(self.layout.center,old);self.assertNotEqual(new.center,old)


class ReachyFake:
    def __init__(self,clock):
        self.clock=clock;self.commands=[];self.closed=False;self.fail=False;self.follow=True;self.stale=False
        self.version='reachy1-generation-2023'
        self.names={j['name']:i for i,j in enumerate(profile('reachy')['joints'])}
        self.positions={n:0. for n in self.names};self.goals=dict(self.positions);self.compliant=True
    def discover(self):return self.names,self.version
    def read(self):
        if self.fail:raise RuntimeError('private SDK detail')
        if self.follow:self.positions=dict(self.goals)
        return {n:Sample(p,self.compliant,1 if self.stale else self.clock(),self.clock(),self.goals[n]) for n,p in self.positions.items()}
    def command_pose(self,targets,calibrations,stiff=False):
        self.commands.append(dict(targets));self.goals=dict(targets)
        if stiff:self.compliant=False
    def close(self):self.closed=True


class ReachyTests(unittest.TestCase):
    def setUp(self):
        self.clock=Clock();self.client=ReachyFake(self.clock)
        self.bridge=ReachyTrainerBridge(lambda _:self.client,clock=self.clock,wall=self.clock)
        p=profile('reachy')
        self.connect=self.bridge.process(dict(protocol=1,op='connect',generation=GEN,robot='reachy',application='personal-trainer',
            instance='synthetic',host='never-used:1',profile={},trainer_json=json.dumps(p)))
    def op(self,op,request='req',**extra):
        return self.bridge.process(dict(protocol=1,op=op,generation=GEN,**({} if op=='poll' else {'request':request}),**extra))
    def polls(self,n=4):
        replies=[]
        for _ in range(n):self.clock.step();replies+=self.op('poll')
        return replies
    def prepare(self):
        self.op('trainer_prepare','prepare');self.polls();self.assertTrue(self.bridge.prepared)
    def test_readonly_connect_does_not_prepare_or_move(self):
        self.assertFalse(self.bridge.prepared);self.assertEqual(self.client.commands,[])
    def test_one_start_prepares_stiffness_and_fresh_hold(self):
        self.op('trainer_prepare','prepare');self.assertFalse(self.bridge.prepared)
        self.polls();self.assertTrue(self.bridge.prepared);self.assertEqual(len(self.client.commands),1)
    def test_every_catalog_motion_completes_from_joint_samples(self):
        self.prepare()
        for action in CATALOG:
            with self.subTest(action=action):
                self.assertEqual(self.op('trainer_action',action,preset=action)[0]['result'],'Accepted')
                replies=self.polls(30)
                self.assertTrue(any(r.get('result')=='Completed' for r in replies))
                self.assertEqual(self.client.positions,{n:0 for n in self.client.names})
        self.assertNotEqual(self.bridge.last_completed,'celebrate')
    def test_repeat_only_last_completed_exercise(self):
        self.prepare();self.assertEqual(self.op('trainer_action','none',preset='repeat_last')[0]['result'],'Rejected')
        self.op('trainer_action','first',preset='elbow-preset');self.polls(20)
        self.assertEqual(self.op('trainer_action','repeat',preset='repeat_last')[0]['result'],'Accepted')
    def test_missing_stale_or_unchanged_feedback_never_completes(self):
        self.prepare();self.client.follow=False
        self.op('trainer_action','motion',preset='elbow-preset');self.polls(5)
        self.assertIsNotNone(self.bridge.work)
        self.client.stale=True;self.bridge.samples=self.client.read();self.assertFalse(self.bridge.control_ready())
    def test_pause_requires_verified_hold_before_explicit_resume(self):
        self.prepare();self.op('trainer_action','motion',preset='front_reach');self.polls(4)
        self.op('trainer_pause','pause')
        self.assertEqual(self.op('trainer_resume','too-early')[0]['result'],'Rejected')
        self.polls();count=len(self.client.commands);self.polls()
        self.assertEqual(len(self.client.commands),count)
        self.assertEqual(self.op('trainer_resume','resume')[0]['result'],'Accepted')
    def test_duplicate_conflict_cross_session_and_unsupported_fields(self):
        self.prepare();self.op('trainer_action','once',preset='elbow-preset');count=len(self.client.commands)
        self.op('trainer_action','once',preset='elbow-preset');self.assertEqual(len(self.client.commands),count)
        self.assertEqual(self.op('trainer_action','once',preset='front_reach')[0]['result'],'Rejected')
        self.assertEqual(self.op('trainer_action','raw',preset='front_reach',coordinates=[1,2])[0]['result'],'Rejected')
        msg=dict(protocol=1,op='trainer_action',generation='0'*32,request='old',preset='front_reach')
        self.assertEqual(self.bridge.process(msg)[0]['result'],'Rejected')
    def test_stop_cancels_every_pose_and_release_requires_fresh_hold(self):
        self.prepare();self.op('trainer_action','motion',preset='side_reach');self.polls(4)
        self.op('stop','stop');self.assertEqual(self.op('release','early')[0]['result'],'Rejected')
        self.polls();count=len(self.client.commands)
        self.assertTrue(self.bridge.stop_verified);self.assertIsNone(self.bridge.work)
        self.assertEqual(self.op('trainer_action','late',preset='front_reach')[0]['result'],'Rejected')
        self.op('release','release');self.assertTrue(self.client.closed);self.assertEqual(len(self.client.commands),count)
    def test_hardware_error_is_sanitized_and_no_restart(self):
        self.prepare();self.client.fail=True
        replies=self.op('poll')
        self.assertNotIn('private',json.dumps(replies));self.assertTrue(self.bridge.disarmed)
    def test_stale_readback_fault_cannot_recover_and_advance_pose(self):
        self.prepare();self.op('trainer_action','motion',preset='front_reach');self.client.stale=True
        rows=self.polls(1);self.assertTrue(any(r.get('kind')=='error' for r in rows))
        count=len(self.client.commands);self.client.stale=False;self.polls(20)
        self.assertTrue(self.bridge.disarmed);self.assertEqual(len(self.client.commands),count)
    def test_stop_tolerance_is_independent_from_completion(self):
        self.prepare();self.op('stop','stop');self.client.follow=False
        self.client.positions={n:.007 for n in self.client.names}
        self.polls(5);self.assertFalse(self.bridge.stop_verified)
        self.client.positions=dict(self.client.goals);self.polls();self.assertTrue(self.bridge.stop_verified)
    def test_compliance_or_joint_bounds_change_blocks_every_later_pose(self):
        for mode in ('compliant','bounds'):
            with self.subTest(mode=mode):
                self.setUp();self.prepare();self.op('trainer_action','motion',preset='front_reach')
                if mode=='compliant':self.client.compliant=True
                else:
                    self.client.follow=False;self.client.positions['l_elbow_pitch']=1
                count=len(self.client.commands);self.polls(10)
                self.assertTrue(self.bridge.disarmed);self.assertEqual(len(self.client.commands),count)
    def test_live_identity_change_invalidates_calibration_without_recovery(self):
        self.prepare();self.op('trainer_action','motion',preset='front_reach')
        count=len(self.client.commands);self.client.version='reachy1-generation-9999';self.polls()
        self.assertTrue(self.bridge.identity_invalid);self.assertEqual(len(self.client.commands),count)
        self.client.version='reachy1-generation-2023';self.polls()
        self.assertFalse(self.bridge.control_ready());self.assertEqual(len(self.client.commands),count)


class SpotFake(FakeSDK):
    def __init__(self):
        super().__init__()
        from bosdyn.client.math_helpers import SE3Pose,Quat
        self.data['pose']=SE3Pose(0,0,.5,Quat())
        self.free=lambda x,y,r:True
        self.goals=[];self.bodies=[];self.held_calls=0;self.goal=None
    def local_space(self,freshness):return self.free
    def navigate(self,goal,heading,speed,duration):
        self.goals.append((goal,heading,speed,duration));self.goal=goal
        return 500+len(self.goals)
    def nav_feedback(self,id):return dict(complete=self.command_complete,failed=self.feedback_failed,age_seconds=self.feedback_age)
    def body(self,height,pitch,*args):self.bodies.append((height,pitch));return 600+len(self.bodies)
    def hold(self,*args):self.held_calls+=1;return 700


class SpotTests(unittest.TestCase):
    def setUp(self):
        self.clock=Clock();self.sdk=SpotFake();self.bridge=SpotTrainerBridge(lambda:self.sdk,clock=self.clock)
        p=profile('spot')
        self.bridge.handle(dict(protocol=1,op='connect',generation=GEN,robot='spot',application='exercise-trainer',instance='synthetic',
            host='never-used',username='synthetic',password='synthetic',profile=stand_only_profile(),trainer_json=json.dumps(p)))
        self.op('acquire','acquire');self.op('move','stand',preset='stand');self.sdk.command_complete=True
        self.polls();self.op('trainer_prepare','prepare');self.assertTrue(self.bridge.prepared)
    def op(self,op,request='req',**extra):
        return self.bridge.handle(dict(protocol=1,op=op,generation=GEN,**({} if op=='poll' else {'request':request}),**extra))
    def polls(self,n=4):
        rows=[]
        for _ in range(n):self.clock.step();rows+=self.op('poll')
        return rows
    def release_step(self):return self.op('trainer_release_step','step-'+str(self.bridge.segment_token),preset=str(self.bridge.segment_token))
    def travel(self):
        if self.sdk.goal:
            pose=self.sdk.data['pose'];x,y=self.sdk.goal;dx,dy=x-pose.x,y-pose.y
            dist=math.hypot(dx,dy)
            if dist>.02:
                scale=min(.06/dist,1);pose.x+=dx*scale;pose.y+=dy*scale
        if self.sdk.bodies:
            height,pitch=self.sdk.bodies[-1];self.sdk.data['pose'].z=.5+height;self.sdk.data['position']=pitch
        return self.polls(1)
    def finish(self,limit=1000):
        rows=[]
        for _ in range(limit):
            if self.bridge.work is None:return rows
            if self.bridge.work['waiting']:rows+=self.release_step()
            rows+=self.travel()
        self.fail('trainer did not finish')
    def test_prepare_center_automatically_without_map(self):
        self.assertEqual(self.bridge.layout.center,(0.,0.,0.))
        self.assertIn('LEFT',self.bridge.layout.stations);self.assertIn('RIGHT',self.bridge.layout.stations)
        self.assertEqual(self.sdk.goals,[])
        summary=self.bridge.state_event(self.bridge.sample)['summary']
        self.assertIn('separate reviewed catalog',summary)
        self.assertNotIn('custom pitch disabled',summary)
    def test_every_action_completes_sdk_and_measured_pose(self):
        for action in ('walk-1','walk-2','walk-3','pushups-1','pushups-2','pushups-3','body-demo','celebrate','left','center','right','center'):
            with self.subTest(action=action):
                rows=self.op('trainer_action','motion-'+str(len(self.sdk.goals))+action,preset=action)
                self.assertEqual(rows[0]['result'],'Accepted',rows)
                result=self.finish()
                self.assertTrue(any(r.get('result')=='Completed' for r in result),result[-3:])
    def test_announcement_gates_and_old_segment_cannot_release(self):
        self.op('trainer_action','motion',preset='left');self.polls()
        self.assertEqual(self.sdk.goals,[])
        self.assertEqual(self.op('trainer_release_step','old',preset='-1')[0]['result'],'Rejected')
        self.release_step();self.assertEqual(len(self.sdk.goals),1)
    def test_feedback_without_arrival_never_completes(self):
        self.op('trainer_action','motion',preset='right');self.release_step()
        rows=self.polls(12)
        self.assertFalse(any(r.get('result')=='Completed' for r in rows));self.assertIsNotNone(self.bridge.work)
    def test_native_goal_with_wrong_heading_is_not_arrival(self):
        self.op('trainer_action','motion',preset='right');self.release_step()
        self.sdk.data['pose'].y=-1.2
        # Establish gradual heading drift, staying below frame-jump policy.
        from bosdyn.client.math_helpers import Quat
        self.bridge.last_pose=None;self.sdk.data['pose'].rot=Quat.from_yaw(.3)
        rows=self.polls(10)
        self.assertFalse(any(r.get('result')=='Completed' for r in rows))
    def test_blocked_queued_endpoint_revises_before_dispatch(self):
        self.op('trainer_action','motion',preset='left');token=self.bridge.segment_token
        self.sdk.free=lambda x,y,r:y<.95
        rows=self.release_step()
        self.assertEqual(self.sdk.goals,[]);self.assertGreater(self.bridge.segment_token,token)
        self.assertTrue(any(r.get('kind')=='segment' for r in rows))
        self.release_step();self.assertLessEqual(self.sdk.goals[-1][0][1],.95)
    def test_inflight_blockage_waits_for_measured_hold_then_reannounces(self):
        self.op('trainer_action','motion',preset='left');self.release_step()
        self.sdk.free=lambda x,y,r:not (.3<y<.6 and abs(x)<.1)
        self.polls(1);self.assertEqual(self.sdk.held_calls,1)
        self.polls();self.assertTrue(self.bridge.work['waiting'])
        self.assertEqual(len(self.sdk.goals),1)
    def test_explicit_pause_cannot_auto_resume_when_obstacle_clears(self):
        self.op('trainer_action','motion',preset='right');self.release_step()
        self.op('trainer_pause','pause');self.polls();self.polls()
        self.assertTrue(self.bridge.held);self.assertEqual(len(self.sdk.goals),1)
        self.op('trainer_resume','resume');self.assertTrue(self.bridge.work['waiting'])
    def test_blocked_center_or_unknown_space_holds_without_fake_success(self):
        self.op('trainer_action','motion',preset='body-demo');self.release_step()
        self.sdk.free=lambda x,y,r:False
        rows=self.polls(1)
        self.assertTrue(self.bridge.faulted);self.assertFalse(any(r.get('result')=='Completed' for r in rows))
    def test_frame_jump_never_recenters(self):
        old=self.bridge.layout.center;self.sdk.data['pose'].x=3
        self.polls();self.assertTrue(self.bridge.faulted);self.assertEqual(self.bridge.layout.center,old)
    def test_ownership_loss_and_stop_cancel_no_replay(self):
        self.op('trainer_action','motion',preset='left');self.release_step()
        self.sdk.alive=False;rows=self.polls(1)
        self.assertTrue(self.bridge.faulted);self.sdk.alive=True
        self.assertEqual(self.op('trainer_resume','resume')[0]['result'],'Rejected')
        self.op('stop','stop');self.sdk.stop_complete=True;self.sdk.data.update(powered=False,power_off=True)
        self.polls();self.assertTrue(self.bridge.stop_verified)
        self.assertEqual(len(self.sdk.goals),1)


class ActualSdk(unittest.TestCase):
    def setUp(self):
        self.sdk=TrainerSDK();self.sdk.command_client=Mock();self.sdk.command_client.robot_command.return_value=123
    def test_native_navigation_wire_keeps_avoidance_on_and_limits(self):
        from bosdyn.api.spot import robot_command_pb2 as p
        self.sdk.navigate((.5,.2),.1,.12,5)
        cmd=self.sdk.command_client.robot_command.call_args.args[0]
        params=p.MobilityParams();cmd.synchronized_command.mobility_command.params.Unpack(params)
        self.assertEqual(params.stairs_mode,p.MobilityParams.STAIRS_MODE_PROHIBITED)
        self.assertFalse(params.allow_degraded_perception)
        for f in params.obstacle_params.DESCRIPTOR.fields:
            if f.name.startswith('disable_'):self.assertFalse(getattr(params.obstacle_params,f.name))
        self.assertAlmostEqual(params.vel_limit.max_vel.linear.x,.12)
        self.assertEqual(cmd.synchronized_command.mobility_command.se2_trajectory_request.se2_frame_name,'odom')
    def test_body_wire_has_bounded_supported_trajectory(self):
        from bosdyn.api.spot import robot_command_pb2 as p
        self.sdk.body(-.03,.02,0,0,.01,.01)
        cmd=self.sdk.command_client.robot_command.call_args.args[0]
        params=p.MobilityParams();cmd.synchronized_command.mobility_command.params.Unpack(params)
        points=params.body_control.base_offset_rt_footprint.points
        self.assertEqual(len(points),2);self.assertAlmostEqual(points[-1].pose.position.z,-.03)
        self.assertGreaterEqual(points[-1].time_since_reference.seconds,3)
    def test_hold_preserves_body_pose_in_balanced_command(self):
        self.sdk.hold(-.02,.03)
        cmd=self.sdk.command_client.robot_command.call_args.args[0]
        self.assertTrue(cmd.synchronized_command.mobility_command.HasField('se2_velocity_request'))

    def grids(self,rle=False):
        from bosdyn.api import local_grid_pb2 as p
        import numpy as np
        rows=[]
        for name,value,cell_format,dtype in (('terrain_valid',1,4,'u1'),('no_step',0,4,'u1'),('obstacle_distance',200,5,'<i2')):
            row=p.LocalGridResponse(status=p.LocalGridResponse.STATUS_OK,local_grid_type_name=name)
            g=row.local_grid;g.local_grid_type_name=name;g.acquisition_time.seconds=1000
            g.extent.cell_size=.1;g.extent.num_cells_x=g.extent.num_cells_y=60
            g.frame_name_local_grid_data=name+'-frame'
            g.transforms_snapshot.child_to_parent_edge_map['odom'].parent_frame_name=''
            edge=g.transforms_snapshot.child_to_parent_edge_map[g.frame_name_local_grid_data]
            edge.parent_frame_name='odom';edge.parent_tform_child.position.x=-3;edge.parent_tform_child.position.y=-3
            edge.parent_tform_child.rotation.w=1
            g.cell_format=cell_format;g.encoding=g.ENCODING_RLE if rle else g.ENCODING_RAW
            g.data=np.asarray([value] if rle else [value]*3600,dtype=dtype).tobytes()
            if rle:g.rle_counts.append(3600)
            if name=='obstacle_distance':g.cell_value_scale=.01
            rows.append(row)
        client=Mock();client.get_local_grids.return_value=rows
        self.sdk.robot=Mock();self.sdk.robot.ensure_client.return_value=client;self.sdk.robot.time_sec.return_value=1000.1
        return rows
    def test_actual_grid_raw_rle_transforms_and_known_footprint(self):
        for rle in (False,True):
            self.grids(rle)
            observed=self.sdk.local_space(1)
            self.assertTrue(observed(0,0,.6));self.assertFalse(observed(2.8,0,.6))
    def test_actual_grid_unknown_cells_stale_missing_and_bad_encoding_refuse(self):
        rows=self.grids();rows[0].local_grid.unknown_cells=bytes([1])*3600
        self.assertFalse(self.sdk.local_space(1)(0,0,.6))
        rows=self.grids();rows[0].local_grid.acquisition_time.seconds=1
        with self.assertRaises(Exception):self.sdk.local_space(1)
        rows=self.grids();rows.pop()
        with self.assertRaises(Exception):self.sdk.local_space(1)
        rows=self.grids(True);rows[0].local_grid.rle_counts[0]=3601
        with self.assertRaises(Exception):self.sdk.local_space(1)
    def test_actual_grid_no_step_or_occupied_footprint_refuse(self):
        rows=self.grids();rows[1].local_grid.data=bytes([1])*3600
        self.assertFalse(self.sdk.local_space(1)(0,0,.6))
        rows=self.grids();rows[2].local_grid.data=bytes(7200)
        self.assertFalse(self.sdk.local_space(1)(0,0,.6))


if __name__=='__main__':unittest.main()
