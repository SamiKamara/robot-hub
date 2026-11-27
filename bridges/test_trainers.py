"""P09 behavioral/SDK tests. No robot endpoints, credentials or physical passes."""
import copy
import hashlib
import json
import math
from pathlib import Path
import unittest
from unittest.mock import Mock, patch
from trainer_profile import digest, validate, admitted, load_wire, ProfileError
from reachy_bridge import Sample, fingerprint
from reachy_trainer import ReachyTrainerBridge, CATALOG
from spot_layout import Layout
from spot_trainer import SpotTrainerBridge
from spot_trainer_sdk import TrainerSDK
from spot_bridge import BridgeError
from test_spot_bridge import FakeSDK, stand_only_profile

GEN='12345678123456781234567812345678'


class Clock:
    now=1000.
    def __call__(self): return self.now
    def step(self): self.now+=.11


def profile(robot,mode='observed'):
    p=json.loads((Path(__file__).parent/('trainer-'+robot+'.example.json')).read_text())
    p.update(operator_trial=True,accepted_actions=[],expected_version='5.2.0' if robot=='spot' else 'reachy1-generation-2023')
    if robot=='reachy':
        for j in p['joints']:
            j.update(minimum=-.5,maximum=.5,rest=0.,span=.1,rate=.02,maximum_delta=.4)
        p.update(allow_stiffness=True,joint_fingerprint=fingerprint({j['name']:i for i,j in enumerate(p['joints'])}))
    elif mode=='observed':
        p['stations'].pop('default_pace', None)
        # Preserve coverage of the retained observed-layout policy independently
        # from the new native-fixed hardware draft.
        p['stations'].update(mode='observed',minimum_leg=.8,preferred_leg=1.2,
                             half_width=2.,half_depth=1.5,arrival=.1,slow_speed=.12,max_speed=.2)
    p['review_digest']=digest(p)
    return p


class Profiles(unittest.TestCase):
    def test_unknown_pushups_require_bounded_fixed_operator_profile(self):
        p=profile('spot','native_fixed_40cm')
        p['body']['allow_unknown_pushups']=True
        p['review_digest']=digest(p)
        validate(p,'spot')
        for section,key,value in (('body','allow_unknown_pushups',1),('body','lower_height',-.051),
                                  ('body','height_rate',.021),('stations','mode','observed')):
            bad=copy.deepcopy(p)
            bad[section][key]=value
            bad['review_digest']=digest(bad)
            with self.subTest(key=key), self.assertRaises(ProfileError):
                validate(bad,'spot')
        p['operator_trial']=False
        with self.assertRaises(ProfileError):
            validate(p,'spot')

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
        self.rates={};self.rate_limited=False;self.sampled_at=clock();self.position_floor={}
        self.version='reachy1-generation-2023'
        self.names={j['name']:i for i,j in enumerate(profile('reachy')['joints'])}
        self.positions={n:0. for n in self.names};self.goals=dict(self.positions);self.compliant=True
    def discover(self):return self.names,self.version
    def read(self):
        if self.fail:raise RuntimeError('private SDK detail')
        elapsed=self.clock()-self.sampled_at
        self.sampled_at=self.clock()
        if self.follow and self.rate_limited:
            for name,position in self.positions.items():
                delta=self.goals[name]-position
                self.positions[name]=position+math.copysign(min(abs(delta),self.rates[name]*elapsed),delta)
        elif self.follow:self.positions=dict(self.goals)
        for name,minimum in self.position_floor.items():
            self.positions[name]=max(self.positions[name],minimum)
        return {n:Sample(p,self.compliant,1 if self.stale else self.clock(),self.clock(),self.goals[n]) for n,p in self.positions.items()}
    def command_pose(self,targets,calibrations,stiff=False):
        self.commands.append(dict(targets));self.goals=dict(targets)
        self.rates={n:calibrations[n]['rate'] for n in targets}
        if stiff:self.compliant=False
    def close(self):self.closed=True


