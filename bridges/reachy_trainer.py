"""P09 Reachy multi-joint adapter, selectively based on the audited unary bridge.

Catalog amplitudes map only through a reviewed physical joint calibration. This
does not import the simulator rest/angles or the reference's service restart UI.
"""
import json
import math
from pathlib import Path
from reachy_bridge import ReachyBridge, ReachyRpcClient, Refusal, fingerprint, RPC_TIMEOUT
from trainer_profile import REACHY_ACTIONS, ProfileError, validate, admitted, digest, finite, load_wire

# Independent authored pose sequence, in fractions of each calibrated span.
CATALOG = {
    'elbow-preset': ({'l_elbow_pitch':1,'r_elbow_pitch':1},{},),
    'shoulder_mobility': ({'l_shoulder_roll':.6,'r_shoulder_roll':.6},{},),
    'side_reach': ({'l_shoulder_roll':1,'r_shoulder_roll':1},{},),
    'alternating_elbows': ({'l_elbow_pitch':1},{},{'r_elbow_pitch':1},{},),
    'front_reach': ({'l_shoulder_pitch':1,'r_shoulder_pitch':1,'l_elbow_pitch':.3,'r_elbow_pitch':.3},{},),
    'celebrate': ({'l_shoulder_roll':.4,'r_shoulder_roll':.4,'l_elbow_pitch':.7,'r_elbow_pitch':.7},{},),
}

SPEECH_GESTURE_POSES = (
    {'l_elbow_pitch': .30, 'l_shoulder_pitch': .12, 'r_elbow_pitch': .06},
    {'r_elbow_pitch': .30, 'r_shoulder_pitch': .12, 'l_elbow_pitch': .06},
)
SPEECH_GESTURE_MAX_OFFSET = .12  # Protocol ceilings, within reviewed joint limits.
SPEECH_GESTURE_MAX_RATE = .15
# The built-in operator profile uses a raised two-arm stance with alternating
# emphasis, inspired by Reachy 1's Speech A. Fractions stay inside the existing
# exercise spans. Custom profiles retain the speech motion they were reviewed for.
REFERENCE_SPEECH_GESTURE_POSES = (
    {'l_elbow_pitch': .90, 'r_elbow_pitch': .50,
     'l_shoulder_pitch': .55, 'r_shoulder_pitch': .25,
     'l_shoulder_roll': .45, 'r_shoulder_roll': .20},
    {'l_elbow_pitch': .50, 'r_elbow_pitch': .90,
     'l_shoulder_pitch': .25, 'r_shoulder_pitch': .55,
     'l_shoulder_roll': .20, 'r_shoulder_roll': .45},
)
REFERENCE_GESTURE_POSITION_TOLERANCE = .05
REFERENCE_GESTURE_RETURN_MARGIN = .075
SPEECH_GESTURE_MAX_SECONDS = 45.0
SPEECH_GESTURE_LEASE_SECONDS = 2.5
ARM_JOINTS = {name for motion in CATALOG.values() for pose in motion for name in pose}


class TrainerRpcClient(ReachyRpcClient):
    def command_pose(self, positions, calibrations, stiff=False):
        commands=[]
        for name, position in positions.items():
            values=dict(id=self.pb.JointId(name=name),goal_position=self.wrappers.FloatValue(value=position),
                        speed_limit=self.wrappers.FloatValue(value=calibrations[name]['rate']))
            if stiff:
                values['compliant']=self.wrappers.BoolValue(value=False)
            commands.append(self.pb.JointCommand(**values))
        ack=self.stub.SendJointsCommands(self.pb.JointsCommand(commands=commands),timeout=RPC_TIMEOUT,wait_for_ready=False)
        if not ack.success:
            raise Refusal('Reachy rejected the prepared multi-joint command; verify stop.')


