"""Manual Control software/SDK acceptance. All robot data are synthetic."""
import copy
import json
import math
import time
import unittest
import uuid
from concurrent.futures import Future
from dataclasses import replace
from types import SimpleNamespace
from unittest.mock import Mock, patch
from spot_manual import DANCE_FILE, SpotManualBridge, ManualSDK
from spot_preparation import StartupPowerRejected, StartupPowerUncertain
from test_spot_bridge import FakeSDK, stand_only_profile


class ManualFake(FakeSDK):
    dance_client = object()
    dance_status = 'Synthetic dance available.'
    wall = staticmethod(time.time)

    def check_stop_pending(self): pass
    def drive(self, *axes, duration=.35): self.calls.append(('drive',axes))
    def dance_pose(self, roll, pitch, yaw, height): self.calls.append(('dance_pose', roll, pitch, yaw, height))
    def sit(self): self.calls.append('sit');return 99
    def sit_complete(self, command): return True
    def request_image(self, source):
        future = Future()
        future.set_result([])
        return future
    def upload_dance(self):
        from bosdyn.api.spot.choreography_sequence_pb2 import ChoreographySequence
        from google.protobuf import text_format
        self.calls.append('dance_upload')
        future = Future()
        future.set_result(None)
        return text_format.Parse(DANCE_FILE.read_text(encoding='utf-8'), ChoreographySequence()), future

    def execute_dance(self, name):
        self.calls.append(('dance_execute', name))
        future = Future()
        future.set_result(SimpleNamespace(execution_id=1))
        return future

    def dance_feedback(self):
        from bosdyn.api.spot.choreography_sequence_pb2 import ChoreographyStatusResponse
        future = Future()
        future.set_result((ChoreographyStatusResponse(
            status=ChoreographyStatusResponse.STATUS_COMPLETED_SEQUENCE, execution_id=1), self.wall()))
        return future


