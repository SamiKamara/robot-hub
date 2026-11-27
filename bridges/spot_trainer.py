"""P09 trainer over the existing non-takeover Spot ownership/safing lifecycle."""
import json
import math
from spot_bridge import BridgeError, PollInterrupted, number
from spot_preparation import PreparedSpotBridge
from spot_trainer_sdk import TrainerSDK
from spot_layout import Layout
from trainer_profile import validate, admitted, finite, ProfileError, load_wire

TELEMETRY_STAND_TIMEOUT=3.
TELEMETRY_STAND_READBACK=3.


class TrainerCondition(BridgeError):
    def __init__(self, code, message):
        self.code=code
        super().__init__(message)


class SpotTrainerBridge(PreparedSpotBridge):
    def __init__(self,sdk_factory=TrainerSDK,**kwargs):
        super().__init__(sdk_factory=sdk_factory,**kwargs)
        self.trainer=None
        self.layout=None
        self.prepared=False
        self.work=None
        self.holding=None
        self.held=False
        self.pace='slow'
        self.trainer_seen={}
        self.last_pose=None
        self.baseline_z=None
        self.space=None
        self.segment_token=0

    @property
    def prepared_application(self):
        return self.trainer is not None

    def handle(self,msg):
        if isinstance(msg,dict) and msg.get('op')=='connect' and not self.generation and msg.get('trainer_json'):
            msg=dict(msg)
            try:
                self.trainer=validate(load_wire(msg.pop('trainer_json'),msg.get('profile',{})),'spot')
            except Exception:
                msg.pop('trainer_json',None); msg['profile']={}
                replies=super().handle(msg)
                return replies+[self.event('error',result='Failed',message='Trainer profile is invalid or changed.')]
        op=msg.get('op') if isinstance(msg,dict) else None
        if self.trainer is None or op in ('connect','acquire','power_on','move','release','disconnect'):
            # The diagnostic move path is reserved for the startup standard stand.
            if self.trainer is not None and op=='move' and msg.get('preset')!='stand':
                return [self.result(msg.get('request',''),'Rejected','H1 pitch is separate from the trainer catalog.')]
            return super().handle(msg)
        if op=='stop':
            self.prepared=False; self.work=None; self.holding=None; self.held=False
            return super().handle(msg)
        request=msg.get('request','')
        try:
            if msg.get('generation')!=self.generation or msg.get('protocol')!=1:
                raise BridgeError('Stale trainer context or protocol.')
            clean={k:v for k,v in msg.items() if v not in ('',None)}
            allowed={'protocol','op','generation'} | ({'request','preset'} if op in ('trainer_action','trainer_pace','trainer_release_step') else {'request'} if op!='poll' else set())
            if set(clean)-allowed:
                raise BridgeError('Unexpected trainer request fields.')
            if op=='poll':
                return self.poll()
            if not isinstance(request,str) or not request or len(request)>128:
                raise BridgeError('A bounded request identifier is required.')
            fingerprint=(op,msg.get('preset'))
            if request in self.trainer_seen:
                if self.trainer_seen[request]!=fingerprint:
                    raise BridgeError('Request identifier conflicts with an earlier operation.')
                return [self.result(request,'Duplicate','Already received; no command replayed.')]
            self.trainer_seen[request]=fingerprint
            if len(self.trainer_seen)>256:
                raise BridgeError('End the session before more trainer requests.')
            self.require_sdk()
            from bosdyn.client.exceptions import RetryableRpcError
            defer_step=(op=='trainer_release_step' and self.work is not None and self.work['waiting']
                        and msg.get('preset')==str(self.segment_token) and not self.holding)
            try:
                self.sample=self.read_sample()
            except RetryableRpcError as error:
                if defer_step and self.sdk.control_alive() and not self.incoming_stop.is_set():
                    return self.defer_segment()
                if op=='trainer_action' and self.prepared and self.work is None and self.can_wait_for_readback():
                    return [self.unavailable(request,'action_readback','Spot could not read fresh state for this request. Try again when ready.'),
                            self.event('telemetry_wait',message=self.telemetry_detail(error).strip())]
                raise
            if defer_step and self.stale_stationary_sample(self.sample):
                return self.defer_segment()
            if op=='trainer_action' and self.prepared and self.work is None and self.can_wait_for_readback() and self.stale_stationary_sample(self.sample):
                return [self.unavailable(request,'action_readback','Spot could not read fresh state for this request. Try again when ready.'),
                        self.event('telemetry_wait')]
            if self.incoming_stop.is_set() or self.stopped or self.faulted or not self.ready(self.sample):
                raise BridgeError('Trainer physical readiness is unavailable; STOP and explicit restart are required.')
            if op=='trainer_prepare':
                if self.prepared or not self.standing_verified:
                    raise BridgeError('Fresh completed standard stand is required before CENTER capture.')
                self.check_pose(self.sample)
                if self.sample['velocity']>self.profile.stop_velocity_tolerance:
                    raise BridgeError('Settle at the intended CENTER before startup.')
                self.baseline_z=self.sample['pose'].z
                self.layout=Layout(self.pose(self.sample),self.trainer['stations'])
                self.refresh_space()
                self.layout.resolve(self.space)
                body=self.trainer.get('body',{})
                for k in ('lower_height','celebration_pitch','height_rate','pitch_rate','height_tolerance'):
                    if not finite(body.get(k)):
                        raise BridgeError('Review the supported body routine calibration.')
                if not (-.15<=body['lower_height']<0 and 0<body['celebration_pitch']<=.1 and
                        0<body['height_rate']<=.05 and 0<body['pitch_rate']<=.05 and 0<body['height_tolerance']<abs(body['lower_height'])/2):
                    raise BridgeError('Body routine exceeds the bounded operator policy.')
                if not self.ready(self.sample):
                    raise BridgeError('Readiness expired during station discovery; no automatic preparation retry.')
                self.pace = self.layout.default_pace
                self.prepared=True
                description=('CENTER/initial heading captured; LEFT/RIGHT fixed at 0.40 m; Spot native avoidance ON.'
                             if self.layout.native_fixed else 'CENTER/initial heading fixed; LEFT and RIGHT automatically resolved.')
                return [self.state_event(self.sample),self.result(request,'Prepared',description)]
            if not self.prepared or self.layout is None:
                raise BridgeError('Trainer setup has not completed.')
            if op=='trainer_pace':
                if msg.get('preset') not in ('slow','normal'):
                    raise BridgeError('Choose slow or normal pace.')
                self.pace=msg['preset']  # Applied to future legs; no replacement of in-flight SDK goals.
                return [self.result(request,'Completed','Pace saved for the next validated leg; held motion remains held.')]
            if op in ('trainer_pause','trainer_skip'):
                if op=='trainer_pause' and self.holding and self.holding['mode']=='telemetry':
                    return [self.result(request,'Accepted','Spot is already verifying the interrupted-walk stand.')]
                if op=='trainer_skip' and self.user_hold_verified() and self.sample['velocity']<=self.profile.stop_velocity_tolerance:
                    pose=self.check_pose(self.sample)
                    if not self.layout.inside(self.layout.local(pose)):
                        raise BridgeError('Measured footprint left the approved envelope.')
                    self.work=None
                    self.holding.update(request=request,mode='skip')
                    return [self.state_event(self.sample),self.hold_result(request,'skip')]
                self.begin_hold(request,'skip' if op=='trainer_skip' else 'pause')
                if op=='trainer_skip':
                    self.work=None
            elif op=='trainer_resume':
                if not self.held or self.work is None or self.holding is None:
                    raise BridgeError('Resume requires a verified held action.')
                self.refresh_space(); self.layout.resolve(self.space)
                self.held=False; self.holding=None
                self.work['nav_id']=None; self.work['waiting']=True; self.work['started']=self.clock()
                self.segment_token+=1
                return [self.result(request,'Completed','Resume checked; a fresh segment announcement is required.'),self.step_event()]
            elif op=='trainer_release_step':
                if self.work is None or not self.work['waiting'] or msg.get('preset')!=str(self.segment_token) or self.holding:
                    raise BridgeError('Segment/layout announcement is no longer current.')
                return self.dispatch_step()
            elif op=='trainer_action':
                action=msg.get('preset')
                if self.work or self.holding and not self.held:
                    raise BridgeError('Another operation is active.')
                if not admitted(self.trainer,action):
                    return [self.unavailable(request,'action_unqualified','This action is unavailable in the reviewed profile.')]
                self.check_pose(self.sample)
                if not self.layout.inside(self.layout.local(self.pose(self.sample))):
                    raise BridgeError('Measured footprint left the approved envelope.')
                try:
                    self.refresh_space(); self.layout.resolve(self.space)
                except (BridgeError,ProfileError):
                    return [self.unavailable(request,'action_layout','No verified layout is available for this action.')]
                if action.startswith('walk-'):
                    if not self.at_center():
                        return [self.unavailable(request,'walk_center','Walking rounds start at fixed CENTER. Return to CENTER before starting a new round.')]
                    steps=[('station',s) for _ in range(int(action[-1])) for s in ('LEFT','CENTER','RIGHT','CENTER')]
                elif action in ('left','center','right'):
                    steps=[('station',action.upper())]
                else:
                    steps=[] if self.at_center() else [('station','CENTER')]
                    if action=='celebrate':
                        steps += [('body',(0.,self.trainer['body']['celebration_pitch'])),('body',(0.,0.))]
                    else:
                        count=1 if action=='body-demo' else int(action[-1])
                        steps += [('body',target) for _ in range(count) for target in
                                  ((self.trainer['body']['lower_height'],0.),(0.,0.))]
                self.work={'request':request,'steps':steps,'index':0,'started':self.clock(),
                           'waiting':True,'nav_id':None,'revision':self.layout.revision,
                           'stationary_pushup': (action.startswith('pushups-') or action=='body-demo') and
                                                self.trainer['body'].get('allow_unknown_pushups',False)}
                self.holding=None; self.held=False; self.segment_token+=1
                return [self.result(request,'Accepted','Bounded trainer action accepted; segment announcement is pending.'),self.step_event()]
            else:
                raise BridgeError('Unsupported trainer operation.')
            return [self.result(request,'Accepted','Waiting for measured balanced hold.')]
        except (BridgeError,ProfileError) as error:
            # An invalid dispatch never starts a new goal; active faults stay held.
            return [self.event('result',request=request,result='Rejected',message=str(error),code=getattr(error,'code','trainer_rejected'))]
        except PollInterrupted:
            return []
        except Exception as error:
            self.faulted=True; self.prepared=False; self.work=None
            # Exception class names are runtime identifiers, never SDK response
            # text (which may contain credentials). Preserve useful diagnostics.
            name=type(error).__name__
            if not name.replace('_','').isalnum() or len(name)>64:name='RuntimeError'
            return [self.event('error',request=request,result='Failed',code=name,message='Spot trainer SDK/runtime failure ('+name+'); verified STOP is required.')]

    @staticmethod
    def pose(sample):
        p=sample['pose']
        return (p.x,p.y,p.rot.to_yaw())

    def unavailable(self, request, code, message):
        return self.event('result',request=request,result='Unavailable',code=code,message=message)

    def check_pose(self,sample):
        pose=self.pose(sample)
        if not all(finite(v) for v in pose):
            raise BridgeError('Invalid odom localization.')
        if self.last_pose is not None:
            old,t=self.last_pose
            dt=max(0,self.clock()-t)
            angle=abs(math.atan2(math.sin(pose[2]-old[2]),math.cos(pose[2]-old[2])))
            if math.dist(pose[:2],old[:2])>.1+dt*.8 or angle>.15+dt*.8:
                raise BridgeError('Unexpected frame/pose discontinuity; explicit new CENTER setup is required.')
        self.last_pose=(pose,self.clock())
        return pose

    def refresh_space(self):
        self.space=(None if self.layout and self.layout.native_fixed else
                    self.sdk.local_space(self.trainer['freshness']))

    def goal_error(self, sample, goal):
        x,y,heading=self.pose(sample)
        heading_delta=heading-self.layout.center[2]
        return math.dist((x,y),goal),abs(math.atan2(math.sin(heading_delta),math.cos(heading_delta)))

    def at_center(self):
        distance,heading=self.goal_error(self.sample,self.layout.center[:2])
        return distance<=self.layout.policy['arrival'] and heading<=self.layout.policy['heading_tolerance']

    def require_body_clearance(self, *, settled=False):
        stationary_pushup=self.work['stationary_pushup']
        distance,heading=self.goal_error(self.sample,self.layout.center[:2])
        if not self.at_center():
            raise TrainerCondition('body_center',f'Body motion needs CENTER: position error {distance:.3f} m, heading error {heading:.3f} rad.')
        if settled and self.sample['velocity']>self.profile.stop_velocity_tolerance:
            raise TrainerCondition('body_unsettled','Body motion needs a settled standing pose at CENTER.')
        if stationary_pushup and self.sample.get('feet_supported') is not True:
            raise TrainerCondition('body_unsettled','Push-ups with unknown cells require measured contact on all four feet.')
        try:
            observed=self.sdk.local_space(self.trainer['freshness'],stationary_pushup=stationary_pushup)
        except BridgeError as error:
            raise TrainerCondition('body_grid_unavailable',f'Body clearance could not be read. {error}') from error
        if not self.layout.free((0,0),observed,True):
            reason=getattr(observed,'reason','') or 'Required footprint was not verified.'
            raise TrainerCondition('body_clearance',f'Body clearance at CENTER failed. {reason}')
        return getattr(observed,'unknown_cells',0)

    def step_event(self):
        w=self.work
        kind,target=w['steps'][w['index']]
        if kind=='station':
            cue={'LEFT': "Let's head left.", 'CENTER': "Let's come back to the middle.", 'RIGHT': "Let's head right."}[target]
        elif target[0]<0:
            cue="Let's lower down."
        elif target[1]!=0:
            cue='Here goes a little bow.'
        else:
            cue='And back up.'
        return self.event('segment',request=w['request'],preset=str(self.segment_token),result='Waiting',
            revision=self.layout.revision,message=cue)

    def dispatch_step(self):
        w=self.work
        self.check_pose(self.sample)
        if not self.ready(self.sample):
            raise BridgeError('Fresh physical control readiness is required at segment release.')
        self.refresh_space()
        old=self.layout.revision
        self.layout.resolve(self.space)
        if self.layout.revision!=old:
            self.segment_token+=1
            return [self.step_event()]  # No motion until the changed layout is announced.
        kind,target=w['steps'][w['index']]
        if not self.ready(self.sample):
            raise BridgeError('Physical readiness expired during route/clearance checks; no goal was sent.')
        if kind=='station':
            start=self.layout.local(self.pose(self.sample))
            path=self.layout.route(start,self.layout.stations[target],self.space)
            if path is None:
                raise BridgeError('No observed in-envelope route is available. Motion is held.')
            if not self.ready(self.sample):
                raise BridgeError('Readiness expired during route search; no goal was sent.')
            w['path']=path; w['goal']=path[0]
            speed=self.layout.policy['slow_speed' if self.pace=='slow' else 'max_speed']
            goal=self.layout.world(path[0])
            distance,_=self.goal_error(self.sample,goal)
            duration=min(self.trainer['timeout'],max(2,distance/speed*2+2))
            if self.layout.native_fixed:
                # Allow time for discrete stepping and three settled samples.
                duration=min(self.trainer['timeout'],25,max(18,2*distance/speed+2))
            started=self.clock()
            self.actuation_attempted=True
            w['nav_id']=self.sdk.navigate(goal,self.layout.center[2],speed,duration)
            w.update(nav_deadline=started+duration,nav_duration=duration,nav_status='pending',nav_blocked=False)
            description=f'Walking to {target}: {distance:.3f} m at {speed:.2f} m/s, deadline {duration:.1f} s.'
        else:
            height,pitch=target
            body=self.trainer['body']
            current_z=self.sample['pose'].z
            try:
                unknown=self.require_body_clearance(settled=True)
                if w['stationary_pushup'] and 'pushup_reference_z' not in w:
                    # SDK targets are relative to nominal stand. Measure this set
                    # from its own settled neutral height at CENTER. Account for
                    # both the neutral readback and the last verified return band.
                    neutral_limit=min(2*body['height_tolerance'], abs(body['lower_height'])/2)
                    if (not finite(current_z) or abs(current_z-self.baseline_z)>neutral_limit
                            or abs(self.sample['position'])>self.trainer['tolerance']):
                        raise TrainerCondition('body_unsettled','Start push-ups from a neutral standing pose at CENTER.')
                    w['pushup_reference_z']=current_z
            except TrainerCondition as error:
                # A refused first body segment has sent no body trajectory.
                # After lowering starts, refusal requires normal verified safing.
                if w.get('body_started'):
                    raise
                self.work=None
                return [self.event('result',request=w['request'],result='Unavailable',code=error.code,message=str(error))]
            if not self.ready(self.sample):
                raise TrainerCondition('body_state_expired','Fresh control state expired during the body clearance check.')
            self.actuation_attempted=True
            w['nav_id']=self.sdk.body(height,pitch,current_z-w.get('pushup_reference_z',self.baseline_z),
                self.sample['position'],body['height_rate'],body['pitch_rate'])
            w['body_started']=True
            description=f'Body target: height offset {height:.3f} m, pitch {pitch:.3f} rad.'
            if w['stationary_pushup']:
                description+=f' Four-foot contact verified. Allowed {unknown} unknown obstacle cells.'
        w.update(waiting=False,revision=self.layout.revision,stamp=self.sample['stamp'],stable=0,last=self.clock(),started=self.clock())
        events=[self.result(w['request'],'Running',description)]
        if self.fresh(self.sample):
            state=self.state_event(self.sample)
            state['code']='dispatch_sample'
            events.append(state)
        return events

    def begin_hold(self,request,mode):
        self.actuation_attempted=True; self.held=False
        self.holding={'request':request,'mode':mode,'started':self.clock(),'stamp':self.sample['stamp'],'stable':0}
        reference_z=self.work.get('pushup_reference_z',self.baseline_z) if self.work else self.baseline_z
        self.sdk.hold(self.sample['pose'].z-reference_z,self.sample['position'])

    def user_hold_verified(self):
        return self.held and self.holding and self.holding['mode'] in ('pause','skip')

    def can_stop_delayed_walk(self):
        w=self.work
        return (self.layout.native_fixed and self.holding is None and w is not None and not w['waiting']
                and w['nav_id'] is not None and w['steps'][w['index']][0]=='station'
                and not self.incoming_stop.is_set() and self.control_conditions(self.sample))

    def stop_delayed_walk(self, error=None):
        request=self.work['request']
        # Spot's default stand stops walking without using stale pose targets.
        try:
            command=self.sdk.stand()
        except PollInterrupted:
            raise
        except Exception:
            return self.fail_telemetry_stand('Spot did not acknowledge the interrupted-walk stand command.')
        acknowledged=self.clock()
        self.holding=dict(request=request,mode='telemetry',deadline=acknowledged+TELEMETRY_STAND_TIMEOUT,
                          stamp=self.sample['stamp'],stable=0,command=command,last=acknowledged,sdk_standing=False)
        self.held=False
        return [self.event('telemetry_hold',request=request,result='Running',
                           message='Walking interrupted by a telemetry delay. Checking that Spot is standing.'+
                           self.telemetry_detail(error))]

    @staticmethod
    def telemetry_detail(error):
        service=getattr(error,'telemetry_service','')
        return ' Delayed SDK read: '+service+'.' if service else ''

    def between_segments(self):
        return self.holding is None and (self.work is None or self.work['waiting'])

    def can_wait_for_readback(self):
        return (not self.incoming_stop.is_set() and (self.user_hold_verified() or self.between_segments())
                and self.sample is not None and self.control_conditions(self.sample)
                and self.sample['velocity']<=self.profile.stop_velocity_tolerance)

    def stale_stationary_sample(self,sample):
        age=self.sample_age(sample)
        return (number(age) and age>self.profile.freshness and self.control_conditions(sample)
                and number(sample['stamp']) and number(sample['velocity'])
                and sample['velocity']<=self.profile.stop_velocity_tolerance)

    def defer_segment(self):
        self.segment_token+=1
        return [self.step_event(),self.event('telemetry_wait')]

    def hold_result(self,request,mode):
        message=('Exercise skipped. Spot is holding position. Choose another action or keep talking.' if mode=='skip'
                 else 'Balanced hold verified. Choose Resume or Skip.')
        return self.result(request,'Held',message)

    def fail_telemetry_stand(self, message):
        self.faulted=True; self.prepared=False; self.work=None
        return [self.event('error',result='Failed',code='telemetry_hold_failed',message=message)]

    def check_telemetry_stand(self, sample=None, snapshot_error=None):
        from bosdyn.client.exceptions import RetryableRpcError
        h=self.holding
        now=self.clock()
        if now>=h['deadline']:
            return self.fail_telemetry_stand('Spot did not verify standing after the walking interruption.')
        try:
            feedback=self.sdk.feedback(h['command'],timeout=min(.35,h['deadline']-now))
        except RetryableRpcError:
            feedback=None
        if self.clock()>=h['deadline']:
            return self.fail_telemetry_stand('Spot did not verify standing after the walking interruption.')
        if feedback and (feedback['failed'] or not self.feedback_fresh(feedback)
                         or h['sdk_standing'] and not feedback['complete']):
            return self.fail_telemetry_stand('Spot could not confirm the interrupted-walk stand command.')

        if sample is not None and not self.ready(sample):
            sample=None  # The measured sample aged while the separate feedback RPC ran.
        complete=bool(feedback and feedback['complete'])
        if sample is not None and sample['stamp']>h['stamp'] and self.clock()-h['last']>=self.trainer['stop_interval']:
            settled=complete and sample['velocity']<=self.profile.stop_velocity_tolerance
            h.update(stable=h['stable']+1 if settled else 0,stamp=sample['stamp'],last=self.clock())
        if h['stable']>=self.trainer['stop_samples']:
            self.held=True
            h.update(mode='pause',started=self.clock())
            return [self.state_event(sample),self.event('telemetry_hold',request=h['request'],result='Held',
                message='Walking paused. Spot is standing. Choose Resume or Skip.')]

        if complete and not h['sdk_standing'] and (sample is None or sample['velocity']<=self.profile.stop_velocity_tolerance):
            # SDK stand is enough to keep checking readback briefly. It never enables Resume.
            h['sdk_standing']=True
            h['deadline']+=TELEMETRY_STAND_READBACK
            return [self.event('telemetry_hold',request=h['request'],result='Standing',
                               message='Spot reports standing. Waiting for fresh measured verification.')]
        return [self.state_event(sample)] if sample is not None else [self.event('telemetry_wait',
                                                                               message=self.telemetry_detail(snapshot_error).strip())]

    def poll(self):
        if self.trainer is None or self.stopped or self.stop_action is not None:
            return super().poll()
        from bosdyn.client.exceptions import RetryableRpcError
        if not self.prepared:
            try:
                self.require_sdk()
                sample=self.read_sample()
                age=self.sample_age(sample)
                if self.awaiting_startup_stand() and self.control_conditions(sample) and number(age) and age>self.profile.freshness:
                    return [self.event('telemetry_wait')]
                return self.poll_sample(sample)
            except RetryableRpcError as error:
                if (not self.owned and not self.actuation_attempted) or self.awaiting_startup_stand():
                    return [self.event('telemetry_wait', message=self.telemetry_detail(error).strip())]
                raise
        try:
            sample=self.read_sample()
        except RetryableRpcError as error:
            if self.holding and self.holding['mode']=='telemetry' and self.sdk.control_alive():
                return self.check_telemetry_stand(snapshot_error=error)
            if self.can_stop_delayed_walk():
                return self.stop_delayed_walk(error)
            if self.sdk.control_alive():
                return [self.event('telemetry_wait', message=self.telemetry_detail(error).strip())]
            self.faulted=True; self.prepared=False; self.work=None
            return [self.event('error',result='Failed',code='telemetry_io',message='Spot telemetry request timed out.')]
        self.sample=sample
        if self.can_wait_for_readback() and self.stale_stationary_sample(sample):
            return [self.event('telemetry_wait')]
        try:
            self.check_pose(sample)
            if not self.ready(sample):
                raise BridgeError('Spot control/localization readiness was lost. No automatic fault resume.')
            if self.layout and not self.layout.inside(self.layout.local(self.pose(sample))):
                raise BridgeError('Measured footprint left the approved envelope. STOP and new setup are required.')
            if self.holding:
                h=self.holding
                if h['mode']=='telemetry':
                    return self.check_telemetry_stand(sample)
                if self.clock()-h['started']>self.trainer['timeout'] and not self.held:
                    raise BridgeError('Balanced hold was not verified before its deadline.')
                if sample['stamp']>h['stamp']:
                    h['stable']=h['stable']+1 if sample['velocity']<=self.profile.stop_velocity_tolerance else 0
                    h['stamp']=sample['stamp']
                if self.held and sample['velocity']>self.profile.stop_velocity_tolerance:
                    raise BridgeError('Verified balanced hold was lost.')
                if not self.held and h['stable']>=self.trainer['stop_samples']:
                    self.held=True
                    if h['mode']=='obstacle' and self.work:
                        try:
                            self.refresh_space(); self.layout.resolve(self.space)
                            target=self.work['steps'][self.work['index']][1]
                            if not self.layout.route(self.layout.local(self.pose(sample)),self.layout.stations[target],self.space):
                                raise ProfileError('No observed detour.')
                        except (BridgeError,ProfileError):
                            h['mode']='blocked'
                            return [self.state_event(sample),self.event('held',result='Blocked',message='No feasible current layout/route. Motion held; explicit recovery is required.')]
                        self.holding=None; self.held=False
                        self.work.update(waiting=True,nav_id=None,started=self.clock())
                        self.segment_token+=1
                        return [self.state_event(sample),self.step_event()]
                    return [self.state_event(sample),self.hold_result(h['request'],h['mode'])]
                return [self.state_event(sample)]
            w=self.work
            if not w:
                return [self.state_event(sample)]
            if not w['waiting'] and self.clock()-w['started']>self.trainer['timeout']:
                raise BridgeError('Trainer action timed out; no automatic retry.')
            if w['waiting']:
                return [self.state_event(sample)]
            kind,target=w['steps'][w['index']]
            if kind=='station':
                goal=self.layout.world(w['goal'])
                distance,heading=self.goal_error(sample,goal)
                def status():
                    return (f'{target}: position error {distance:.3f} m, heading error {heading:.3f} rad, '
                            f'max velocity component {sample["velocity"]:.3f}, SDK status {w["nav_status"]}.')
                if self.clock()>=w['nav_deadline']:
                    if w['nav_blocked']:
                        raise TrainerCondition('nav_blocked',f'Spot still reported the target blocked at the {w["nav_duration"]:.1f} s deadline. {status()}')
                    raise TrainerCondition('nav_deadline',f'Walking deadline {w["nav_duration"]:.1f} s expired. {status()}')
                # The whole remaining leg must stay observed and inside the envelope.
                self.refresh_space()
                start=self.layout.local(self.pose(sample))
                if not self.layout.segment(start,w['goal'],self.space):
                    # Do not silently replace an in-flight goal. Balanced hold must
                    # settle, and only an explicit Resume can authorize a new goal.
                    self.begin_hold('obstacle-'+str(self.segment_token),'obstacle')
                    return [self.state_event(sample),self.event('held',result='Blocked',message='Route became blocked/unknown; waiting for verified hold. Resume explicitly to resolve a new route.')]
                try:
                    feedback=self.sdk.nav_feedback(w['nav_id'])
                except RetryableRpcError as error:
                    if self.can_stop_delayed_walk():
                        return self.stop_delayed_walk(error)
                    raise
                w['nav_status']=feedback.get('status','unknown')
                description=status()
                if not self.feedback_fresh(feedback):
                    if not feedback['failed'] and self.can_stop_delayed_walk():
                        return self.stop_delayed_walk()
                    raise TrainerCondition('nav_feedback_age',f'Walking feedback is outside the freshness window ({feedback["age_seconds"]:.3f} s). {description}')
                if feedback['failed']:
                    raise TrainerCondition('nav_sdk_failure',f'Spot rejected or ended the walking command. {description}')
                # Spot can report an unreachable goal transiently while moving
                # or stopping, then continue its existing native trajectory.
                w['nav_blocked']=feedback.get('blocked',False)
                if w['nav_blocked']:
                    description='Spot currently reports the target blocked. '+description
                measured=distance<=self.layout.policy['arrival'] and heading<=self.layout.policy['heading_tolerance']
                if measured and feedback['complete'] and len(w['path'])>1:
                    # Follow a newly announced observed waypoint, never a blind re-ID retry.
                    w['path']=w['path'][1:]; w['goal']=w['path'][0]
                    w['waiting']=True; w['nav_id']=None; self.segment_token+=1
                    return [self.state_event(sample),self.step_event()]
            else:
                unknown=self.require_body_clearance()
                feedback=self.sdk.feedback(w['nav_id'])
                offset=sample['pose'].z-w.get('pushup_reference_z',self.baseline_z)
                height_error=abs(offset-target[0])
                pitch_error=abs(sample['position']-target[1])
                measured=height_error<=self.trainer['body']['height_tolerance'] and pitch_error<=self.trainer['tolerance']
                description=(f'Body height offset {offset:.3f} m, target {target[0]:.3f} m, '
                             f'height error {height_error:.3f} m, pitch error {pitch_error:.3f} rad.')
                if w['stationary_pushup'] and self.clock()-w['started']>=12:
                    raise TrainerCondition('body_deadline','Push-up segment did not settle within 12 s. '+description)
                if w['stationary_pushup']:
                    description+=f' Four-foot contact verified. Allowed {unknown} unknown obstacle cells.'
            if feedback['failed'] or not self.feedback_fresh(feedback):
                raise BridgeError('SDK feedback failed or expired; arrival cannot be inferred.')
            if sample['stamp']>w['stamp'] and self.clock()-w['last']>=self.trainer['stop_interval']:
                arrived=feedback['complete'] and not feedback.get('blocked') and measured
                w['stable']=w['stable']+1 if arrived and sample['velocity']<=self.profile.stop_velocity_tolerance else 0
                w['stamp']=sample['stamp']; w['last']=self.clock()
            if w['stable']>=self.trainer['stop_samples']:
                completed=self.result(w['request'],'SegmentCompleted',description)
                w['index']+=1
                if w['index']==len(w['steps']):
                    self.work=None
                    return [self.state_event(sample),completed,self.result(w['request'],'Completed','SDK feedback and measured settled pose confirm every segment.')]
                w['waiting']=True; w['nav_id']=None; self.segment_token+=1
                return [self.state_event(sample),completed,self.step_event()]
            return [self.state_event(sample),self.result(w['request'],'Running',description)]
        except (BridgeError,ProfileError) as error:
            request=self.work['request'] if self.work else ''
            self.faulted=True; self.prepared=False; self.work=None
            return [self.event('error',request=request,result='Failed',code=getattr(error,'code','trainer_fault'),message=str(error)+' Verified STOP is required.')]

    def awaiting_startup_stand(self):
        return (self.active is not None and self.profile is not None and self.owned and self.sdk.control_alive()
                and self.active['preset']==self.profile.stand_preset
                and self.clock()-self.active['started']<self.profile.timeout)

    def defer_motion_feedback(self, sample, feedback, action):
        if self.trainer is None or self.prepared or not self.awaiting_startup_stand() or feedback['failed']:
            return False
        if self.fresh(sample) and self.feedback_fresh(feedback):
            return False
        action.update(completion_count=0,completion_stamp=sample['stamp'])
        return True

    def state_event(self,sample):
        row=super().state_event(sample)
        if self.trainer is not None:
            if not self.owned and not self.stopped:
                row['message']=self.preparation_reason(sample)
            row.update(trainer_ready=self.prepared and not self.faulted and self.ready(sample),held=self.held,
                       revision=self.layout.revision if self.layout else 0)
            row['trainer_stationary']=(row['trainer_ready'] and self.between_segments() and
                                       sample['velocity']<=self.profile.stop_velocity_tolerance)
            row['summary']=row['summary'].replace('trainer actions disabled','prepared operator trainer' if self.trainer['operator_trial'] else 'per-action H2 qualification enforced')
            row['summary']=row['summary'].replace('; scope: standard stand only, custom pitch disabled',
                '; startup: standard stand; trainer body actions use their separate reviewed catalog')
            if self.layout and self.layout.native_fixed:
                row['summary']+='; fixed LEFT/RIGHT 0.40 m; native obstacle avoidance ON; no Hub grid gate for walking'
        return row
