using System;

namespace RobotHub.Hardware
{
    public enum GateState { AwaitingReadiness, Ready, Executing, StopUnverified, Stopped, Released }
    public enum BridgeResult { Accepted, Running, Completed, Rejected, Failed, StopVerified }

    // Implementations must enqueue promptly; neither SDK calls nor waits may block Unity's stop path.
    // StopVerified requires robot-specific evidence, never just a successful RPC.
    public interface IHardwareBridge
    {
        void Move(Guid generation, Guid request, string preset);
        void Stop(Guid generation, Guid request);
        void Release();
    }

    public sealed class HardwareProfile
    {
        public readonly string Robot, Application, Instance, Version, Preset;
        public readonly double Minimum, Maximum, Target, Timeout, Freshness;
        public HardwareProfile(string robot, string application, string instance, string version,
            string preset, double minimum, double maximum, double target, double timeout, double freshness)
        {
            if (string.IsNullOrWhiteSpace(robot) || string.IsNullOrWhiteSpace(application) ||
                string.IsNullOrWhiteSpace(instance) || string.IsNullOrWhiteSpace(version) ||
                string.IsNullOrWhiteSpace(preset) || !Finite(minimum) || !Finite(maximum) ||
                !Finite(target) || minimum >= maximum || target < minimum || target > maximum ||
                !Finite(timeout) || timeout <= 0 || !Finite(freshness) || freshness <= 0)
                throw new ArgumentException("Hardware identity, reviewed preset and finite bounds are required.");
            Robot = robot; Application = application; Instance = instance; Version = version; Preset = preset;
            Minimum = minimum; Maximum = maximum; Target = target; Timeout = timeout; Freshness = freshness;
        }
        internal static bool Finite(double n) => !double.IsNaN(n) && !double.IsInfinity(n);
    }

    // Preparation boundary only: no SDK implementation or production hardware activation yet.
    // One owner thread delivers callbacks. An external coordinator must enforce process-wide ownership.
    public sealed class HardwareGate
    {
        readonly HardwareProfile profile;
        readonly IHardwareBridge bridge;
        readonly Func<double> now;
        double lastClock, lastSample = double.NegativeInfinity, actionStarted;
        long sequence = -1;
        Guid action, stop;
        public SessionContext Context { get; }
        public GateState State { get; private set; } = GateState.AwaitingReadiness;
        public string Feedback { get; private set; } = "Awaiting fresh, verified readiness.";
        public bool CanRelease => State == GateState.Stopped;
        public HardwareGate(SessionContext context, HardwareProfile profile, IHardwareBridge bridge, Func<double> clock)
        {
            if (context == null || profile == null || bridge == null || clock == null ||
                context.Backend != Backend.Hardware || context.RobotId != profile.Robot ||
                context.ApplicationId != profile.Application || context.InstanceId != profile.Instance)
                throw new ArgumentException("Hardware context/profile mismatch.");
            Context = context; this.profile = profile; this.bridge = bridge; now = clock;
            lastClock = now();
            if (!HardwareProfile.Finite(lastClock)) throw new ArgumentException("Invalid clock.");
        }
        bool Clock(out double time)
        {
            time = now();
            if (!HardwareProfile.Finite(time) || time < lastClock) { RequestStop(); return false; }
            lastClock = time; return true;
        }
        // Timestamp uses this process's monotonic clock after bridge age validation. A future
        // SDK bridge must reject cached samples, and verify identity/capability/lease/E-stop itself.
        public bool Readiness(SessionContext context, long sampleSequence, double sampledAt,
            string instance, string version, bool capability, bool controlReady, double position)
        {
            if (!Context.Matches(context) || State == GateState.Released || sampleSequence <= sequence)
                return false;
            if (!Clock(out var time)) return false;
            sequence = sampleSequence;
            bool valid = instance == profile.Instance && version == profile.Version && capability && controlReady &&
                HardwareProfile.Finite(sampledAt) && sampledAt <= time && time - sampledAt <= profile.Freshness &&
                HardwareProfile.Finite(position) && position >= profile.Minimum && position <= profile.Maximum;
            if (!valid) { RequestStop(); return false; }
            lastSample = sampledAt;
            if (State == GateState.AwaitingReadiness) { State = GateState.Ready; Feedback = "Ready for reviewed preset."; }
            return true;
        }
        public bool Execute(SessionContext context, string preset)
        {
            if (!Context.Matches(context) || preset != profile.Preset || State != GateState.Ready) return false;
            if (!Clock(out var time)) return false;
            if (time - lastSample > profile.Freshness) { RequestStop(); return false; }
            action = Guid.NewGuid(); actionStarted = time; State = GateState.Executing;
            Feedback = "Awaiting command feedback.";
            try { bridge.Move(Context.Generation, action, preset); }
            catch { RequestStop(); return false; } // Ambiguous delivery: never retry movement.
            return true;
        }
        public void Tick(bool watchReadiness = true)
        {
            if (State == GateState.Released || State == GateState.Stopped || State == GateState.StopUnverified) return;
            if (!Clock(out var time)) return;
            if ((watchReadiness && State != GateState.AwaitingReadiness && time - lastSample > profile.Freshness) ||
                (State == GateState.Executing && time - actionStarted >= profile.Timeout)) RequestStop();
        }
        public void ConnectionLost() { if (State != GateState.Released) RequestStop(); }
        public void RequestStop()
        {
            if (State == GateState.Released || State == GateState.Stopped || State == GateState.StopUnverified) return;
            action = Guid.Empty; stop = Guid.NewGuid(); State = GateState.StopUnverified;
            Feedback = "Stop unverified; retain operator controls and ownership.";
            SendStop();
        }
        public void RetryStop()
        {
            if (State == GateState.StopUnverified) SendStop(); // Same idempotency key, explicit operator retry.
        }
        void SendStop() { try { bridge.Stop(Context.Generation, stop); } catch { /* Ownership remains held. */ } }
        public bool Receive(Guid generation, Guid request, BridgeResult result)
        {
            if (generation != Context.Generation || request == Guid.Empty) return false;
            if (State == GateState.StopUnverified && request == stop)
            {
                if (result != BridgeResult.StopVerified) return false;
                State = GateState.Stopped; Feedback = "Bridge reports verified stop; release is permitted."; return true;
            }
            if (State != GateState.Executing || request != action) return false;
            Tick(); // Expired completion cannot turn a timeout into success.
            if (State != GateState.Executing) return false;
            switch (result)
            {
                case BridgeResult.Accepted: Feedback = "Accepted, not completed."; return true;
                case BridgeResult.Running: Feedback = "Running."; return true;
                case BridgeResult.Completed: action = Guid.Empty; State = GateState.Ready; Feedback = "Completed."; return true;
                case BridgeResult.Rejected:
                case BridgeResult.Failed: RequestStop(); return true;
                default: return false;
            }
        }
        public bool TryRelease()
        {
            if (!CanRelease) return false;
            try { bridge.Release(); }
            catch { Feedback = "Release failed; ownership unresolved."; return false; }
            State = GateState.Released; return true;
        }
    }
}
