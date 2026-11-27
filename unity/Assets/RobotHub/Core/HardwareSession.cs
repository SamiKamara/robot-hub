using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace RobotHub.Hardware
{
    // Owns the transport before startup. Poll must continue while the coordinator is Closing:
    // cancellation rejects new work, but stop/release feedback still has to reach the owner.
    public sealed class HardwareSession : IManagedSession, IHardwareBridge
    {
        readonly HardwareConnection connection;
        readonly IHardwareTransport transport;
        readonly Func<double> clock;
        readonly string generation;
        readonly string artifactHash;
        double lastClock, lastPoll = double.NegativeInfinity, lastSample = double.NegativeInfinity, acquireStarted, startedAt;
        long sequence = -1;
        Guid stopRequest, releaseRequest, acquireRequest, powerRequest;
        double powerStarted;
        bool powerOnAllowed, powering, acquireAllowed, pitchAllowed, faultTestAllowed, faultTestRequested;
        bool started, stopping, controlAttempted, acquiring, readonlyStopped, releaseRequested, released, disposed, fault;
        bool capability, controlReady, identityMatches, controlOwned, wasReady;
        bool pollOutstanding, receivedState;
        bool acquisitionAttempted, ownershipObserved, motionAttempted;
        bool pitchTrialAttempted;
        string selectedPreset, statusFeedback = "Read-only hardware connection has not started.";
        public const double SpotStartupTimeout = 25;
        public const double OtherStartupTimeout = 15;
        double nextNetworkRefresh;
        public const double SpotPowerTimeout = 35;
        public SessionContext Context { get; }
        public HardwareGate Gate { get; }
        // A cleanup acknowledgement must not erase the failure that prompted cleanup.
        public string FailureDetail { get; private set; } = "";
        public string StartupStage { get; private set; } = "process";
        public string StartupErrorCode { get; private set; } = "";
        public string Feedback {
            get => string.IsNullOrEmpty(FailureDetail) ? statusFeedback : FailureDetail + " | " + statusFeedback;
            private set => statusFeedback = value;
        }
        public string Summary { get; private set; } = "";
        public string EvidencePath { get; private set; }
        public string EvidenceStatus { get; private set; } = "";
        public string NetworkStatus { get; private set; } = "";
        bool manualReady;
        bool manualSitRequested;
        bool IsManualControl => Context.RobotId=="spot" && Context.ApplicationId=="manual-control";
        long manualSequence;
        Guid manualRequest;
        Guid cameraRequest;
        double releaseSent;
        bool manualReleaseRetryPending;
        int manualReleaseRetries;
        public long ManualAccepted { get; private set; }
        double manualSent;
        bool danceAcknowledged;
        Guid danceRequest;
        double danceSent;
        public bool DanceActive => danceRequest!=Guid.Empty && !stopping;
        public string DanceFeedback { get; private set; }
        public string DanceAvailability { get; private set; }="Checking Spot choreography availability.";
        public string ManualPreparationReason { get; private set; }="";
        public bool CanManualDrive => IsManualControl && CanMove && manualReady && !DanceActive;
        public bool CanPlayDance => CanManualDrive && manualRequest==Guid.Empty;
        public bool PlayDance(bool fun=false) {
            if(!CanPlayDance) return false;
            danceRequest=Guid.NewGuid();danceSent=clock();danceAcknowledged=false;
            var request=Request(fun ? "dance_fun_v3" : "dance",danceRequest);
            request.deadline=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000.0+1.5;
            DanceFeedback=fun ? "Starting Spot Fun Dance V3." : "Starting dance.";
            try { transport.Send(request); return true; }
            catch { Fail("Dance request delivery is uncertain; verified stop is required.");return false; }
        }
        public string CameraImage { get; private set; }
        public double CameraTime { get; private set; }=-100;
        public string CameraSource { get; private set; }
        public bool ManualDrive(float forward,float left,float turn,string mode="drive") {
            if(!CanManualDrive || manualRequest!=Guid.Empty) return false;
            if(!HardwareProfile.Finite(forward) || !HardwareProfile.Finite(left) || !HardwareProfile.Finite(turn) ||
                Math.Abs(forward)>.5 || Math.Abs(left)>.35 || Math.Abs(turn)>.75 || (mode!="drive" && mode!="sit")) return false;
            manualRequest=Guid.NewGuid();manualSent=clock();
            manualSitRequested=mode=="sit";
            var value=Request("manual",manualRequest);value.mode=mode;value.forward=forward;value.left=left;value.turn=turn;
            value.sequence=++manualSequence;value.deadline=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000.0+.3;
            try { transport.Send(value); return true; } catch { Fail("Manual command delivery failed; verified stop is required.");return false; }
        }
        public bool ManualSit() { bool sent=ManualDrive(0,0,0,"sit");if(sent)manualReady=false;return sent; }
        public void ManualCamera(string source) {
            if(!IsManualControl || stopping || !receivedState || cameraRequest!=Guid.Empty) return;
            // Optional video must not accumulate behind a slow state RPC.
            cameraRequest=Guid.NewGuid();
            try { transport.Send(Request("camera",cameraRequest,source)); } catch { Fail("Camera transport failed."); }
        }
        void PauseManualInput(string message) {
            manualReady=false;
            capability=controlReady=acquireAllowed=powerOnAllowed=false;
            Feedback=message;
        }
        [Serializable] sealed class TraceRecord
        {
            public string utc, kind, robot, application, generation, operation, request, preset, result, version, artifact_sha256, code;
            public long sequence;
            public double age_seconds, pitch, velocity, sample_stamp;
            public bool control_owned, control_ready, motors_on, motors_off, pitch_allowed, fault_test_allowed, valid_measurement;
            public HardwareMotionProfile profile;
        }
        void Trace(string kind, HardwareEvent data=null, HardwareRequest request=null)
        {
            if(string.IsNullOrEmpty(EvidencePath)) return;
            try
            {
                var row=new TraceRecord { utc=DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture),kind=kind,
                    robot=Context.RobotId,application=Context.ApplicationId,generation=generation,artifact_sha256=artifactHash,
                    operation=request?.op,request=request?.request ?? data?.request,preset=request?.preset,
                    result=data?.result,version=data?.version,sequence=data?.sequence ?? 0,
                    code=IsManualControl && System.Text.RegularExpressions.Regex.IsMatch(data?.code ?? "", "^(STATUS_[A-Z_]{1,48}|FEEDBACK_AGE_INVALID)$") ? data.code : null,
                    age_seconds=HardwareProfile.Finite(data?.age_seconds ?? 0) ? data?.age_seconds ?? 0 : 0,
                    pitch=HardwareProfile.Finite(data?.position ?? 0) ? data?.position ?? 0 : 0,
                    velocity=HardwareProfile.Finite(data?.velocity ?? 0) ? data?.velocity ?? 0 : 0,
                    sample_stamp=HardwareProfile.Finite(data?.sample_stamp ?? 0) ? data?.sample_stamp ?? 0 : 0,
                    valid_measurement=data!=null && HardwareProfile.Finite(data.position) && HardwareProfile.Finite(data.age_seconds) &&
                        HardwareProfile.Finite(data.velocity) && HardwareProfile.Finite(data.sample_stamp),control_owned=data?.control_owned ?? false,
                    control_ready=data?.control_ready ?? false,motors_on=data?.motors_on ?? false,motors_off=data?.motors_off ?? false,
                    pitch_allowed=data?.pitch_allowed ?? false,fault_test_allowed=data?.fault_test_allowed ?? false,
                    profile=kind=="start" ? connection.profile : null };
                // Whitelist only. Credentials, raw SDK messages and event summaries never enter evidence.
                Directory.CreateDirectory(Path.GetDirectoryName(EvidencePath));
                File.AppendAllText(EvidencePath,JsonUtility.ToJson(row)+Environment.NewLine,new UTF8Encoding(false));
                EvidenceStatus="H1 trace: "+EvidencePath;
            }
            catch { EvidenceStatus="H1 trace could not be written; record this trial manually."; }
        }
        public bool Stopped => readonlyStopped || Gate?.State == GateState.Stopped || Gate?.State == GateState.Released ||
            (started && !controlAttempted && SafeExited());
        public bool CanMove => started && !stopping && !fault && !powering && !faultTestRequested && Gate?.State == GateState.Ready &&
            (Context.RobotId != "spot" || (controlAttempted && controlOwned && !acquiring)) &&
            capability && controlReady && identityMatches && Fresh();
        public bool CanAcquire => started && !stopping && !fault && !controlAttempted && !acquiring &&
            Context.RobotId == "spot" && Gate != null && connection.profile.estop_verified &&
            capability && acquireAllowed && identityMatches && !controlReady && Fresh();
        public bool StandOnly => Context.RobotId=="spot" && connection.profile.stand_only;
        public bool CanExecutePreset => CanMove && !StandOnly && (Context.RobotId!="spot" || (pitchAllowed && !pitchTrialAttempted));
        public string PresetDescription => connection.profile.preset+" · target "+
            (connection.profile.target*180/Math.PI).ToString("F2",CultureInfo.InvariantCulture)+"° · rate "+
            (connection.profile.rate*180/Math.PI).ToString("F2",CultureInfo.InvariantCulture)+"°/s";
        public bool CanTestLeaseLoss => started && !stopping && !fault && !powering && !faultTestRequested &&
            Context.RobotId=="spot" && controlOwned && !acquiring && !motionAttempted &&
            faultTestAllowed && identityMatches && Fresh();
        public string AcquireBlockReason => CanAcquire ? "Ready: Acquire control → Start motors → Operator test: stand." :
            !receivedState ? "Waiting for live robot state." :
            Gate==null ? "No prepared test profile. Disconnect, prepare/save the profile and reconnect." :
            stopping || fault ? "Session is stopping or faulted; complete verified cleanup before reconnecting." :
            controlAttempted ? "Control has already been requested; follow the current control/power state." :
            !Fresh() ? "Robot state is too old; waiting for fresh telemetry." :
            "Robot preflight has not admitted control. Check identity, pose, faults and independent shutdown in the telemetry above.";
        public bool CanPowerOn => started && !stopping && !fault && !powering && !faultTestRequested && powerRequest == Guid.Empty &&
            Context.RobotId == "spot" && Gate?.State == GateState.AwaitingReadiness &&
            connection.profile.power_on_reviewed && controlOwned && !acquiring && powerOnAllowed && identityMatches && Fresh();

        public HardwareSession(SessionContext context, HardwareConnection connection,
            IHardwareTransport transport, Func<double> clock, string evidencePath=null, string artifactHash="")
        {
            if (context == null || context.Backend != Backend.Hardware || connection == null ||
                connection.profile == null || context.InstanceId != connection.instance || transport == null || clock == null)
                throw new ArgumentException("Hardware session requires a matching explicit connection and transport.");
            Context = context;
            // The caller can keep editing its settings object; the active reviewed profile stays fixed.
            this.connection = JsonUtility.FromJson<HardwareConnection>(JsonUtility.ToJson(connection));
            this.connection.networkPlan=connection.networkPlan;
            this.transport = transport; this.clock = clock; EvidencePath=evidencePath; this.artifactHash=artifactHash;
            generation = context.Generation.ToString("N"); lastClock = clock();
            if (!HardwareProfile.Finite(lastClock)) throw new ArgumentException("Invalid hardware clock.");
            if (this.connection.profile.IsReviewed(out _))
                Gate = new HardwareGate(context, this.connection.profile.ToGateProfile(context), this, clock);
        }
        public void Start(string username = "", string password = "")
        {
            if (started || disposed) throw new InvalidOperationException("Hardware session cannot restart.");
            started = true; startedAt = lastClock; pollOutstanding = true;
            nextNetworkRefresh = startedAt + 3;
            Trace("start");
            Feedback = "Connecting read-only. No control has been requested.";
            try { transport.Start(Context, connection, username, password); }
            catch { Fail("Hardware bridge startup failed. Cleanup is required."); throw; }
        }
        bool SafeExited()
        {
            try { return transport.Exited; } catch { return false; }
        }
        bool Fresh() => HardwareProfile.Finite(lastClock) && lastClock - lastSample <= connection.profile.freshness;
        HardwareRequest Request(string operation, Guid request = default(Guid), string preset = null)
        {
            var value=new HardwareRequest { op=operation,generation=generation,
                request=request==Guid.Empty ? null : request.ToString("N"),preset=preset };
            Trace("request",request:value); return value;
        }
        bool Time(out double time)
        {
            time = clock();
            if (!HardwareProfile.Finite(time) || time < lastClock) { Fail("Hardware monotonic clock failed; stop remains required."); return false; }
            lastClock = time; return true;
        }
        void Fail(string message)
        {
            fault = true;
            if (string.IsNullOrEmpty(FailureDetail)) FailureDetail = message;
            Feedback = "Stop and cleanup are required.";
            if (started && !disposed) RequestStop();
        }
        static bool StartupStageKnown(string stage)
        {
            switch (stage)
            {
                case "validation": case "runtime": case "authentication": case "directory":
                case "time_sync": case "identity": case "state": case "estop_config":
                case "estop_status": case "measurement_validation": return true;
                default: return false;
            }
        }
        static bool StartupCodeKnown(string code)
        {
            switch (code)
            {
                case "sdk_failure": case "rpc_timeout": case "startup_timeout":
                case "invalid_configuration": case "invalid_measurement": case "interrupted": return true;
                default: return false;
            }
        }
        void StartupFailed(string stage, string code)
        {
            // Only fixed protocol labels enter UI/evidence. Arbitrary SDK messages never do.
            if (stage != "process" && !StartupStageKnown(stage)) stage = "validation";
            if (!StartupCodeKnown(code)) code = "sdk_failure";
            if (string.IsNullOrEmpty(FailureDetail)) { StartupStage = stage; StartupErrorCode = code; }
            Fail("Spot startup failed at " + stage + " [" + code + "].");
        }
        public void Poll()
        {
            if (!started || disposed || !Time(out var time)) return;
            try
            {
                // Bound a frame's work even if a malfunctioning bridge floods stdout.
                for (int i = 0; i < 128 && transport.TryRead(out var data); i++)
                    if (data == null) Fail("Hardware bridge returned invalid protocol data."); else Receive(data, time);
                if(!stopping && manualRequest!=Guid.Empty && time-manualSent>1) {
                    manualRequest=Guid.Empty;
                    if(manualSitRequested) Fail("Sit acknowledgement timed out.");
                    else PauseManualInput("Velocity acknowledgement delayed. Waiting for fresh Spot feedback.");
                }
                if(DanceActive && !danceAcknowledged && time-danceSent>5)
                    Fail("Dance request acknowledgement timed out; verified stop is required.");
                var prior = Gate?.State;
                Gate?.Tick(watchReadiness: !IsManualControl);
                if (Gate?.State == GateState.StopUnverified && prior != GateState.StopUnverified)
                { stopping = true; fault = true; Feedback = Gate.Feedback; }
                if (acquiring && time - acquireStarted >= connection.profile.timeout)
                    Fail("Control acquisition timed out; stop is unverified.");
                if (powering && time - powerStarted >= SpotPowerTimeout)
                    Fail("Motor startup timed out; stop and ownership remain unresolved.");
                // Connection liveness is an application deadline, independent of physical motion bounds.
                bool waitForReachy = WiredNetwork.WaitForReachy(Context.RobotId, connection.networkPlan);
                if (!stopping && !receivedState && time - startedAt >=
                    (waitForReachy ? WiredNetwork.ReachyStartupTimeout : Context.RobotId == "spot" ? SpotStartupTimeout : OtherStartupTimeout))
                {
                    if (Context.RobotId == "spot") StartupFailed(StartupStage, "startup_timeout");
                    else Fail("Hardware read-only connection timed out; cleanup is required.");
                }
                if (!stopping && !receivedState && waitForReachy)
                    WiredNetwork.RefreshReachyStartup(connection, generation, transport, time, ref nextNetworkRefresh);
                if (!stopping && receivedState && !Fresh()) {
                    if(IsManualControl) PauseManualInput("Waiting for fresh Spot telemetry. Drive input is paused.");
                    else if(time - lastSample > (Gate == null ? 15 : connection.profile.freshness))
                        Fail("Hardware telemetry expired; stop and cleanup are required.");
                }
                string failure = transport.Failure;
                if (failure != null && !released) Fail("Hardware bridge is unavailable; retained session requires cleanup.");
                if(IsManualControl && manualReleaseRetryPending && Stopped && !released && !SafeExited() &&
                    manualReleaseRetries<3 && time-releaseSent>=2) {
                    manualReleaseRetries++;
                    RetryRelease();
                }
                double pollInterval=Context.ApplicationId=="manual-control" ? .4 : .2;
                if (!SafeExited() && !released && !pollOutstanding && time - lastPoll >= pollInterval)
                { lastPoll = time; pollOutstanding = true; transport.Send(Request("poll")); }
            }
            catch { Fail("Hardware transport failed; stop and ownership are unresolved."); }
        }
        void Receive(HardwareEvent data, double time)
        {
            if (data.protocol != 1) { Fail("Hardware protocol version mismatch."); return; }
            if (data.generation != generation) return;
            Trace(data.kind,data);
            if(IsManualControl && data.kind=="manual_paused") {
                pollOutstanding=false;
                if(!stopping) PauseManualInput(data.message);
                return;
            }
            if(IsManualControl && data.kind=="camera") {
                if(data.request!=cameraRequest.ToString("N")) return;
                cameraRequest=Guid.Empty;
                if(!string.IsNullOrEmpty(data.image) && data.image.Length<=200000) {
                    CameraImage=data.image;CameraSource=data.camera;
                    CameraTime=HardwareProfile.Finite(data.age_seconds) && data.age_seconds>=0 ? time-data.age_seconds : -100;
                }
                return;
            }
            if(data.kind=="network") { NetworkStatus=WiredNetwork.Display(data); return; }
            if (data.kind == "startup")
            {
                // Generation correlates connection progress before the first state; it grants no control.
                if (Context.RobotId != "spot" || receivedState || controlAttempted || stopping) return;
                if (!StartupStageKnown(data.stage)) { StartupFailed("validation", "invalid_configuration"); return; }
                if (data.result == "Running" && data.code == "starting")
                {
                    StartupStage = data.stage;
                    Feedback = "Connecting read-only: " + StartupStage + ". No control has been requested.";
                }
                else if (data.result == "Failed" || data.result == "Rejected") StartupFailed(data.stage, data.code);
                else StartupFailed(data.stage, "invalid_configuration");
                return;
            }
            if (data.kind == "state")
            {
                if (data.sequence <= sequence) return;
                sequence = data.sequence; pollOutstanding = false;
                if (Context.RobotId == "spot" && (data.control_owned || data.control_ready))
                {
                    ownershipObserved = true;
                    if (!controlAttempted)
                    {
                        // Contradictory late ownership also invalidates read-only cleanup while Closing.
                        // Even invalid telemetry cannot make reported physical ownership safe to discard.
                        controlAttempted = true; readonlyStopped = false; released = false;
                        Fail("Unexpected Spot control ownership without explicit acquisition; stop is required."); return;
                    }
                }
                if (!HardwareProfile.Finite(data.age_seconds) || data.age_seconds < 0 || !HardwareProfile.Finite(data.position))
                { Fail("Hardware telemetry age or position is invalid."); return; }
                lastSample = time - data.age_seconds;
                receivedState = true;
                manualReady=data.manual_ready;
                ManualPreparationReason=data.manual_prepare_reason ?? "";
                if(!string.IsNullOrEmpty(data.manual_dance_status)) DanceAvailability=data.manual_dance_status;
                capability = data.capability; controlReady = data.control_ready;
                powerOnAllowed = data.power_on_allowed;
                acquireAllowed = data.acquire_allowed;
                pitchAllowed = data.pitch_allowed; faultTestAllowed = data.fault_test_allowed;
                identityMatches = data.instance == Context.InstanceId &&
                    (Gate == null || data.version == connection.profile.expected_version);
                Summary = (data.summary ?? "Hardware telemetry received.") + " | Version: " + (data.version ?? "unknown") +
                    " | Sample age: " + data.age_seconds.ToString("0.000", CultureInfo.InvariantCulture) + " s";
                if (!identityMatches) { Fail("Hardware identity differs from the reviewed profile."); return; }
                if(IsManualControl && !stopping && !Fresh()) {
                    PauseManualInput("Waiting for fresh Spot telemetry. Drive input is paused.");
                    return;
                }
                if (!stopping && Context.RobotId == "spot" && controlAttempted)
                {
                    if (controlReady && !data.control_owned)
                    { Fail("Spot motion readiness lacks verified control ownership; stop is required."); return; }
                    if (data.control_owned)
                    {
                        if (!Fresh()) { Fail("Spot ownership telemetry is stale; stop is required."); return; }
                        controlOwned = true; acquiring = false;
                    }
                    else if (controlOwned)
                    { controlOwned = false; Fail("Spot control ownership was lost; stop is required."); return; }
                }
                if (!stopping && !powering && Gate != null && capability && controlReady)
                {
                    Gate.Readiness(Context, data.sequence, lastSample, data.instance, data.version,
                        capability, controlReady, data.position);
                    if (Gate.State == GateState.StopUnverified) { stopping = true; fault = true; Feedback = Gate.Feedback; }
                    if (Gate.State == GateState.Ready) { wasReady = true; acquiring = false; Feedback = Gate.Feedback; }
                }
                else if (!stopping && (wasReady || Gate?.State == GateState.Executing))
                    Fail("Hardware control readiness was lost; stop is unverified.");
                else if (!stopping) Feedback = acquiring ? "Acquiring control explicitly. Waiting for fresh ownership telemetry." :
                    powering ? "Starting motors. Waiting for SDK success and fresh motor-on state; stand is a separate action." :
                    controlOwned ? "Control acquired. Use Start motors after reviewing the supported starting pose and independent shutdown." :
                    Gate == null ? "Read-only telemetry. Reviewed physical profile is required for motion." :
                    capability ? "Read-only telemetry. Explicit control acquisition is required." : "Read-only telemetry. Reviewed motion capability is unavailable.";
                return;
            }
            if (data.kind == "error") {
                if(IsManualControl && releaseRequested && data.request==releaseRequest.ToString("N"))
                    manualReleaseRetryPending=true;
                string detail = (Context.RobotId == "reachy" || Context.ApplicationId=="manual-control") &&
                    data.message != null && data.message.Length <= 600 ? " " + data.message : "";
                Fail("Hardware bridge reported a failure; retained session requires cleanup." + detail + " " + NetworkStatus); return;
            }
            if (data.kind != "result" && data.kind != "released")
            { Fail("Hardware bridge returned an unknown event."); return; }
            // Older bridges reject connect before assigning a command GUID. Do not lose that failure.
            if (data.kind == "result" && string.IsNullOrEmpty(data.request) && !receivedState && !controlAttempted &&
                (data.result == "Rejected" || data.result == "Failed"))
            {
                if (Context.RobotId == "spot") StartupFailed("validation", "invalid_configuration");
                else Fail("Hardware read-only startup was rejected; cleanup is required.");
                return;
            }
            if (!Guid.TryParseExact(data.request, "N", out var request) || request == Guid.Empty) return;
            if(request==danceRequest) {
                if(stopping) return;
                DanceFeedback=data.message;
                if(data.result=="Accepted" || data.result=="Running") danceAcknowledged=true;
                else {
                    danceRequest=Guid.Empty;
                    if(data.result=="Completed") manualReady=false;
                    else if(data.result!="Rejected") Fail("Dance completion is unverified; verified stop is required.");
                }
                return;
            }
            if(request==manualRequest && manualRequest!=Guid.Empty) {
                manualRequest=Guid.Empty;
                if(!stopping && data.result=="Completed") ManualAccepted++;
                if(!stopping && data.result=="Deferred" && !manualSitRequested)
                    PauseManualInput(data.message);
                else if(!stopping && data.result!="Completed")
                    Fail("Manual request was refused; stop and cleanup are required.");
                return;
            }
            if (stopping && request == stopRequest) pollOutstanding = false;
            if (data.kind == "released")
            {
                if (releaseRequested && request == releaseRequest && Stopped)
                { released = true; Feedback = "Control released. Waiting for bridge exit."; }
                return;
            }
            if (stopping && request == stopRequest && data.result == "ReadOnlyClosed")
            {
                if (!controlAttempted) { readonlyStopped = true; Feedback = "Read-only connection closed; release is permitted."; }
                else Feedback = "Read-only close cannot verify stop after control was attempted.";
                return;
            }
            if (stopping && request == stopRequest && data.result == "ControlNotAcquired")
            {
                // Only a conclusive pre-control refusal can clear an ambiguous acquisition attempt.
                // Once ownership or any motion was observed/attempted, this result cannot prove stop.
                if (Context.RobotId == "spot" && acquisitionAttempted && !ownershipObserved && !motionAttempted)
                {
                    controlAttempted = false; readonlyStopped = true;
                    Feedback = "Control was not acquired; read-only release is permitted.";
                }
                else Feedback = "Control refusal cannot verify stop after ownership or motion.";
                return;
            }
            if (request == acquireRequest && acquiring)
            {
                if (data.result == "Rejected" || data.result == "Failed") Fail("Control acquisition failed; stop is required.");
                // RPC completion is not readiness. A fresh state must establish control ownership.
                return;
            }
            if (request == powerRequest && powerRequest != Guid.Empty)
            {
                if (stopping) return; // Late startup feedback cannot restore motion after STOP.
                if (data.result == "Completed") { powering = false; Feedback = "Motor startup confirmed. Waiting for fresh motion readiness."; }
                else if (data.result == "Rejected" || data.result == "Failed")
                    Fail("Motor startup failed; stop and verified cleanup are required." +
                        (Context.ApplicationId == "manual-control" && !string.IsNullOrEmpty(data.message) ? " " + data.message : ""));
                else if (data.result != "Accepted" && data.result != "Running") Fail("Invalid motor-start result; stop is required.");
                return;
            }
            BridgeResult result;
            switch (data.result)
            {
                case "Accepted": result = BridgeResult.Accepted; break;
                case "Running": result = BridgeResult.Running; break;
                case "Completed": result = BridgeResult.Completed; break;
                case "Rejected": result = BridgeResult.Rejected; break;
                case "Failed": result = BridgeResult.Failed; break;
                case "StopVerified": result = BridgeResult.StopVerified; break;
                default: Fail("Hardware bridge returned an unknown result."); return;
            }
            if (Gate != null && Gate.Receive(Context.Generation, request, result))
            {
                Feedback = Gate.Feedback;
                if (Gate.State == GateState.StopUnverified) { stopping = true; fault = true; }
            }
        }
        public bool Acquire()
        {
            if (!Time(out var time) || !CanAcquire) return false;
            controlAttempted = true; acquisitionAttempted = true; acquiring = true; acquireStarted = time; acquireRequest = Guid.NewGuid();
            Feedback = "Acquiring control explicitly. Waiting for fresh ownership telemetry.";
            try { transport.Send(Request("acquire", acquireRequest)); return true; }
            catch { Fail("Control acquisition delivery is ambiguous; no automatic retry."); return false; }
        }
        public bool PowerOn()
        {
            if (!Time(out var time) || !CanPowerOn) return false;
            powering = true; motionAttempted = true; powerStarted = time; powerRequest = Guid.NewGuid();
            Feedback = "Starting motors explicitly. Waiting for SDK feedback and fresh motor-on state.";
            try { transport.Send(Request("power_on", powerRequest)); return true; }
            catch { Fail("Motor startup delivery is ambiguous; no automatic retry."); return false; }
        }
        public bool Execute(string preset = null)
        {
            if(DanceActive) return false;
            preset = preset ?? connection.profile.preset;
            if(StandOnly && preset!="stand") return false;
            if(Context.RobotId=="spot" && preset!=connection.profile.stand_preset && !CanExecutePreset) return false;
            if (!CanMove || (preset != connection.profile.preset &&
                !(Context.RobotId == "spot" && preset == connection.profile.stand_preset))) return false;
            selectedPreset = preset;
            bool accepted = Gate.Execute(Context, connection.profile.preset);
            Feedback = Gate.Feedback;
            if (Gate.State == GateState.StopUnverified) { stopping = true; fault = true; }
            return accepted;
        }
        void IHardwareBridge.Move(Guid owner, Guid request, string preset)
        {
            controlAttempted = true; motionAttempted = true;
            // Latch before transport delivery. Fresh/stale native state, completion,
            // rejection and a later standard stand cannot rearm this H1 session.
            if(Context.RobotId=="spot" && (selectedPreset ?? preset)!=connection.profile.stand_preset)
                pitchTrialAttempted=true;
            transport.Send(Request("move", request, selectedPreset ?? preset));
        }
        void IHardwareBridge.Stop(Guid owner, Guid request)
        {
            stopping = true; acquiring = false; stopRequest = request; pollOutstanding = false;
            transport.Send(Request("stop", request));
        }
        void IHardwareBridge.Release() => SendRelease();
        void RequestStop()
        {
            stopping = true; acquiring = false; powering = false;
            if (Gate != null) Gate.RequestStop();
            else if (stopRequest == Guid.Empty)
            {
                stopRequest = Guid.NewGuid(); pollOutstanding = false;
                try { transport.Send(Request("stop", stopRequest)); } catch { }
            }
        }
        public bool TestLeaseLoss()
        {
            if(!CanTestLeaseLoss) return false;
            faultTestRequested=true;
            Feedback="H1: interrupting lease check-ins with motors off. Movement stays locked; complete cleanup.";
            try { transport.Send(Request("test_lease_loss",Guid.NewGuid())); return true; }
            catch { Fail("Lease test delivery is unresolved; stop and cleanup remain required."); return false; }
        }
        public void CancelPending() { if (started && !disposed) RequestStop(); }
        public bool TryStop()
        {
            if (!started || disposed) return true;
            RequestStop();
            return Stopped;
        }
        public void RetryStop()
        {
            if (!started || disposed || Stopped) return;
            bool alreadyStopping = stopping;
            RequestStop();
            if (alreadyStopping)
            {
                if (Gate != null) Gate.RetryStop();
                else try { pollOutstanding = false; transport.Send(Request("stop", stopRequest)); } catch { }
            }
            Feedback = "Stop retry sent with the original request ID; verification is pending.";
        }
        void SendRelease()
        {
            if (releaseRequested) return;
            if (releaseRequest == Guid.Empty) releaseRequest = Guid.NewGuid();
            releaseRequested = true;
            releaseSent=lastClock;
            manualReleaseRetryPending=false;
            // An explicit negative reply permits bounded manual-utility retries.
            // Ambiguous delivery still requires an operator retry.
            transport.Send(Request("release", releaseRequest));
        }
        public void RetryRelease()
        {
            if (!Stopped || released || !releaseRequested || disposed) return;
            releaseRequested = false;
            try { SendRelease(); Feedback = "Release retry sent with the original request ID; acknowledgement is pending."; }
            catch { Feedback = "Release retry delivery failed; ownership remains retained."; }
        }
        public bool TryCleanup()
        {
            if (disposed) return true;
            if (!started) { transport.Dispose(); disposed = true; return true; }
            if (!Stopped) return false;
            // An exited process that never attempted control cannot own a physical robot.
            // Once control delivery was possible, both verified stop and correlated release are required.
            if (!(SafeExited() && !controlAttempted))
            {
                try
                {
                    if (!releaseRequested)
                    {
                        if (Gate?.State == GateState.Stopped) { if (!Gate.TryRelease()) return false; }
                        else SendRelease();
                    }
                }
                catch { Feedback = "Release delivery failed; session ownership remains retained."; return false; }
                if (!released || !SafeExited()) return false;
            }
            try { transport.Dispose(); disposed = true; Feedback = "Hardware session closed."; return true; }
            catch { Feedback = "Bridge process cleanup is pending."; return false; }
        }
    }
}
