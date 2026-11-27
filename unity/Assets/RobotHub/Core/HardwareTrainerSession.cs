using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using RobotHub.Simulation;
using RobotHub.Robots.Reachy;

namespace RobotHub.Hardware
{
    // Owns startup, adapter and transport before connection. Polling continues while
    // Closing; a failure never discards unresolved physical ownership.
    public sealed class HardwareTrainerSession : IManagedSession, ITrainerRuntime
    {
        public SessionContext Context => Adapter.Context;
        public HardwareTrainerAdapter Adapter { get; }
        public ITrainerAdapter TrainerAdapter => Adapter;
        public CommandGateway Gateway { get; private set; }
        public ProposalInbox Inbox { get; private set; }
        public FixtureDialogue Dialogue { get; private set; }
        public SessionVoice Voice { get; private set; }
        internal ReachyAudioConnection ReachyAudio { get; set; }
        readonly ITrainerProvider provider;
        bool telemetryWasDelayed;
        readonly GameObject root;
        double previous;
        bool disposed;
        public HardwareTrainerSession(SessionContext context,HardwareConnection connection,IHardwareTransport transport,Func<double> clock,ITrainerProvider provider=null,string evidence=null,bool confirmSpotRestart=false)
        {
            this.provider=provider;
            try {
                Adapter=context.RobotId=="reachy" ? (HardwareTrainerAdapter)new ReachyTrainerAdapter(context,connection,transport,clock,evidence) :
                    new SpotTrainerAdapter(context,connection,transport,clock,evidence,confirmSpotRestart);
                root=new GameObject("Hardware trainer "+context.Generation);
                previous=clock();
            } catch { (provider as IDisposable)?.Dispose(); if(transport.Exited) transport.Dispose(); throw; }
        }
        public void Start(string username,string password) => Adapter.Start(username,password);
        public void Update()
        {
            Adapter.Poll();
            double now=Adapter.Clock,elapsed=Math.Max(0,Math.Min(.2,now-previous)); previous=now;
            if(Adapter.Ready && Gateway==null) {
                Gateway=new CommandGateway(Adapter); Inbox=new ProposalInbox(Gateway);
                Dialogue=new FixtureDialogue(Adapter,Gateway,Inbox,provider);
            }
            if(Gateway!=null) {
                if(Adapter.WaitingForSpotTelemetry || Adapter.WaitingForTelemetryStand) {
                    if(!telemetryWasDelayed) {
                        Gateway.SuspendPendingResume();
                        Dialogue.SuspendForTelemetry();
                        Voice?.SuspendForTelemetry();
                    }
                    telemetryWasDelayed=true;
                    return;
                }
                if(telemetryWasDelayed && Adapter.Accepting) Dialogue.TelemetryRecovered(Adapter.State==ActivityState.Paused);
                telemetryWasDelayed=false;
                if(Adapter.Accepting) Voice?.Tick();
                if(Voice?.StopReason is string stopReason) Adapter.ReportVoiceStop(stopReason);
                if(Adapter.Accepting) { Gateway.Poll(); Dialogue.Tick(elapsed); Inbox.DrainOne(); }
                else { Gateway.Stop(); Voice?.Dispose(); Voice=null; }
            }
        }
        public void EnableVoice(IAudioProvider audio,bool automatic=false,ISpeechOutput outputDevice=null,IAudioInput inputDevice=null)
        {
            if(disposed || Voice!=null || Dialogue==null || Dialogue.Busy || !Adapter.Accepting) { audio.Dispose(); return; }
            if(ReachyAudio!=null) {
                inputDevice=new ReachyMicrophone(ReachyAudio,Adapter.ReachyEndpoint,Adapter.ReachyWiredSource);
                outputDevice=new ReachySpeaker(ReachyAudio,Adapter.ReachyEndpoint,Adapter.ReachyWiredSource);
            }
            Voice=new SessionVoice(Dialogue,Gateway,audio,root.transform,outputDevice,inputDevice,
                Adapter as ISpeechGestureMotion,usesWindowsDevices:ReachyAudio==null,keepTrainerOnAudioFailure:Context.RobotId=="spot");
            Voice.SetAutomaticListening(automatic);
        }
        public void DisableVoice()
        {
            if(Voice==null) return;
            if(!Voice.Closed) { Dialogue.Control("skip"); Dialogue.AttachSpeech(null); }
            Voice.Dispose(); Voice=null;
        }
        public void CancelPending() { Gateway?.Stop(); Adapter.Stop(); Voice?.Dispose(); Voice=null; }
        public bool TryStop() => Adapter.Stop();
        public bool TryCleanup()
        {
            if(!Adapter.Cleanup()) return false;
            if(!disposed) { ReachyAudio=null; (provider as IDisposable)?.Dispose(); UnityEngine.Object.Destroy(root); disposed=true; }
            return true;
        }
    }