class ManualTests(unittest.TestCase):
    def setUp(self):
        self.sdk=ManualFake();self.sdk.command_complete=True
        self.sdk.wall=lambda:100
        self.now=0.
        self.bridge=SpotManualBridge(sdk_factory=lambda:self.sdk,wall=lambda:100,clock=lambda:self.now)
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

    def test_stand_feedback_delay_waits_with_power_and_then_verifies_fresh_feedback(self):
        self.bridge.handle(self.message('move',preset='stand'))
        self.sdk.feedback_age=-.02
        row=self.bridge.handle(self.message('poll',request=None))[-1]
        self.assertEqual(row['result'],'Running')
        self.assertFalse(self.bridge.faulted)
        self.assertTrue(self.sdk.data['powered'])
        self.assertFalse(self.bridge.standing_verified)
        self.sdk.feedback_age=.01
        for _ in range(2):self.bridge.handle(self.message('poll',request=None))
        self.assertTrue(self.bridge.standing_verified)
        self.assertNotIn('safe_stop',self.sdk.calls)

    def test_native_power_rejection_resolves_startup_and_allows_verified_cleanup(self):
        self.sdk.data.update(powered=False,power_off=True)
        self.bridge.standing_verified=False
        self.sdk.power_on=Mock(side_effect=StartupPowerRejected('Spot rejected motor startup: STATUS_ESTOPPED.'))
        row=self.bridge.handle(self.message('power_on'))[-1]
        self.assertEqual(row['result'],'Failed')
        self.assertIn('STATUS_ESTOPPED',row['message'])
        self.assertTrue(self.bridge.power_action['terminal'])
        self.assertIsNone(self.bridge.active)
        self.bridge.handle(self.message('stop'))
        self.sdk.stop_complete=True
        for _ in range(3):self.bridge.handle(self.message('poll',request=None))
        self.assertTrue(self.bridge.stop_verified)
        self.assertEqual(self.bridge.handle(self.message('release'))[-1]['result'],'Completed')

    def test_uncertain_power_delivery_still_retains_cleanup_responsibility(self):
        self.sdk.data.update(powered=False,power_off=True)
        self.bridge.standing_verified=False
        self.sdk.fail_power=True
        self.assertEqual(self.bridge.handle(self.message('power_on'))[-1]['result'],'Failed')
        self.assertFalse(self.bridge.power_action['terminal'])
        self.bridge.handle(self.message('stop'))
        self.sdk.stop_complete=True
        for _ in range(3):self.bridge.handle(self.message('poll',request=None))
        self.assertFalse(self.bridge.stop_verified)

    def test_invalid_vectors_and_context_never_dispatch(self):
        for field,value in [('forward',float('nan')),('left',float('inf')),('turn',1),('forward',True),('deadline',100),('deadline',101),('sequence',False),('generation','c'*32),('arbitrary',1),('protocol',True)]:
            with self.subTest(field=field,value=value):
                before=len(self.sdk.calls);row=self.bridge.handle(self.drive(**{field:value}))
                self.assertEqual(row[-1]['result'],'Deferred' if field=='deadline' else 'Rejected')
                self.assertFalse(any(isinstance(c,tuple) for c in self.sdk.calls[before:]))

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
            if failure=='fault':
                self.sdk.data['faulted']=True
                self.bridge.handle(self.message('poll',request=None))
            if failure=='stale':self.now=10
            if failure=='stop':self.bridge.incoming_stop.set()
            if failure=='stand':self.bridge.standing_verified=False
            self.assertEqual(self.bridge.handle(self.drive())[-1]['result'],'Deferred',failure)

    def test_endpoint_uses_its_watchdog_and_motion_state_stays_fresh(self):
        endpoint = self.sdk.data['estop_endpoints'][0]
        endpoint.update(age=1.5, timeout=5.)
        self.bridge.handle(self.message('poll',request=None))
        self.assertEqual(self.bridge.handle(self.drive())[-1]['result'], 'Completed')
        self.sdk.data['age_seconds'] = 1.5
        self.bridge.handle(self.message('poll',request=None))
        self.assertEqual(self.bridge.handle(self.drive(sequence=2))[-1]['result'], 'Deferred')
        self.sdk.data['age_seconds'] = .01
        endpoint['age'] = 5.
        self.bridge.handle(self.message('poll',request=None))
        self.assertEqual(self.bridge.handle(self.drive(sequence=2))[-1]['result'], 'Deferred')

    def test_expired_software_stop_is_reconnected_only_on_explicit_prepare(self):
        self.sdk.held=self.sdk.alive=False
        self.sdk.calls.clear()
        self.sdk.data.update(powered=False,power_off=True)
        self.sdk.data['estop_endpoints'][0].update(
            name='Estop NoGUI',role='PDB_rooted',age=120.,timeout=5.)
        self.connect['profile']['external_stop_description']='Operator-controlled independent physical power cutoff'
        self.bridge=SpotManualBridge(sdk_factory=lambda:self.sdk,wall=lambda:100,clock=lambda:self.now)
        state=self.bridge.handle(self.connect)[-1]
        self.assertTrue(state['acquire_allowed'])
        self.assertIn('Hub software E-stop',state['manual_prepare_reason'])
        def recover(profile):
            self.sdk.calls.append('prepare_estop')
            self.sdk.data['estop_endpoints'][0].update(id='renewed',name='Robot Hub Manual Control',age=.01)
            self.sdk.prepared_estop_keepalive=object()
            return 'synthetic-config','renewed'
        self.sdk.prepare_estop=Mock(side_effect=recover)
        self.sdk.prepare_estop.assert_not_called()
        reply=self.bridge.handle(self.message('acquire'))
        self.assertEqual(reply[0]['result'],'Accepted')
        self.assertTrue(reply[-1]['control_owned'])
        self.assertEqual(self.bridge.profile.estop_endpoint_id,'renewed')
        self.assertLess(self.sdk.calls.index('prepare_estop'),self.sdk.calls.index('acquire'))
        self.assertNotIn('power_on',self.sdk.calls)

    def test_software_stop_recovery_requires_independent_cutoff_and_expired_clear_endpoint(self):
        self.bridge.owned=False
        self.bridge.profile=replace(self.bridge.profile,external_stop_description='Independent physical cutoff')
        self.sdk.data.update(powered=False,power_off=True)
        endpoint=self.sdk.data['estop_endpoints'][0]
        endpoint.update(name='Estop NoGUI',role='PDB_rooted',age=120.,timeout=5.)
        sample=self.bridge.read_sample()
        self.assertTrue(self.bridge.can_reconnect_estop(sample))
        for change in ({'name':'Tablet operator'},{'level_none':False},{'age':.2},{'id':'unknown'}):
            modified=copy.deepcopy(sample)
            modified['estop_endpoints'][0].update(change)
            self.assertFalse(self.bridge.can_reconnect_estop(modified),change)
        self.bridge.profile=replace(self.bridge.profile,external_stop_description='')
        self.assertFalse(self.bridge.can_reconnect_estop(sample))

    def test_low_battery_fault_explains_preparation_blocker_without_actuation(self):
        self.sdk.data.update(powered=False,power_off=True,faulted=True,
                             low_battery_fault=True,battery_percent=4.6)
        self.bridge.owned=False
        self.sdk.calls.clear()
        row=self.bridge.handle(self.message('poll',request=None))[0]
        self.assertFalse(row['acquire_allowed'])
        self.assertIn('low battery fault (4.6%)',row['manual_prepare_reason'])
        self.assertIn('Charge or replace',row['manual_prepare_reason'])
        self.assertEqual(set(self.sdk.calls),{'sample'})

    def test_empty_stop_configuration_after_reboot_can_be_prepared(self):
        self.bridge.owned=False
        self.bridge.profile=replace(self.bridge.profile,external_stop_description='Independent physical cutoff')
        self.sdk.data.update(powered=False,power_off=True,estop_config_id='',estop_endpoints=[])
        sample=self.bridge.read_sample()
        self.assertTrue(self.bridge.can_reconnect_estop(sample))
        sample['estop_none']=False
        self.assertFalse(self.bridge.can_reconnect_estop(sample))
        sample.update(estop_none=True,estop_config_id='unreviewed')
        self.assertFalse(self.bridge.can_reconnect_estop(sample))

    def test_sit_waits_for_feedback_and_new_stand(self):
        self.assertEqual(self.bridge.handle(self.drive(mode='sit',forward=0))[-1]['result'],'Completed')
        self.assertFalse(self.bridge.standing_verified)
        self.assertEqual(self.bridge.handle(self.drive(sequence=2))[-1]['result'],'Deferred')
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
        self.assertEqual(self.bridge.handle(self.message('camera',preset='frontleft_fisheye_image')),[])
        self.assertEqual(self.bridge.handle(self.message('poll',request=None))[-1]['kind'],'camera')

    def test_dance_uses_bound_sequence_and_requires_fresh_stand_after_completion(self):
        request = self.message('dance', deadline=101)
        self.assertEqual(self.bridge.handle(request)[-1]['result'], 'Accepted')
        self.assertEqual(self.bridge.handle(self.drive())[-1]['result'], 'Deferred')
        self.assertEqual(self.bridge.handle(self.message('move', preset='stand'))[-1]['result'], 'Rejected')
        for _ in range(5):
            rows = self.bridge.handle(self.message('poll', request=None))
        self.assertEqual(rows[-1]['result'], 'Completed')
        self.assertIn(('dance_execute', 'Upload Choreography Example'), self.sdk.calls)
        self.assertTrue(self.bridge.standing_verified)
        self.assertEqual(self.bridge.handle(request)[-1]['result'], 'Rejected')

    def test_missing_license_plays_native_steps_and_verifies_final_stand(self):
        self.sdk.dance_client = None
        self.sdk.dance_status = 'Built-in dance available.'
        row = self.bridge.handle(self.message('dance', deadline=101))[-1]
        self.assertEqual(row['result'], 'Accepted')
        self.assertEqual(self.bridge.handle(self.drive())[-1]['result'], 'Deferred')
        for _ in range(65):
            self.now += .4
            rows = self.bridge.handle(self.message('poll', request=None))
            if any(row.get('result')=='Completed' for row in rows): break
        self.assertEqual(rows[-1]['message'], 'Dance completed. Spot is standing.')
        self.assertNotIn('dance_upload', self.sdk.calls)
        axes = [call[1] for call in self.sdk.calls if isinstance(call, tuple) and call[0]=='drive']
        self.assertTrue(any(left>0 for _, left, _ in axes))
        self.assertTrue(any(left<0 for _, left, _ in axes))
        self.assertTrue(any(turn>0 for _, _, turn in axes))
        self.assertTrue(all(forward==0 and abs(left)<=.125 and abs(turn)<=.3 for forward, left, turn in axes))
        self.assertIn(('dance_pose', .08, -.06, 0, 0), self.sdk.calls)
        self.assertTrue(self.bridge.standing_verified)
        self.assertEqual(self.bridge.handle(self.drive())[-1]['result'], 'Completed')

    def test_stop_and_lost_readiness_prevent_further_native_steps(self):
        for stop in (True, False):
            self.setUp()
            self.sdk.dance_client = None
            self.bridge.handle(self.message('dance', deadline=101))
            self.bridge.handle(self.message('poll', request=None))
            count = self.sdk.calls.count(('drive', (0, .125, 0)))
            self.assertEqual(count, 1)
            if stop: self.bridge.handle(self.message('stop'))
            else: self.sdk.alive = False
            self.now += .4
            rows = self.bridge.handle(self.message('poll', request=None))
            self.assertEqual(self.sdk.calls.count(('drive', (0, .125, 0))), count)
            if not stop: self.assertTrue(any(row['kind']=='error' for row in rows))

    def test_native_dance_timeout_returns_to_powered_stand(self):
        from bosdyn.client.exceptions import TimedOutError
        self.sdk.dance_client = None
        self.bridge.handle(self.message('dance', deadline=101))
        with patch.object(self.sdk, 'drive', side_effect=TimedOutError(None, 'Synthetic delay')):
            self.assertEqual(self.bridge.handle(self.message('poll', request=None))[-1]['kind'], 'manual_paused')
        for _ in range(3):
            rows = self.bridge.handle(self.message('poll', request=None))
        self.assertEqual(rows[-1]['message'], 'Dance interrupted. Spot is standing.')
        self.assertTrue(self.bridge.standing_verified)
        self.assertTrue(self.sdk.data['powered'])
        self.assertNotIn('safe_stop', self.sdk.calls)

    def test_fun_dance_dispatches_uploaded_script_movements_with_existing_lease(self):
        self.bridge.manual.update(linear=.15, angular=.3)
        request = self.message('dance_fun_v3', deadline=101)
        response = self.bridge.handle(request)[-1]
        self.assertEqual((response['result'], response['message']), ('Accepted', 'Playing Spot Fun Dance V3.'))
        self.assertEqual(self.bridge.handle(self.drive())[-1]['result'], 'Deferred')
        for _ in range(400):
            self.now += .2
            rows = self.bridge.handle(self.message('poll', request=None))
            if any(row.get('request')==request['request'] and row.get('result')=='Completed' for row in rows):
                break
        self.assertEqual(rows[-1]['message'], 'Dance completed. Spot is standing.')
        self.assertNotIn('dance_upload', self.sdk.calls)
        self.assertNotIn('safe_stop', self.sdk.calls)
        self.assertTrue(self.sdk.data['powered'])
        poses = [call[1:] for call in self.sdk.calls if isinstance(call, tuple) and call[0]=='dance_pose']
        self.assertEqual([roll for roll, _, _, _ in poses[:5]], [.20, -.20, .20, -.20, .20])
        self.assertEqual([height for roll, pitch, yaw, height in poses[6:12]], [-.08, .07] * 3)
        self.assertEqual([pitch for _, pitch, _, _ in poses if pitch], [.50, -.50, .50, -.50, .50] * 2)
        self.assertEqual([yaw for _, _, yaw, _ in poses if yaw], [.10, -.10] * 2)
        self.assertEqual(poses[-1], (0, 0, 0, 0))
        axes = [call[1] for call in self.sdk.calls if isinstance(call, tuple) and call[0]=='drive']
        self.assertTrue(all(abs(forward)<=.15 and left==0 and abs(turn)<=.3 for forward, left, turn in axes))
        for expected in [(.15, 0, 0), (-.15, 0, 0), (0, 0, .3), (0, 0, -.3)]:
            self.assertIn(expected, axes)
        self.assertTrue(self.bridge.standing_verified)

    def test_stop_during_upload_prevents_execute(self):
        sequence, _ = self.sdk.upload_dance()
        pending = Future()
        self.sdk.upload_dance = lambda: (sequence, pending)
        request = self.message('dance', deadline=101)
        self.assertEqual(self.bridge.handle(request)[-1]['result'], 'Accepted')
        self.bridge.handle(self.message('stop'))
        self.assertTrue(pending.cancelled())
        self.assertIsNone(self.bridge.dance)
        self.assertFalse(any(isinstance(call, tuple) and call[0]=='dance_execute' for call in self.sdk.calls))
        self.assertEqual(self.bridge.handle(self.message('dance', deadline=101))[-1]['result'], 'Rejected')


