using System;
using System.Globalization;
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
        double lastClock, lastPoll = double.NegativeInfinity, lastSample = double.NegativeInfinity, acquireStarted, startedAt;
        long sequence = -1;
        Guid stopRequest, releaseRequest, acquireRequest;
        bool started, stopping, controlAttempted, acquiring, readonlyStopped, releaseRequested, released, disposed, fault;
        bool capability, controlReady, identityMatches, controlOwned, wasReady;
        bool pollOutstanding, receivedState;
        bool acquisitionAttempted, ownershipObserved, motionAttempted;
        string selectedPreset, statusFeedback = "Read-only hardware connection has not started.";
        public const double SpotStartupTimeout = 25;
        public const double OtherStartupTimeout = 15;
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
        public bool Stopped => readonlyStopped || Gate?.State == GateState.Stopped || Gate?.State == GateState.Released ||
            (started && !controlAttempted && SafeExited());
        public bool CanMove => started && !stopping && !fault && Gate?.State == GateState.Ready &&
            (Context.RobotId != "spot" || (controlAttempted && controlOwned && !acquiring)) &&
            capability && controlReady && identityMatches && Fresh();
        public bool CanAcquire => started && !stopping && !fault && !controlAttempted && !acquiring &&
            Context.RobotId == "spot" && Gate != null && connection.profile.estop_verified &&
            capability && identityMatches && !controlReady && Fresh();

        public HardwareSession(SessionContext context, HardwareConnection connection,
            IHardwareTransport transport, Func<double> clock)
        {
            if (context == null || context.Backend != Backend.Hardware || connection == null ||
                connection.profile == null || context.InstanceId != connection.instance || transport == null || clock == null)
                throw new ArgumentException("Hardware session requires a matching explicit connection and transport.");
            Context = context;
            // The caller can keep editing its settings object; the active reviewed profile stays fixed.
            this.connection = JsonUtility.FromJson<HardwareConnection>(JsonUtility.ToJson(connection));
            this.transport = transport; this.clock = clock;
            generation = context.Generation.ToString("N"); lastClock = clock();
            if (!HardwareProfile.Finite(lastClock)) throw new ArgumentException("Invalid hardware clock.");
            if (this.connection.profile.IsReviewed(out _))
                Gate = new HardwareGate(context, this.connection.profile.ToGateProfile(context), this, clock);
        }
        public void Start(string username = "", string password = "")
        {
            if (started || disposed) throw new InvalidOperationException("Hardware session cannot restart.");
            started = true; startedAt = lastClock; pollOutstanding = true;
            Feedback = "Connecting read-only. No control has been requested.";
            try { transport.Start(Context, connection, username, password); }
            catch { Fail("Hardware bridge startup failed. Cleanup is required."); throw; }
        }
        bool SafeExited()
        {
            try { return transport.Exited; } catch { return false; }
        }
        bool Fresh() => HardwareProfile.Finite(lastClock) && lastClock - lastSample <= connection.profile.freshness;
        HardwareRequest Request(string operation, Guid request = default(Guid), string preset = null) => new HardwareRequest {
            op = operation, generation = generation, request = request == Guid.Empty ? null : request.ToString("N"), preset = preset
        };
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
                var prior = Gate?.State;
                Gate?.Tick();
                if (Gate?.State == GateState.StopUnverified && prior != GateState.StopUnverified)
                { stopping = true; fault = true; Feedback = Gate.Feedback; }
                if (acquiring && time - acquireStarted >= connection.profile.timeout)
                    Fail("Control acquisition timed out; stop is unverified.");
                // Connection liveness is an application deadline, independent of physical motion bounds.
                if (!stopping && !receivedState && time - startedAt >=
                    (Context.RobotId == "spot" ? SpotStartupTimeout : OtherStartupTimeout))
                {
                    if (Context.RobotId == "spot") StartupFailed(StartupStage, "startup_timeout");
                    else Fail("Hardware read-only connection timed out; cleanup is required.");
                }
                if (!stopping && receivedState && time - lastSample > (Gate == null ? 15 : connection.profile.freshness))
                    Fail("Hardware telemetry expired; stop and cleanup are required.");
                string failure = transport.Failure;
                if (failure != null && !released) Fail("Hardware bridge is unavailable; retained session requires cleanup.");
                if (!SafeExited() && !released && !pollOutstanding && time - lastPoll >= .2)
                { lastPoll = time; pollOutstanding = true; transport.Send(Request("poll")); }
            }
            catch { Fail("Hardware transport failed; stop and ownership are unresolved."); }
        }
        void Receive(HardwareEvent data, double time)
        {
            if (data.protocol != 1) { Fail("Hardware protocol version mismatch."); return; }
            if (data.generation != generation) return;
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
                capability = data.capability; controlReady = data.control_ready;
                identityMatches = data.instance == Context.InstanceId &&
                    (Gate == null || data.version == connection.profile.expected_version);
                Summary = (data.summary ?? "Hardware telemetry received.") + " | Version: " + (data.version ?? "unknown") +
                    " | Sample age: " + data.age_seconds.ToString("0.000", CultureInfo.InvariantCulture) + " s";
                if (!identityMatches) { Fail("Hardware identity differs from the reviewed profile."); return; }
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
                if (!stopping && Gate != null && capability && controlReady)
                {
                    Gate.Readiness(Context, data.sequence, lastSample, data.instance, data.version,
                        capability, controlReady, data.position);
                    if (Gate.State == GateState.StopUnverified) { stopping = true; fault = true; Feedback = Gate.Feedback; }
                    if (Gate.State == GateState.Ready) { wasReady = true; acquiring = false; Feedback = Gate.Feedback; }
                }
                else if (!stopping && (wasReady || Gate?.State == GateState.Executing))
                    Fail("Hardware control readiness was lost; stop is unverified.");
                else if (!stopping) Feedback = acquiring ? "Acquiring control explicitly. Waiting for fresh ownership telemetry." :
                    controlOwned ? "Control acquired. Waiting for ready robot state; Robot Hub does not power on automatically." :
                    Gate == null ? "Read-only telemetry. Reviewed physical profile is required for motion." :
                    capability ? "Read-only telemetry. Explicit control acquisition is required." : "Read-only telemetry. Reviewed motion capability is unavailable.";
                return;
            }
            if (data.kind == "error") { Fail("Hardware bridge reported a failure; retained session requires cleanup."); return; }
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
        public bool Execute(string preset = null)
        {
            preset = preset ?? connection.profile.preset;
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
            stopping = true; acquiring = false;
            if (Gate != null) Gate.RequestStop();
            else if (stopRequest == Guid.Empty)
            {
                stopRequest = Guid.NewGuid(); pollOutstanding = false;
                try { transport.Send(Request("stop", stopRequest)); } catch { }
            }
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
            // Delivery may have happened even if Send throws; only the operator retries this request.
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
