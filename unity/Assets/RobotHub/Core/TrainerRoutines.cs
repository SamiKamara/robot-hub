using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Simulation;

namespace RobotHub
{
    public sealed class RoutineStep
    {
        public string Command { get; }
        public string Announcement { get; }
        public RoutineStep(string command,string announcement)
        {
            if(string.IsNullOrWhiteSpace(command) || string.IsNullOrWhiteSpace(announcement) || announcement.Length>600)
                throw new ArgumentException("Invalid routine step.");
            Command=command; Announcement=announcement;
        }
    }
    public sealed class RoutinePlan
    {
        public string Id { get; }
        public string Label { get; }
        public IReadOnlyList<RoutineStep> Steps { get; }
        public RoutinePlan(string id,string label,IEnumerable<RoutineStep> steps)
        {
            var copy=steps?.ToArray();
            if(string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(label) || copy==null || copy.Length<2 || copy.Length>4 || copy.Any(s=>s==null))
                throw new ArgumentException("Invalid routine plan.");
            Id=id; Label=label; Steps=Array.AsReadOnly(copy);
        }
    }
    // The gateway owns this bounded execution; only application-authored commands enter it.
    // Speech and movement have separate cancellation from the session-ending STOP token.
    internal sealed class RoutineExecution : IDisposable
    {
        readonly SimulatedAdapter adapter;
        readonly RoutinePlan plan;
        readonly ITrainerSpeech speech;
        readonly CancellationToken sessionToken;
        CancellationTokenSource narrationCancellation;
        Task narration;
        bool moving,disposed,resumePending;
        double announcedAt;
        int step;
        public ActionPhase Phase { get; private set; }=ActionPhase.Accepted;
        public string Code { get; private set; }="routine-accepted";
        public bool Paused { get; private set; }
        public string Message => plan.Label+": movement "+Math.Min(step+1,plan.Steps.Count)+" of "+plan.Steps.Count+". "+
            (Paused ? "Paused; resume explicitly or skip." : Code.StartsWith("routine-announcing-",StringComparison.Ordinal) ? plan.Steps[step].Announcement :
             Phase==ActionPhase.Failed ? "The break did not complete. No next movement is queued." :
             Phase==ActionPhase.Completed ? "All simulated movements completed." : "The simulated movement is active; completion is not yet confirmed.");
        public RoutineExecution(SimulatedAdapter adapter,RoutinePlan plan,ITrainerSpeech speech,CancellationToken token)
        { this.adapter=adapter; this.plan=plan; this.speech=speech; sessionToken=token; }
        void CancelNarration()
        {
            if(narrationCancellation!=null)
            {
                try { narrationCancellation.Cancel(); } catch(AggregateException) { }
                narrationCancellation.Dispose(); narrationCancellation=null;
            }
            narration=null;
        }
        public bool Pause()
        {
            if(disposed || Paused || Phase==ActionPhase.Completed || Phase==ActionPhase.Failed) return false;
            if(moving && !resumePending && !adapter.Pause()) return false;
            resumePending=false;
            Paused=true; CancelNarration(); Code="routine-paused-explicit-resume-required"; return true;
        }
        public bool Resume()
        {
            if(disposed || !Paused || !adapter.Accepting) return false;
            resumePending=moving;
            Paused=false; Code="routine-resume-announcement"; return true;
        }
        public void Poll()
        {
            if(disposed || Paused || sessionToken.IsCancellationRequested || Phase==ActionPhase.Completed || Phase==ActionPhase.Failed) return;
            if(moving && !resumePending)
            {
                if(adapter.Phase==ActionPhase.Accepted || adapter.Phase==ActionPhase.Running) return;
                if(adapter.Phase!=ActionPhase.Completed) { Phase=ActionPhase.Failed; Code="routine-child-did-not-complete"; return; }
                moving=false; step++;
                if(step==plan.Steps.Count) { Phase=ActionPhase.Completed; Code="routine-completed"; return; }
            }
            if(narration==null)
            {
                narrationCancellation=CancellationTokenSource.CreateLinkedTokenSource(sessionToken);
                announcedAt=adapter.Clock;
                try { narration=speech?.Speak((resumePending ? "We will resume this interrupted simulated movement. " : "")+plan.Steps[step].Announcement,narrationCancellation.Token) ?? Task.CompletedTask; }
                catch { narration=Task.FromException(new InvalidOperationException("Routine speech failed.")); }
                narration.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted);
                Phase=ActionPhase.Running; Code="routine-announcing-"+plan.Steps[step].Command;
                return;
            }
            if(!narration.IsCompleted)
            {
                if(adapter.Clock-announcedAt>40) { CancelNarration(); Phase=ActionPhase.Failed; Code="routine-speech-timeout"; }
                return;
            }
            if(narration.IsFaulted || narration.IsCanceled)
            { CancelNarration(); Phase=ActionPhase.Failed; Code="routine-speech-failed"; return; }
            if(adapter.Clock-announcedAt<.5) return;
            CancelNarration();
            if(resumePending)
            {
                resumePending=false;
                if(!adapter.Resume()) { Phase=ActionPhase.Failed; Code="routine-resume-rejected"; }
                else Code="routine-resumed-"+plan.Steps[step].Command;
                return;
            }
            try { moving=adapter.Execute(adapter.Context,plan.Steps[step].Command); }
            catch { adapter.Stop(); moving=false; }
            if(!moving) { Phase=ActionPhase.Failed; Code="routine-child-rejected"; }
            else Code="routine-running-"+plan.Steps[step].Command;
        }
        public void Dispose() { if(disposed) return; disposed=true; CancelNarration(); }
    }
}
