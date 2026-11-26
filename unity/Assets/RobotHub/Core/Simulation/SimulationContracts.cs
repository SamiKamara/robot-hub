using System;
using System.Collections.Generic;
using UnityEngine;

namespace RobotHub.Simulation
{
    public enum ActivityState { Idle, Executing, Paused, Stopped, Fault, Disconnected }
    public enum ActionPhase { None, Accepted, Running, Completed, Interrupted, Rejected, Failed }
    public enum FaultMode { None, Reject, Timeout, Disconnect, Latency, StaleReply }

    public sealed class SimulationCommand
    {
        public string Id { get; }
        public string Label { get; }
        public SimulationCommand(string id, string label) { Id = id; Label = label; }
    }

    public interface ISimulationProvider
    {
        SimulatedAdapter CreateSimulation(SessionContext context);
        SimulationVisual CreateVisual(Transform parent, SimulatedAdapter adapter);
    }

    public interface IExerciseSession { string LastCompletedExerciseId { get; } }
    public class ExerciseDescription
    {
        public readonly string Id,Label,Description;
        public readonly bool RepeatEligible;
        protected ExerciseDescription(string id,string label,string description,bool repeatEligible)
        { Id=id; Label=label; Description=description; RepeatEligible=repeatEligible; }
    }

    public interface IWalkingSession { }

    public interface ISequencedSimulation
    {
        string StepAnnouncement { get; }
        bool WaitingForAnnouncement { get; }
        void EnableStepAnnouncements();
        bool ReleaseAnnouncedStep();
    }

    public interface IPaceControl { bool SetPace(string level); }

    // Same contextual command/result/cancellation boundary is intended for later hardware adapters.
    // No hardware implementation or physical success is implied by this simulation implementation.
    public interface IRobotSession : IDisposable
    {
        SessionContext Context { get; }
        ActivityState State { get; }
        ActionPhase Phase { get; }
        string Feedback { get; }
        bool Execute(SessionContext context, string command);
        bool Stop();
    }

    public abstract class SimulatedAdapter : ITrainerAdapter
    {
        public SessionContext Context { get; }
        public ActivityState State { get; protected set; } = ActivityState.Idle;
        public ActionPhase Phase { get; private set; }
        public string Feedback { get; private set; } = "Simulation ready. No physical robot is connected.";
        public FaultMode NextFault { get; set; }
        public int IgnoredStaleReplies { get; private set; }
        public double Clock { get; private set; }
        public bool Accepting { get; private set; } = true;
        public abstract IReadOnlyList<SimulationCommand> Commands { get; }
        public abstract string Telemetry { get; }
        public abstract float MotionValue { get; }
        protected double elapsed;
        protected string activeCommand;
        FaultMode activeFault;
        double delay, waiting;

        protected SimulatedAdapter(SessionContext context, string robotId)
        {
            if (context == null || context.RobotId != robotId || context.Backend != Backend.Simulated)
                throw new ArgumentException("Simulation requires matching explicit simulated context.");
            Context = context;
        }

        public bool Execute(SessionContext context, string command)
        {
            if (!Accepting || !Context.Matches(context)) return false;
            if (State == ActivityState.Executing || State == ActivityState.Paused) return false;
            if (!CanStart(command, out string reason)) { SetResult(ActionPhase.Rejected, reason); return false; }
            activeFault = NextFault; NextFault = FaultMode.None;
            if (activeFault == FaultMode.Reject) { SetResult(ActionPhase.Rejected, "Injected command rejection; no movement."); return false; }
            if (activeFault == FaultMode.StaleReply) ReceiveStaleReply(Guid.NewGuid());
            activeCommand = command; elapsed = 0; waiting = 0;
            delay = activeFault == FaultMode.Latency ? 2 : .2;
            Begin(command); State = ActivityState.Executing;
            SetResult(ActionPhase.Accepted, "Accepted in simulation: " + command);
            return true;
        }

        public void Tick(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            Clock += seconds;
            if (!Accepting) return;
            if((State==ActivityState.Executing || State==ActivityState.Paused) && !ReadyToContinue(out var reason)) { Fail(reason); return; }
            if (State != ActivityState.Executing) return;
            waiting += seconds;
            if (activeFault == FaultMode.Disconnect && waiting >= .6) { Disconnect(); return; }
            if (activeFault == FaultMode.Timeout)
            {
                if (waiting >= 2) Fail("Injected timeout. Start a new simulation to recover.");
                return;
            }
            if (waiting <= delay) return;
            double step = Math.Min(seconds, waiting - delay);
            elapsed += step;
            SetResult(ActionPhase.Running, "Running in simulation: " + activeCommand);
            if (Advance(step))
            {
                State = ActivityState.Idle;
                SetResult(ActionPhase.Completed, "Completed in simulation: " + activeCommand);
                activeCommand = null;
            }
        }

        protected virtual bool ReadyToContinue(out string reason) { reason=null; return true; }
        protected abstract bool CanStart(string command, out string reason);
        protected abstract void Begin(string command);
        protected abstract bool Advance(double seconds);
        protected void SetResult(ActionPhase phase, string text) { Phase = phase; Feedback = text; }
        public bool Pause()
        {
            if (!Accepting || State != ActivityState.Executing) return false;
            State = ActivityState.Paused; Feedback = "Paused in simulation; explicit Resume required."; return true;
        }
        public bool Resume()
        {
            if (!Accepting || State != ActivityState.Paused) return false;
            if(!ReadyToContinue(out var reason)) { Fail(reason); return false; }
            State = ActivityState.Executing; Feedback = "Resumed in simulation."; return true;
        }
        // Discard the current action while holding the visible pose. Only a new explicit
        // command may recover or move; this is a simulation primitive, not a physical stop.
        public bool Skip()
        {
            if(!Accepting) return false;
            OnSkip(); activeCommand=null; State=ActivityState.Idle;
            SetResult(ActionPhase.Interrupted,"Skipped. Partial work discarded; pose held until an explicit new action.");
            return true;
        }
        protected virtual void OnSkip() { }
        protected virtual void OnStop() { }
        public bool Stop()
        {
            if (!Accepting) return true;
            OnStop();
            Accepting = false; activeCommand = null;
            State = ActivityState.Stopped;
            SetResult(ActionPhase.Interrupted, "Stopped. Pose held; no automatic return or restart. Start a new simulation to continue.");
            return true;
        }
        public void Disconnect()
        {
            if (!Accepting) return;
            Accepting = false; activeCommand = null; State = ActivityState.Disconnected;
            SetResult(ActionPhase.Failed, "Simulated connection lost. Pose held; new simulation required.");
        }
        protected void Fail(string reason)
        {
            Accepting = false; activeCommand = null; State = ActivityState.Fault;
            SetResult(ActionPhase.Failed, reason);
        }
        public bool ReceiveStaleReply(Guid generation)
        {
            if (!Accepting || generation != Context.Generation) { IgnoredStaleReplies++; return false; }
            // This diagnostic never marks commands complete or changes motion state.
            return true;
        }
        public void Dispose() { Stop(); }
    }

    public abstract class SimulationVisual : IDisposable
    {
        public abstract Bounds Bounds { get; }
        public abstract float DisplayedMotionValue { get; }
        public virtual Vector3 ViewDirection => new Vector3(.25f,.5f,-1);
        public virtual bool GroundShadows => false;
        public virtual int RenderSamples => 1;
        public abstract void Refresh();
        public abstract void Dispose();
    }
}