class ReachyTests(unittest.TestCase):
    def setUp(self):
        self.clock=Clock();self.client=ReachyFake(self.clock)
        self.bridge=ReachyTrainerBridge(lambda _:self.client,clock=self.clock,wall=self.clock)
        self.connect_profile(profile('reachy'))
    def connect_profile(self,p):
        hardware=json.loads(p['hardware_json']) if 'hardware_json' in p else {}
        self.connect=self.bridge.process(dict(protocol=1,op='connect',generation=GEN,robot='reachy',application='personal-trainer',
            instance='synthetic',host='never-used:1',profile=hardware,trainer_json=json.dumps(p)))
    def op(self,op,request='req',**extra):
        return self.bridge.process(dict(protocol=1,op=op,generation=GEN,**({} if op=='poll' else {'request':request}),**extra))
    def polls(self,n=4):
        replies=[]
        for _ in range(n):self.clock.step();replies+=self.op('poll')
        return replies
    def prepare(self):
        self.op('trainer_prepare','prepare');self.polls();self.assertTrue(self.bridge.prepared)
    def use_reference_profile(self, *, operator_trial=True):
        self.client=ReachyFake(self.clock)
        self.bridge=ReachyTrainerBridge(lambda _:self.client,clock=self.clock,wall=self.clock)
        source=Path(__file__).with_name('trainer-reachy.reference.json').read_text(encoding='utf-8')
        self.reference_wire=dict(configuration_json=source,hardware_json='{}',operator_trial=operator_trial,
                                 review_digest=hashlib.sha256((source+'\n{}').encode()).hexdigest())
    def test_reference_profile_prepares_neutral_and_enables_gesture_without_saved_mapping(self):
        self.use_reference_profile()
        self.client.goals['l_elbow_pitch']=-.16
        self.connect_profile(self.reference_wire)
        self.assertEqual(self.connect[-1]['kind'],'state')
        self.assertEqual(self.client.commands,[])
        self.op('trainer_prepare','prepare')
        self.assertAlmostEqual(self.client.commands[0]['l_elbow_pitch'],-.16)
        self.polls(12)
        self.assertTrue(self.bridge.prepared)
        self.assertEqual(self.client.commands[-1]['l_elbow_pitch'],0)
        self.assertEqual(self.gesture('start')[0]['result'],'GestureStarted')
        self.assertAlmostEqual(self.client.commands[-1]['l_elbow_pitch'],-.54)
        self.assertAlmostEqual(self.client.commands[-1]['r_elbow_pitch'],-.30)

    def test_reference_profile_accepts_windows_line_endings_with_review_digest(self):
        self.use_reference_profile()
        wire = self.reference_wire
        source = wire['configuration_json'].replace('\n', '\r\n')
        wire['configuration_json'] = source
        wire['review_digest'] = hashlib.sha256((source + '\n{}').encode()).hexdigest()
        self.connect_profile(wire)
        self.assertEqual(self.connect[-1]['kind'], 'state')
        self.assertEqual(self.client.commands, [])
        self.prepare()

    def test_reference_speech_gesture_reaches_both_beats_at_the_reviewed_rate(self):
        self.use_reference_profile()
        self.connect_profile(self.reference_wire)
        self.prepare()
        self.client.rate_limited=True
        self.assertEqual(self.gesture('start')[0]['result'],'GestureStarted')
        left=self.client.commands[-1]
        self.assertAlmostEqual(left['l_shoulder_pitch'],-.22)
        self.assertAlmostEqual(left['l_shoulder_roll'],.189)
        for name,angle in left.items():
            joint=self.bridge.calibration[name]
            self.assertLessEqual(abs(angle-joint['rest']),abs(joint['span']))
            self.assertEqual(self.client.rates[name],joint['rate'])
        for _ in range(4):
            self.polls(6)
            self.gesture('renew')
        self.assertAlmostEqual(self.client.commands[-1]['r_elbow_pitch'],-.54)
        right_peak=0
        for _ in range(2):
            for _ in range(6):
                self.polls(1)
                right_peak=min(right_peak,self.client.positions['r_elbow_pitch'])
            self.gesture('renew')
        self.assertLess(right_peak,-.5)
        self.gesture('end')
        self.assertTrue(any(reply['result']=='GestureEnded' for reply in self.polls(28)))
        self.assertEqual(self.client.positions,{name:0 for name in self.client.names})
        self.assertEqual(self.gesture('start','next-reply')[0]['result'],'GestureStarted')
        self.assertAlmostEqual(self.client.commands[-1]['r_elbow_pitch'],-.54)

    def test_reference_speech_gesture_switches_sides_with_observed_shoulder_tracking_error(self):
        self.use_reference_profile()
        self.connect_profile(self.reference_wire)
        self.prepare()
        self.client.rate_limited=True
        self.client.position_floor['r_shoulder_pitch']=-.186
        self.bridge.next_reference_gesture_side=1
        self.assertEqual(self.gesture('start')[0]['result'],'GestureStarted')
        self.assertAlmostEqual(self.client.commands[-1]['r_shoulder_pitch'],-.22)
        replies=[]
        for _ in range(15):
            replies+=self.polls(6)
            self.gesture('renew')
        self.assertFalse(any(reply['kind']=='error' for reply in replies))
        self.assertTrue(any(math.isclose(pose['l_shoulder_pitch'],-.22) for pose in self.client.commands))
        self.assertEqual(self.bridge.speech_gesture['request'],'speech')
        self.gesture('end')
        self.assertTrue(any(reply['result']=='GestureEnded' for reply in self.polls(28)))
        self.assertEqual(self.client.positions,{name:0 for name in self.client.names})
        self.assertTrue(self.bridge.control_ready())

    def test_reference_speech_gesture_recovers_only_from_bounded_position_error(self):
        for floor,wrong_goal,recovers in ((-.157,False,True),(-.10,False,False),(-.157,True,False)):
            with self.subTest(floor=floor, wrong_goal=wrong_goal):
                self.use_reference_profile()
                self.connect_profile(self.reference_wire)
                self.prepare()
                self.client.position_floor['r_shoulder_pitch']=floor
                self.bridge.next_reference_gesture_side=1
                self.assertEqual(self.gesture('start')[0]['result'],'GestureStarted')
                command_count=len(self.client.commands)
                if wrong_goal:
                    self.client.goals['r_shoulder_pitch']=floor
                replies=[]
                for _ in range(15):
                    replies+=self.polls(6)
                    self.gesture('renew')
                if recovers:
                    result=next(reply for reply in replies if reply['result']=='GestureEnded')
                    self.assertIn('Early return to verified rest',result['message'])
                    self.assertEqual(len(self.client.commands),command_count+1)
                    self.assertEqual(self.client.positions,{name:0 for name in self.client.names})
                    self.assertTrue(self.bridge.control_ready())
                else:
                    result=next(reply for reply in replies if reply['kind']=='error')
                    self.assertEqual(result['result'],'Failed')
                    self.assertIn('r_shoulder_pitch',result['message'])
                    self.assertEqual(len(self.client.commands),command_count)
                    self.assertFalse(self.bridge.control_ready())

    def test_reference_profile_does_not_start_on_unsupported_mapping_or_generation(self):
        for mismatch in ('generation','joint'):
            with self.subTest(mismatch=mismatch):
                self.use_reference_profile()
                if mismatch=='generation':
                    self.client.version='reachy1-generation-2021'
                else:
                    self.client.names.pop('l_elbow_pitch')
                self.connect_profile(self.reference_wire)
                self.assertEqual(self.connect[-1]['kind'],'error')
                self.assertEqual(self.op('trainer_prepare','prepare')[0]['result'],'Rejected')
                self.assertEqual(self.client.commands,[])
    def test_modified_reference_and_participant_use_are_rejected(self):
        for changed in (True,False):
            with self.subTest(changed=changed):
                self.use_reference_profile(operator_trial=changed)
                wire=self.reference_wire
                if changed:
                    wire['configuration_json']=wire['configuration_json'].replace('0.30','0.31')
                    wire['review_digest']=hashlib.sha256((wire['configuration_json']+'\n{}').encode()).hexdigest()
                self.connect_profile(wire)
                self.assertEqual(self.connect[-1]['kind'],'error')
                self.assertEqual(self.client.commands,[])
    def test_reference_fingerprint_is_pinned_for_session(self):
        self.use_reference_profile();self.connect_profile(self.reference_wire)
        self.prepare();count=len(self.client.commands)
        self.client.names['l_elbow_pitch']=20
        self.assertTrue(any(r['kind']=='error' for r in self.polls(1)))
        self.assertEqual(len(self.client.commands),count)
    def gesture(self,op,request='speech'):
        return self.op('speech_gesture_'+op,request,deadline=self.clock()+2)
    def test_speech_gesture_alternates_then_returns_without_recording_exercise(self):
        self.prepare()
        self.assertEqual(self.gesture('start')[0]['result'],'GestureStarted')
        self.assertEqual(self.op('trainer_action','blocked',preset='front_reach')[0]['result'],'Rejected')
        self.assertGreater(self.client.commands[-1]['l_elbow_pitch'],self.client.commands[-1]['r_elbow_pitch'])
        self.assertAlmostEqual(self.client.commands[-1]['l_elbow_pitch'],.03)
        self.assertEqual(self.client.rates['l_elbow_pitch'],.02)
        self.polls(8);self.gesture('renew');self.polls(7)
        self.assertGreater(self.client.commands[-1]['r_elbow_pitch'],self.client.commands[-1]['l_elbow_pitch'])
        self.gesture('end');self.gesture('renew')
        self.assertTrue(any(r['result']=='GestureEnded' for r in self.polls(8)))
        self.assertEqual(self.client.positions,{n:0 for n in self.client.names})
        self.assertIsNone(self.bridge.last_completed)
        self.assertEqual(self.op('trainer_action','next',preset='front_reach')[0]['result'],'Accepted')
    def test_speech_gesture_lease_expires_and_old_requests_cannot_reopen(self):
        self.prepare();self.gesture('start');self.polls(25)
        self.assertIsNone(self.bridge.speech_gesture)
        count=len(self.client.commands)
        self.gesture('start');self.gesture('renew');self.polls()
        self.assertEqual(count,len(self.client.commands))
        self.assertEqual(self.op('speech_gesture_start','expired',deadline=self.clock()-.1)[0]['result'],'GestureUnavailable')
    def test_speech_gesture_stop_holds_instead_of_returning_or_looping(self):
        self.prepare();self.gesture('start');self.polls(2)
        pose=dict(self.client.positions)
        self.assertNotEqual(pose,{n:0 for n in pose})
        self.bridge.stop_pending.set()
        self.op('stop','stop');self.gesture('end');self.gesture('renew')
        self.assertTrue(any(r['result']=='StopVerified' for r in self.polls(8)))
        self.assertIsNone(self.bridge.speech_gesture)
        self.assertEqual(self.client.commands[-1],pose)
        self.assertEqual(self.op('release','release')[0]['kind'],'released')
    def test_speech_gesture_requires_rest_and_separate_participant_acceptance(self):
        self.prepare()
        p=self.bridge.trainer
        p['speech_gestures']=False
        self.assertEqual(self.gesture('start')[0]['result'],'GestureUnavailable')
        p['speech_gestures']=True
        self.client.positions['l_elbow_pitch']=self.client.goals['l_elbow_pitch']=.2
        self.assertEqual(self.gesture('start')[0]['result'],'GestureUnavailable')
        self.client.positions['l_elbow_pitch']=self.client.goals['l_elbow_pitch']=0
        p.update(operator_trial=False,accepted_digest=digest(p),accepted_actions=['elbow-preset'])
        self.assertEqual(self.gesture('start')[0]['result'],'GestureUnavailable')
        self.assertEqual(len(self.client.commands),1)
        p['accepted_actions'].append('speech-gesture')
        self.assertEqual(self.gesture('start')[0]['result'],'GestureStarted')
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

    def test_unconfirmed_stiffness_expires_once_and_stop_retry_uses_current_feedback(self):
        self.assertEqual(self.op('trainer_prepare', 'prepare')[0]['result'], 'Accepted')
        self.client.compliant = True
        self.clock.now += self.bridge.trainer['timeout'] + .1
        failure = self.op('poll')[0]
        self.assertEqual(failure['request'], 'prepare')
        self.assertIn('did not confirm stiffness', failure['message'])
        self.assertEqual(self.op('poll')[-1]['kind'], 'state')
        for _ in range(2):
            refused = self.op('stop', 'stop')[0]
            self.assertEqual(refused['result'], 'Rejected')
            self.assertIn('stiff joint feedback unavailable', refused['message'])
            self.assertFalse(self.bridge.stop_verified)
        self.assertEqual(len(self.client.commands), 1)
        self.assertEqual(self.op('release', 'too-early')[0]['result'], 'Rejected')

        self.client.compliant = False
        self.assertEqual(self.op('stop', 'stop')[0]['result'], 'Running')
        self.assertEqual(self.op('stop', 'stop')[0]['result'], 'Running')
        self.assertEqual(len(self.client.commands), 2)
        self.assertTrue(any(row['result'] == 'StopVerified' for row in self.polls()))
        self.assertEqual(self.op('trainer_prepare', 'prepare-again')[0]['result'], 'Rejected')
        self.assertEqual(self.op('release', 'release')[0]['kind'], 'released')

    def test_expired_stop_can_retry_without_replaying_the_action(self):
        self.prepare()
        self.op('stop', 'stop')
        self.client.follow = False
        self.client.positions['l_elbow_pitch'] = .03
        self.clock.now += self.bridge.trainer['timeout'] + .1
        failure = self.op('poll')[0]
        self.assertEqual(failure['request'], 'stop')
        self.assertIn('outside tolerance', failure['message'])
        self.assertEqual(self.op('poll')[-1]['kind'], 'state')
        self.assertEqual(self.op('stop', 'stop')[0]['result'], 'Running')
        self.assertEqual(self.client.commands[-1]['l_elbow_pitch'], .03)
        self.assertTrue(any(row['result'] == 'StopVerified' for row in self.polls()))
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
        self.data['feet_supported']=True
        self.free=lambda x,y,r:True
        self.goals=[];self.bodies=[];self.held_calls=0;self.goal=None
    def local_space(self,freshness,*,stationary_pushup=False):return self.free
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

    def test_skip_reuses_verified_hold_and_reports_delayed_telemetry_without_replay(self):
        from bosdyn.client.exceptions import TimedOutError
        self.op('trainer_action','motion',preset='left');self.release_step()
        self.op('trainer_pause','pause')
        rows=self.polls(8)
        self.assertEqual(sum(row.get('result')=='Held' for row in rows),1)
        self.assertTrue(self.bridge.held)
        skipped=self.op('trainer_skip','skip')
        self.assertEqual(skipped[-1]['result'],'Held')
        self.assertIn('Exercise skipped',skipped[-1]['message'])
        self.assertEqual(self.sdk.held_calls,1)
        self.assertEqual(self.op('trainer_resume','resume')[0]['result'],'Rejected')
        real_sample=self.sdk.sample
        self.sdk.sample=Mock(side_effect=TimedOutError(None,'Synthetic transient timeout'))
        self.assertEqual(self.polls(1)[-1]['kind'],'telemetry_wait')
        self.sdk.sample=real_sample
        self.sdk.data['age_seconds']=1.2
        self.assertEqual(self.polls(1)[-1]['kind'],'telemetry_wait')
        self.sdk.data['age_seconds']=.01
        self.assertTrue(self.polls(1)[-1]['trainer_ready'])
        self.assertEqual(len(self.sdk.goals),1)
        self.sdk.data.update(age_seconds=1.2,estop_none=False)
        self.assertEqual(self.polls(1)[-1]['kind'],'error')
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


