using System;
using UnityEngine;

namespace RobotHub
{
    public static class SessionCoordinatorChecks
    {
        sealed class Service : ISessionService
        {
            public bool FailStart, FailCancel, Cleanup = true;
            public int Starts, Cancels, Cleanups;
            public void Start(SessionContext context) { Starts++; if(FailStart) throw new Exception("service start"); }
            public void CancelPending() { Cancels++; if(FailCancel) throw new Exception("service cancel"); }
            public bool TryCleanup() { Cleanups++; return Cleanup; }
        }
        sealed class Fixture : IManagedSession
        {
            public SessionContext Context { get; } = new SessionContext("test", "app", "local", Backend.Simulated);
            public bool Stop = true, Cleanup = true, Throw;
            public int Cancellations, Cleanups;
            public void CancelPending() { Cancellations++; if (Throw) throw new Exception("fixture cancellation"); }
            public bool TryStop() { Require(Cancellations > 0, "stop before cancellation"); return Stop; }
            public bool TryCleanup() { Require(Stop, "cleanup before stop"); Cleanups++; return Cleanup; }
        }
        static void Require(bool condition, string message)
        { if (!condition) throw new Exception("Lifecycle: " + message); }
        public static void Run()
        {
            var coordinator = new SessionCoordinator(); var first = new Fixture(); int starts = 0;
            Require(coordinator.Start(() => first) && coordinator.Accepts(first.Context), "start");
            first.Stop = false;
            Require(!coordinator.Start(() => { starts++; return new Fixture(); }) && starts == 0 &&
                coordinator.Active == first && first.Cleanups == 0 && !coordinator.Accepts(first.Context), "failed stop switched/disposed");
            first.Stop = true; first.Cleanup = false;
            Require(!coordinator.End() && coordinator.Active == first, "failed cleanup dropped session");
            first.Throw = true;
            Require(!coordinator.End() && coordinator.Active == first, "exception dropped ownership");
            first.Throw = false; first.Cleanup = true; var second = new Fixture();
            Require(coordinator.Start(() => second) && !coordinator.Accepts(first.Context) &&
                coordinator.Accepts(second.Context), "fresh generation");
            Require(coordinator.End() && coordinator.End(), "idempotent end");
            Require(!coordinator.Start(() => throw new Exception("startup fixture")) && coordinator.Active == null, "startup failure");
            Require(coordinator.Start(() => new Fixture()), "recovery after startup failure");
            coordinator.End();
            var services = new SessionServices();
            int inactiveStarts = 0;
            services.Register("spot", "exercise-trainer", Backend.Hardware, () => { inactiveStarts++; throw new Exception("SDK missing"); });
            var service = new Service { FailStart = true, Cleanup = false };
            var other = new Service();
            services.Register("test", "app", Backend.Simulated, () => other);
            services.Register("test", "app", Backend.Simulated, () => service);
            coordinator = new SessionCoordinator(services);
            var owner = new Fixture();
            Require(!coordinator.Start(() => owner) && coordinator.Active == owner && coordinator.Closing &&
                service.Cleanups == 1 && other.Cleanups == 1 && inactiveStarts == 0, "partial service startup ownership/isolation");
            int factories = 0;
            Require(!coordinator.Start(() => { factories++; return new Fixture(); }) && factories == 0, "service leak allowed replacement");
            service.Cleanup = true;
            Require(coordinator.End() && coordinator.Active == null, "service cleanup recovery");
            service.FailStart = false;
            Require(coordinator.Start(() => new Fixture()), "service restart");
            service.FailCancel = true;
            Require(!coordinator.End() && other.Cancels > 1 && !coordinator.Accepts(coordinator.Active.Context), "failed service cancellation");
            service.FailCancel = false; Require(coordinator.End(), "cancel recovery");

            var settings = new SessionSettings();
            var context = new SessionContext("spot", "exercise-trainer", "local", Backend.Simulated);
            settings.SetPace(context, "slow");
            Require(settings.Pace(new SessionContext("spot", "exercise-trainer", "local", Backend.Simulated)) == "slow", "preference lost across generation");
            foreach (var separate in new[] {
                new SessionContext("reachy", "exercise-trainer", "local", Backend.Simulated),
                new SessionContext("spot", "other-app", "local", Backend.Simulated),
                new SessionContext("spot", "exercise-trainer", "local", Backend.Hardware) })
                Require(settings.Pace(separate) == "normal", "settings crossed scope");
            bool rejected = false;
            try { settings.SetPace(context, "arbitrary"); } catch (ArgumentException) { rejected = true; }
            Require(rejected, "invalid setting");
            Debug.Log("HUB_LIFECYCLE_PASS: cancellation, stop/cleanup failure retention, stale context and restart.");
        }
    }
}
