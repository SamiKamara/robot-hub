"""Manual Control software/SDK acceptance. All robot data are synthetic."""
import copy
import json
import math
import unittest
import uuid
from unittest.mock import Mock, patch
from spot_manual import SpotManualBridge, ManualSDK
from test_spot_bridge import FakeSDK, stand_only_profile


class ManualFake(FakeSDK):
    def check_stop_pending(self): pass
    def drive(self, *axes): self.calls.append(('drive',axes))
    def sit(self): self.calls.append('sit');return 99
    def sit_complete(self, command): return True
    def image(self, source): return None


class ManualTests(unittest.TestCase):
    def setUp(self):
        self.sdk=ManualFake();self.sdk.command_complete=True
        self.bridge=SpotManualBridge(sdk_factory=lambda:self.sdk,wall=lambda:100)
        self.generation='a'*32
        self.profile={'linear':.35,'lateral':.25,'angular':.5,'identity':'SYNTHETIC-SERIAL/5.2.0','reviewed':True}
        self.connect={'protocol':1,'op':'connect','generation':self.generation,'robot':'spot','application':'manual-control',
                      'instance':'SYNTHETIC-SERIAL','host':'synthetic','username':'synthetic','password':'synthetic',
                      'profile':stand_only_profile(),'manual_json':json.dumps(self.profile)}
        self.bridge.handle(self.connect)
        self.bridge.handle(self.message('acquire'))
        self.bridge.handle(self.message('move',preset='stand'))
        self.bridge.handle(self.message('poll',request=None))
        self.bridge.handle(self.message('poll',request=None))

    def message(self,op,**fields):
        msg=dict(protocol=1,op=op,generation=self.generation,request=uuid.uuid4().hex);msg.update(fields);return msg

    def drive(self,**fields):
        msg=self.message('manual',mode='drive',forward=.1,left=0.,turn=0.,sequence=1,deadline=100.3)
        msg.update(fields);return msg

    def test_ready_then_velocity(self):
        self.assertTrue(self.bridge.standing_verified)
        result=self.bridge.handle(self.drive())
        self.assertEqual(result[-1]['result'],'Completed');self.assertIn(('drive',(.1,0.,0.)),self.sdk.calls)

    def test_invalid_vectors_and_context_never_dispatch(self):
        for field,value in [('forward',float('nan')),('left',float('inf')),('turn',1),('forward',True),('deadline',100),('deadline',101),('sequence',False),('generation','c'*32),('arbitrary',1),('protocol',True)]:
            with self.subTest(field=field,value=value):
                before=len(self.sdk.calls);row=self.bridge.handle(self.drive(**{field:value}))
                self.assertEqual(row[-1]['result'],'Rejected');self.assertFalse(any(isinstance(c,tuple) for c in self.sdk.calls[before:]))

    def test_diagonal_and_replay(self):
        self.assertEqual(self.bridge.handle(self.drive(forward=.35,left=.25))[-1]['result'],'Rejected')
        self.bridge.handle(self.drive())
        count=sum(isinstance(c,tuple) for c in self.sdk.calls)
        self.assertEqual(self.bridge.handle(self.drive())[-1]['result'],'Rejected')
        self.assertEqual(count,sum(isinstance(c,tuple) for c in self.sdk.calls))

    def test_lease_fault_stale_and_stop_refuse_drive(self):
        for failure in ('lease','fault','stale','stop','stand'):
            self.setUp()
            if failure=='lease':self.sdk.alive=False
            if failure=='fault':self.sdk.data['faulted']=True
            if failure=='stale':self.sdk.data['age_seconds']=10
            if failure=='stop':self.bridge.incoming_stop.set()
            if failure=='stand':self.bridge.standing_verified=False
            self.assertEqual(self.bridge.handle(self.drive())[-1]['result'],'Rejected',failure)

    def test_sit_waits_for_feedback_and_new_stand(self):
        self.assertEqual(self.bridge.handle(self.drive(mode='sit',forward=0))[-1]['result'],'Completed')
        self.assertFalse(self.bridge.standing_verified)
        self.assertEqual(self.bridge.handle(self.drive(sequence=2))[-1]['result'],'Rejected')
        self.bridge.handle(self.message('poll',request=None))
        self.bridge.handle(self.message('move',preset='stand'))
        self.bridge.handle(self.message('poll',request=None))
        self.bridge.handle(self.message('poll',request=None))
        self.assertTrue(self.bridge.standing_verified)

    def test_changed_or_missing_review_cannot_acquire(self):
        for change in ({'identity':'other'},{'reviewed':False},{'linear':1}):
            sdk=ManualFake();bridge=SpotManualBridge(sdk_factory=lambda:sdk)
            config=copy.deepcopy(self.connect);profile=dict(self.profile,**change);config['manual_json']=json.dumps(profile)
            bridge.handle(config);result=bridge.handle(self.message('acquire'))
            self.assertEqual(result[-1]['result'],'Rejected');self.assertNotIn('acquire',sdk.calls)

    def test_camera_source_allowlist(self):
        self.assertEqual(self.bridge.handle(self.message('camera',preset='arbitrary'))[-1]['result'],'Rejected')
        self.assertEqual(self.bridge.handle(self.message('camera',preset='frontleft_fisheye_image'))[-1]['kind'],'camera')


class NativeSDKTests(unittest.TestCase):
    def test_velocity_protobuf_avoidance_and_expiry(self):
        sdk=ManualSDK();sdk.command_client=Mock();sdk.check_stop_pending=Mock()
        with patch('spot_manual.time.time',return_value=100): sdk.drive(.2,-.1,.3)
        args=sdk.command_client.robot_command.call_args
        self.assertAlmostEqual(args.kwargs['end_time_secs'],100.35)
        mobility=args.args[0].synchronized_command.mobility_command
        self.assertAlmostEqual(mobility.se2_velocity_request.velocity.linear.x,.2)
        self.assertAlmostEqual(mobility.se2_velocity_request.velocity.linear.y,-.1)
        self.assertAlmostEqual(mobility.se2_velocity_request.velocity.angular,.3)
        from bosdyn.api.spot import robot_command_pb2 as spot
        params=spot.MobilityParams();mobility.params.Unpack(params)
        for name in ('disable_vision_body_obstacle_avoidance','disable_vision_foot_obstacle_avoidance','disable_vision_foot_constraint_avoidance'):
            self.assertFalse(getattr(params.obstacle_params,name))
        sdk.check_stop_pending.assert_called_once()

    def test_camera_actual_sdk_request(self):
        from bosdyn.api import image_pb2
        client=Mock();response=image_pb2.ImageResponse(status=image_pb2.ImageResponse.STATUS_OK)
        response.shot.image.data=b'jpeg';client.get_image.return_value=[response]
        sdk=ManualSDK();sdk.robot=Mock();sdk.robot.ensure_client.return_value=client;sdk.check_stop_pending=Mock()
        self.assertEqual(sdk.image('frontleft_fisheye_image'),'anBlZw==')
        request=client.get_image.call_args.args[0][0]
        self.assertEqual(request.image_source_name,'frontleft_fisheye_image')
        self.assertAlmostEqual(request.resize_ratio,.5)


if __name__=='__main__':unittest.main()