class SpotStartupTests(unittest.TestCase):
    op=SpotTests.op
    polls=SpotTests.polls

    def setUp(self):
        self.clock=Clock()
        self.sdk=SpotFake()
        self.sdk.data.update(powered=False, power_off=True, estop_config_id='changed-config')
        self.endpoint=self.sdk.data['estop_endpoints'][0]
        self.endpoint.update(id='changed-id', name='Robot Hub Manual Control', role='PDB_rooted', age=120., timeout=5.)
        self.sdk.prepare_estop=Mock(side_effect=self.recover_estop)
        self.bridge=SpotTrainerBridge(lambda:self.sdk,clock=self.clock)
        self.connection=dict(protocol=1,op='connect',generation=GEN,robot='spot',application='exercise-trainer',
            instance='SYNTHETIC-SERIAL',host='never-used',username='synthetic',password='synthetic',
            profile=dict(stand_only_profile(),external_stop_description='Independent physical cutoff'),
            trainer_json=json.dumps(profile('spot','native_fixed_40cm')))

    def recover_estop(self, hardware):
        self.assertEqual(hardware.estop_config_id,'changed-config')
        self.assertEqual(hardware.estop_endpoint_id,'changed-id')
        self.sdk.calls.append('prepare_estop')
        self.sdk.prepared_estop_keepalive=object()
        self.endpoint['age']=1.2  # Within the E-stop watchdog, beyond the motion freshness budget.
        return hardware.estop_config_id, hardware.estop_endpoint_id

    def test_one_start_reuses_hub_endpoint_and_reaches_fixed_center(self):
        state=self.bridge.handle(self.connection)[-1]
        self.assertTrue(state['acquire_allowed'])
        self.assertIn('software E-stop',state['message'])
        self.sdk.prepare_estop.assert_not_called()
        self.assertTrue(self.op('acquire','acquire')[-1]['power_on_allowed'])
        self.assertEqual(self.op('power_on','power')[0]['result'],'Accepted')
        self.sdk.power_complete=True
        self.sdk.data.update(powered=True,power_off=False)
        self.assertTrue(any(row.get('result')=='Completed' for row in self.polls()))
        self.assertEqual(self.op('move','stand',preset='stand')[0]['result'],'Accepted')
        self.sdk.command_complete=True
        self.polls()
        prepared=self.op('trainer_prepare','prepare')
        self.assertTrue(prepared[0]['trainer_ready'])
        self.assertEqual(prepared[1]['result'],'Prepared')
        self.assertEqual([call for call in self.sdk.calls if call in ('prepare_estop','acquire','power_on','stand')],
                         ['prepare_estop','acquire','power_on','stand'])
        self.assertEqual(self.sdk.goals,[])
        self.assertEqual(self.sdk.bodies,[])
        self.assertEqual(self.sdk.operator_seen,self.clock.now)
        self.op('stop','stop')
        self.sdk.stop_complete=True
        self.sdk.data.update(powered=False,power_off=True)
        self.polls()
        self.assertTrue(self.bridge.stop_verified)
        self.assertEqual(self.op('release','release')[-1]['result'],'Completed')

    def test_active_stop_or_other_controller_refuses_preparation(self):
        for change in ({'level_none':False},{'name':'Other controller'}):
            with self.subTest(change=change):
                self.setUp()
                self.endpoint.update(change)
                self.assertFalse(self.bridge.handle(self.connection)[-1]['acquire_allowed'])
                self.assertEqual(self.op('acquire','acquire')[-1]['result'],'Rejected')
                self.sdk.prepare_estop.assert_not_called()
                self.assertNotIn('acquire',self.sdk.calls)

    def test_diagnostic_connect_keeps_separate_reviewed_stop_policy(self):
        self.connection.pop('trainer_json')
        self.assertFalse(self.bridge.handle(self.connection)[-1]['acquire_allowed'])
        self.sdk.prepare_estop.assert_not_called()

    def test_transient_startup_stand_reply_does_not_repeat_or_complete_motion(self):
        from bosdyn.client.exceptions import TimedOutError
        self.bridge.handle(self.connection)
        self.op('acquire','acquire'); self.op('power_on','power')
        self.sdk.power_complete=True; self.sdk.data.update(powered=True,power_off=False)
        self.polls(); self.op('move','stand',preset='stand')
        self.sdk.command_complete=True
        sample=self.sdk.sample
        self.sdk.sample=Mock(side_effect=TimedOutError(None,'Synthetic startup read timeout'))
        self.assertEqual(self.polls(1)[-1]['kind'],'telemetry_wait')
        self.sdk.sample=sample
        for age in (-.014,1.2):
            self.sdk.feedback_age=age
            rows=self.polls(6)
            self.assertTrue(any(row.get('result')=='Running' for row in rows))
            self.assertFalse(self.bridge.standing_verified or self.bridge.faulted)
        self.sdk.feedback_age=.04; self.polls(8)
        self.assertTrue(self.bridge.standing_verified)
        self.assertEqual(self.sdk.calls.count('stand'),1)
        self.assertNotIn('safe_stop',self.sdk.calls)


