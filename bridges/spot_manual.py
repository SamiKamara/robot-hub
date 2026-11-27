"""Operator teleoperation utility. Outside the thesis trainer/evaluation scope.

Original implementation using the installed, pinned Boston Dynamics SDK.
No tablet application, Rewired or SDK example source is redistributed.
"""
import base64
import json
import math
import re
import time
from pathlib import Path

from spot_bridge import BridgeError, PollInterrupted, RPC_TIMEOUT, number
from spot_preparation import PreparedSpotBridge, PreparedSpotSDK
from spot_manual_dances import DanceDrive, built_in_dance, fun_dance_v3


DANCE_FILE = Path(__file__).with_name('default_dance.csq')
DANCE_START_DELAY = .75


class ManualSDK(PreparedSpotSDK):
    dance_client = None
    dance_status = 'Choreography capability has not been checked.'

    def connect(self, host, username, password):
        super().connect(host, username, password)
        from bosdyn.client.license import LicenseClient
        try:
            from bosdyn.choreography.client.choreography import ChoreographyClient
        except ImportError:
            self.dance_status = 'Built-in dance available. SDK choreography client missing.'
            return
        if ChoreographyClient.default_service_name not in self.robot.authorities_by_name:
            self.dance_status = 'Built-in dance available. Spot has no Choreography service.'
            return
        try:
            self.check_stop_pending()
            client = self.robot.ensure_client(LicenseClient.default_service_name)
            feature = ChoreographyClient.license_name
            if not client.get_feature_enabled([feature], timeout=min(self.request_timeout(), 1.0)).get(feature):
                self.dance_status = 'Built-in dance available. Spot has no Choreography license.'
                return
            self.robot.service_client_factories_by_type[ChoreographyClient.service_type] = ChoreographyClient
            self.dance_client = self.robot.ensure_client(ChoreographyClient.default_service_name)
            self.dance_status = 'Boston Dynamics example dance available.'
        except PollInterrupted:
            raise
        except Exception:
            self.dance_status = 'Built-in dance available. Could not verify Spot Choreography.'

    def upload_dance(self):
        from bosdyn.choreography.client.choreography import load_choreography_sequence_from_txt_file
        sequence = load_choreography_sequence_from_txt_file(DANCE_FILE)
        self.check_stop_pending()
        return sequence, self.dance_client.upload_choreography_async(
            sequence, non_strict_parsing=True, timeout=RPC_TIMEOUT)

    def execute_dance(self, name):
        self.check_stop_pending()
        return self.dance_client.execute_choreography_async(
            name, time.time() + DANCE_START_DELAY, 0, timeout=RPC_TIMEOUT)

    def dance_feedback(self):
        self.check_stop_pending()
        return self.dance_client.get_choreography_status_async(timeout=RPC_TIMEOUT)

    def drive(self, forward, left, turn, duration=.35):
        from bosdyn.client.robot_command import RobotCommandBuilder
        from bosdyn.api.spot import robot_command_pb2 as spot
        # Keep all native avoidance switches on, including body/foot obstacles.
        params = RobotCommandBuilder.mobility_params()
        params.obstacle_params.disable_vision_body_obstacle_avoidance = False
        params.obstacle_params.disable_vision_foot_obstacle_avoidance = False
        params.obstacle_params.disable_vision_foot_constraint_avoidance = False
        params.locomotion_hint = spot.HINT_AUTO
        command = RobotCommandBuilder.synchro_velocity_command(forward, left, turn, params=params)
        self.check_stop_pending()
        # Robot-side expiry continues to work if Unity/stdio/Python stops updating.
        return self.command_client.robot_command(command, end_time_secs=time.time()+duration, timeout=.3)

    def dance_pose(self, roll, pitch, yaw, height):
        from bosdyn import geometry
        from bosdyn.client.robot_command import RobotCommandBuilder
        self.check_stop_pending()
        command = RobotCommandBuilder.synchro_stand_command(
            body_height=height, footprint_R_body=geometry.EulerZXY(roll=roll, pitch=pitch, yaw=yaw))
        return self.command_client.robot_command(command, timeout=RPC_TIMEOUT)

    def sit(self):
        from bosdyn.client.robot_command import RobotCommandBuilder
        self.check_stop_pending()
        return self.command_client.robot_command(RobotCommandBuilder.synchro_sit_command(), timeout=RPC_TIMEOUT)

    def sit_complete(self, command_id):
        from bosdyn.api import basic_command_pb2
        feedback=self.command_client.robot_command_feedback(command_id, timeout=RPC_TIMEOUT)
        return feedback.feedback.synchronized_feedback.mobility_command_feedback.sit_feedback.status == basic_command_pb2.SitCommand.Feedback.STATUS_IS_SITTING

    def request_image(self, source):
        from bosdyn.client.image import ImageClient, build_image_request
        from bosdyn.api import image_pb2
        client=self.robot.ensure_client(ImageClient.default_service_name)
        # Spot's body image service accepts native-size JPEG only.
        request=build_image_request(source, quality_percent=25, image_format=image_pb2.Image.FORMAT_JPEG)
        self.check_stop_pending()
        return client.get_image_async([request], timeout=1.0)


