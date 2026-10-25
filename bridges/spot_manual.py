"""Operator teleoperation utility. Outside the thesis trainer/evaluation scope.

Original implementation using the installed, pinned Boston Dynamics SDK.
No tablet application, Rewired or SDK example source is redistributed.
"""
import base64
import json
import math
import re
import time
from spot_bridge import SpotBridge, SpotSDK, BridgeError, RPC_TIMEOUT, number


class ManualSDK(SpotSDK):
    def drive(self, forward, left, turn):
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
        return self.command_client.robot_command(command, end_time_secs=time.time()+.35, timeout=RPC_TIMEOUT)

    def sit(self):
        from bosdyn.client.robot_command import RobotCommandBuilder
        self.check_stop_pending()
        return self.command_client.robot_command(RobotCommandBuilder.synchro_sit_command(), timeout=RPC_TIMEOUT)

    def sit_complete(self, command_id):
        from bosdyn.api import basic_command_pb2
        feedback=self.command_client.robot_command_feedback(command_id, timeout=RPC_TIMEOUT)
        return feedback.feedback.synchronized_feedback.mobility_command_feedback.sit_feedback.status == basic_command_pb2.SitCommand.Feedback.STATUS_IS_SITTING

    def image(self, source):
        from bosdyn.client.image import ImageClient, build_image_request
        from bosdyn.api import image_pb2
        client=self.robot.ensure_client(ImageClient.default_service_name)
        request=build_image_request(source, quality_percent=25, image_format=image_pb2.Image.FORMAT_JPEG, resize_ratio=.5)
        self.check_stop_pending()
        result=client.get_image([request], timeout=.25)[0]
        if result.status!=image_pb2.ImageResponse.STATUS_OK or len(result.shot.image.data)>140000:
            return None
        return base64.b64encode(result.shot.image.data).decode('ascii')


class SpotManualBridge(SpotBridge):
    application_id='manual-control'
    cameras={'frontleft_fisheye_image','frontright_fisheye_image','back_fisheye_image','left_fisheye_image','right_fisheye_image'}
    def __init__(self, sdk_factory=ManualSDK, wall=time.time, **kwargs):
        super().__init__(sdk_factory=sdk_factory, **kwargs)
        self.manual=None
        self.wall=wall
        self.drive_sequence=0
        self.sitting=None

    def state_event(self, sample):
        event=super().state_event(sample)
        event['manual_ready']=bool(self.manual and self.standing_verified and self.sitting is None and self.active is None and self.ready(sample))
        event['summary']=event['summary'].replace('; trainer actions disabled','; manual utility; native obstacle avoidance ON')
        return event

    def poll(self):
        if self.sitting is not None:
            sample=self.read_sample()
            if not self.ready(sample) or self.clock()-self.sitting[1]>self.profile.timeout:
                self.faulted=True
                return [self.event('error',result='Failed',message='Sit readiness or feedback deadline lost; STOP required.')]
            if self.sdk.sit_complete(self.sitting[0]):
                self.sitting=None
        return super().poll()

    def handle(self, msg):
        if not isinstance(msg,dict): return super().handle(msg)
        op=msg.get('op')
        if op=='connect':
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
        if op=='move' and self.sitting is not None:
            return [self.result(msg.get('request',''),'Rejected','Wait for completed sit before standing.')]
        if op not in ('manual','camera'): return super().handle(msg)
        request=msg.get('request','')
        try:
            if type(msg.get('protocol')) is not int or msg['protocol']!=1 or msg.get('generation')!=self.generation or not self.generation or not re.fullmatch('[a-fA-F0-9]{32}',request):
                raise BridgeError('Invalid manual context or request.')
            if op=='camera':
                clean={k:v for k,v in msg.items() if v not in ('',None)}
                if set(clean)!={'protocol','op','generation','request','preset'} or msg['preset'] not in self.cameras:
                    raise BridgeError('Unknown camera.')
                self.require_sdk()
                # Optional image failures never admit motion or erase a STOP.
                try: data=self.sdk.image(msg['preset'])
                except Exception: data=None
                return [self.event('camera',request=request,camera=msg['preset'],image=data or '')]
            required={'protocol','op','generation','request','mode','forward','left','turn','sequence','deadline'}
            if set(msg)!=required or not self.manual or msg['mode'] not in ('drive','sit'):
                raise BridgeError('Invalid or unreviewed manual request.')
            if type(msg['sequence']) is not int or msg['sequence']<=self.drive_sequence:
                raise BridgeError('Stale manual sequence.')
            if not number(msg['deadline']) or not 0<msg['deadline']-self.wall()<=.35:
                raise BridgeError('Expired manual input.')
            for key,limit in [('forward','linear'),('left','lateral'),('turn','angular')]:
                if not number(msg[key]) or abs(msg[key])>self.manual[limit]+1e-6:
                    raise BridgeError('Manual velocity exceeds reviewed policy.')
            if math.hypot(msg['forward']/self.manual['linear'],msg['left']/self.manual['lateral'])>1.00001:
                raise BridgeError('Combined translation exceeds reviewed policy.')
            self.require_sdk();self.sample=self.read_sample()
            if not self.standing_verified or self.active is not None or self.sitting is not None or not self.ready(self.sample) or self.incoming_stop.is_set():
                raise BridgeError('Fresh completed stand, ownership and readiness required.')
            self.drive_sequence=msg['sequence']
            self.sdk.check_stop_pending()
            if msg['mode']=='sit':
                if any(msg[k]!=0 for k in ('forward','left','turn')): raise BridgeError('Sit requires zero velocity.')
                self.standing_verified=False
                self.sitting=(self.sdk.sit(),self.clock())
            else: self.sdk.drive(msg['forward'],msg['left'],msg['turn'])
            return [self.result(request,'Completed','Manual input accepted with robot-side expiry.')]
        except BridgeError as error:
            return [self.result(request,'Rejected',str(error))]
        except Exception:
            self.faulted=True
            return [self.event('error',request=request,result='Failed',message='Manual SDK operation failed; STOP required.')]
