"""P09 trainer over the existing non-takeover Spot ownership/safing lifecycle."""
import json
import math
from spot_bridge import SpotBridge, BridgeError, PollInterrupted
from spot_trainer_sdk import TrainerSDK
from spot_layout import Layout
from trainer_profile import validate, admitted, finite, ProfileError, load_wire


class SpotTrainerBridge(SpotBridge):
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

    def handle(self,msg):
        if isinstance(msg,dict) and msg.get('op')=='connect' and msg.get('trainer_json'):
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
            self.sample=self.read_sample()
            if self.incoming_stop.is_set() or self.stopped or self.faulted or not self.ready(self.sample):
                raise BridgeError('Trainer physical readiness is unavailable; STOP and explicit restart are required.')
            if op=='trainer_prepare':
                if self.prepared or not self.standing_verified:
                    raise BridgeError('Fresh completed standard stand is required before CENTER capture.')
                self.sample=self.read_sample()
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
                self.prepared=True
                return [self.result(request,'Prepared','CENTER/initial heading fixed; LEFT and RIGHT automatically resolved.'),self.state_event(self.sample)]
            if not self.prepared or self.layout is None:
                raise BridgeError('Trainer setup has not completed.')
            if op=='trainer_pace':
                if msg.get('preset') not in ('slow','normal'):
                    raise BridgeError('Choose slow or normal pace.')
                self.pace=msg['preset']  # Applied to future legs; no replacement of in-flight SDK goals.
                return [self.result(request,'Completed','Pace saved for the next validated leg; held motion remains held.')]
            if op in ('trainer_pause','trainer_skip'):
                if op=='trainer_skip':
                    self.work=None
                self.begin_hold(request,'skip' if op=='trainer_skip' else 'pause')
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
                if self.work or self.holding and not self.held or not admitted(self.trainer,action):
                    raise BridgeError('Action is unqualified, unavailable or another operation is active.')
                self.refresh_space(); self.layout.resolve(self.space)
                if action.startswith('walk-'):
                    if not self.at_center():
                        raise BridgeError('Walking rounds start at fixed CENTER.')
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
                           'waiting':True,'nav_id':None,'revision':self.layout.revision}
                self.holding=None; self.held=False; self.segment_token+=1
                return [self.result(request,'Accepted','Bounded trainer action accepted; segment announcement is pending.'),self.step_event()]
            else:
                raise BridgeError('Unsupported trainer operation.')
            return [self.result(request,'Accepted','Waiting for measured balanced hold.')]
        except (BridgeError,ProfileError) as error:
            # An invalid dispatch never starts a new goal; active faults stay held.
            return [self.result(request,'Rejected',str(error))]
        except PollInterrupted:
            return []
        except Exception:
            self.faulted=True; self.prepared=False; self.work=None
            return [self.event('error',request=request,result='Failed',message='Spot trainer feedback/delivery is uncertain; verified STOP is required.')]

    @staticmethod
    def pose(sample):
        p=sample['pose']
        return (p.x,p.y,p.rot.to_yaw())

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
        self.space=self.sdk.local_space(self.trainer['freshness'])

    def at_center(self):
        pose=self.pose(self.sample)
        return math.dist(pose[:2],self.layout.center[:2])<=self.layout.policy['arrival'] and abs(
            math.atan2(math.sin(pose[2]-self.layout.center[2]),math.cos(pose[2]-self.layout.center[2])))<=self.layout.policy['heading_tolerance']

    def step_event(self):
        w=self.work
        kind,target=w['steps'][w['index']]
        station=target if kind=='station' else 'CENTER body routine'
        return self.event('segment',request=w['request'],preset=str(self.segment_token),result='Waiting',
            revision=self.layout.revision,message='I will move to '+station+' using the current verified free-space layout. You can pause or stop.')

    def dispatch_step(self):
        w=self.work
        self.sample=self.read_sample(); self.check_pose(self.sample)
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
            duration=min(self.trainer['timeout'],max(2,math.dist(self.pose(self.sample)[:2],goal)/speed*2+2))
            self.actuation_attempted=True
            w['nav_id']=self.sdk.navigate(goal,self.layout.center[2],speed,duration)
        else:
            if not self.at_center() or not self.layout.free((0,0),self.space,True):
                raise BridgeError('Body routine requires fresh verified fixed CENTER and clearance.')
            height,pitch=target; body=self.trainer['body']
            self.actuation_attempted=True
            w['nav_id']=self.sdk.body(height,pitch,self.sample['pose'].z-self.baseline_z,
                self.sample['position'],body['height_rate'],body['pitch_rate'])
        w.update(waiting=False,revision=self.layout.revision,stamp=self.sample['stamp'],stable=0,last=self.clock(),started=self.clock())
        return [self.result(w['request'],'Running','Actual SDK command dispatched; arrival is not yet confirmed.')]

    def begin_hold(self,request,mode):
        self.actuation_attempted=True; self.held=False
        self.holding={'request':request,'mode':mode,'started':self.clock(),'stamp':self.sample['stamp'],'stable':0}
        self.sdk.hold(self.sample['pose'].z-self.baseline_z,self.sample['position'])

    def poll(self):
        if self.trainer is None or not self.prepared or self.stopped or self.stop_action is not None:
            return super().poll()
        sample=self.read_sample(); self.sample=sample
        try:
            self.check_pose(sample)
            if not self.ready(sample):
                raise BridgeError('Spot control/localization readiness was lost. No automatic fault resume.')
            if self.layout and not self.layout.inside(self.layout.local(self.pose(sample))):
                raise BridgeError('Measured footprint left the approved envelope. STOP and new setup are required.')
            if self.holding:
                h=self.holding
                if self.clock()-h['started']>self.trainer['timeout'] and not self.held:
                    raise BridgeError('Balanced hold was not verified before its deadline.')
                if sample['stamp']>h['stamp']:
                    h['stable']=h['stable']+1 if sample['velocity']<=self.profile.stop_velocity_tolerance else 0
                    h['stamp']=sample['stamp']
                if self.held and sample['velocity']>self.profile.stop_velocity_tolerance:
                    raise BridgeError('Verified balanced hold was lost.')
                if h['stable']>=self.trainer['stop_samples']:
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
                    return [self.state_event(sample),self.result(h['request'],'Held','Fresh measured balanced hold verified; explicit Resume is required.')]
                return [self.state_event(sample)]
            w=self.work
            if not w:
                return [self.state_event(sample)]
            if not w['waiting'] and self.clock()-w['started']>self.trainer['timeout']:
                raise BridgeError('Trainer action timed out; no automatic retry.')
            if w['waiting']:
                return [self.state_event(sample)]
            self.refresh_space()
            kind,target=w['steps'][w['index']]
            if kind=='station':
                # The whole remaining leg must stay observed and inside the envelope.
                start=self.layout.local(self.pose(sample))
                if not self.layout.segment(start,w['goal'],self.space):
                    # Do not silently replace an in-flight goal. Balanced hold must
                    # settle, and only an explicit Resume can authorize a new goal.
                    self.begin_hold('obstacle-'+str(self.segment_token),'obstacle')
                    return [self.state_event(sample),self.event('held',result='Blocked',message='Route became blocked/unknown; waiting for verified hold. Resume explicitly to resolve a new route.')]
                feedback=self.sdk.nav_feedback(w['nav_id'])
                goal=self.layout.world(w['goal'])
                measured=math.dist(self.pose(sample)[:2],goal)<=self.layout.policy['arrival'] and abs(math.atan2(
                    math.sin(self.pose(sample)[2]-self.layout.center[2]),math.cos(self.pose(sample)[2]-self.layout.center[2])))<=self.layout.policy['heading_tolerance']
                if measured and feedback['complete'] and len(w['path'])>1:
                    # Follow a newly announced observed waypoint, never a blind re-ID retry.
                    w['path']=w['path'][1:]; w['goal']=w['path'][0]
                    w['waiting']=True; w['nav_id']=None; self.segment_token+=1
                    return [self.state_event(sample),self.step_event()]
            else:
                if not self.at_center() or not self.layout.free((0,0),self.space,True):
                    raise BridgeError('Fixed CENTER is blocked or unverified during body motion.')
                feedback=self.sdk.feedback(w['nav_id'])
                measured=(abs(sample['pose'].z-self.baseline_z-target[0])<=self.trainer['body']['height_tolerance'] and
                          abs(sample['position']-target[1])<=self.trainer['tolerance'])
            if feedback['failed'] or not self.feedback_fresh(feedback):
                raise BridgeError('SDK feedback failed or expired; arrival cannot be inferred.')
            if sample['stamp']>w['stamp'] and self.clock()-w['last']>=self.trainer['stop_interval']:
                w['stable']=w['stable']+1 if feedback['complete'] and measured and sample['velocity']<=self.profile.stop_velocity_tolerance else 0
                w['stamp']=sample['stamp']; w['last']=self.clock()
            if w['stable']>=self.trainer['stop_samples']:
                w['index']+=1
                if w['index']==len(w['steps']):
                    self.work=None
                    return [self.state_event(sample),self.result(w['request'],'Completed','SDK feedback and measured settled pose confirm every segment.')]
                w['waiting']=True; w['nav_id']=None; self.segment_token+=1
                return [self.state_event(sample),self.step_event()]
            return [self.state_event(sample),self.result(w['request'],'Running','Waiting for fresh SDK feedback and measured settled pose.')]
        except (BridgeError,ProfileError):
            self.faulted=True; self.prepared=False; self.work=None
            return [self.event('error',result='Failed',message='Perception/frame/control/arrival could not be verified. No automatic resume; use STOP and a new setup.')]

    def state_event(self,sample):
        row=super().state_event(sample)
        if self.trainer is not None:
            row.update(trainer_ready=self.prepared and not self.faulted and self.ready(sample),held=self.held,
                       revision=self.layout.revision if self.layout else 0)
            row['summary']=row['summary'].replace('trainer actions disabled','prepared operator trainer' if self.trainer['operator_trial'] else 'per-action H2 qualification enforced')
            row['summary']=row['summary'].replace('; scope: standard stand only, custom pitch disabled',
                '; startup: standard stand; trainer body actions use their separate reviewed catalog')
        return row