    public abstract class HardwareTrainerAdapter : ITrainerAdapter
    {
        const double StationaryTelemetryGraceSeconds=12;
        const double TelemetryStandTimeout=3;
        const double TelemetryStandReadback=3;
        readonly IHardwareTransport transport;
        protected readonly HardwareConnection connection;
        readonly Func<double> clock;
        readonly string evidence;
        readonly bool confirmSpotRestart;
        bool restartAdmission;
        readonly Dictionary<string,string> terminal=new Dictionary<string,string>();
        Guid speechGestureRequest;
        double nextGestureRenew,gestureReplyDeadline;
        bool gestureStarted,gestureEnding;
        protected bool GestureBusy => speechGestureRequest!=Guid.Empty && !ending;
        Guid stageRequest,active,pauseRequest,stopRequest,releaseRequest;
        bool releaseDeferred;
        int releaseRetries;
        double nextReleaseAttempt;
        long sequence=-1;
        double stageStarted,lastState=double.NegativeInfinity,lastPoll=double.NegativeInfinity,actionStarted;
        readonly double freshness,timeout;
        int segmentSerial;
        bool started,ending,stopVerified,released,disposed,pollOutstanding,actuationPossible,skipPending,ownershipObserved,passiveStop,verifiedUserHold;
        string stage="Not started",segmentToken,stepAnnouncement;
        public SessionContext Context { get; }
        public ActivityState State { get; private set; }=ActivityState.Idle;
        public ActionPhase Phase { get; private set; }
        public string Feedback { get; private set; }="Trainer has not started.";
        internal string ActionUnavailableCode { get; private set; }
        public string Failure { get; private set; }
        public string StopDetail { get; private set; }="";
        public string Summary { get; private set; }="";
        public string NetworkStatus { get; private set; }="";
        string wiredEndpoint;
        internal string ReachyEndpoint => wiredEndpoint ?? connection.host;
        internal string ReachyWiredSource { get; private set; }
        public string Stage => stage;
        internal bool EndRequested => ending;
        internal bool ReconnectAfterFault { get; private set; }
        internal bool VerifiedStopAndRelease => stopVerified && released && !passiveStop;
        internal bool AwaitingRestartConfirmation => stage=="Confirm trainer restart";
        internal bool CanConfirmRestart => AwaitingRestartConfirmation && restartAdmission && Fresh && !ending;
        public bool OperatorTrial => connection.trainer.operator_trial;
        public bool Ready { get; private set; }
        double nextNetworkRefresh;
        public bool Accepting => Ready && !ending && Failure==null && Fresh && !WaitingForSpotTelemetry && !WaitingForTelemetryStand;
        public double Clock { get; private set; }
        bool Fresh => Clock-lastState<=freshness;
        public bool Held { get; private set; }
        internal bool WaitingForSpotTelemetry { get; private set; }
        internal bool WaitingForTelemetryStand { get; private set; }
        double telemetryStandDeadline;
        bool telemetryStandReported;
        bool spotStationary;
        bool CanWaitForSpotTelemetry => Context.RobotId=="spot" && Ready && !ending &&
            (Held && verifiedUserHold && (State==ActivityState.Idle || State==ActivityState.Paused) ||
             spotStationary && (State==ActivityState.Idle || State==ActivityState.Executing && segmentToken!=null));
        protected string LastExercise { get; private set; }
        protected bool Waiting => segmentToken!=null && State!=ActivityState.Paused;
        protected string Announcement => stepAnnouncement ?? "";
        public IReadOnlyList<SimulationCommand> Commands { get; }
        protected HardwareTrainerAdapter(SessionContext context,HardwareConnection configuration,IHardwareTransport transport,Func<double> clock,string evidence,bool confirmSpotRestart=false)
        {
            if(context?.Backend!=Backend.Hardware || configuration?.trainer==null || transport==null || clock==null ||
                !configuration.trainer.Matches(context.RobotId,configuration.profile,out _)) throw new ArgumentException("A matching reviewed trainer configuration is required.");
            Context=context; this.transport=transport; this.clock=clock; this.evidence=evidence; this.confirmSpotRestart=confirmSpotRestart;
            connection=JsonUtility.FromJson<HardwareConnection>(JsonUtility.ToJson(configuration));
            connection.networkPlan=configuration.networkPlan;
            connection.trainerWire=JsonUtility.ToJson(connection.trainer);
            freshness=connection.trainer.Freshness; timeout=connection.trainer.Timeout;
            if(!HardwareProfile.Finite(freshness) || freshness<.1 || freshness>5 || !HardwareProfile.Finite(timeout) || timeout<1 || timeout>120)
                throw new ArgumentException("Review bounded trainer freshness and action deadlines.");
            Clock=clock();
            var actions=PreviewActionProfiles.For(context).Where(a=>a!="pause" && a!="resume" && a!="stop" && a!="demonstrate_exercise" && a!="run_micro_break" && a!="go_to_station" && a!="run_walk_round" && a!="demonstrate_pushups" && a!="set_pace" && !a.StartsWith("pace-"));
            Commands=Array.AsReadOnly(actions.Select(a=>new SimulationCommand(a,a)).ToArray());
        }
        [Serializable] sealed class Trace { public string utc,robot,application,generation,kind,operation,request,result,stage,preset,code,message; public long sequence; public double age_seconds; }
        static string Diagnostic(string value) => !string.IsNullOrEmpty(value) && value.Length<=600 ? value : "";
        void TraceEvent(string kind,HardwareEvent data=null,HardwareRequest command=null)
        {
            if(string.IsNullOrEmpty(evidence)) return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(evidence));
                File.AppendAllText(evidence,JsonUtility.ToJson(new Trace { utc=DateTime.UtcNow.ToString("O"),robot=Context.RobotId,application=Context.ApplicationId,
                    generation=Context.Generation.ToString("N"),kind=kind,operation=command?.op,request=command?.request ?? data?.request,
                    result=data?.result,stage=stage,preset=command?.preset ?? data?.preset,code=data?.code,
                    message=(kind=="host-fault" || Context.RobotId=="spot" && kind!="state" || Context.RobotId=="reachy" && (kind=="result" || kind=="error"))
                        ? Diagnostic(data?.message) : "",
                    sequence=data?.sequence ?? 0,age_seconds=data!=null && HardwareProfile.Finite(data.age_seconds) ? data.age_seconds : 0 })+Environment.NewLine,new UTF8Encoding(false));
            } catch { /* Evidence failure never alters control state. */ }
        }
        public void Start(string username,string password)
        {
            if(started) throw new InvalidOperationException("Trainer sessions cannot restart.");
            started=true; stage="Connect and verify"; stageStarted=Clock;
            nextNetworkRefresh = stageStarted + 3;
            try { transport.Start(Context,connection,username,password); }
            catch { Fail("Bridge startup failed; cleanup is required."); }
        }
        void Send(string op,Guid request,string preset=null)
        {
            var command=new HardwareRequest { op=op,generation=Context.Generation.ToString("N"),request=request==Guid.Empty ? null : request.ToString("N"),preset=preset };
            TraceEvent("request",command:command);
            transport.Send(command);
        }
        void BeginStage(string text,string op,string preset=null)
        {
            stage=text; stageStarted=Clock; stageRequest=Guid.NewGuid();
            // Once a preparation/acquisition request might have been delivered, a
            // process exit alone is never sufficient cleanup evidence.
            actuationPossible=true; Send(op,stageRequest,preset);
        }
        void Fail(string reason)
        {
            if(Failure==null) {
                Failure=reason;
                TraceEvent("host-fault",new HardwareEvent { result="Failed",message=reason });
            }
            Ready=false; State=ActivityState.Fault; Phase=ActionPhase.Failed; Feedback=Failure;
            Stop();
        }
        void FailWithReconnect(string reason)
        {
            if(Context.RobotId=="spot" && Ready && !ending) ReconnectAfterFault=true;
            Fail(reason);
        }
        internal void CancelAutomaticReconnect() => ReconnectAfterFault=false;
        internal void ConfirmRestart()
        {
            if(!CanConfirmRestart) return;
            try { BeginStage("Acquire without takeover","acquire"); }
            catch { Fail("Spot restart request could not be delivered. Verified STOP is required."); }
        }
        internal void ReportVoiceStop(string reason) => Fail(reason);
        public void Poll()
        {
            if(!started || disposed) return;
            try {
                double now=clock();
                if(!HardwareProfile.Finite(now) || now<Clock) { Fail("Monotonic clock failed; verified stop required."); return; }
                Clock=now;
                if(WaitingForTelemetryStand && Clock>=telemetryStandDeadline)
                    FailWithReconnect("Spot did not verify standing after the walking interruption.");
                if(WaitingForSpotTelemetry && Clock-lastState>freshness+StationaryTelemetryGraceSeconds)
                    FailWithReconnect("Spot telemetry did not recover while movement was waiting.");
                for(int i=0;i<128 && transport.TryRead(out var data);i++) Receive(data);
                if(!released && transport.Failure!=null) Fail("Hardware service exited or transport failed; stop/ownership are unresolved.");
                bool waitForReachy = stage == "Connect and verify" && WiredNetwork.WaitForReachy(Context.RobotId, connection.networkPlan);
                double startupTimeout = waitForReachy ? WiredNetwork.ReachyStartupTimeout : stage == "Power preparation" ? 40 :
                    stage == "Prepare reviewed joints" && connection.trainer.UsesReachyReference ? 45 : 30;
                if(!ending && !Ready && !AwaitingRestartConfirmation && Clock-stageStarted>startupTimeout) Fail("Trainer startup timed out at "+stage+".");
                if(!ending && AwaitingRestartConfirmation && Clock-lastState>startupTimeout)
                    Fail("Spot reconnect lost its read-only telemetry. Select Start hardware trainer to try again.");
                if(!ending && waitForReachy)
                    WiredNetwork.RefreshReachyStartup(connection, Context.Generation.ToString("N"), transport, Clock, ref nextNetworkRefresh);
                if(!ending && Ready && !Fresh && !WaitingForTelemetryStand) {
                    if(CanWaitForSpotTelemetry && Clock-lastState<=freshness+StationaryTelemetryGraceSeconds)
                        WaitingForSpotTelemetry=true;
                    else FailWithReconnect("Fresh hardware telemetry expired.");
                }
                if(GestureBusy && (!gestureStarted || gestureEnding) && Clock>gestureReplyDeadline)
                    Fail("Reachy speech gesture feedback timed out. Verified STOP is required.");
                if(!ending && active!=Guid.Empty && State==ActivityState.Executing && Clock-actionStarted>timeout+45)
                    Fail("Trainer command feedback timed out; no automatic retry.");
                // Keep one snapshot in flight and retain the state freshness watchdog.
                double pollInterval=Context.RobotId=="spot" && !ending ? .4 : .2;
                if(!released && !transport.Exited && !pollOutstanding && Clock-lastPoll>=pollInterval &&
                    (ending ? actuationPossible && !passiveStop : stage!="Connect and verify")) {
                    pollOutstanding=true; lastPoll=Clock; Send("poll",Guid.Empty);
                }
            } catch { Fail("Hardware delivery or feedback is invalid; retain STOP and ownership controls."); }
        }
        void Receive(HardwareEvent data)
        {
            if(data==null || data.protocol!=1) { Fail("Invalid hardware protocol."); return; }
            if(data.generation!=Context.Generation.ToString("N")) return;
            TraceEvent(data.kind,data);
            if(data.kind=="telemetry_wait") {
                pollOutstanding=false;
                if(ending || WaitingForTelemetryStand) return;
                if(AwaitingRestartConfirmation) WaitForReadOnlyTelemetry();
                else if(stage=="Standard stand") Feedback="Waiting for fresh Spot stand feedback.";
                else if(CanWaitForSpotTelemetry) WaitingForSpotTelemetry=true;
                else if(!Ready || !Fresh) FailWithReconnect("Fresh Spot telemetry is unavailable.");
                return;
            }
            if(data.kind=="telemetry_hold" && Context.RobotId=="spot") {
                ReceiveTelemetryStand(data);
                return;
            }
            if(data.kind=="network") {
                NetworkStatus=WiredNetwork.Display(data);
                if(Context.RobotId=="reachy" && data.result=="EthernetSelected") {
                    wiredEndpoint=data.network_endpoint;
                    ReachyWiredSource=data.network_source;
                }
                return;
            }
            if(data.kind=="state") {
                if(data.sequence<=sequence) return;
                sequence=data.sequence;
                if(data.code!="dispatch_sample") pollOutstanding=false;
                if(!HardwareProfile.Finite(data.age_seconds) || data.age_seconds<0) { Fail("Invalid hardware state."); return; }
                if(Context.RobotId=="spot" && data.control_owned) {
                    ownershipObserved=true; actuationPossible=true;
                    if(passiveStop) { stopVerified=false; passiveStop=false; Failure="Late ownership contradicted read-only cleanup. Retry verified stop."; }
                }
                if(data.instance!=Context.InstanceId || data.version!=connection.trainer.ExpectedVersion) { Fail("Robot identity/version changed. Review the affected profile."); return; }
                if(data.age_seconds>freshness) {
                    if(AwaitingRestartConfirmation) WaitForReadOnlyTelemetry();
                    else if(!ending) FailWithReconnect("Expired hardware state.");
                    return;
                }
                lastState=Clock-data.age_seconds; Summary=data.summary ?? "Measured hardware state received.";
                Held=data.held;
                spotStationary=data.trainer_stationary;
                if(ending) return;
                if(WaitingForSpotTelemetry) {
                    if(!data.trainer_ready || !CanWaitForSpotTelemetry) { Fail("Spot's verified stationary state was lost during the telemetry delay."); return; }
                    WaitingForSpotTelemetry=false;
                    Feedback=State==ActivityState.Paused ? "Spot telemetry is back. Choose Resume or Skip." : "Spot telemetry is back.";
                }
                if(stage=="Connect and verify") {
                    if(Context.RobotId=="reachy") BeginStage("Prepare reviewed joints","trainer_prepare");
                    else if(confirmSpotRestart) {
                        stage="Confirm trainer restart";
                        UpdateRestartAdmission(data);
                    }
                    else {
                        string preparation = Diagnostic(data.message);
                        if(data.acquire_allowed) {
                            Feedback=string.IsNullOrEmpty(preparation) ? "Spot connected. Requesting control without takeover." : preparation;
                            BeginStage("Acquire without takeover","acquire");
                        } else {
                            Fail(string.IsNullOrEmpty(preparation) ? "Spot connected, but the saved profile did not admit control." : preparation);
                        }
                    }
                }
                else if(AwaitingRestartConfirmation) UpdateRestartAdmission(data);
                else if(stage=="Acquire without takeover" && data.control_owned) {
                    Feedback="Spot control acquired. Preparing standard stand.";
                    if(data.motors_on) BeginStage("Standard stand","move","stand");
                    else if(data.power_on_allowed) BeginStage("Power preparation","power_on");
                    else Fail("Prepared startup cannot power this robot in its current state.");
                }
                else if(Ready && !data.trainer_ready) Fail("Hardware trainer readiness was lost. Stop and start a new session.");
                return;
            }
            if(data.kind=="startup") {
                if(data.result=="Failed" || data.result=="Rejected") Fail("Read-only connection failed at "+data.stage+" ["+data.code+"].");
                return;
            }
            if(data.kind=="error") {
                if(ending) pollOutstanding=false;
                if(!ending && Context.RobotId=="spot" && data.code=="telemetry_io") {
                    FailWithReconnect("Spot stopped responding to telemetry requests.");
                    return;
                }
                if(!ending && Context.RobotId=="spot" && (WaitingForTelemetryStand || data.code=="telemetry_hold_failed")) {
                    FailWithReconnect("Spot could not verify standing after the walking interruption. " + Diagnostic(data.message));
                    return;
                }
                if(!ending && Context.RobotId=="spot" && data.code=="body_deadline") {
                    FailWithReconnect(Diagnostic(data.message));
                    return;
                }
                if(ending && Context.RobotId=="reachy" && !actuationPossible) return;
                if(ending && Context.RobotId=="reachy" && data.request==stopRequest.ToString("N"))
                    StopDetail=Diagnostic(data.message);
                string detail=data.message!=null && data.message.Length<=600 ? " "+data.message : "";
                string status=Context.RobotId=="reachy" && !actuationPossible ? "Reachy connection failed." :
                    "Robot adapter reports failed or uncertain state. Verified STOP is required.";
                Fail(status+detail+" "+NetworkStatus); return;
            }
            if(data.kind=="segment" && !ending && active!=Guid.Empty && data.request==active.ToString("N")) {
                if(!int.TryParse(data.preset,out var serial) || serial<=segmentSerial) return;
                segmentSerial=serial;
                actionStarted=Clock;
                segmentToken=data.preset;
                stepAnnouncement=data.message;
                return;
            }
            if(data.kind=="held" && !ending) { State=ActivityState.Paused; Feedback=data.message; return; }
            if(!Guid.TryParseExact(data.request,"N",out var id)) return;
            if(data.kind=="released" && id==releaseRequest && data.result=="Completed") { released=true; return; }
            if(ending && Context.RobotId=="spot" && id==releaseRequest && data.result=="Rejected" && data.code=="release_deferred") {
                stopVerified=false;
                releaseDeferred=true;
                nextReleaseAttempt=Clock+Math.Min(2,.5*Math.Pow(2,releaseRetries));
                StopDetail=Diagnostic(data.message);
                return;
            }
            if(ending && Context.RobotId=="reachy" && id==releaseRequest && data.result=="Rejected") {
                stopVerified=false;
                releaseRequest=Guid.Empty;
                StopDetail=Diagnostic(data.message);
                return;
            }
            // A poll sent alongside priority STOP may itself be interrupted
            // before the worker handles STOP. Its acknowledgement is the new
            // boundary after which cleanup polling must be allowed to continue.
            if(id==stopRequest && (data.result=="Accepted" || data.result=="Running" || data.result=="Failed"))
                pollOutstanding=false;
            if(ending && Context.RobotId=="spot" && id==stopRequest && data.result=="Failed") {
                stopVerified=false;
                StopDetail=Diagnostic(data.message);
            }
            if(id==stopRequest && Context.RobotId=="reachy" && (data.result=="Rejected" || data.result=="Running")) {
                pollOutstanding=false;
                StopDetail=Diagnostic(data.message);
            }
            if(id==stopRequest && (data.result=="StopVerified" || data.result=="ReadOnlyClosed" || data.result=="ControlNotAcquired")) {
                if(data.result!="StopVerified" && ownershipObserved) { stopVerified=false; return; }
                passiveStop=data.result!="StopVerified";
                stopVerified=true; StopDetail=""; if(Failure==null) State=ActivityState.Stopped; return;
            }
            if(ending) return;
            if(id==speechGestureRequest) {
                if(data.result=="GestureStarted") gestureStarted=true;
                else if(data.result=="GestureEnded" || data.result=="GestureUnavailable") speechGestureRequest=Guid.Empty;
                else Fail("Unexpected Reachy speech gesture feedback. Verified STOP is required.");
                return;
            }
            if(terminal.ContainsKey(data.request)) return;
            if(Context.RobotId=="spot" && id==active && data.result=="Unavailable" &&
                (data.code=="body_center" || data.code=="body_unsettled" || data.code=="body_clearance" || data.code=="body_grid_unavailable" ||
                 data.code=="walk_center" || data.code=="action_unqualified" || data.code=="action_layout" || data.code=="action_readback")) {
                terminal[data.request]=data.result;
                Feedback=Diagnostic(data.message);
                ActionUnavailableCode=data.code;
                Phase=ActionPhase.Failed; State=ActivityState.Idle; active=Guid.Empty; segmentToken=null;
                return;
            }
            bool complete=data.result=="Completed" || data.result=="Prepared" || data.result=="Held";
            if(complete) terminal[data.request]=data.result;
            if(data.result=="Rejected" || data.result=="Failed") {
                string detail=data.message!=null && data.message.Length<=600 ? " "+data.message : "";
                Fail("Robot operation refused/failed at "+stage+"."+detail+" No automatic retry."); return;
            }
            if(id==stageRequest && complete) {
                if(stage=="Power preparation") BeginStage("Standard stand","move","stand");
                else if(stage=="Standard stand") {
                    lastPoll=Clock; // Prepare already obtains a fresh snapshot.
                    BeginStage("Capture CENTER and set stations","trainer_prepare");
                }
                else if(data.result=="Prepared") { stage="Trainer ready"; Ready=true; Feedback="Prepared trainer ready. Physical acceptance remains per action."; }
                return;
            }
            if(id==pauseRequest && data.result=="Held") {
                Held=true; verifiedUserHold=true;
                if(skipPending) { skipPending=false; State=ActivityState.Idle; } else State=ActivityState.Paused;
                if(Context.RobotId=="spot") Feedback=Diagnostic(data.message);
                return;
            }
            if(id==active && State!=ActivityState.Paused) {
                if(Context.RobotId=="spot" && !string.IsNullOrEmpty(data.message)) Feedback=Diagnostic(data.message);
                if(data.result=="Completed") { Phase=ActionPhase.Completed; State=ActivityState.Idle; LastExercise=data.last_exercise ?? LastExercise; active=Guid.Empty; }
                else if(data.result=="Running") Phase=ActionPhase.Running;
            }
            if(!string.IsNullOrEmpty(data.last_exercise)) LastExercise=data.last_exercise;
        }
        void UpdateRestartAdmission(HardwareEvent data)
        {
            restartAdmission=data.acquire_allowed;
            Feedback=restartAdmission ? "Spot reconnected in read-only mode. Confirm restart when the area is clear." :
                "Spot reconnected in read-only mode. " + Diagnostic(data.message);
        }
        void WaitForReadOnlyTelemetry()
        {
            restartAdmission=false;
            Feedback="Spot reconnected in read-only mode. Waiting for fresh telemetry before restart.";
        }
        void ReceiveTelemetryStand(HardwareEvent data)
        {
            pollOutstanding=false;
            if(ending) return;
            if(active==Guid.Empty || data.request!=active.ToString("N") || !Ready) {
                FailWithReconnect("Spot's interrupted-walk stand could not be confirmed within the telemetry deadline.");
                return;
            }
            if(data.result=="Running" && !WaitingForTelemetryStand && Fresh &&
                (State==ActivityState.Executing || State==ActivityState.Paused)) {
                State=ActivityState.Paused;
                Held=false; verifiedUserHold=false; segmentToken=null;
                WaitingForTelemetryStand=true;
                telemetryStandDeadline=Clock+TelemetryStandTimeout;
                telemetryStandReported=false;
                Feedback="Walking interrupted. Waiting for Spot to verify standing.";
            } else if(data.result=="Standing" && WaitingForTelemetryStand) {
                if(!telemetryStandReported) {
                    telemetryStandReported=true;
                    telemetryStandDeadline+=TelemetryStandReadback;
                }
                Feedback="Spot reports standing. Waiting for fresh measured verification.";
            } else if(data.result=="Held" && WaitingForTelemetryStand && Held && Fresh) {
                WaitingForTelemetryStand=false;
                verifiedUserHold=true;
                Feedback="Walking paused. Spot is standing. Choose Resume or Skip.";
            } else {
                FailWithReconnect("Unexpected interrupted-walk stand feedback.");
            }
        }
        public bool Execute(SessionContext context,string command)
        {
            if(!Accepting || !Context.Matches(context) || State!=ActivityState.Idle || active!=Guid.Empty || GestureBusy || !Commands.Any(c=>c.Id==command)) return false;
            active=Guid.NewGuid(); Phase=ActionPhase.Accepted; State=ActivityState.Executing; actionStarted=Clock;
            verifiedUserHold=false;
            ActionUnavailableCode=null;
            Feedback="Waiting for the trainer action.";
            try { actuationPossible=true; Send("trainer_action",active,command); return true; }
            catch { Fail("Action delivery is uncertain; it will never be replayed."); return false; }
        }
        public bool Pause()
        {
            if(!Accepting || State!=ActivityState.Executing) return false;
            State=ActivityState.Paused; pauseRequest=Guid.NewGuid(); Held=false; verifiedUserHold=false; segmentToken=null;
            try { Send("trainer_pause",pauseRequest); return true; } catch { Fail("Pause delivery is uncertain."); return false; }
        }
        public bool Resume()
        {
            if(!Accepting || State!=ActivityState.Paused || !Held || active==Guid.Empty) return false;
            try { Send("trainer_resume",Guid.NewGuid()); State=ActivityState.Executing; Held=false; verifiedUserHold=false; actionStarted=Clock; return true; }
            catch { Fail("Resume delivery is uncertain."); return false; }
        }
        public bool Skip()
        {
            if(!Accepting) return false;
            if(GestureBusy) { EndGesture(); return Accepting; }
            if(skipPending) return true;
            if(State==ActivityState.Idle && active==Guid.Empty) return true;
            active=Guid.Empty; segmentToken=null; pauseRequest=Guid.NewGuid(); skipPending=true; Held=false; verifiedUserHold=false;
            Phase=ActionPhase.Interrupted; State=ActivityState.Paused;
            try { Send("trainer_skip",pauseRequest); return true; } catch { Fail("Skip hold delivery is uncertain."); return false; }
        }
        void SendGesture(string operation)
        {
            var command=new HardwareRequest { op=operation,generation=Context.Generation.ToString("N"),request=speechGestureRequest.ToString("N"),
                deadline=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000.0+2 };
            TraceEvent("request",command:command);
            transport.Send(command);
        }
        protected bool BeginGesture()
        {
            if(!Accepting || !connection.trainer.AllowsSpeechGestures || GestureBusy || State!=ActivityState.Idle || active!=Guid.Empty) return false;
            speechGestureRequest=Guid.NewGuid(); gestureStarted=false; gestureEnding=false;
            nextGestureRenew=Clock+.5; gestureReplyDeadline=Clock+5;
            try { SendGesture("speech_gesture_start"); return true; }
            catch { Fail("Speech gesture delivery is uncertain. Verified STOP is required."); return false; }
        }
        protected void RenewGesture()
        {
            if(!Accepting || !GestureBusy || !gestureStarted || gestureEnding || Clock<nextGestureRenew) return;
            nextGestureRenew=Clock+.5;
            try { SendGesture("speech_gesture_renew"); }
            catch { Fail("Speech gesture renewal failed. Verified STOP is required."); }
        }
        protected void EndGesture()
        {
            if(!GestureBusy || gestureEnding) return;
            gestureEnding=true; gestureReplyDeadline=Clock+12;
            try { SendGesture("speech_gesture_end"); }
            catch { Fail("Speech gesture stop delivery is uncertain. Verified STOP is required."); }
        }
        protected bool ReleaseStep()
        {
            if(!Accepting || !Waiting || active==Guid.Empty) return false;
            string token=segmentToken; segmentToken=null;
            try { Send("trainer_release_step",Guid.NewGuid(),token); return true; }
            catch { Fail("Segment release delivery is uncertain."); return false; }
        }
        protected bool Pace(string value)
        {
            if(!Accepting || (value!="slow" && value!="normal")) return false;
            try { Send("trainer_pace",Guid.NewGuid(),value); return true; }
            catch { Fail("Pace request delivery failed."); return false; }
        }
        public bool Stop()
        {
            if(!started) { ending=true; stopVerified=true; return true; }
            if(!ending) {
                ending=true; Ready=false; WaitingForSpotTelemetry=false; WaitingForTelemetryStand=false;
                segmentToken=null; active=Guid.Empty; Phase=ActionPhase.Interrupted;
                stage="Stopping and cleanup";
                if(Failure==null) Feedback="Waiting for verified robot stop and ownership release.";
                stopRequest=Guid.NewGuid();
                // Priority STOP can interrupt a poll without a state reply.
                // Begin fresh cleanup polling; verification still requires the robot's ACK.
                pollOutstanding=false; lastPoll=double.NegativeInfinity;
                try { Send("stop",stopRequest); } catch { }
            }
            return stopVerified || !actuationPossible && transport.Exited;
        }
        public void RetryStop()
        {
            Stop();
            if(stopVerified || transport.Exited) return;
            pollOutstanding=false; lastPoll=double.NegativeInfinity;
            try { Send("stop",stopRequest); } catch { }
        }
        public void RetryCleanup()
        {
            RetryStop();
            if(stopVerified && !released) {
                releaseRequest=Guid.Empty;
                releaseDeferred=false;
                releaseRetries=0;
            }
        }
        public bool Cleanup()
        {
            if(disposed) return true;
            if(!Stop()) return false;
            if(!released && !transport.Exited && (releaseRequest==Guid.Empty || releaseDeferred && releaseRetries<3 && Clock>=nextReleaseAttempt)) {
                if(releaseRequest==Guid.Empty) releaseRequest=Guid.NewGuid();
                else releaseRetries++;
                releaseDeferred=false;
                try { Send("release",releaseRequest); } catch { return false; }
            }
            if(!transport.Exited || !released && actuationPossible) return false;
            transport.Dispose(); disposed=true; return true;
        }
        public void Dispose() { Stop(); Cleanup(); }
    }
    sealed class ReachyTrainerAdapter : HardwareTrainerAdapter, IExerciseSession, ISpeechGestureMotion
    {
        public string LastCompletedExerciseId => LastExercise;
        bool ISpeechGestureMotion.SpeechGestureBusy => GestureBusy;
        bool ISpeechGestureMotion.BeginSpeechGesture() => BeginGesture();
        void ISpeechGestureMotion.RenewSpeechGesture() => RenewGesture();
        void ISpeechGestureMotion.EndSpeechGesture() => EndGesture();
        public ReachyTrainerAdapter(SessionContext c,HardwareConnection p,IHardwareTransport t,Func<double> clock,string evidence):base(c,p,t,clock,evidence) { }
    }
    sealed class SpotTrainerAdapter : HardwareTrainerAdapter, IWalkingSession, IPaceControl, ISequencedSimulation
    {
        public SpotTrainerAdapter(SessionContext c,HardwareConnection p,IHardwareTransport t,Func<double> clock,string evidence,bool confirmRestart=false):base(c,p,t,clock,evidence,confirmRestart) { }
        public bool SetPace(string level) => Pace(level);
        public string StepAnnouncement => Announcement;
        public bool WaitingForAnnouncement => Waiting;
        public void EnableStepAnnouncements() { }
        public bool ReleaseAnnouncedStep() => ReleaseStep();
    }
}
