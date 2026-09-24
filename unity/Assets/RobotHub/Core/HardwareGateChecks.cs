using System;
using RobotHub.Hardware;
using UnityEngine;

namespace RobotHub
{
    // No SDK, sockets or hardware. Numeric values below are synthetic unit-test data.
    public static class HardwareGateChecks
    {
        sealed class Double : IHardwareBridge
        {
            public Guid Generation, Motion, StopId;
            public int Moves, Stops, Releases;
            public bool ThrowMove, ThrowStop, ThrowRelease;
            public void Move(Guid generation, Guid request, string preset)
            { Generation = generation; Motion = request; Moves++; if (ThrowMove) throw new Exception(); }
            public void Stop(Guid generation, Guid request)
            { Generation = generation; StopId = request; Stops++; if (ThrowStop) throw new Exception(); }
            public void Release() { Releases++; if (ThrowRelease) throw new Exception(); }
        }
        sealed class Fixture
        {
            public double Time;
            public readonly Double Bridge = new Double();
            public readonly HardwareGate Gate;
            public readonly SessionContext Context;
            public Fixture(string robot)
            {
                Context = new SessionContext(robot, robot == "reachy" ? "personal-trainer" : "exercise-trainer", "test-only", Backend.Hardware);
                Gate = new HardwareGate(Context, new HardwareProfile(robot, Context.ApplicationId,
                    "test-only", "fixture-version", "fixture-preset", -1, 1, .1, 2, 5), Bridge, () => Time);
            }
            public bool Ready(long sequence = 1) => Gate.Readiness(Context, sequence, Time,
                "test-only", "fixture-version", true, true, 0);
            public bool Move() => Gate.Execute(Context, "fixture-preset");
            public bool Reply(BridgeResult result) => Gate.Receive(Context.Generation, Bridge.Motion, result);
        }
        static void Check(bool value, string message)
        { if (!value) throw new InvalidOperationException("Hardware double: " + message); }
        public static void Run()
        {
            foreach (string robot in new[] { "reachy", "spot" }) Run(robot);
            foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, 2d })
            {
                bool rejected = false;
                try { new HardwareProfile("r", "a", "i", "v", "p", -1, 1, invalid, 2, 5); }
                catch (ArgumentException) { rejected = true; }
                Check(rejected, "invalid limits/target accepted");
            }
            Debug.Log("HUB_HARDWARE_DOUBLE_PASS: reachy and spot; no SDK or physical evidence.");
        }
        static void Run(string robot)
        {
            var f = new Fixture(robot);
            Check(!f.Move() && f.Bridge.Moves == 0, "movement without readiness");
            Check(f.Ready() && !f.Gate.Execute(f.Context, "other"), "preset whitelist");
            var stale = new SessionContext(robot, f.Context.ApplicationId, "test-only", Backend.Hardware);
            Check(!f.Gate.Execute(stale, "fixture-preset"), "stale dispatch");
            Check(f.Move() && !f.Move() && f.Bridge.Moves == 1, "single motion");
            Check(f.Reply(BridgeResult.Accepted) && f.Gate.State == GateState.Executing, "acceptance reported completion");
            Check(!f.Gate.Receive(Guid.NewGuid(), f.Bridge.Motion, BridgeResult.Completed), "stale reply");
            Check(f.Reply(BridgeResult.Completed) && f.Gate.State == GateState.Ready, "completion");
            Check(!f.Reply(BridgeResult.Completed), "duplicate completion");
            Check(!f.Gate.TryRelease(), "release before stop");
            f.Gate.RequestStop();
            Check(!f.Gate.Receive(f.Context.Generation, f.Bridge.StopId, BridgeResult.Accepted) &&
                !f.Gate.TryRelease(), "stop RPC treated as proof");
            Check(f.Gate.Receive(f.Context.Generation, f.Bridge.StopId, BridgeResult.StopVerified), "verified stop");
            f.Bridge.ThrowRelease = true;
            Check(!f.Gate.TryRelease() && f.Gate.State == GateState.Stopped, "failed release discarded ownership");
            f.Bridge.ThrowRelease = false;
            Check(f.Gate.TryRelease() && !f.Move() && !f.Ready(2), "released session reused");

            f = new Fixture(robot); f.Ready(); f.Move(); f.Time = 2;
            Check(!f.Reply(BridgeResult.Completed) && f.Gate.State == GateState.StopUnverified && f.Bridge.Stops == 1,
                "late completion after timeout");
            Check(!f.Move() && !f.Gate.TryRelease(), "timeout resumed/released");
            f.Ready(2); Check(!f.Move(), "telemetry restarted stopped session");

            f = new Fixture(robot); f.Ready(); f.Time = 6;
            Check(!f.Move() && f.Bridge.Moves == 0 && f.Gate.State == GateState.StopUnverified, "stale telemetry dispatch");
            f = new Fixture(robot); f.Ready(); f.Move(); f.Gate.ConnectionLost();
            Check(!f.Reply(BridgeResult.Completed) && !f.Gate.TryRelease(), "disconnect accepted old completion");

            f = new Fixture(robot); f.Ready(); f.Bridge.ThrowMove = true; f.Bridge.ThrowStop = true;
            Check(!f.Move() && f.Bridge.Moves == 1 && !f.Gate.TryRelease(), "ambiguous send retried or released");
            var stopId = f.Bridge.StopId;
            f.Gate.RequestStop(); Check(f.Bridge.Stops == 1, "implicit stop retry");
            f.Gate.RetryStop(); Check(f.Bridge.StopId == stopId && f.Bridge.Stops == 2, "stop retry identity");

            for (int fault = 0; fault < 7; fault++)
            {
                f = new Fixture(robot); f.Ready(); f.Move();
                Check(!f.Gate.Readiness(f.Context, 2, fault == 0 ? 1 : 0,
                    fault == 1 ? "wrong" : "test-only", fault == 2 ? "wrong" : "fixture-version",
                    fault != 3, fault != 4, fault == 5 ? double.NaN : fault == 6 ? 2 : 0), "bad readiness accepted");
                Check(f.Gate.State == GateState.StopUnverified && !f.Gate.TryRelease(), "readiness loss continued");
            }
            f = new Fixture(robot); f.Ready(); f.Move();
            Check(!f.Gate.Readiness(f.Context, 1, 0, "wrong", "wrong", false, false, 0) &&
                f.Gate.State == GateState.Executing, "out-of-order telemetry changed state");
            f.Time = double.NaN; f.Gate.Tick();
            Check(f.Gate.State == GateState.StopUnverified, "invalid clock");
            f = new Fixture(robot); f.Ready(); f.Move(); f.Reply(BridgeResult.Rejected);
            Check(f.Gate.State == GateState.StopUnverified, "rejection did not invalidate motion");
        }
    }
}