class NativeSDKTests(unittest.TestCase):
    def test_negative_power_response_uses_only_native_status_and_timeout_remains_ambiguous(self):
        from bosdyn.api import power_pb2
        from bosdyn.client.power import EstoppedError
        from bosdyn.client.exceptions import TimedOutError
        sdk=ManualSDK();sdk.power_client=Mock()
        sdk.power_client.power_command.side_effect=EstoppedError(
            power_pb2.PowerCommandResponse(status=power_pb2.STATUS_ESTOPPED),'synthetic-password')
        with self.assertRaisesRegex(StartupPowerRejected,'^Spot rejected motor startup: STATUS_ESTOPPED\\.$'):
            sdk.power_on()
        sdk.power_client.power_command.side_effect=TimedOutError(None,'synthetic-password')
        with self.assertRaisesRegex(StartupPowerUncertain,'\\(TimedOutError\\)'):sdk.power_on()

    def test_software_stop_uses_existing_role_and_retains_native_watchdog(self):
        from bosdyn.api import estop_pb2,robot_state_pb2
        from spot_bridge import Profile
        config=estop_pb2.EstopConfig(unique_id='synthetic-config')
        ep=config.endpoints.add(name='Estop NoGUI',role='PDB_rooted')
        ep.timeout.seconds=5
        status=estop_pb2.EstopSystemStatus(stop_level=estop_pb2.ESTOP_LEVEL_NONE)
        current=status.endpoints.add(stop_level=estop_pb2.ESTOP_LEVEL_NONE)
        current.endpoint.CopyFrom(ep)
        current.endpoint.unique_id='synthetic-independent-estop'
        current.time_since_valid_response.seconds=120
        state=robot_state_pb2.RobotState()
        state.power_state.motor_power_state=robot_state_pb2.PowerState.STATE_OFF
        sdk=ManualSDK(clock=lambda:100)
        sdk.reconcile_estop_policies=Mock()
        sdk.estop_client=Mock()
        sdk.lease_client=Mock()
        sdk.lease_client.list_leases_full.return_value=SimpleNamespace(resources=[])
        sdk.state_client=Mock()
        sdk.estop_client.get_config.return_value=config
        sdk.estop_client.get_status.return_value=status
        sdk.state_client.get_robot_state.return_value=state
        registered=estop_pb2.EstopEndpoint()
        registered.CopyFrom(ep)
        registered.unique_id='renewed'
        sdk.estop_client.call.return_value=estop_pb2.RegisterEstopEndpointResponse(
            status=estop_pb2.RegisterEstopEndpointResponse.STATUS_SUCCESS,new_endpoint=registered)
        sdk.estop_client.check_in.return_value=123
        with patch('bosdyn.client.estop.EstopKeepAlive') as keepalive:
            self.assertEqual(sdk.prepare_estop(Profile.parse(stand_only_profile())),('synthetic-config','synthetic-independent-estop'))
            sdk.estop_client.call.assert_not_called()
            sdk.estop_client.set_config.assert_not_called()
            self.assertEqual(sdk.estop_client.check_in.call_args_list[0].args[0],estop_pb2.ESTOP_LEVEL_CUT)
            self.assertEqual(sdk.estop_client.check_in.call_args_list[1].args[0],estop_pb2.ESTOP_LEVEL_NONE)
            callback=keepalive.call_args.kwargs['keep_running_cb']
            self.assertTrue(callback())
            sdk.clock=lambda:111
            self.assertFalse(callback())
            sdk.close()
            keepalive.return_value.shutdown.assert_called_once()
        sdk.lease_client.list_leases_full.return_value=SimpleNamespace(resources=[
            SimpleNamespace(resource='body',lease_owner=SimpleNamespace(client_name='Other operator'))])
        sdk.estop_client.call.reset_mock()
        with self.assertRaisesRegex(Exception,'Release the other controller'):
            sdk.prepare_estop(Profile.parse(stand_only_profile()))
        sdk.estop_client.call.assert_not_called()

    def test_empty_native_stop_configuration_is_created_with_compare_and_set(self):
        from bosdyn.api import estop_pb2,robot_state_pb2
        from spot_bridge import Profile
        sdk=ManualSDK();sdk.estop_client=Mock();sdk.state_client=Mock();sdk.lease_client=Mock()
        sdk.reconcile_estop_policies=Mock()
        sdk.lease_client.list_leases_full.return_value=SimpleNamespace(resources=[])
        sdk.estop_client.get_config.return_value=estop_pb2.EstopConfig()
        sdk.estop_client.get_status.return_value=estop_pb2.EstopSystemStatus(stop_level=estop_pb2.ESTOP_LEVEL_NONE)
        state=robot_state_pb2.RobotState()
        state.power_state.motor_power_state=robot_state_pb2.PowerState.STATE_OFF
        sdk.state_client.get_robot_state.return_value=state
        created=estop_pb2.EstopConfig(unique_id='new-config')
        endpoint=created.endpoints.add(name='Robot Hub Manual Control',role='PDB_rooted')
        endpoint.timeout.seconds=5
        sdk.estop_client.set_config.return_value=created
        registered=estop_pb2.EstopEndpoint();registered.CopyFrom(endpoint);registered.unique_id='new-endpoint'
        sdk.estop_client.call.return_value=estop_pb2.RegisterEstopEndpointResponse(
            status=estop_pb2.RegisterEstopEndpointResponse.STATUS_SUCCESS,new_endpoint=registered)
        sdk.estop_client.check_in.return_value=123
        with patch('bosdyn.client.estop.EstopKeepAlive'):
            self.assertEqual(sdk.prepare_estop(Profile.parse(stand_only_profile())),('new-config','new-endpoint'))
            args=sdk.estop_client.set_config.call_args
            self.assertEqual(args.args[1],'')
            self.assertEqual(args.kwargs['timeout'],3)
            self.assertEqual(len(args.args[0].endpoints),1)
            self.assertEqual(args.args[0].endpoints[0].timeout.seconds,5)
            self.assertEqual(sdk.estop_client.call.call_args.args[1].target_config_id,'new-config')

    def test_only_expired_orphaned_autogenerated_motoroff_policies_are_removed(self):
        from bosdyn.api import estop_pb2
        from bosdyn.api.keepalive import keepalive_pb2 as p
        sdk=ManualSDK();sdk.robot=Mock();sdk.estop_client=Mock()
        sdk.robot.time_sec.return_value=100.
        live=estop_pb2.EstopSystemStatus()
        live.endpoints.add().endpoint.unique_id='current'
        sdk.estop_client.get_status.return_value=live
        status=p.GetStatusResponse()
        for policy_id,name in enumerate(('retired','current','fresh','leased','other-action','operator'),1):
            entry=status.status.add(policy_id=policy_id,client_name='supervisor_autopolicy')
            entry.policy.name=f"estop id '{name}' (autogenerated)"
            entry.last_checkin.seconds=99 if name=='fresh' else 90
            action=entry.policy.actions.add();action.after.seconds=5
            if name=='other-action':action.halt_robot.SetInParent()
            else:action.controlled_motors_off.SetInParent()
            if name=='leased':entry.policy.associated_leases.add(resource='body')
            if name=='operator':entry.client_name='Other operator'
        client=sdk.robot.ensure_client.return_value
        client.get_status.side_effect=[status,p.GetStatusResponse()]
        sdk.reconcile_estop_policies()
        client.modify_policy.assert_called_once_with(policy_ids_to_remove=[1],timeout=3)
        client.modify_policy.reset_mock()
        client.get_status.side_effect=None
        client.get_status.return_value=p.GetStatusResponse(
            active_control_actions=[p.GetStatusResponse.POLICY_CONTROL_ACTION_MOTORS_OFF])
        with self.assertRaisesRegex(Exception,'Another active Keepalive'):
            sdk.reconcile_estop_policies()
        client.modify_policy.assert_not_called()

    def test_only_battery_firmware_maintenance_warning_is_advisory_for_manual(self):
        from spot_bridge import SpotSDK
        for maintenance in (True,False):
            with patch.object(SpotSDK,'sample',return_value={'faulted':True,'battery_maintenance_only':maintenance}):
                self.assertEqual(ManualSDK().sample()['faulted'],not maintenance)

    def test_sdk_uses_vendor_upload_execute_and_feedback(self):
        sdk = ManualSDK()
        sdk.dance_client = Mock()
        sequence, _ = sdk.upload_dance()
        self.assertEqual(len(sequence.moves), 17)
        sdk.dance_client.upload_choreography_async.assert_called_once_with(sequence, non_strict_parsing=True, timeout=3)
        with patch('spot_manual.time.time', return_value=100):
            sdk.execute_dance(sequence.name)
        sdk.dance_client.execute_choreography_async.assert_called_once_with(sequence.name, 100.75, 0, timeout=3)
        sdk.dance_feedback()
        sdk.dance_client.get_choreography_status_async.assert_called_once_with(timeout=3)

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
        response.shot.image.format=image_pb2.Image.FORMAT_JPEG
        response.shot.image.data=b'jpeg'
        future=Future(); future.set_result([response]); client.get_image_async.return_value=future
        sdk=ManualSDK();sdk.robot=Mock();sdk.robot.ensure_client.return_value=client;sdk.check_stop_pending=Mock()
        self.assertIs(sdk.request_image('frontleft_fisheye_image'),future)
        self.assertEqual(SpotManualBridge().camera_result('request','frontleft_fisheye_image',future)['image'],'anBlZw==')
        request=client.get_image_async.call_args.args[0][0]
        self.assertEqual(request.image_source_name,'frontleft_fisheye_image')
        self.assertEqual(request.resize_ratio,0)


if __name__=='__main__':unittest.main()
