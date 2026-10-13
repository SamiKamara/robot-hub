using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RobotHub.Hardware;
using UnityEngine;

namespace RobotHub
{
    // Synthetic transport events only. No SDK imports, robot access or physical-stop claim.
    public static class HardwareSessionChecks
    {
        sealed class Transport : IHardwareTransport
        {
            public readonly List<HardwareRequest> Sent = new List<HardwareRequest>();
            public readonly Queue<HardwareEvent> Incoming = new Queue<HardwareEvent>();
            public bool Exited { get; set; } = true;
            public string Failure { get; set; }
            public bool FailStart, ThrowSend, ThrowDispose, Disposed;
            public int Starts;
            public void Start(SessionContext context, HardwareConnection connection, string username, string password)
            { Starts++; Exited = false; if (FailStart) throw new InvalidOperationException("synthetic partial startup"); }
            public void Send(HardwareRequest request)
            { Sent.Add(request); if (ThrowSend) throw new InvalidOperationException("synthetic ambiguous delivery"); }
            public bool TryRead(out HardwareEvent data)
            { data = Incoming.Count == 0 ? null : Incoming.Dequeue(); return data != null; }
            public void Dispose() { if (ThrowDispose) throw new InvalidOperationException(); Disposed = true; }
            public HardwareRequest Last(string operation)
            {
                for (int i = Sent.Count - 1; i >= 0; i--) if (Sent[i].op == operation) return Sent[i];
                return null;
            }
            public int Count(string operation) { int n = 0; foreach (var r in Sent) if (r.op == operation) n++; return n; }
        }
        sealed class Fixture
        {
            public double Time;
            public long Sequence;
            public readonly SessionContext Context;
            public readonly HardwareConnection Connection;
            public readonly Transport Bridge = new Transport();
            public readonly HardwareSession Session;
            public Fixture(string robot, bool reviewed = true)
            {
                Context = new SessionContext(robot, robot == "reachy" ? "personal-trainer" : "exercise-trainer", "synthetic-instance", Backend.Hardware);
                Connection = new HardwareConnection { instance = Context.InstanceId, profile = new HardwareMotionProfile {
                    reviewed = reviewed, identity_reviewed = reviewed, stop_reviewed = reviewed, estop_verified = reviewed,
                    expected_version = "synthetic-version", expected_joint_fingerprint = "synthetic-joints", sdk_version = "synthetic-sdk",
                    joint = "synthetic-joint", units = "synthetic-units", preset = "synthetic-small-preset", stand_preset = "synthetic-stand",
                    minimum = -1, maximum = 1, target = .1, rate = .2, timeout = 3, freshness = 2, tolerance = .01,
                    stop_samples = 3, stop_velocity_tolerance = .01, stop_mode = "synthetic-hold"
                } };
                Session = new HardwareSession(Context, Connection, Bridge, () => Time);
            }
            public void Start() => Session.Start();
            public void StartReady()
            {
                Start();
                if (Context.RobotId == "spot") { State(false); Require(Session.Acquire(), "synthetic explicit control acquisition"); }
                State();
            }
            public void State(bool control = true, bool capability = true, string version = "synthetic-version", double age = 0, bool? owned = null)
            {
                Bridge.Incoming.Enqueue(new HardwareEvent { protocol = 1, generation = Context.Generation.ToString("N"),
                    kind = "state", sequence = ++Sequence, instance = Context.InstanceId, version = version,
                    age_seconds = age, position = 0, capability = capability, control_ready = control,
                    control_owned = owned ?? (Context.RobotId == "spot" && control), summary = "Synthetic state" });
                Session.Poll();
            }
            public void Reply(string operation, string result, string kind = "result", string generation = null)
            {
                var request = Bridge.Last(operation) ?? throw new Exception("No synthetic request: " + operation);
                Bridge.Incoming.Enqueue(new HardwareEvent { protocol = 1,
                    generation = generation ?? Context.Generation.ToString("N"), request = request.request, kind = kind, result = result });
                Session.Poll();
            }
            public void Startup(string stage, string code = "starting", string result = "Running", string generation = null)
            {
                Bridge.Incoming.Enqueue(new HardwareEvent { protocol = 1,
                    generation = generation ?? Context.Generation.ToString("N"), kind = "startup",
                    stage = stage, code = code, result = result, message = "offline-secret-must-not-appear" });
                Session.Poll();
            }
        }
        static void Require(bool passed, string message)
        { if (!passed) throw new Exception("Hardware session: " + message); }
        public static void Run()
        {
            foreach (string robot in new[] { "reachy", "spot" })
            {
                var f = new Fixture(robot, false);
                Require(f.Bridge.Starts == 0 && f.Bridge.Sent.Count == 0 && f.Session.Gate == null,
                    "construction connected or granted unreviewed motion");
                f.Start(); f.State(false, false);
                Require(!f.Session.CanMove && !f.Session.CanAcquire && !f.Session.Execute() && f.Bridge.Count("stop") == 0,
                    "read-only capability absence stopped or enabled control");
                f.Session.CancelPending(); string stop = f.Bridge.Last("stop").request;
                Require(!f.Session.TryStop() && f.Bridge.Count("stop") == 1, "implicit stop retry or false completion");
                f.Reply("stop", "ReadOnlyClosed", generation: Guid.NewGuid().ToString("N"));
                Require(!f.Session.Stopped, "stale read-only close accepted");
                f.Reply("stop", "ReadOnlyClosed");
                Require(f.Session.TryStop() && !f.Session.TryCleanup(), "release/exit not awaited");
                f.Reply("release", null, "released");
                Require(!f.Session.TryCleanup(), "live bridge disposed");
                f.Bridge.Exited = true;
                Require(f.Session.TryCleanup() && f.Bridge.Disposed && f.Session.TryCleanup(), "verified read-only cleanup");

                f = new Fixture(robot); f.StartReady();
                Require(f.Session.CanMove && !f.Session.Execute("unreviewed-preset"), "preset whitelist");
                Require(f.Session.Execute() && !f.Session.Execute() && f.Bridge.Count("move") == 1, "single physical request");
                f.Reply("move", "Accepted");
                Require(f.Session.Gate.State == GateState.Executing, "accepted treated as completed");
                f.Session.CancelPending(); stop = f.Bridge.Last("stop").request;
                f.Reply("move", "Completed");
                Require(!f.Session.CanMove && !f.Session.TryStop(), "late motion result restarted closing session");
                f.Reply("stop", "ReadOnlyClosed");
                Require(!f.Session.Stopped && !f.Session.TryCleanup(), "read-only close proved physical stop");
                f.Session.RetryStop();
                Require(f.Bridge.Count("stop") == 2 && f.Bridge.Last("stop").request == stop, "stop retry identity");
                f.Reply("stop", "StopVerified");
                Require(f.Session.TryStop() && !f.Session.TryCleanup(), "physical release not awaited");
                f.Reply("release", null, "released"); f.Bridge.Exited = true;
                f.Bridge.ThrowDispose = true;
                Require(!f.Session.TryCleanup(), "failed process disposal dropped ownership");
                f.Bridge.ThrowDispose = false;
                Require(f.Session.TryCleanup(), "physical verified close");

                f = new Fixture(robot); f.StartReady(); f.Session.Execute();
                f.Bridge.Exited = true; f.Bridge.Failure = "synthetic process exit"; f.Session.Poll();
                Require(!f.Session.TryStop() && !f.Session.TryCleanup(), "process exit proved physical stop");

                f = new Fixture(robot); f.StartReady(); f.Bridge.ThrowSend = true;
                Require(!f.Session.Execute() && f.Bridge.Count("move") == 1 && !f.Session.TryCleanup(),
                    "ambiguous move delivery retried or released");
                f.Session.Poll();
                Require(f.Bridge.Count("move") == 1, "poll retried ambiguous motion");

                f = new Fixture(robot); f.StartReady(); f.Time = 3; f.Session.Poll();
                Require(!f.Session.CanMove && f.Bridge.Count("stop") == 1, "stale telemetry did not stop");
                f = new Fixture(robot); f.Start(); f.State(version: "other-version");
                Require(!f.Session.CanMove && f.Bridge.Count("stop") == 1, "reviewed identity mismatch accepted");

                f = new Fixture(robot, false); f.Bridge.FailStart = true;
                bool threw = false; try { f.Start(); } catch { threw = true; }
                Require(threw && !f.Session.TryCleanup(), "partial startup resource discarded");
                f.Bridge.Exited = true;
                Require(f.Session.TryStop() && f.Session.TryCleanup(), "read-only startup cleanup could not recover");
            }
            var spot = new Fixture("spot"); spot.Start(); spot.State(false);
            Require(spot.Session.CanAcquire && !spot.Session.CanMove && spot.Session.Acquire(), "explicit Spot acquisition");
            spot.State(false);
            Require(spot.Bridge.Count("stop") == 0, "queued pre-acquisition state falsely stopped acquisition");
            spot.Reply("acquire", "Completed");
            Require(!spot.Session.CanMove, "acquire RPC completion proved ownership");
            spot.State(false, owned: true);
            Require(!spot.Session.CanMove && spot.Bridge.Count("stop") == 0 && !spot.Session.CanAcquire,
                "motors-off ownership confirmation enabled movement or forced reacquisition");
            spot.State();
            Require(spot.Session.CanMove && spot.Session.Execute(spot.Connection.profile.stand_preset) &&
                spot.Bridge.Last("move").preset == spot.Connection.profile.stand_preset, "reviewed Spot stand preset");
            spot.State(false, owned: true);
            Require(spot.Bridge.Count("stop") == 1 && !spot.Session.CanMove, "Spot motion readiness loss did not stop");
            spot = new Fixture("spot"); spot.Start(); spot.State(false); spot.Session.Acquire(); spot.State(false, owned: true);
            spot.State(false, owned: false);
            Require(spot.Bridge.Count("stop") == 1 && !spot.Session.TryCleanup(), "motors-off control ownership loss released");
            spot = new Fixture("spot"); spot.Start(); spot.State(false); spot.Session.Acquire(); spot.State(false, owned: true);
            spot.Time = 3; spot.Session.Poll();
            Require(spot.Bridge.Count("stop") == 1 && !spot.Session.TryCleanup(), "motors-off ownership telemetry expiry ignored");
            spot = new Fixture("spot"); spot.Start(); spot.State(false); spot.Session.Acquire(); spot.Time = 3; spot.Session.Poll();
            Require(spot.Bridge.Count("stop") == 1 && !spot.Session.TryCleanup(), "ambiguous acquisition timeout released");
            var refusal = new Fixture("spot"); refusal.Start(); refusal.State(false); refusal.Session.Acquire();
            refusal.Reply("acquire", "Failed"); refusal.Reply("stop", "ControlNotAcquired");
            Require(refusal.Session.TryStop() && !refusal.Session.TryCleanup(), "conclusive pre-control refusal could not close read-only");
            refusal.Reply("release", null, "released"); refusal.Bridge.Exited = true;
            Require(refusal.Session.TryCleanup(), "conclusive acquisition refusal release failed");
            var falseRefusal = new Fixture("spot"); falseRefusal.StartReady(); falseRefusal.Session.CancelPending();
            falseRefusal.Reply("stop", "ControlNotAcquired");
            Require(!falseRefusal.Session.Stopped && !falseRefusal.Session.TryCleanup(), "observed ownership downgraded to read-only refusal");
            var immutable = new Fixture("reachy"); immutable.StartReady();
            string originalPreset = immutable.Connection.profile.preset;
            immutable.Connection.profile.preset = "caller-mutated-preset"; immutable.Connection.profile.freshness = 100;
            Require(immutable.Session.Execute() && immutable.Bridge.Last("move").preset == originalPreset,
                "caller mutation changed active reviewed preset");
            var immutableFreshness = new Fixture("spot"); immutableFreshness.Start(); immutableFreshness.State(false);
            immutableFreshness.Session.Acquire(); immutableFreshness.State(false, owned: true);
            immutableFreshness.Connection.profile.freshness = 100;
            immutableFreshness.Time = 3; immutableFreshness.Session.Poll();
            Require(immutableFreshness.Bridge.Count("stop") == 1 && !immutableFreshness.Session.CanMove,
                "caller mutation extended active physical freshness");
            var closing = new Fixture("reachy"); var coordinator = new SessionCoordinator();
            Require(coordinator.Start(() => closing.Session), "managed hardware ownership start");
            closing.Start(); closing.State(); closing.Session.Execute();
            Require(!coordinator.End() && coordinator.Closing && !coordinator.Accepts(closing.Context), "Closing still admitted hardware work");
            closing.Reply("stop", "StopVerified");
            Require(!coordinator.End() && coordinator.Active == closing.Session, "Closing skipped release handshake");
            closing.Reply("release", null, "released"); closing.Bridge.Exited = true;
            Require(coordinator.End() && coordinator.Active == null, "Closing could not process final hardware feedback");
            var releaseFailure = new Fixture("reachy"); releaseFailure.StartReady(); releaseFailure.Session.Execute();
            releaseFailure.Session.CancelPending(); releaseFailure.Reply("stop", "StopVerified");
            Require(!releaseFailure.Session.TryCleanup(), "release response not awaited");
            string releaseId = releaseFailure.Bridge.Last("release").request;
            releaseFailure.Reply("release", null, "error");
            Require(!releaseFailure.Session.TryCleanup() && !releaseFailure.Session.TryCleanup() &&
                releaseFailure.Bridge.Count("release") == 1, "implicit release retry after SDK failure");
            releaseFailure.Session.RetryRelease();
            Require(releaseFailure.Bridge.Count("release") == 2 && releaseFailure.Bridge.Last("release").request == releaseId,
                "explicit release retry changed request identity");
            releaseFailure.Reply("release", null, "released"); releaseFailure.Bridge.Exited = true;
            Require(releaseFailure.Session.TryCleanup(), "explicit release retry could not recover");
            var backpressure = new Fixture("reachy"); backpressure.Start();
            for (int i = 0; i < 10; i++) { backpressure.Time += .05; backpressure.Session.Poll(); }
            Require(backpressure.Bridge.Count("poll") == 0, "connect flooded pending SDK with poll requests");
            backpressure.State(); int polls = backpressure.Bridge.Count("poll");
            for (int i = 0; i < 10; i++) { backpressure.Time += .05; backpressure.Session.Poll(); }
            Require(polls == 1 && backpressure.Bridge.Count("poll") == 1, "outstanding poll request flood");
            backpressure.State();
            Require(backpressure.Bridge.Count("poll") == 2, "fresh state did not release poll backpressure");
            var noConnection = new Fixture("reachy", false); noConnection.Start(); noConnection.Time = 15; noConnection.Session.Poll();
            Require(noConnection.Bridge.Count("stop") == 1 && !noConnection.Session.TryCleanup(), "read-only connect timeout silently discarded live bridge");
            CheckStartupFailures();
            CheckSettings();
            Debug.Log("HUB_HARDWARE_SESSION_PASS: synthetic read-only/control ownership, Closing feedback, stop verification and release/exit retention.");
        }
        static void CheckStartupFailures()
        {
            foreach (bool reviewed in new[] { false, true })
            {
                var f = new Fixture("spot", reviewed); f.Start();
                f.Startup("authentication", "rpc_timeout", "Failed", Guid.NewGuid().ToString("N"));
                Require(f.Session.FailureDetail == "" && f.Bridge.Count("stop") == 0, "stale startup failure applied");
                f.Startup("directory");
                Require(f.Session.StartupStage == "directory" && !f.Session.CanMove && !f.Session.CanAcquire,
                    "startup progress granted control or lost its stage");
                f.Startup("directory", "rpc_timeout", "Failed");
                string failure = f.Session.FailureDetail;
                Require(failure.Contains("directory") && failure.Contains("rpc_timeout") &&
                    !failure.Contains("offline-secret") && f.Session.StartupErrorCode == "rpc_timeout" &&
                    f.Bridge.Count("stop") == 1, "uncorrelated startup failure was ignored or leaked raw diagnostics");
                f.Bridge.Failure = "offline-secret-transport";
                f.Session.Poll();
                Require(f.Session.FailureDetail == failure, "later transport failure replaced startup cause");
                f.Reply("stop", "ReadOnlyClosed");
                Require(f.Session.Stopped && f.Session.Feedback.Contains(failure) && !f.Session.TryCleanup(),
                    "read-only acknowledgement erased failure or skipped release");
                f.Reply("release", null, "released"); f.Bridge.Exited = true;
                Require(f.Session.TryCleanup() && f.Session.FailureDetail == failure && f.Session.Feedback.Contains(failure),
                    "completed cleanup erased startup failure");
            }
            foreach (string robot in new[] { "reachy", "spot" })
            {
                var legacy = new Fixture(robot, false); legacy.Start();
                legacy.Bridge.Incoming.Enqueue(new HardwareEvent { protocol = 1, generation = legacy.Context.Generation.ToString("N"),
                    kind = "result", result = "Rejected", request = "", message = "offline-secret" });
                legacy.Session.Poll();
                Require(!string.IsNullOrEmpty(legacy.Session.FailureDetail) && legacy.Bridge.Count("stop") == 1 &&
                    !legacy.Session.Feedback.Contains("offline-secret"), "legacy GUID-less connect rejection was lost");
            }
            var delayed = new Fixture("spot", false); delayed.Start();
            delayed.Time = 18; delayed.Startup("state");
            Require(delayed.Bridge.Count("stop") == 0, "Spot stopped before the bridge startup budget");
            delayed.Time = 24; delayed.State(false, false);
            Require(delayed.Session.Summary.Contains("Synthetic state") && delayed.Bridge.Count("stop") == 0 &&
                !delayed.Session.CanAcquire && !delayed.Session.CanMove, "late bounded first state did not remain read-only");
            delayed.Startup("authentication", "rpc_timeout", "Failed");
            Require(delayed.Session.FailureDetail == "", "late startup event replaced established state");
            var expired = new Fixture("spot", false); expired.Start();
            expired.Time = 24; expired.Startup("estop_status");
            expired.Time = HardwareSession.SpotStartupTimeout; expired.Session.Poll();
            Require(expired.Bridge.Count("stop") == 1 && expired.Session.FailureDetail.Contains("estop_status") &&
                expired.Session.StartupErrorCode == "startup_timeout" && !expired.Session.TryCleanup(),
                "progress extended overall deadline or startup timeout lost the stage");
            var interrupted = new Fixture("spot", false); interrupted.Start(); interrupted.Startup("authentication");
            interrupted.Session.CancelPending(); interrupted.Startup("state");
            Require(interrupted.Bridge.Count("stop") == 1 && !interrupted.Session.CanAcquire && !interrupted.Session.CanMove &&
                interrupted.Session.StartupStage == "authentication", "startup progress revived STOPped session");
            var invalid = new Fixture("spot", false); invalid.Start();
            invalid.Startup("offline-secret-stage", "offline-secret-code", "Failed");
            Require(invalid.Bridge.Count("stop") == 1 && !invalid.Session.Feedback.Contains("offline-secret"),
                "arbitrary startup fields entered diagnostic UI");
            foreach (bool reviewed in new[] { false, true })
            foreach (bool closeAcknowledged in new[] { false, true })
            foreach (double age in new[] { 0.0, double.NaN })
            {
                var contradiction = new Fixture("spot", reviewed); contradiction.Start();
                contradiction.Startup("state", "rpc_timeout", "Failed");
                if (closeAcknowledged) contradiction.Reply("stop", "ReadOnlyClosed");
                contradiction.State(false, false, age: age, owned: true);
                contradiction.Reply("stop", "ReadOnlyClosed");
                contradiction.Bridge.Exited = true;
                Require(!contradiction.Session.Stopped && !contradiction.Session.TryCleanup() &&
                    contradiction.Bridge.Count("release") == 0 && !contradiction.Bridge.Disposed,
                    "late ownership during failed startup/Closing was discarded as read-only cleanup");
            }
        }
        static void CheckSettings()
        {
            string directory = Path.Combine(Path.GetTempPath(), "robot-hub-hardware-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                bool editable = true;
                var settings = new HardwareSettings(directory, () => editable);
                var reachy = settings.Load("reachy"); var spot = settings.Load("spot");
                Require(reachy.host == "192.168.1.118" && spot.host == "192.168.80.3" &&
                    !reachy.profile.IsReviewed(out _) && !spot.profile.IsReviewed(out _), "observed addresses enabled an unreviewed physical profile");
                const string first = "offline-robot-password-one", second = "offline-robot-password-two";
                spot.username = "offline-operator"; spot.host = "editable-fixture-address";
                Require(settings.Save("spot", spot, first) && settings.Password("spot") == first &&
                    settings.Password("reachy") == "", "separate local hardware password persistence");
                string profilePath = Path.Combine(directory, "Hardware", "spot-v1.json");
                string secretPath = Path.Combine(directory, "Secrets", "spot-hardware.dpapi");
                byte[] secret = File.ReadAllBytes(secretPath);
                Require(!File.ReadAllText(profilePath).Contains(first) &&
                    !Encoding.UTF8.GetString(secret).Contains(first) && !Encoding.Unicode.GetString(secret).Contains(first), "plaintext hardware password persisted");
                Require(new HardwareSettings(directory, () => true).Load("spot").host == spot.host &&
                    new HardwareSettings(directory, () => true).Password("spot") == first, "hardware settings/password reload");
                Require(settings.Save("spot", spot, second) && settings.Password("spot") == second,
                    "hardware password replacement");
                editable = false; spot.host = "must-not-persist";
                Require(!settings.Save("spot", spot, first) && !settings.RemovePassword("spot") &&
                    settings.Password("spot") == second && settings.Load("spot").host == "editable-fixture-address", "active session write guard");
                editable = true;
                File.WriteAllText(secretPath, "corrupt synthetic DPAPI data");
                Require(settings.Password("spot") == "", "corrupt secret decrypted or fell back to plaintext");
                File.WriteAllText(profilePath, "{not valid json");
                Require(!settings.Load("spot").profile.IsReviewed(out _), "corrupt profile granted motion");
                Require(settings.RemovePassword("spot") && settings.Password("spot") == "" &&
                    settings.RemovePassword("spot"), "hardware secret removal/idempotency");
            }
            finally
            {
                string prefix = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string resolved = Path.GetFullPath(directory);
                if (resolved.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(resolved).StartsWith("robot-hub-hardware-settings-", StringComparison.Ordinal))
                    Directory.Delete(resolved, true);
            }
        }
    }
}
