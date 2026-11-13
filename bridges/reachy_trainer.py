"""P09 Reachy multi-joint adapter, selectively based on the audited unary bridge.

Catalog amplitudes map only through a reviewed physical joint calibration. This
does not import the simulator rest/angles or the reference's service restart UI.
"""
import json
import math
from reachy_bridge import ReachyBridge, ReachyRpcClient, Refusal, fingerprint, RPC_TIMEOUT
from trainer_profile import REACHY_ACTIONS, ProfileError, validate, admitted, finite, load_wire

# Independent authored pose sequence, in fractions of each calibrated span.
CATALOG = {
    'elbow-preset': ({'l_elbow_pitch':1,'r_elbow_pitch':1},{},),
    'shoulder_mobility': ({'l_shoulder_roll':.6,'r_shoulder_roll':.6},{},),
    'side_reach': ({'l_shoulder_roll':1,'r_shoulder_roll':1},{},),
    'alternating_elbows': ({'l_elbow_pitch':1},{},{'r_elbow_pitch':1},{},),
    'front_reach': ({'l_shoulder_pitch':1,'r_shoulder_pitch':1,'l_elbow_pitch':.3,'r_elbow_pitch':.3},{},),
    'celebrate': ({'l_shoulder_roll':.4,'r_shoulder_roll':.4,'l_elbow_pitch':.7,'r_elbow_pitch':.7},{},),
}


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

    def validate_profile(self):
        if self.trainer is None:
            return super().validate_profile()
        p=validate(self.trainer,'reachy')
        if p.get('expected_version')!=self.version or 'unknown' in self.version or p.get('joint_fingerprint')!=fingerprint(self.joints):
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
        required={name for motion in CATALOG.values() for pose in motion for name in pose}
        if not required<=set(calibration):
            raise Refusal('Required exercise joints are absent from the calibration.')
        self.calibration=calibration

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
            except Exception:
                self.trainer=None
                # Bind a cleanable read-only generation but never enable trainer work.
                msg.pop('trainer_json',None); msg['profile']={}
                replies=super().process(msg)
                return replies+[self.output('error',result='Failed',message='Trainer profile is invalid or changed.')]
        if self.trainer is None:
            return super().process(msg)
        op=msg.get('op') if isinstance(msg,dict) else None
        if op=='connect':
            return super().process(msg)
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
                    if self.hold is None:
                        self.start_hold(request,'stop')
                    return [self.output('result',request,'StopVerified' if self.held and self.hold_valid() else 'Running','Retained STOP is being verified; exercise is never replayed.')]
                return [self.output('result',request,'Duplicate','Already received; no command replayed.')]
            self.trainer_seen[request]=(op,msg.get('preset'))
            if len(self.trainer_seen)>256:
                raise Refusal('Trainer request limit reached; end the session.')
            if op=='stop':
                self.disarmed=True; self.prepared=False; self.work=None; self.stop_pending.clear()
                if not self.ever_commanded:
                    return [self.output('result',request,'ReadOnlyClosed','No preparation or motion was sent.')]
                self.start_hold(request,'stop')
                return [self.output('result',request,'Running','Waiting for fresh multi-joint hold feedback.')]
            if op=='release':
                if self.ever_commanded:
                    self.verify_identity()
                    self.samples=self.client.read()
                    if not self.held or not self.hold_valid():
                        raise Refusal('Fresh verified multi-joint hold is required before release.')
                if self.client:
                    self.client.close()
                self.client=None; self.released=True
                return [self.output('released',request,'Completed','Verified hold retained; local channel released.')]
            if self.disarmed or self.stop_pending.is_set() or self.profile_error:
                raise Refusal('Trainer is stopped, faulted or unreviewed.')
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
                return [self.output('error',request,'Failed','Measured Reachy readiness was lost; STOP and a new session are required.')]
            return [self.output('result',request,'Rejected',str(error))]
        except Exception:
            self.disarmed=True; self.prepared=False; self.work=None
            return [self.output('error',request,'Failed','Reachy trainer delivery/readback is uncertain; verified STOP is required.')]

    def stamp(self):
        return min(self.samples[n].source_time for n in self.calibration)

    def send_pose(self,targets,stiff=False):
        if self.stop_pending.is_set():
            raise Refusal('Priority STOP cancels later preparation/poses.')
        self.verify_identity()
        for n,target in targets.items():
            c=self.calibration[n]
            if not self.valid_sample(n,not stiff) or not c['minimum']<=target<=c['maximum'] or abs(target-self.samples[n].position)>c['maximum_delta']:
                raise Refusal('Physical pose exceeds reviewed range/displacement or current state is stale.')
        self.ever_commanded=True; self.stop_verified=False
        self.client.command_pose(targets,self.calibration,stiff)

    def verify_identity(self):
        joints,version=self.client.discover()
        if self.identity_invalid or version!=self.version or fingerprint(joints)!=self.trainer['joint_fingerprint']:
            self.identity_invalid=True;self.disarmed=True;self.prepared=False
            raise Refusal('Reachy generation or joint mapping changed; affected calibration/stop must be reviewed.')

    def dispatch_pose(self):
        w=self.work
        targets=w['poses'][w['index']]
        self.send_pose(targets)
        w.update(target=targets,stamp=self.stamp(),stable=0,last=self.clock(),started=self.clock())

    def start_hold(self,request,mode):
        self.samples=self.client.read()
        targets={n:self.samples[n].position for n in self.calibration}
        # STOP bypasses the queued-dispatch flag, but never bypasses measured readiness.
        self.stop_pending.clear()
        self.send_pose(targets)
        self.held=False
        self.hold={'request':request,'mode':mode,'target':targets,'stamp':self.stamp(),'stable':0,'started':self.clock(),'last':self.clock()}

    def hold_valid(self):
        h=self.hold
        tolerance=self.trainer['stop_tolerance']
        return bool(h and all(self.valid_sample(n) and self.samples[n].goal is not None and
            abs(self.samples[n].goal-target)<=tolerance and abs(self.samples[n].position-target)<=tolerance for n,target in h['target'].items()))

    def poll(self):
        if self.trainer is None:
            return super().poll()
        self.verify_identity()
        self.samples=self.client.read()
        t=self.hold or self.work
        replies=[]
        if self.prepared and not self.disarmed and not self.control_ready():
            raise Refusal('Fresh physical readiness was lost. STOP and a new session are required.')
        if t:
            if not self.held and self.clock()-t['started']>self.trainer['timeout']:
                self.disarmed=True; self.prepared=False
                return [self.output('error',t['request'],'Failed','Measured trainer operation timed out. No automatic resume.')]
            tol=self.trainer['stop_tolerance'] if self.hold else self.trainer['tolerance']
            within=all(self.valid_sample(n) and self.samples[n].goal is not None and abs(self.samples[n].goal-v)<=tol and
                       abs(self.samples[n].position-v)<=tol for n,v in t['target'].items())
            stamp=self.stamp()
            if stamp>t['stamp'] and self.clock()-t['last']>=self.trainer['stop_interval']:
                t['stable']=t['stable']+1 if within else 0
                t['stamp']=stamp; t['last']=self.clock()
            if self.held and not within:
                self.held=False; self.stop_verified=False; self.disarmed=True
                return [self.output('error',t['request'],'Failed','Previously verified physical hold changed; cleanup is blocked.')]
            if t['stable']>=self.trainer['stop_samples']:
                if self.hold:
                    self.held=True
                    if t['mode']=='prepare':
                        self.prepared=True; self.hold=None
                        replies.append(self.output('result',t['request'],'Prepared','Prepared stiffness and fresh physical hold verified.'))
                    else:
                        self.stop_verified=t['mode']=='stop'
                        replies.append(self.output('result',t['request'],'StopVerified' if self.stop_verified else 'Held','Fresh multi-joint hold verified.'))
                else:
                    t['index']+=1
                    if t['index']==len(t['poses']):
                        self.work=None
                        if t['action']!='celebrate':
                            self.last_completed=t['action']
                        replies.append(self.output('result',t['request'],'Completed','All physical pose targets completed from fresh joint readback.'))
                    elif not self.stop_pending.is_set():
                        self.dispatch_pose()
        return replies+[self.output('state',message='Measured Reachy trainer joint state.')]