class NativeFixedTests(unittest.TestCase):
    op=SpotTests.op
    polls=SpotTests.polls
    release_step=SpotTests.release_step
    travel=SpotTests.travel
    finish=SpotTests.finish

    def setUp(self):
        self.clock=Clock();self.sdk=SpotFake()
        self.sdk.local_space=Mock(side_effect=BridgeError('Unknown local grid.'))
        self.bridge=SpotTrainerBridge(lambda:self.sdk,clock=self.clock)
        p=profile('spot','native_fixed_40cm')
        self.bridge.handle(dict(protocol=1,op='connect',generation=GEN,robot='spot',application='exercise-trainer',instance='synthetic',
            host='never-used',username='synthetic',password='synthetic',profile=stand_only_profile(),trainer_json=json.dumps(p)))
        self.op('acquire','acquire');self.op('move','stand',preset='stand');self.sdk.command_complete=True
        self.polls();self.op('trainer_prepare','prepare');self.assertTrue(self.bridge.prepared)

    def test_draft_prepares_fixed_points_without_grid_service(self):
        self.assertEqual(self.bridge.layout.stations,{'CENTER':(0.,0.),'LEFT':(0.,.4),'RIGHT':(0.,-.4)})
        self.assertEqual(self.sdk.goals,[]);self.sdk.local_space.assert_not_called()
        self.assertIn('native obstacle avoidance ON',self.bridge.state_event(self.bridge.sample)['summary'])

    def test_repeated_requests_off_center_leave_session_ready_for_explicit_return(self):
        self.op('trainer_action','left',preset='left'); self.finish()
        for attempt in range(40):
            rows=self.op('trainer_action','walk-off-center-'+str(attempt),preset='walk-1')
            self.assertEqual((rows[0]['result'],rows[0]['code']),('Unavailable','walk_center'))
            self.assertTrue(self.bridge.prepared and not self.bridge.faulted)
            self.assertEqual(len(self.sdk.goals),1)
        self.op('trainer_action','return-center',preset='center'); self.finish()
        self.assertEqual(self.sdk.goals[-1][0],(0.,0.))
        self.assertEqual(self.op('trainer_action','round-after-return',preset='walk-1')[0]['result'],'Accepted')

    def test_temporary_idle_read_failure_does_not_fault_or_dispatch(self):
        from bosdyn.client.exceptions import TimedOutError
        sample=self.sdk.sample
        for outage in ('timeout','stale'):
            with self.subTest(outage=outage):
                if outage=='timeout':
                    self.sdk.sample=Mock(side_effect=TimedOutError(None,'Synthetic transient timeout'))
                else:
                    self.sdk.data['age_seconds']=1.2
                events=self.op('trainer_action','walk-without-'+outage,preset='walk-1')
                self.assertEqual((events[0]['result'],events[0]['code']),('Unavailable','action_readback'))
                self.assertEqual(events[-1]['kind'],'telemetry_wait')
                self.assertEqual(self.sdk.goals,[])
                self.sdk.sample=sample; self.sdk.data['age_seconds']=.01
                self.assertTrue(self.polls(1)[0]['trainer_ready'])

    def test_retryable_navigation_feedback_requests_stand_but_native_failure_faults(self):
        from bosdyn.client.exceptions import TimedOutError
        for feedback_failure in ('timeout','stamp','native'):
            with self.subTest(feedback_failure=feedback_failure):
                self.setUp()
                self.op('trainer_action','left',preset='left'); self.release_step()
                if feedback_failure=='timeout':
                    self.sdk.nav_feedback=Mock(side_effect=TimedOutError(None,'Synthetic delayed nav feedback'))
                if feedback_failure=='stamp':
                    self.sdk.feedback_age=1.2
                if feedback_failure=='native':
                    self.sdk.feedback_failed=True
                row=self.polls(1)[-1]
                self.assertEqual(row['kind'],'error' if feedback_failure=='native' else 'telemetry_hold')
                self.assertEqual(len(self.sdk.goals),1)

    def test_stop_indication_and_ownership_loss_block_next_motion(self):
        for failure in ('estop','lease','localization'):
            with self.subTest(failure=failure):
                self.setUp()
                self.op('trainer_action','left',preset='left')
                if failure=='estop':self.sdk.data['estop_none']=False
                if failure=='lease':self.sdk.alive=False
                if failure=='localization':self.sdk.data['pose'].x=5.
                self.assertEqual(self.polls(1)[-1]['kind'],'error')
                self.assertEqual(self.sdk.goals,[])
                self.assertFalse(self.bridge.prepared)

    def test_release_deferral_requires_new_stop_evidence_and_never_replays_motor_off(self):
        from bosdyn.client.exceptions import TimedOutError
        self.op('stop','stop'); self.sdk.stop_complete=True
        self.sdk.data.update(powered=False,power_off=True)
        self.polls(10)
        self.assertTrue(self.bridge.stop_verified)
        sample=self.sdk.sample
        self.sdk.sample=Mock(side_effect=TimedOutError(None,'Synthetic pre-release read timeout'))
        row=self.op('release','release')[0]
        self.assertEqual((row['result'],row['code']),('Rejected','release_deferred'))
        self.assertEqual(self.sdk.calls.count('release'),0)
        self.assertTrue(self.bridge.owned)
        self.sdk.sample=sample; self.polls(10)
        self.assertTrue(self.bridge.stop_verified)
        self.assertEqual(self.op('release','release')[-1]['kind'],'released')
        self.assertEqual(self.sdk.calls.count('release'),1)
        self.assertEqual(self.sdk.calls.count('safe_stop'),1)

    def test_full_walk_round_keeps_fixed_goals_and_native_speed(self):
        self.op('trainer_action','walk',preset='walk-1');rows=self.finish()
        self.assertTrue(any(r.get('result')=='Completed' for r in rows))
        self.assertEqual([g[0] for g in self.sdk.goals],[(0.,.4),(0.,0.),(0.,-.4),(0.,0.)])
        self.assertTrue(all(g[2]==.15 and 18<=g[3]<=25 for g in self.sdk.goals))
        self.op('trainer_pace', 'pace', preset='slow')
        self.op('trainer_action', 'slow-walk', preset='left')
        self.release_step()
        self.assertEqual(self.sdk.goals[-1][2], .08)
        self.sdk.local_space.assert_not_called()

    def test_stale_pre_dispatch_read_reannounces_without_sending_a_goal(self):
        self.op('trainer_action','walk',preset='walk-1')
        original_token=self.bridge.segment_token
        self.assertTrue(self.polls(1)[0]['trainer_stationary'])
        self.sdk.data['age_seconds']=1.15
        events=self.release_step()
        self.assertEqual([event['kind'] for event in events],['segment','telemetry_wait'])
        self.assertGreater(self.bridge.segment_token,original_token)
        self.assertEqual(self.sdk.goals,[])
        self.assertEqual(self.polls(1)[-1]['kind'],'telemetry_wait')
        self.sdk.data['age_seconds']=.05
        self.assertTrue(self.polls(1)[0]['trainer_stationary'])
        self.assertEqual(self.op('trainer_release_step','old-segment',preset=str(original_token))[0]['result'],'Rejected')
        self.assertEqual(self.sdk.goals,[])
        self.assertEqual(self.release_step()[0]['result'],'Running')
        self.assertEqual(len(self.sdk.goals),1)
        self.assertFalse(self.polls(1)[0]['trainer_stationary'])
        self.sdk.data['age_seconds']=1.15
        self.assertEqual(self.polls(1)[-1]['kind'],'error')
        self.assertEqual(len(self.sdk.goals),1)

    def test_missed_read_during_native_walk_stands_then_waits_for_resume(self):
        from bosdyn.client.exceptions import TimedOutError
        self.op('trainer_action','left',preset='left');self.release_step()
        stands=self.sdk.calls.count('stand')
        sample=self.sdk.sample
        self.sdk.sample=Mock(side_effect=TimedOutError(None,'Synthetic missed snapshot'))
        row=self.polls(1)[-1]
        self.assertEqual((row['kind'],row['result'],row['request']),('telemetry_hold','Running','left'))
        self.assertEqual(self.sdk.calls.count('stand'),stands+1)
        self.assertFalse(self.bridge.held)
        self.sdk.command_complete=False
        self.assertEqual(self.polls(1)[-1]['kind'],'telemetry_wait')
        self.sdk.sample=sample
        self.assertFalse(any(row.get('result')=='Held' for row in self.polls(5)))
        self.sdk.command_complete=True
        rows=self.polls(8)
        self.assertTrue(any(row.get('kind')=='telemetry_hold' and row.get('result')=='Held' for row in rows))
        self.assertEqual(len(self.sdk.goals),1)
        self.assertEqual(self.op('trainer_resume','resume')[0]['result'],'Completed')
        self.assertEqual(len(self.sdk.goals),1)
        self.release_step()
        self.assertEqual(len(self.sdk.goals),2)
        self.assertEqual(self.sdk.goals[0][0],self.sdk.goals[1][0])

    def test_stand_feedback_buys_one_bounded_window_for_stalled_snapshots(self):
        from bosdyn.client.exceptions import TimedOutError
        self.op('trainer_action','left',preset='left');self.release_step()
        sample=self.sdk.sample
        error=TimedOutError(None,'Synthetic missed snapshot')
        error.telemetry_service='robot state'
        self.sdk.sample=Mock(side_effect=error)
        self.assertIn('robot state',self.polls(1)[-1]['message'])
        base_deadline=self.bridge.holding['deadline']
        row=self.polls(1)[-1]
        self.assertEqual((row['kind'],row['result']),('telemetry_hold','Standing'))
        deadline=self.bridge.holding['deadline']
        self.assertEqual(deadline,base_deadline+3)
        self.assertFalse(self.bridge.held)
        self.clock.now=base_deadline+.5
        self.assertEqual(self.polls(1)[-1]['kind'],'telemetry_wait')
        self.assertEqual(self.bridge.holding['deadline'],deadline)
        self.sdk.sample=sample
        self.assertTrue(any(row.get('result')=='Held' for row in self.polls(8)))
        self.assertEqual(len(self.sdk.goals),1)

    def test_sdk_stand_alone_never_unlocks_motion(self):
        from bosdyn.client.exceptions import TimedOutError
        self.op('trainer_action','left',preset='left');self.release_step()
        self.sdk.sample=Mock(side_effect=TimedOutError(None,'Synthetic missed snapshot'))
        self.assertEqual(self.polls(1)[-1]['result'],'Running')
        self.assertEqual(self.polls(1)[-1]['result'],'Standing')
        self.clock.now=self.bridge.holding['deadline']
        self.assertEqual(self.polls(1)[-1]['code'],'telemetry_hold_failed')
        self.assertFalse(self.bridge.held)
        self.assertEqual(len(self.sdk.goals),1)

    def test_unverified_stand_after_missed_read_faults_without_repeating_motion(self):
        from bosdyn.client.exceptions import TimedOutError
        self.op('trainer_action','left',preset='left');self.release_step()
        sample=self.sdk.sample
        self.sdk.sample=Mock(side_effect=TimedOutError(None,'Synthetic missed snapshot'))
        self.assertEqual(self.polls(1)[-1]['kind'],'telemetry_hold')
        self.sdk.sample=sample
        self.sdk.command_complete=False
        self.clock.now+=3
        row=self.polls(1)[-1]
        self.assertEqual((row['kind'],row['code']),('error','telemetry_hold_failed'))
        self.assertFalse(self.bridge.prepared)
        self.assertEqual(len(self.sdk.goals),1)

    def test_fixed_axes_survive_heading_change_and_repeated_resolution(self):
        p=profile('spot','native_fixed_40cm')['stations'];layout=Layout((10,20,math.pi/2),p)
        layout.resolve(None);revision=layout.revision
        self.assertEqual(layout.world(layout.stations['LEFT']),(9.6,20.))
        self.assertEqual(layout.world(layout.stations['RIGHT']),(10.4,20.))
        layout.local((10,20,-math.pi/2));layout.resolve(None)
        self.assertEqual(layout.revision,revision);self.assertEqual(layout.center,(10,20,math.pi/2))
        self.assertIsNone(layout.route((5,0),(0,.4),None))

    def test_native_at_goal_without_measured_arrival_expires_without_retry(self):
        self.op('trainer_action','left',preset='left');self.release_step()
        rows=self.polls(12)
        self.assertFalse(any(r.get('result')=='Completed' for r in rows))
        self.clock.now+=10;rows=self.polls(1)
        self.assertFalse(self.bridge.faulted)
        self.clock.now+=8;rows=self.polls(1)
        self.assertTrue(self.bridge.faulted);self.assertEqual(len(self.sdk.goals),1)
        self.assertTrue(any(r.get('code')=='nav_deadline' and '0.400 m' in r['message'] for r in rows))

    def test_native_failure_stops_and_cleanup_never_reissues_goal(self):
        self.op('trainer_action','left',preset='left');self.release_step()
        self.sdk.feedback_failed=True;self.polls(1);self.assertTrue(self.bridge.faulted)
        self.op('stop','stop');self.sdk.feedback_failed=False;self.sdk.stop_complete=True
        self.sdk.data.update(powered=False,power_off=True);self.polls()
        self.assertTrue(self.bridge.stop_verified)
        self.assertEqual(self.op('release','release')[-1]['kind'],'released')
        self.assertEqual(len(self.sdk.goals),1)

    def test_body_motion_still_requires_its_observed_clearance(self):
        self.op('trainer_action','body',preset='body-demo')
        rows=self.release_step()
        self.assertEqual(rows[0]['result'],'Unavailable');self.assertEqual(self.sdk.bodies,[])
        self.assertEqual(rows[0]['request'],'body')
        self.assertEqual(rows[0]['code'],'body_grid_unavailable')
        self.assertIsNone(self.bridge.work);self.assertTrue(self.bridge.prepared)
        self.sdk.local_space.assert_called_once()

    def test_body_refusal_reports_obstacle_grid_reason_without_actuation(self):
        def unknown(*args): return False
        unknown.reason='obstacle_distance: required footprint contains unknown cells.'
        self.sdk.local_space.side_effect=None
        self.sdk.local_space.return_value=unknown
        self.op('trainer_action','body',preset='pushups-1')
        row=self.release_step()[0]
        self.assertEqual(row['code'],'body_clearance')
        self.assertIn(unknown.reason,row['message'])
        self.assertEqual(self.sdk.bodies,[])

    def test_opted_in_pushup_keeps_four_feet_on_ground_and_uses_stationary_grid(self):
        self.bridge.trainer['body']['allow_unknown_pushups']=True
        self.sdk.local_space.side_effect=None
        self.sdk.local_space.return_value=lambda *_:True
        self.sdk.data['feet_supported']=False
        self.polls(1)
        self.op('trainer_action','unsupported',preset='pushups-1')
        row=self.release_step()[0]
        self.assertEqual(row['code'],'body_unsettled')
        self.assertEqual(self.sdk.bodies,[])
        self.sdk.local_space.assert_not_called()
        self.sdk.data['feet_supported']=True
        self.polls(1)
        self.op('trainer_action','body',preset='pushups-1')
        self.assertEqual(self.release_step()[0]['result'],'Running')
        self.sdk.local_space.assert_called_once_with(self.bridge.trainer['freshness'],stationary_pushup=True)
        self.assertEqual(self.sdk.bodies,[(-.05,0.)])
        self.sdk.data['feet_supported']=False
        self.assertTrue(any(r.get('code')=='body_unsettled' and r.get('result')=='Failed' for r in self.polls(1)))
        self.assertTrue(self.bridge.faulted)

    def test_pushup_measures_from_current_neutral_and_returns_to_that_height(self):
        self.bridge.trainer['body']['allow_unknown_pushups']=True
        self.sdk.local_space.side_effect=None
        self.sdk.local_space.return_value=lambda *_:True
        self.sdk.data['pose'].z=.509
        self.op('trainer_action','body',preset='pushups-2')
        self.assertEqual(self.release_step()[0]['result'],'Running')
        self.assertAlmostEqual(self.bridge.work['pushup_reference_z'],.509)
        for offset in (-.039,.011,-.039,.011):
            self.sdk.data['pose'].z=.5+offset
            rows=self.polls(8)
            self.assertTrue(any(r.get('result')=='SegmentCompleted' for r in rows))
            if self.bridge.work:
                self.assertAlmostEqual(self.bridge.work['pushup_reference_z'],.509)
                self.assertEqual(self.release_step()[0]['result'],'Running')
        self.assertEqual(self.sdk.bodies,[(-.05,0.),(0.,0.),(-.05,0.),(0.,0.)])
        self.assertTrue(any(r.get('result')=='Completed' for r in rows))
        self.op('trainer_action','next-set',preset='pushups-1')
        self.assertEqual(self.release_step()[0]['result'],'Running')

    def test_pushup_rejects_an_already_lowered_start_and_times_out_if_depth_is_short(self):
        self.bridge.trainer['body']['allow_unknown_pushups']=True
        self.sdk.local_space.side_effect=None
        self.sdk.local_space.return_value=lambda *_:True
        self.sdk.data['pose'].z=.47
        self.op('trainer_action','already-low',preset='pushups-1')
        self.assertEqual(self.release_step()[0]['code'],'body_unsettled')
        self.assertEqual(self.sdk.bodies,[])
        self.sdk.data['pose'].z=.509
        self.op('trainer_action','short',preset='pushups-1')
        self.assertEqual(self.release_step()[0]['result'],'Running')
        self.sdk.data['pose'].z=.479
        self.assertFalse(any(r.get('result')=='SegmentCompleted' for r in self.polls(8)))
        self.clock.now+=12
        self.assertEqual(self.polls(1)[-1]['code'],'body_deadline')
        self.assertTrue(self.bridge.faulted)
        self.assertEqual(self.sdk.bodies,[(-.05,0.)])

    def test_unknown_pushups_opt_in_does_not_affect_celebration(self):
        self.bridge.trainer['body']['allow_unknown_pushups']=True
        self.op('trainer_action','celebration',preset='celebrate')
        self.assertEqual(self.release_step()[0]['code'],'body_grid_unavailable')
        self.sdk.local_space.assert_called_once_with(self.bridge.trainer['freshness'],stationary_pushup=False)

    def test_transient_native_block_can_clear_without_new_command(self):
        self.op('trainer_action','left',preset='left');self.release_step()
        normal=self.sdk.nav_feedback
        self.sdk.nav_feedback=lambda _:dict(complete=False,failed=False,blocked=True,status='1/1/1/3',age_seconds=.01)
        rows=self.polls(3)
        self.assertTrue(any('currently reports' in r.get('message','') for r in rows))
        self.assertFalse(self.bridge.faulted)
        self.sdk.nav_feedback=normal
        self.assertTrue(any(r.get('result')=='Completed' for r in self.finish()))
        self.assertEqual(len(self.sdk.goals),1)

    def test_persistent_native_block_expires_without_replay(self):
        self.op('trainer_action','left',preset='left');self.release_step()
        self.sdk.nav_feedback=lambda _:dict(complete=False,failed=False,blocked=True,status='1/1/2/3',age_seconds=.01)
        self.polls(3)
        self.clock.now+=18
        rows=self.polls(1)
        self.assertTrue(any(r.get('code')=='nav_blocked' for r in rows))
        self.assertTrue(self.bridge.faulted);self.assertEqual(len(self.sdk.goals),1)

    def test_fixed_policy_rejects_longer_or_faster_goals(self):
        for key,value in (('minimum_leg',.8),('preferred_leg',.8),('max_speed',.151),('arrival',.1),('mode','anything'),('default_pace','fast')):
            p=profile('spot','native_fixed_40cm');p['stations'][key]=value;p['review_digest']=digest(p)
            with self.subTest(key=key),self.assertRaises(ProfileError):validate(p,'spot')


