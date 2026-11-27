using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Hardware;
using RobotHub.Simulation;

namespace RobotHub
{
    public sealed class CommandResult
    {
        public readonly int Version = 1;
        public readonly Guid Request, Generation;
        public readonly ActionPhase Phase;
        public readonly string Code;
        public CommandResult(Guid request, Guid generation, ActionPhase phase, string code)
        { Request=request; Generation=generation; Phase=phase; Code=code; }
    }
    public sealed class CommandGateway
    {
        readonly ITrainerAdapter adapter;
        readonly IReadOnlyCollection<string> allowed;
        readonly Dictionary<Guid, CommandResult> results = new Dictionary<Guid, CommandResult>();
        readonly Dictionary<Guid,string> payloads = new Dictionary<Guid,string>();
        readonly Queue<string> events = new Queue<string>();
        readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        Guid active;
        bool stopped;
        RoutineExecution routine;
        ITrainerSpeech speech;
        bool narratedSteps;
        public void EnableSegmentNarration() { narratedSteps=true; }
        CancellationTokenSource stepCancellation;
        Task stepSpeech;
        double stepAnnouncedAt;
        bool resumeAfterSpeech;
        public string RoutineMessage => routine?.Message ?? (stepSpeech!=null ? "Announcing the next segment." : "");
        public bool RoutinePaused => routine?.Paused==true || adapter.State==ActivityState.Paused;
        public bool Executing => adapter.State==ActivityState.Executing;
        public bool Narrating => stepSpeech!=null || (routine!=null && adapter.State==ActivityState.Idle && !routine.Paused);
        public void AttachSpeech(ITrainerSpeech output) { speech=output; }
        public CancellationToken Token => cancellation.Token;
        public IReadOnlyCollection<string> Capabilities => Array.AsReadOnly(adapter.Commands.Select(c=>c.Id)
            .Concat(adapter is IWalkingSession ? new[]{"go_to_station","run_walk_round","pace-slow","pace-normal"}:Array.Empty<string>())
            .Concat(adapter is IExerciseSession ? new[]{"demonstrate_exercise","run_micro_break"}:Array.Empty<string>())
            .Concat(adapter is ISequencedSimulation ? new[]{"demonstrate_pushups"}:Array.Empty<string>())
            .Concat(new[]{"pause","resume","stop"}).Concat(adapter is IPaceControl ? new[]{"set_pace"} : Array.Empty<string>()).Where(allowed.Contains).ToArray());
        public string[] Events => events.ToArray();
        public CommandResult FindResult(Guid id) { Poll(); return results.TryGetValue(id,out var result) ? result : null; }
        public CommandGateway(ITrainerAdapter adapter)
        { this.adapter=adapter ?? throw new ArgumentNullException(nameof(adapter)); allowed=PreviewActionProfiles.For(adapter.Context); }
        public Dictionary<string,object> Proposal(string action, Guid? request=null, string pace=null,string exerciseId=null,string station=null,int? count=null,string routineId=null) => new Dictionary<string,object> {
            ["version"]=1, ["requestId"]=(request ?? Guid.NewGuid()).ToString("D"),
            ["generation"]=adapter.Context.Generation.ToString("D"), ["robot"]=adapter.Context.RobotId,
            ["application"]=adapter.Context.ApplicationId, ["instance"]=adapter.Context.InstanceId,
            ["backend"]=adapter.Context.Backend==Backend.Hardware ? "hardware" : "simulated", ["action"]=action,
            ["parameters"]=routineId!=null ? new Dictionary<string,object>{{"id",routineId}} : station!=null ? new Dictionary<string,object>{{"id",station}} : count.HasValue ? new Dictionary<string,object>{{"count",count.Value}} : exerciseId!=null ? new Dictionary<string,object>{{"id",exerciseId}} : pace==null ? new Dictionary<string,object>() : new Dictionary<string,object>{{"level",pace}}
        };
        CommandResult Result(Guid id, ActionPhase phase, string code, bool remember=false)
        {
            var value=new CommandResult(id,adapter.Context.Generation,phase,code);
            if(remember) results[id]=value;
            // Only fixed codes, opaque IDs and local model time; never input text or credentials.
            if(events.Count==128) events.Dequeue();
            events.Enqueue(adapter.Clock.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" "+id.ToString("N")+" "+code);
            return value;
        }
        public void Poll()
        {
            if(adapter is HardwareTrainerAdapter hardware && (hardware.WaitingForSpotTelemetry || hardware.WaitingForTelemetryStand)) return;
            if(routine!=null)
            {
                routine.Poll();
                results[active]=new CommandResult(active,adapter.Context.Generation,routine.Phase,routine.Code);
                if(routine.Phase==ActionPhase.Completed || routine.Phase==ActionPhase.Failed)
                {
                    if(routine.Phase==ActionPhase.Failed) adapter.Skip();
                    routine.Dispose(); routine=null; active=Guid.Empty;
                }
                if(!adapter.Accepting && !stopped) Stop();
                return;
            }
            if(active!=Guid.Empty && adapter is ISequencedSimulation sequence && ((sequence.WaitingForAnnouncement && adapter.State!=ActivityState.Paused) || resumeAfterSpeech))
            {
                if(stepSpeech==null)
                {
                    stepCancellation=CancellationTokenSource.CreateLinkedTokenSource(Token); stepAnnouncedAt=adapter.Clock;
                    try { stepSpeech=speech?.Speak((resumeAfterSpeech ? "Let's pick up here. " : "")+sequence.StepAnnouncement,stepCancellation.Token) ?? Task.CompletedTask; }
                    catch { stepSpeech=Task.FromException(new InvalidOperationException()); }
                    stepSpeech.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted);
                }
                if(stepSpeech.IsCompleted)
                {
                    if(stepSpeech.IsFaulted || stepSpeech.IsCanceled)
                    { Interrupt("segment-speech-failed"); return; }
                    if(adapter.Clock-stepAnnouncedAt>=.5)
                    {
                        CancelStepSpeech();
                        if(resumeAfterSpeech)
                        {
                            resumeAfterSpeech=false;
                            if(!adapter.Resume() || sequence.WaitingForAnnouncement && !sequence.ReleaseAnnouncedStep())
                            { Interrupt("resume-readiness-failed"); return; }
                        }
                        else if(!sequence.ReleaseAnnouncedStep()) { Interrupt("segment-release-rejected"); return; }
                    }
                }
                else if(adapter.Clock-stepAnnouncedAt>40) { Interrupt("segment-speech-timeout"); return; }
            }
            if(active!=Guid.Empty)
            {
                results[active]=new CommandResult(active,adapter.Context.Generation,adapter.Phase,"adapter-feedback");
                if(adapter.Phase==ActionPhase.Completed || adapter.Phase==ActionPhase.Failed || adapter.Phase==ActionPhase.Interrupted) active=Guid.Empty;
            }
            if(!adapter.Accepting && !stopped) Stop();
        }
        void CancelStepSpeech()
        {
            if(stepCancellation!=null)
            {
                try { stepCancellation.Cancel(); } catch(AggregateException) { }
                stepCancellation.Dispose(); stepCancellation=null;
            }
            stepSpeech=null;
        }
        internal void SuspendPendingResume()
        {
            CancelStepSpeech();
            resumeAfterSpeech=false;
        }
        public bool Interrupt(string code="skipped")
        {
            if(stopped) return false;
            routine?.Dispose(); routine=null; CancelStepSpeech(); resumeAfterSpeech=false;
            if(active!=Guid.Empty) Result(active,code=="skipped" ? ActionPhase.Interrupted : ActionPhase.Failed,code,true);
            active=Guid.Empty;
            if(!adapter.Accepting) { Stop(); return false; }
            return adapter.Skip();
        }
        public void Stop()
        {
            if(stopped) return;
            stopped=true; // Invalidate first; callback failures cannot suppress stop.
            routine?.Dispose(); routine=null; CancelStepSpeech(); resumeAfterSpeech=false;
            try { cancellation.Cancel(); }
            catch(AggregateException) { Result(Guid.Empty,ActionPhase.Failed,"cancellation-callback-failed"); }
            finally
            {
                adapter.Stop();
                if(active!=Guid.Empty) Result(active,ActionPhase.Interrupted,"stopped",true);
                active=Guid.Empty;
            }
        }
        public CommandResult Submit(IDictionary<string,object> proposal)
        {
            Poll();
            var required=new[]{"version","requestId","generation","robot","application","instance","backend","action","parameters"};
            if(proposal==null || proposal.Count!=required.Length || required.Any(k=>!proposal.ContainsKey(k)))
                return Result(Guid.Empty,ActionPhase.Rejected,"invalid-fields");
            if(!(proposal["requestId"] is string request) || !Guid.TryParseExact(request,"D",out var id) || id==Guid.Empty)
                return Result(Guid.Empty,ActionPhase.Rejected,"invalid-request");
            var context=adapter.Context;
            if(!(proposal["version"] is int version) || version!=1 ||
                !Equals(proposal["generation"],context.Generation.ToString("D")) ||
                !Equals(proposal["robot"],context.RobotId) || !Equals(proposal["application"],context.ApplicationId) ||
                !Equals(proposal["instance"],context.InstanceId) || !Equals(proposal["backend"],context.Backend==Backend.Hardware ? "hardware" : "simulated"))
                return Result(id,ActionPhase.Rejected,"invalid-context");
            if(!(proposal["action"] is string action) || !Capabilities.Contains(action) ||
                !(proposal["parameters"] is IDictionary<string,object> parameters))
                return Result(id,ActionPhase.Rejected,"unsupported-action");
            bool validParameters=parameters.Count==0;
            if(action=="demonstrate_exercise")
                validParameters=parameters.Count==1 && parameters.TryGetValue("id",out var exercise) && exercise is string exerciseId &&
                    PreviewActionProfiles.Exercise(context,exerciseId)?.RepeatEligible==true;
            else if(action=="run_micro_break")
                validParameters=parameters.Count==1 && parameters.TryGetValue("id",out var routineValue) && routineValue is string routineId &&
                    Applications.Reachy.ReachyMicroBreakCatalog.Find(routineId)!=null;
            else if(action=="go_to_station")
                validParameters=parameters.Count==1 && parameters.TryGetValue("id",out var station) && station is string stationId &&
                    (stationId=="LEFT" || stationId=="CENTER" || stationId=="RIGHT");
            else if(action=="run_walk_round" || action=="demonstrate_pushups")
                validParameters=parameters.Count==1 && parameters.TryGetValue("count",out var rounds) && rounds is int count && count>=1 && count<=3;
            else if(action=="set_pace")
                validParameters=parameters.Count==1 && parameters.TryGetValue("level",out var level) && level is string text && (text=="slow" || text=="normal");
            if(!validParameters) return Result(id,ActionPhase.Rejected,"invalid-parameters");
            if(action=="stop") { Stop(); return Result(id,ActionPhase.Interrupted,"stopped"); }
            string fingerprint=action+(action=="set_pace" ? ":"+(string)parameters["level"] : (action=="demonstrate_exercise" || action=="go_to_station" || action=="run_micro_break") ? ":"+(string)parameters["id"] : (action=="run_walk_round" || action=="demonstrate_pushups") ? ":"+parameters["count"] : "");
            if(results.TryGetValue(id,out var prior)) return payloads[id]==fingerprint ? prior : Result(id,ActionPhase.Rejected,"request-id-conflict");
            if(stopped || !adapter.Accepting) return Result(id,ActionPhase.Rejected,"session-ended");
            if(results.Count>=256) return Result(id,ActionPhase.Rejected,"session-request-limit");
            payloads[id]=fingerprint;
            bool accepted;
            if(action=="pause")
            {
                bool wasResuming=resumeAfterSpeech; CancelStepSpeech(); resumeAfterSpeech=false;
                accepted=routine!=null ? routine.Pause() : wasResuming && adapter.State==ActivityState.Paused || adapter.Pause();
            }
            else if(action=="resume")
            {
                if(resumeAfterSpeech) accepted=false;
                else if(routine!=null) accepted=routine.Resume();
                else if(narratedSteps && adapter is ISequencedSimulation && adapter.State==ActivityState.Paused && active!=Guid.Empty && !resumeAfterSpeech)
                { resumeAfterSpeech=true; accepted=true; }
                else accepted=adapter.Resume();
            }
            else if(action=="pace-slow" || action=="pace-normal") accepted=((IPaceControl)adapter).SetPace(action=="pace-slow" ? "slow":"normal");
            else if(action=="set_pace") accepted=((IPaceControl)adapter).SetPace((string)parameters["level"]);
            else
            {
                if(active!=Guid.Empty || routine!=null) return Result(id,ActionPhase.Rejected,"activity-in-progress",true);
                if(action=="run_micro_break")
                {
                    if(adapter.State!=ActivityState.Idle) return Result(id,ActionPhase.Rejected,"adapter-rejected",true);
                    routine=new RoutineExecution(adapter,Applications.Reachy.ReachyMicroBreakCatalog.Find((string)parameters["id"]),speech,Token);
                    active=id; return Result(id,ActionPhase.Accepted,"routine-accepted",true);
                }
                // Reserve ID before dispatch; an ambiguous exception must never retry movement.
                Result(id,ActionPhase.Accepted,"dispatching",true);
                string command=action=="demonstrate_exercise" ? (string)parameters["id"] :
                    action=="go_to_station" ? ((string)parameters["id"]).ToLowerInvariant() :
                    action=="run_walk_round" ? "walk-"+parameters["count"] :
                    action=="demonstrate_pushups" ? "pushups-"+parameters["count"] : action;
                if(narratedSteps && adapter is ISequencedSimulation narrated) narrated.EnableStepAnnouncements();
                try { accepted=adapter.Execute(context,command); }
                catch { Stop(); return Result(id,ActionPhase.Failed,"ambiguous-dispatch",true); }
                if(accepted) active=id;
                return Result(id,accepted ? ActionPhase.Accepted : ActionPhase.Rejected,accepted ? "accepted" : "adapter-rejected",true);
            }
            return Result(id,accepted ? ActionPhase.Completed : ActionPhase.Rejected,accepted ? "control-applied" : "adapter-rejected",true);
        }
    }
}