class SpotManualBridge(PreparedSpotBridge):
    application_id='manual-control'
    cameras={'frontleft_fisheye_image','frontright_fisheye_image','back_fisheye_image','left_fisheye_image','right_fisheye_image'}
    def __init__(self, sdk_factory=ManualSDK, wall=time.time, **kwargs):
        super().__init__(sdk_factory=sdk_factory, **kwargs)
        self.manual=None
        self.wall=wall
        self.drive_sequence=0
        self.sitting=None
        self.dance=None
        self.camera=None

    @property
    def prepared_application(self):
        return self.manual is not None

    def state_event(self, sample):
        event=super().state_event(sample)
        event['manual_ready']=bool(self.manual and self.standing_verified and self.sitting is None
                                   and self.active is None and self.dance is None and self.ready(sample))
        event['manual_dance_status']=self.sdk.dance_status
        event['manual_prepare_reason']=self.preparation_reason(sample)
        event['summary']=event['summary'].replace('; trainer actions disabled','; manual utility; native avoidance on for driving')
        return event

    def poll(self):
        from bosdyn.client.exceptions import RetryableRpcError
        self.require_sdk()
        try:
            sample=self.read_sample()
            if (not self.stopped and self.profile and number(self.sample_age(sample)) and not self.fresh(sample)
                    and sample['instance']==self.profile.expected_serial and sample['version']==self.profile.expected_version
                    and sample['upright'] and sample['time_sync'] and not sample['faulted'] and self.estop_ready(sample)
                    and (not self.owned or (self.sdk.control_alive() and (not self.was_motion_ready or sample['powered'])))):
                return self.pause_poll('Waiting for a fresh Spot measurement. Drive input is paused.')
            if self.sitting is not None:
                if not self.ready(sample) or self.clock()-self.sitting[1]>self.profile.timeout:
                    self.faulted=True
                    return [self.event('error',result='Failed',message='Sit readiness or feedback deadline lost; STOP required.')]
                if self.sdk.sit_complete(self.sitting[0]):
                    self.sitting=None
            events = self.poll_sample(sample)
        except RetryableRpcError:
            return self.pause_poll('Spot is temporarily slow to respond. Drive input is paused.')
        if self.dance is not None:
            events.extend(self.poll_dance())
        if self.camera is not None and self.camera[2].done():
            request, source, future = self.camera
            self.camera = None
            events.append(self.camera_result(request, source, future))
        return events

    def pause_poll(self, message):
        if self.dance is not None and self.dance['phase'] == 'native':
            self.recover_dance(self.dance)
        self.sample = None
        return [self.event('manual_paused',message=message)]

    def defer_motion_feedback(self, sample, feedback, action):
        return (action['preset'] == self.profile.stand_preset and self.fresh(sample)
                and not feedback['failed'] and not self.feedback_fresh(feedback))

    def camera_result(self, request, source, future=None):
        from bosdyn.api import image_pb2
        encoded = ''
        try:
            response = future.result()[0] if future is not None else None
            if response is not None and response.status == image_pb2.ImageResponse.STATUS_OK:
                frame = response.shot.image
                if frame.format == image_pb2.Image.FORMAT_JPEG and 0 < len(frame.data) <= 140000:
                    encoded = base64.b64encode(frame.data).decode('ascii')
        except Exception:
            pass  # Optional video RPCs are independent of motion readiness.
        return self.event('camera', request=request, camera=source, image=encoded)

    def start_dance(self, request, fun=False):
        self.require_sdk()
        if not self.manual or not self.standing_verified or self.sitting is not None or self.active is not None or self.dance is not None or request in self.seen_requests:
            raise BridgeError('Stand and finish other manual commands before playing the dance.')
        if self.sample is None or not self.ready(self.sample) or self.incoming_stop.is_set():
            raise BridgeError('Fresh Spot telemetry and a prepared manual session are required.')
        if self.sample['velocity'] > self.profile.stop_velocity_tolerance:
            raise BridgeError('Wait for Spot to settle and press Play dance again.')
        self.seen_requests.add(request)
        if fun:
            steps = fun_dance_v3(self.manual['linear'], self.manual['angular'])
            return self.start_native_dance(request, steps, 'Playing Spot Fun Dance V3.')
        if self.sdk.dance_client is None:
            return self.start_native_dance(request)
        try:
            sequence, future = self.sdk.upload_dance()
        except PollInterrupted:
            raise
        except Exception:
            return self.start_native_dance(request)
        duration = max(move.start_slice + move.requested_slices for move in sequence.moves) * 60 / sequence.slices_per_minute
        self.dance = dict(request=request, sequence=sequence.name, future=future, phase='upload',
                          deadline=self.clock() + duration + 12, execution_id=None, observed=False)
        return [self.result(request, 'Accepted', 'Uploading the Boston Dynamics example dance.')]

    def start_native_dance(self, request, steps=None, message='Playing the built-in dance with standard Spot commands.'):
        if steps is None:
            steps = built_in_dance(self.manual['lateral'], self.manual['angular'])
        now = self.clock()
        self.dance = dict(request=request, phase='native', future=None, steps=steps, step=-1, step_end=now,
                          completion_stamp=self.sample['stamp'], completion_count=0,
                          deadline=now + sum(step.duration + .4 for step in steps) + 15)
        return [self.result(request, 'Accepted', message)]

    def advance_native_dance(self, action):
        now = self.clock()
        request = action['request']
        if action['phase'] == 'final_stand':
            feedback = self.sdk.feedback(action['command'])
            if not self.feedback_fresh(feedback) or feedback['failed']:
                raise RuntimeError('Final stand feedback unavailable.')
            if self.motion_complete(self.sample, feedback, action):
                self.dance = None
                self.standing_verified = True
                message = 'Dance interrupted. Spot is standing.' if action.get('interrupted') else 'Dance completed. Spot is standing.'
                return [self.result(request, 'Completed', message)]
            return []

        next_step = now >= action['step_end']
        if next_step:
            action['step'] += 1
            self.actuation_attempted = True
            self.standing_verified = False
            if action['step'] == len(action['steps']):
                self.finish_dance_in_stand(action)
                return []
            action['step_end'] = now + action['steps'][action['step']].duration
        step = action['steps'][action['step']]
        if isinstance(step,DanceDrive):
            # Refresh only from observed live polls. Each command expires on Spot.
            self.sdk.drive(step.forward, step.left, step.turn,
                           duration=min(.6, action['step_end'] - now))
        elif next_step:
            self.sdk.dance_pose(step.roll, step.pitch, step.yaw, step.height)
        return []

    def finish_dance_in_stand(self, action):
        command = self.sdk.stand()
        action.update(phase='final_stand', command=command, completion_stamp=self.sample['stamp'], completion_count=0)

    def recover_dance(self, action):
        if not action.get('interrupted'):
            action.update(phase='recover_stand', interrupted=True, deadline=self.clock() + self.profile.timeout)

    def poll_dance(self):
        from bosdyn.api.spot.choreography_sequence_pb2 import ChoreographyStatusResponse as Status
        from bosdyn.client.exceptions import RetryableRpcError
        from bosdyn.client.robot_command import ExpiredError
        action = self.dance
        request = action['request']
        future = action['future']
        try:
            if not self.ready(self.sample) or self.clock() >= action['deadline']:
                raise RuntimeError()
            if action['phase'] == 'recover_stand':
                self.finish_dance_in_stand(action)
                return [self.result(request, 'Running', 'Dance interrupted by a delayed response. Verifying stand.')]
            if action['phase'] in ('native', 'final_stand'):
                return self.advance_native_dance(action)
            if not future.done():
                return []
            response = future.result()
            if action['phase'] == 'upload':
                if self.sample['velocity'] > self.profile.stop_velocity_tolerance:
                    self.dance = None
                    return [self.result(request, 'Rejected', 'Wait for Spot to settle and press Play dance again.')]
                self.actuation_attempted = True
                self.standing_verified = False
                action['phase'] = 'execute'  # Retain possible motion even if delivery fails.
                action['future'] = self.sdk.execute_dance(action['sequence'])
                return [self.result(request, 'Running', 'Starting the example dance.')]
            if action['phase'] == 'execute':
                action['execution_id'] = response.execution_id
                action['phase'] = 'status'
            else:
                status, valid_at = response
                matching = status.execution_id == action['execution_id'] and status.execution_id > 0
                if number(valid_at) and -.01 <= self.wall() - valid_at <= self.profile.freshness:
                    if matching and status.status == Status.STATUS_DANCING:
                        action['observed'] = True
                    if status.status == Status.STATUS_COMPLETED_SEQUENCE and (matching or
                            (action['observed'] and status.execution_id == 0 and status.sequence_name in ('', action['sequence']))):
                        self.finish_dance_in_stand(action)
                        return []
                    if status.status in (Status.STATUS_FALLEN, Status.STATUS_POWERED_OFF) or (
                            status.status == Status.STATUS_INTERRUPTED and (matching or action['observed'])):
                        raise RuntimeError()
            action['future'] = self.sdk.dance_feedback()
            return []
        except PollInterrupted:
            return []  # The reader already queued priority STOP.
        except (RetryableRpcError, ExpiredError):
            if action['phase'] == 'upload':
                return self.start_native_dance(request)
            if action['phase'] != 'final_stand':
                self.recover_dance(action)
            return self.pause_poll('Spot response delayed during dance. Waiting for fresh state.')
        except Exception:
            if action['phase'] == 'upload' and self.ready(self.sample):
                return self.start_native_dance(request)
            self.faulted = True
            return [self.event('error', request=request, result='Failed', message='Dance readiness or feedback lost; STOP required.')]

    def stop(self, request):
        if request and self.camera is not None:
            self.camera[2].cancel()
            self.camera = None
        if request and self.dance is not None:
            if self.dance['future'] is not None:
                self.dance['future'].cancel()
            self.dance = None
        return super().stop(request)

    def handle(self, msg):
        if not isinstance(msg,dict): return super().handle(msg)
        op=msg.get('op')
        if op=='connect':
            if self.generation:
                return super().handle(msg)
            msg=dict(msg)
            raw=msg.pop('manual_json',None)
            try:
                p=json.loads(raw)
                hp=msg.get('profile',{})
                if not isinstance(p,dict) or set(p)!={'linear','lateral','angular','identity','reviewed'} or p['reviewed'] is not True or p['identity']!=hp.get('expected_serial','')+'/'+hp.get('expected_version',''):
                    raise ValueError()
                for key,upper in [('linear',.5),('lateral',.35),('angular',.75)]:
                    if not number(p[key]) or not 0<p[key]<=upper: raise ValueError()
                if hp.get('stand_only') is not True: raise ValueError()
                self.manual=p
            except (ValueError,TypeError,KeyError):
                self.manual=None;msg['profile']={}
            return super().handle(msg)
        if op=='stop': self.sitting=None
        if op=='move' and (self.sitting is not None or self.dance is not None):
            return [self.result(msg.get('request',''),'Rejected','Wait for the current action before standing.')]
        if op not in ('manual','camera','dance','dance_fun_v3'): return super().handle(msg)
        request=msg.get('request','')
        try:
            if type(msg.get('protocol')) is not int or msg['protocol']!=1 or msg.get('generation')!=self.generation or not self.generation or not isinstance(request,str) or not re.fullmatch('[a-fA-F0-9]{32}',request):
                raise BridgeError('Invalid manual context or request.')
            if op in ('dance','dance_fun_v3'):
                clean={k:v for k,v in msg.items() if v not in ('',None)}
                if set(clean)!={'protocol','op','generation','request','deadline'} or not number(msg['deadline']) or not 0<msg['deadline']-self.wall()<=2:
                    raise BridgeError('Expired or invalid dance request.')
                return self.start_dance(request, fun=op=='dance_fun_v3')
            if op=='camera':
                clean={k:v for k,v in msg.items() if v not in ('',None)}
                if set(clean)!={'protocol','op','generation','request','preset'} or msg['preset'] not in self.cameras:
                    raise BridgeError('Unknown camera.')
                self.require_sdk()
                if self.camera is None:
                    try: self.camera = (request, msg['preset'], self.sdk.request_image(msg['preset']))
                    except PollInterrupted: raise
                    except Exception: return [self.camera_result(request, msg['preset'])]
                return []
            required={'protocol','op','generation','request','mode','forward','left','turn','sequence','deadline'}
            if set(msg)!=required or not self.manual or msg['mode'] not in ('drive','sit'):
                raise BridgeError('Invalid or unreviewed manual request.')
            if type(msg['sequence']) is not int or msg['sequence']<=self.drive_sequence:
                raise BridgeError('Stale manual sequence.')
            if not number(msg['deadline']) or not 0<msg['deadline']-self.wall()<=.35:
                status = 'Deferred' if msg['mode']=='drive' else 'Rejected'
                return [self.result(request,status,'Expired manual input.')]
            for key,limit in [('forward','linear'),('left','lateral'),('turn','angular')]:
                if not number(msg[key]) or abs(msg[key])>self.manual[limit]+1e-6:
                    raise BridgeError('Manual velocity exceeds reviewed policy.')
            if math.hypot(msg['forward']/self.manual['linear'],msg['left']/self.manual['lateral'])>1.00001:
                raise BridgeError('Combined translation exceeds reviewed policy.')
            self.require_sdk()
            if self.sample is None or not self.standing_verified or self.active is not None or self.sitting is not None or self.dance is not None or not self.ready(self.sample) or self.incoming_stop.is_set():
                status = 'Deferred' if msg['mode']=='drive' else 'Rejected'
                return [self.result(request,status,'Fresh completed stand, ownership and readiness required.')]
            self.drive_sequence=msg['sequence']
            self.sdk.check_stop_pending()
            if msg['mode']=='sit':
                if any(msg[k]!=0 for k in ('forward','left','turn')): raise BridgeError('Sit requires zero velocity.')
                self.standing_verified=False
                self.sitting=(self.sdk.sit(),self.clock())
            else:
                from bosdyn.client.exceptions import RetryableRpcError
                from bosdyn.client.robot_command import ExpiredError
                try:
                    self.sdk.drive(msg['forward'],msg['left'],msg['turn'])
                except (RetryableRpcError, ExpiredError):
                    return [self.result(request,'Deferred','Spot did not acknowledge this velocity update.')]
            return [self.result(request,'Completed','Manual input accepted with robot-side expiry.')]
        except BridgeError as error:
            return [self.result(request,'Rejected',str(error))]
        except PollInterrupted:
            return []
        except Exception:
            self.faulted=True
            return [self.event('error',request=request,result='Failed',message='Manual SDK operation failed; STOP required.')]