class ActualSdk(unittest.TestCase):
    def setUp(self):
        self.sdk=TrainerSDK();self.sdk.command_client=Mock();self.sdk.command_client.robot_command.return_value=123
    def test_runtime_snapshot_issues_all_reads_before_waiting_and_honors_stop(self):
        from concurrent.futures import Future
        from spot_bridge import PollInterrupted
        self.sdk.id_client=Mock()
        self.sdk.state_client=Mock()
        self.sdk.estop_client=Mock()
        reads=(self.sdk.id_client.get_id_async,self.sdk.state_client.get_robot_state_async,
               self.sdk.estop_client.get_config_async,self.sdk.estop_client.get_status_async)
        for index,read in enumerate(reads):
            future=Mock(spec=Future)
            future.done.return_value=True
            def result(value=index):
                self.assertTrue(all(call.called for call in reads))
                return value
            future.result.side_effect=result
            read.return_value=future
        self.assertEqual(self.sdk.read_snapshot(),(0,1,2,3))
        self.assertTrue(all(0<read.call_args.kwargs['timeout']<=.7 for read in reads))
        pending=Future()
        reads[0].return_value=pending
        def stop(**kwargs):
            self.sdk.stop_requested.set()
            return Future()
        reads[-1].side_effect=stop
        with self.assertRaises(PollInterrupted): self.sdk.read_snapshot()
        self.assertTrue(pending.cancelled())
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

    def test_sdk_stopped_trajectory_distinguishes_blocked_and_achievable(self):
        from bosdyn.api import basic_command_pb2 as basic, robot_command_pb2 as robot
        reply=robot.RobotCommandFeedbackResponse()
        mobility=reply.feedback.synchronized_feedback.mobility_command_feedback
        mobility.status=basic.RobotCommandFeedbackStatus.STATUS_PROCESSING
        trajectory=basic.SE2TrajectoryCommand.Feedback
        mobility.se2_trajectory_feedback.status=trajectory.STATUS_STOPPED
        mobility.se2_trajectory_feedback.body_movement_status=trajectory.BODY_STATUS_SETTLED
        self.sdk.command_client.robot_command_feedback.return_value=reply
        self.sdk.feedback_age=lambda _: .01
        for goal,complete,blocked in ((trajectory.FINAL_GOAL_STATUS_BLOCKED,False,True),
                                      (trajectory.FINAL_GOAL_STATUS_ACHIEVABLE,True,False)):
            mobility.se2_trajectory_feedback.final_goal_status=goal
            result=self.sdk.nav_feedback(123)
            self.assertEqual((result['complete'],result['blocked']),(complete,blocked))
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
        for name,value,cell_format,dtype in (('terrain_valid',1,4,'u1'),('no_step',1,4,'u1'),('obstacle_distance',200,5,'<i2')):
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
        rows=self.grids();rows[1].local_grid.data=bytes(3600)
        self.assertFalse(self.sdk.local_space(1)(0,0,.6))
        rows=self.grids();rows[2].local_grid.data=bytes(7200)
        self.assertFalse(self.sdk.local_space(1)(0,0,.6))

    def test_stationary_grid_tolerates_unknown_but_rejects_known_obstacle_and_invalid_map(self):
        rows=self.grids()
        obstacle=rows[2].local_grid
        client=self.sdk.robot.ensure_client.return_value
        client.get_local_grids.return_value=[rows[2]]
        obstacle.data=bytes(7200)
        obstacle.unknown_cells=bytes([1])*3600
        observed=self.sdk.local_space(1,stationary_pushup=True)
        self.assertEqual(client.get_local_grids.call_args.args[0],('obstacle_distance',))
        self.assertTrue(observed(0,0,.75))
        self.assertGreater(observed.unknown_cells,0)
        self.assertFalse(observed(2.8,0,.75))
        mask=bytearray(obstacle.unknown_cells)
        mask[30*60+30]=0
        obstacle.unknown_cells=bytes(mask)
        observed=self.sdk.local_space(1,stationary_pushup=True)
        self.assertFalse(observed(0,0,.75))
        self.assertIn('intersects an obstacle',observed.reason)
        obstacle.acquisition_time.seconds=1
        with self.assertRaisesRegex(BridgeError,'stale'):
            self.sdk.local_space(1,stationary_pushup=True)

    def test_scaled_signed_no_step_uses_decoded_positive_values(self):
        # Robot 5.2.1 supplied signed INT16 RLE with nonzero scale and offset.
        import numpy as np
        for rle in (False,True):
            for raw,offset,safe in ((-100,.271,True),(100,-.271,False),(0,0.,False)):
                rows=self.grids(rle);g=rows[1].local_grid
                g.cell_format=g.CELL_FORMAT_INT16;g.cell_value_scale=.001;g.cell_value_offset=offset
                g.data=np.asarray([raw] if rle else [raw]*3600,dtype='<i2').tobytes()
                observed=self.sdk.local_space(1)
                self.assertEqual(observed(0,0,.6),safe)
                if not safe:self.assertIn('no_step',observed.reason)

    def test_unknown_occupied_and_invalid_terrain_still_block_positive_no_step(self):
        for index,value,reason in ((0,0,'terrain_valid'),(2,0,'obstacle_distance')):
            rows=self.grids();g=rows[index].local_grid
            g.data=bytes(3600 if index==0 else 7200)
            observed=self.sdk.local_space(1)
            self.assertFalse(observed(0,0,.6));self.assertIn(reason,observed.reason)
        rows=self.grids();rows[2].local_grid.unknown_cells=bytes([1])*3600
        observed=self.sdk.local_space(1)
        self.assertFalse(observed(0,0,.6));self.assertIn('unknown',observed.reason)
        layout=Layout((0,0,0),profile('spot')['stations'])
        with self.assertRaisesRegex(ProfileError,'obstacle_distance.*unknown'):layout.resolve(observed)

    def test_grid_cache_expires_with_acquisition_age(self):
        self.grids()
        with patch('spot_trainer_sdk.time.monotonic',return_value=10.) as clock:
            observed=self.sdk.local_space(1)
            self.assertTrue(observed(0,0,.6))
            clock.return_value=10.91
            self.assertFalse(observed(0,0,.6));self.assertIn('expired',observed.reason)

    def test_unscaled_grid_ignores_offset_like_pinned_sdk(self):
        rows=self.grids();rows[1].local_grid.cell_value_offset=-10
        self.assertTrue(self.sdk.local_space(1)(0,0,.6))

    def test_grid_duplicate_name_and_nonfinite_metadata_rejected(self):
        rows=self.grids();rows.append(rows[-1])
        with self.assertRaisesRegex(BridgeError,'mismatched'):self.sdk.local_space(1)
        for field in ('cell_value_scale','cell_value_offset'):
            rows=self.grids();setattr(rows[1].local_grid,field,float('nan'))
            with self.assertRaisesRegex(BridgeError,'scale or offset'):self.sdk.local_space(1)

    def test_missing_left_reports_side_without_substituting_center(self):
        layout=Layout((0,0,0),profile('spot')['stations'])
        with self.assertRaisesRegex(ProfileError,'for LEFT'):layout.resolve(lambda x,y,r:y<.5)
        self.assertEqual(layout.stations,{'CENTER':(0.,0.)})


if __name__=='__main__':unittest.main()