class ReachyTrainerBridge(ReachyBridge):
    def __init__(self, client_factory=TrainerRpcClient, **kwargs):
        super().__init__(client_factory=client_factory,**kwargs)
        self.trainer=None
        self.calibration={}
        self.prepared=False
        self.work=None
        self.hold=None
        self.held=False
        self.last_completed=None
        self.trainer_seen={}
        self.identity_invalid=False
        self.connected_fingerprint=None
        self.reference_profile=False
        self.speech_gesture=None
        self.last_gesture_request=None
        self.last_gesture_deadline=0.
        self.next_reference_gesture_side=0

    def validate_profile(self):
        if self.trainer is None:
            return super().validate_profile()
        p=validate(self.trainer,'reachy')
        if type(p.get('speech_gestures', False)) is not bool:
            raise Refusal('Speech gestures must be enabled or disabled in the reviewed profile.')
        observed=fingerprint(self.joints)
        if self.reference_profile and p.get('expected_version')!=self.version:
            raise Refusal('The built-in profile requires a Reachy 2023 SDK endpoint.')
        if (p.get('expected_version')!=self.version or 'unknown' in self.version or
                not self.reference_profile and p.get('joint_fingerprint')!=observed):
            raise Refusal('Reachy identity/joint mapping changed; review this calibration.')
        if p.get('units')!='rad' or p.get('cleanup')!='hold' or type(p.get('allow_stiffness')) is not bool:
            raise Refusal('Review radian mapping, stiffness startup and measured hold cleanup.')
        joints=p.get('joints')
        if not isinstance(joints,list) or not 6<=len(joints)<=16:
            raise Refusal('Review the complete physical exercise joint mapping.')
        calibration={}
        for joint in joints:
            if not isinstance(joint,dict) or joint.get('name') not in self.joints or joint['name'] in calibration:
                raise Refusal('Physical joint calibration is missing or duplicated.')
            if not all(finite(joint.get(k)) for k in ('minimum','maximum','rest','span','rate','maximum_delta')):
                raise Refusal('Physical joint calibration requires finite numbers.')
            if not (joint['minimum']<joint['maximum'] and joint['minimum']<=joint['rest']<=joint['maximum'] and
                    joint['rate']>0 and joint['maximum_delta']>2*p['tolerance'] and joint['span']!=0 and
                    joint['minimum']<=joint['rest']+joint['span']<=joint['maximum']):
                raise Refusal('Physical joint targets/rates do not fit the reviewed envelope.')
            calibration[joint['name']]=joint
        if not ARM_JOINTS<=calibration.keys():
            raise Refusal('Required exercise joints are absent from the calibration.')
        self.calibration=calibration
        self.connected_fingerprint=observed

    def matches_ethernet_identity(self, joints, version):
        if self.reference_profile and not ARM_JOINTS<=joints.keys():
            return False
        return super().matches_ethernet_identity(joints,version)

    def control_ready(self):
        if self.trainer is None:
            return super().control_ready()
        return bool(self.client and not self.profile_error and not self.disarmed and not self.identity_invalid and self.calibration and
            all(self.valid_sample(n) for n in self.calibration))

    def valid_sample(self, name, stiff=True):
        s=self.samples.get(name); p=self.trainer; c=self.calibration[name]
        return bool(s and 0<=self.clock()-s.received<=p['freshness'] and 0<s.source_time and
            -.1<=self.wall()-s.source_time<=p['freshness'] and c['minimum']<=s.position<=c['maximum'] and
            (not stiff or s.compliant is False))

    def output(self,*args,**kwargs):
        row=super().output(*args,**kwargs)
        if self.trainer is not None:
            row.update(trainer_ready=self.prepared and self.control_ready(),held=self.held,
                       last_exercise=self.last_completed or '')
        return row

    def process(self,msg):
        if isinstance(msg,dict) and msg.get('op')=='connect' and msg.get('trainer_json'):
            msg=dict(msg)
            try:
                self.trainer=validate(load_wire(msg.pop('trainer_json'),msg.get('profile',{})),'reachy')
                self.reference_profile=self.trainer.get('reference_profile') is True
                if self.reference_profile:
                    self.verify_reference_profile()
            except Exception:
                self.trainer=None
                self.reference_profile=False
                # Bind a cleanable read-only generation but never enable trainer work.
                msg.pop('trainer_json',None); msg['profile']={}
                replies=super().process(msg)
                return replies+[self.output('error',result='Failed',message='Trainer profile is invalid or changed.')]
        if self.trainer is None:
            return super().process(msg)
        op=msg.get('op') if isinstance(msg,dict) else None
        if op=='connect':
            replies=super().process(msg)
            if self.reference_profile and self.profile_error and replies[-1]['kind']=='state':
                return replies[:-1]+[self.output('error',result='Failed',message=self.profile_error)]
            return replies
        if op in ('speech_gesture_start','speech_gesture_renew','speech_gesture_end'):
            return self.process_speech_gesture(msg)
        if op not in ('trainer_prepare','trainer_action','trainer_pause','trainer_resume','trainer_skip','stop','release','poll'):
            return [self.output('result',msg.get('request',''),'Rejected','Use the bounded trainer action contract.')]
        request=msg.get('request','')
        try:
            allowed={'protocol','op','generation'} | ({'request','preset'} if op=='trainer_action' else {'request'} if op!='poll' else set())
            clean={k:v for k,v in msg.items() if v not in ('',None)}
            if set(clean)-allowed or msg.get('protocol')!=1 or msg.get('generation')!=self.generation:
                raise Refusal('Invalid trainer fields or stale generation.')
            if op=='poll':
                return self.poll()
            if not isinstance(request,str) or not request or len(request)>128:
                raise Refusal('A bounded request identifier is required.')
            if request in self.trainer_seen:
                prior_op,prior_preset=self.trainer_seen[request]
                if (prior_op,prior_preset)!=(op,msg.get('preset')):
                    raise Refusal('Request identifier conflicts with an earlier operation.')
                if op=='stop':
                    return self.stop_hold(request)
                return [self.output('result',request,'Duplicate','Already received; no command replayed.')]
            self.trainer_seen[request]=(op,msg.get('preset'))
            if len(self.trainer_seen)>256:
                raise Refusal('Trainer request limit reached; end the session.')
            if op=='stop':
                return self.stop_hold(request)
            if op=='release':
                if self.ever_commanded:
                    self.verify_identity()
                    self.samples=self.client.read()
                    if not self.stop_verified or not self.held or not self.hold_valid():
                        raise Refusal('Fresh verified multi-joint hold is required before release.')
                if self.client:
                    self.client.close()
                self.client=None; self.released=True
                return [self.output('released',request,'Completed','Verified hold retained; local channel released.')]
            if self.disarmed or self.stop_pending.is_set() or self.profile_error:
                raise Refusal('Trainer is stopped, faulted or unreviewed.')
            if self.speech_gesture:
                raise Refusal('Speech gesture must settle before another trainer operation.')
            self.samples=self.client.read()
            if op=='trainer_prepare':
                if self.prepared or self.ever_commanded or not self.calibration or not all(self.valid_sample(n,False) for n in self.calibration):
                    raise Refusal('Preparation requires fresh calibrated physical state and one explicit startup.')
                if not self.trainer['allow_stiffness'] and not all(self.valid_sample(n) for n in self.calibration):
                    raise Refusal('Saved policy does not permit stiffness preparation.')
                targets={n:self.samples[n].position for n in self.calibration}
                self.send_pose(targets,stiff=self.trainer['allow_stiffness'])
                self.hold={'request':request,'mode':'prepare','target':targets,'stamp':self.stamp(),'stable':0,'started':self.clock(),'last':self.clock()}
            elif op in ('trainer_pause','trainer_skip'):
                if not self.prepared:
                    raise Refusal('Trainer preparation is incomplete.')
                if op=='trainer_skip':
                    self.work=None
                self.start_hold(request,'skip' if op=='trainer_skip' else 'pause')
            elif op=='trainer_resume':
                if not self.held or self.work is None or not self.hold_valid() or not self.control_ready():
                    raise Refusal('Resume requires explicit intent and fresh verified held action.')
                self.hold=None; self.held=False; self.dispatch_pose()
            else:
                action=msg.get('preset')
                if action=='repeat_last':
                    action=self.last_completed
                if not self.prepared or not self.control_ready() or self.work or self.hold and not self.held or not admitted(self.trainer,action):
                    raise Refusal('Action is unavailable in the reviewed profile or another action is active.')
                poses=[{n:c['rest']+c['span']*pose.get(n,0) for n,c in self.calibration.items()} for pose in ({},)+CATALOG[action]]
                self.work={'request':request,'action':action,'poses':poses,'index':0,'started':self.clock()}
                self.hold=None; self.held=False; self.dispatch_pose()
            return [self.output('result',request,'Accepted','Prepared operation accepted; measured feedback is pending.')]
        except (Refusal,ProfileError) as error:
            if op=='poll':
                self.disarmed=True;self.prepared=False;self.work=None
                self.speech_gesture=None
                return [self.output('error',request,'Failed','Measured Reachy readiness was lost; STOP and a new session are required.')]
            return [self.output('result',request,'Rejected',str(error))]
        except Exception:
            self.disarmed=True; self.prepared=False; self.work=None
            self.speech_gesture=None
            return [self.output('error',request,'Failed','Reachy trainer delivery/readback is uncertain; verified STOP is required.')]

    def process_speech_gesture(self, msg):
        request=msg.get('request','')
        op=msg['op']
        try:
            if (set(msg)-{'protocol','op','generation','request','deadline'} or msg.get('protocol')!=1 or
                    msg.get('generation')!=self.generation or not isinstance(request,str) or not 1<=len(request)<=128):
                return []
            gesture=self.speech_gesture
            if op=='speech_gesture_end':
                if gesture and gesture['request']==request:
                    gesture['ending']=True
                return []
            remaining=msg.get('deadline',0)-self.wall() if finite(msg.get('deadline')) else 0
            if op=='speech_gesture_renew':
                if gesture and gesture['request']==request and not gesture['ending'] and self.clock()<gesture['lease'] and 0<remaining<=SPEECH_GESTURE_LEASE_SECONDS:
                    gesture['lease']=min(gesture['expires'],self.clock()+remaining)
                return []
            if request==self.last_gesture_request:
                return []
            p=self.trainer
            admitted=p.get('speech_gestures') is True and (p['operator_trial'] or
                p.get('accepted_digest')==digest(p) and 'speech-gesture' in p['accepted_actions'])
            if (not admitted or not 0<remaining<=SPEECH_GESTURE_LEASE_SECONDS or msg['deadline']<=self.last_gesture_deadline or gesture or self.work or self.hold or
                    not self.prepared or self.disarmed or self.stop_pending.is_set() or self.profile_error):
                return [self.output('result',request,'GestureUnavailable')]
            self.samples=self.client.read()
            remaining=msg['deadline']-self.wall()
            if not 0<remaining<=SPEECH_GESTURE_LEASE_SECONDS or self.stop_pending.is_set() or not self.control_ready() or not all(self.at_gesture_rest(n) for n in self.calibration):
                return [self.output('result',request,'GestureUnavailable')]
            now=self.clock()
            first_side=self.next_reference_gesture_side if self.reference_profile else 0
            self.speech_gesture=dict(request=request,lease=now+remaining,expires=now+SPEECH_GESTURE_MAX_SECONDS,
                                     ending=False,index=first_side,returning=False)
            self.last_gesture_request=request
            self.last_gesture_deadline=msg['deadline']
            self.held=False
            if not self.dispatch_gesture_pose():
                self.speech_gesture=None
                return [self.output('result',request,'GestureUnavailable')]
            if self.reference_profile:
                self.next_reference_gesture_side=(first_side+1)%len(REFERENCE_SPEECH_GESTURE_POSES)
            return [self.output('result',request,'GestureStarted')]
        except Refusal:
            if self.speech_gesture is None:
                return [self.output('result',request,'GestureUnavailable')]
            return self.gesture_fault(request)
        except Exception:
            return self.gesture_fault(request)

    def at_gesture_rest(self, name):
        sample=self.samples[name]
        tolerance=self.trainer['stop_tolerance']
        rest=self.calibration[name]['rest']
        return sample.goal is not None and abs(sample.position-rest)<=tolerance and abs(sample.goal-rest)<=tolerance

    def verify_reference_profile(self):
        source=Path(__file__).with_name('trainer-reachy.reference.json')
        if not self.trainer['operator_trial']:
            raise Refusal('Use a device-specific accepted profile for participant sessions.')
        # Unity reads the file with its original line endings. Its review digest
        # binds that text, and Python's file reader normalizes Windows CRLF.
        reviewed = self.trainer.get('_source', '').replace('\r\n', '\n')
        if reviewed.strip() != source.read_text(encoding='utf-8').strip():
            raise Refusal('The built-in Reachy profile was changed.')

    def dispatch_gesture_pose(self):
        gesture=self.speech_gesture
        poses=REFERENCE_SPEECH_GESTURE_POSES if self.reference_profile else SPEECH_GESTURE_POSES
        factors={} if gesture['returning'] else poses[gesture['index']]
        targets={}
        for name,calibration in self.calibration.items():
            offset=calibration['span']*factors.get(name,0)
            if not self.reference_profile:
                limit=min(SPEECH_GESTURE_MAX_OFFSET,calibration['maximum_delta']*.25)
                offset=math.copysign(min(abs(offset),limit),offset)
            targets[name]=calibration['rest']+offset
        if not self.send_pose(targets,rate_limit=None if self.reference_profile else SPEECH_GESTURE_MAX_RATE,
                              deadline=None if gesture['returning'] else gesture['lease']):
            return False
        now=self.clock()
        gesture.update(target=targets,stamp=self.stamp(),stable=0,last=now,started=now)
        return True

    def gesture_fault(self, request, detail=''):
        self.disarmed=True; self.prepared=False; self.speech_gesture=None
        message='Reachy speech gesture could not be verified. Use STOP and verify the physical hold.'
        return [self.output('error',request,'Failed',f'{message} {detail}'.strip())]

    def stamp(self):
        return min(self.samples[n].source_time for n in self.calibration)

    def send_pose(self,targets,stiff=False,rate_limit=None,deadline=None):
        if self.stop_pending.is_set():
            raise Refusal('Priority STOP cancels later preparation/poses.')
        self.verify_identity()
        if self.stop_pending.is_set():
            raise Refusal('Priority STOP cancels later preparation/poses.')
        for n,target in targets.items():
            c=self.calibration[n]
            if not self.valid_sample(n,not stiff) or not c['minimum']<=target<=c['maximum'] or abs(target-self.samples[n].position)>c['maximum_delta']:
                raise Refusal('Physical pose exceeds reviewed range/displacement or current state is stale.')
        if deadline is not None and self.clock()>=deadline:
            return False
        self.ever_commanded=True; self.stop_verified=False
        calibrations=self.calibration if rate_limit is None else {
            n:dict(c,rate=min(c['rate'],rate_limit)) for n,c in self.calibration.items()}
        self.client.command_pose(targets,calibrations,stiff)
        return True

    def verify_identity(self):
        joints,version=self.client.discover()
        if self.identity_invalid or version!=self.version or fingerprint(joints)!=self.connected_fingerprint:
            self.identity_invalid=True;self.disarmed=True;self.prepared=False
            raise Refusal('Reachy generation or joint mapping changed; affected calibration/stop must be reviewed.')

    def dispatch_pose(self):
        w=self.work
        targets=w['poses'][w['index']]
        self.send_pose(targets)
        w.update(target=targets,stamp=self.stamp(),stable=0,last=self.clock(),started=self.clock())

    def stop_hold(self, request):
        self.disarmed = True
        self.prepared = False
        self.work = None
        self.speech_gesture = None
        self.stop_pending.clear()
        if not self.ever_commanded:
            return [self.output('result', request, 'ReadOnlyClosed', 'No preparation or motion was sent.')]
        hold = self.hold
        if hold and hold['mode'] == 'stop' and hold['request'] == request:
            if not self.held:
                return [self.output('result', request, 'Running', 'Waiting for fresh multi-joint hold feedback.')]
            self.verify_identity()
            self.samples = self.client.read()
            if self.hold_valid():
                return [self.output('result', request, 'StopVerified', 'Fresh multi-joint hold verified.')]
        self.start_hold(request, 'stop')
        return [self.output('result', request, 'Running', 'Waiting for fresh multi-joint hold feedback.')]

    def start_hold(self,request,mode):
        self.hold = None
        self.held = False
        self.stop_verified = False
        self.samples=self.client.read()
        if mode == 'stop':
            unconfirmed = [n for n in self.calibration if not self.valid_sample(n)]
            if unconfirmed:
                joints = ', '.join(unconfirmed)
                raise Refusal(f'STOP cannot verify a stiff hold. Current stiff joint feedback unavailable: {joints}.')
        targets={n:self.samples[n].position for n in self.calibration}
        self.send_pose(targets)
        self.hold={'request':request,'mode':mode,'target':targets,'stamp':self.stamp(),'stable':0,'started':self.clock(),'last':self.clock()}

    def pose_feedback_problem(self, targets, tolerance, *, position_tolerance=None):
        position_tolerance=tolerance if position_tolerance is None else position_tolerance
        for name, target in targets.items():
            if not self.valid_sample(name, stiff=False):
                return f'{name}: missing, stale or outside calibrated bounds.'
            sample = self.samples[name]
            if sample.compliant is not False:
                return f'{name}: Reachy did not confirm stiffness.'
            if sample.goal is None or abs(sample.goal - target) > tolerance:
                return f'{name}: Reachy did not report the requested goal.'
            if abs(sample.position - target) > position_tolerance:
                return (f'{name}: measured position outside tolerance '
                        f'({sample.position:+.3f} rad, target {target:+.3f} rad).')
        return ''

    def hold_valid(self):
        h=self.hold
        return bool(h and not self.pose_feedback_problem(h['target'], self.trainer['stop_tolerance']))

    def poll(self):
        if self.trainer is None:
            return super().poll()
        self.verify_identity()
        self.samples=self.client.read()
        gesture=self.speech_gesture
        t=self.hold or self.work or gesture
        replies=[]
        if self.prepared and not self.disarmed and not self.control_ready():
            raise Refusal('Fresh physical readiness was lost. STOP and a new session are required.')
        if t:
            if gesture and t is gesture and not gesture['returning'] and not self.stop_pending.is_set() and (
                    gesture['ending'] or self.clock()>=gesture['lease']):
                gesture['returning']=True
                self.dispatch_gesture_pose()
                return [self.output('state',message='Measured Reachy trainer joint state.')]
            limit=min(self.trainer['timeout'],8) if t is gesture else self.trainer['timeout']
            tol=self.trainer['stop_tolerance'] if self.hold or gesture and gesture['returning'] else self.trainer['tolerance']
            reference_beat=t is gesture and self.reference_profile and not gesture['returning']
            problem = self.pose_feedback_problem(t['target'], tol,
                position_tolerance=REFERENCE_GESTURE_POSITION_TOLERANCE if reference_beat else None)
            stamp=self.stamp()
            if not self.held and self.clock()-t['started']>limit:
                detail = problem or 'Too few advancing joint samples to verify completion.'
                if t is gesture:
                    # A small, measured tracking error can end a decorative
                    # beat early. Lost state, an unmatched goal or a failed
                    # neutral return must still enter the verified STOP path.
                    if (reference_beat and problem and stamp>t['stamp'] and not self.stop_pending.is_set()
                            and not self.pose_feedback_problem(t['target'], tol,
                                position_tolerance=REFERENCE_GESTURE_RETURN_MARGIN)):
                        gesture.update(returning=True, return_reason=detail)
                        self.dispatch_gesture_pose()
                        return [self.output('state',message='Measured Reachy trainer joint state.')]
                    return self.gesture_fault(t['request'], detail)
                self.disarmed=True; self.prepared=False; self.hold=None; self.work=None
                return [self.output('error', t['request'], 'Failed', f'Measured trainer operation timed out. {detail}')]
            within = not problem
            if stamp>t['stamp'] and self.clock()-t['last']>=self.trainer['stop_interval']:
                t['stable']=t['stable']+1 if within else 0
                t['stamp']=stamp; t['last']=self.clock()
            if self.held and not within:
                self.held=False; self.stop_verified=False; self.disarmed=True
                return [self.output('error',t['request'],'Failed','Previously verified physical hold changed; cleanup is blocked.')]
            if t['stable']>=self.trainer['stop_samples']:
                if self.hold:
                    self.held=True
                    if t['mode']=='prepare' and self.reference_profile and not all(self.at_gesture_rest(n) for n in self.calibration):
                        if self.stop_pending.is_set():
                            return []
                        targets={n:c['rest'] for n,c in self.calibration.items()}
                        self.send_pose(targets)
                        self.held=False
                        now=self.clock()
                        self.hold=dict(request=t['request'],mode='prepare-rest',target=targets,stamp=stamp,stable=0,started=now,last=now)
                    elif t['mode'] in ('prepare','prepare-rest'):
                        self.prepared=True; self.hold=None
                        replies.append(self.output('result',t['request'],'Prepared','Prepared stiffness and fresh physical hold verified.'))
                    else:
                        self.stop_verified=t['mode']=='stop'
                        replies.append(self.output('result',t['request'],'StopVerified' if self.stop_verified else 'Held','Fresh multi-joint hold verified.'))
                elif t is gesture and not self.stop_pending.is_set():
                    if gesture['returning']:
                        self.speech_gesture=None
                        reason=gesture.get('return_reason')
                        message=f'Early return to verified rest. {reason}' if reason else ''
                        replies.append(self.output('result',t['request'],'GestureEnded',message))
                    elif self.clock()-t['started']>=1.2:
                        poses=REFERENCE_SPEECH_GESTURE_POSES if self.reference_profile else SPEECH_GESTURE_POSES
                        t['index']=(t['index']+1)%len(poses)
                        self.dispatch_gesture_pose()
                elif t is self.work:
                    t['index']+=1
                    if t['index']==len(t['poses']):
                        self.work=None
                        if t['action']!='celebrate':
                            self.last_completed=t['action']
                        replies.append(self.output('result',t['request'],'Completed','All physical pose targets completed from fresh joint readback.'))
                    elif not self.stop_pending.is_set():
                        self.dispatch_pose()
        return replies+[self.output('state',message='Measured Reachy trainer joint state.')]
