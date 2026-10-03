using System;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public enum FixtureStage { Ready, Processing, Announcing, AwaitingResult, Acting, Completed, Refused, Cancelled }
    // Session-owned text dialogue for fixture/live providers; no microphone or synthesized audio.
    public sealed class FixtureDialogue
    {
        [Serializable] sealed class Parameters { }
        [Serializable] sealed class Proposal
        {
            public int version=1;
            public string requestId, generation, robot, application, instance, backend="simulated", action;
            public Parameters parameters=new Parameters();
        }
        readonly SimulatedAdapter adapter;
        readonly CommandGateway gateway;
        readonly ProposalInbox inbox;
        readonly ITrainerProvider provider;
        Task<TrainerReply> response;
        CancellationTokenSource requestCancellation;
        string announcement;
        readonly double providerTimeout;
        Guid request;
        double elapsed;
        string pending;
        string pendingUser;
        TrainerReply pendingReply;
        long providerStarted;
        public double LastProviderSeconds { get; private set; }
        ITrainerSpeech speech;
        Task speaking;
        public bool Speaking => speaking!=null;
        public void AttachSpeech(ITrainerSpeech output)
        {
            if(Busy || gateway.Token.IsCancellationRequested) throw new InvalidOperationException("Speech requires an idle active dialogue.");
            speech=output;
        }
        void Speak(string text)
        {
            if(speech==null) return;
            try { speaking=speech.Speak(text,gateway.Token) ?? Task.FromException(new InvalidOperationException()); }
            catch { speaking=Task.FromException(new InvalidOperationException("Speech could not start.")); }
            speaking.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted);
        }
        public TrainerConversation Conversation { get; }
        public FixtureStage Stage { get; private set; } = FixtureStage.Ready;
        internal TrainerReplyKind? LastReplyKind { get; private set; }
        internal string LastReplyAction { get; private set; }
        internal string LastReplyExerciseId { get; private set; }
        internal string LastFailureCode { get; private set; }
        internal bool ProviderPending => response!=null && !response.IsCompleted;
        public string Message { get; private set; } = "Local phrase fixture: try hello, demo, just talk, easier or stop. No AI or audio.";
        public bool Busy => Speaking || Stage==FixtureStage.Processing || Stage==FixtureStage.Announcing || Stage==FixtureStage.AwaitingResult || Stage==FixtureStage.Acting;
        public FixtureDialogue(SimulatedAdapter adapter,CommandGateway gateway,ProposalInbox inbox,ITrainerProvider provider=null)
        {
            this.adapter=adapter; this.gateway=gateway; this.inbox=inbox;
            Conversation=new TrainerConversation(adapter.Context);
            this.provider=provider ?? new LocalTrainerProvider();
            providerTimeout=this.provider is OpenAiTrainerProvider ? 25 : 5;
            if(this.provider is OpenAiTrainerProvider) Message="Live OpenAI: sends current text and recent session turns. Simulation only; STOP clears memory.";
            LocalTrainerProvider.Prompt(adapter.Context); // Fail explicitly if the packaged app profile is missing.
            gateway.Token.Register(()=> { Conversation.Close(); pendingUser=null; pendingReply=null; announcement=null; CancelRequest(); pending=null; response=null; speaking=null; Stage=FixtureStage.Cancelled; Message="Cancelled. Session memory cleared. Start a new simulation to continue."; });
        }
        void Remember(ConversationOutcome outcome)
        {
            if(pendingUser!=null)
                Conversation.Record(pendingUser,pendingReply ?? new TrainerReply(TrainerReplyKind.Refuse,"No valid provider response; no movement dispatched."),outcome);
            pendingUser=null; pendingReply=null; announcement=null;
        }
        void CancelRequest()
        {
            if(requestCancellation==null) return;
            try { requestCancellation.Cancel(); } catch(AggregateException) { }
            requestCancellation.Dispose(); requestCancellation=null;
        }
        public bool Submit(string text)
        {
            // Stop recognition is an exact text fixture, not speech recognition or an LLM decision.
            if(string.Equals(text?.Trim(),"stop",StringComparison.OrdinalIgnoreCase)) { inbox.PriorityStop(); return true; }
            if(gateway.Token.IsCancellationRequested || Busy || adapter.State!=ActivityState.Idle) return false;
            if(string.IsNullOrWhiteSpace(text) || text.Length>512) return false;
            request=Guid.NewGuid(); elapsed=0;
            LastReplyKind=null; LastReplyAction=null; LastReplyExerciseId=null; LastFailureCode=null;
            pendingUser=text; pendingReply=null;
            providerStarted=System.Diagnostics.Stopwatch.GetTimestamp();
            CancelRequest(); requestCancellation=new CancellationTokenSource();
            try
            {
                response=provider.Respond(adapter.Context,text,requestCancellation.Token,Conversation.Snapshot());
                response?.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted);
            }
            catch(Exception e) { LastFailureCode=OpenAiTrainerProvider.FailureCode(e); CancelRequest(); Remember(ConversationOutcome.ProviderFailed); Stage=FixtureStage.Refused; Message="Provider failed ("+LastFailureCode+"); no movement requested."; return false; }
            Stage=FixtureStage.Processing; Message="Preparing the trainer response…"; return true;
        }
        internal static bool IsRepeatRequest(string text)
        {
            var value=(text ?? "").Trim().TrimEnd('.', '!', '?').Trim().ToLowerInvariant();
            return value=="again" || value=="repeat" || value=="repeat that" || value=="repeat last" || value=="show that again";
        }
        internal static bool IsUnqualifiedFollowup(string text)
        {
            var value=(text ?? "").Trim().TrimEnd('.', '!', '?').Trim().ToLowerInvariant();
            return value=="again" || value=="repeat" || value=="another" || value=="easier";
        }
        public void Tick(double seconds)
        {
            if(double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds<0) throw new ArgumentOutOfRangeException(nameof(seconds));
            gateway.Poll();
            if(gateway.Token.IsCancellationRequested) return;
            if(speaking!=null)
            {
                if(!speaking.IsCompleted) return;
                bool failed=speaking.IsFaulted || speaking.IsCanceled;
                speaking=null;
                if(failed)
                {
                    if(Stage==FixtureStage.Announcing)
                    {
                        pending=null; Remember(ConversationOutcome.Failed); Stage=FixtureStage.Refused;
                        Message="Speech output failed; movement was not dispatched. Use STOP or start a new session.";
                    }
                    else Message+=" Speech output failed; read the displayed feedback.";
                    return;
                }
            }
            elapsed+=seconds;
            if(Stage==FixtureStage.Processing && elapsed>=.4)
            {
                if(response==null || response.IsCanceled || response.IsFaulted || elapsed>=providerTimeout)
                {
                    LastFailureCode=response?.IsFaulted==true ? OpenAiTrainerProvider.FailureCode(response.Exception) : "cancelled-or-timeout";
                    CancelRequest(); response=null; Stage=FixtureStage.Refused;
                    Remember(ConversationOutcome.ProviderFailed);
                    Message="Provider failed ("+LastFailureCode+"); no movement requested."; return;
                }
                if(!response.IsCompleted) return;
                var reply=response.Result; response=null;
                LastProviderSeconds=(System.Diagnostics.Stopwatch.GetTimestamp()-providerStarted)/(double)System.Diagnostics.Stopwatch.Frequency;
                requestCancellation.Dispose(); requestCancellation=null;
                if(reply==null || !Enum.IsDefined(typeof(TrainerReplyKind),reply.Kind) || string.IsNullOrWhiteSpace(reply.Text) || reply.Text.Length>600 ||
                    (reply.Kind==TrainerReplyKind.Action ? !gateway.Capabilities.Contains(reply.Action) || (reply.Action=="set_pace" || reply.Action=="go_to_station" || reply.Action=="run_walk_round") : reply.Action!=null) ||
                    (reply.Action=="demonstrate_exercise" ? PreviewActionProfiles.Exercise(adapter.Context,reply.ExerciseId)?.RepeatEligible!=true : reply.ExerciseId!=null))
                { LastFailureCode="invalid-proposal"; Remember(ConversationOutcome.ProviderFailed); Stage=FixtureStage.Refused; Message="Invalid provider response; no movement requested."; return; }
                var reachy=adapter as IExerciseSession;
                if(reachy!=null && IsRepeatRequest(pendingUser))
                    reply=new TrainerReply(TrainerReplyKind.Action,"Repeat request.","repeat_last");
                else if(IsUnqualifiedFollowup(pendingUser))
                    reply=new TrainerReply(TrainerReplyKind.Clarify,"Please name the exercise or preview you want; I will not choose a variation automatically.");
                if(reply.Action=="repeat_last" && reachy?.LastCompletedExerciseId==null)
                    reply=new TrainerReply(TrainerReplyKind.Clarify,"There is no fully completed exercise to repeat in this session. Please choose an exercise first.");
                if(reply.Kind==TrainerReplyKind.Action)
                    reply=new TrainerReply(reply.Kind,PreviewActionProfiles.Announcement(adapter.Context,reply.Action,reply.ExerciseId),reply.Action,reply.ExerciseId);
                LastReplyKind=reply.Kind; LastReplyAction=reply.Action; LastReplyExerciseId=reply.ExerciseId;
                pendingReply=reply;
                if(reply.Kind!=TrainerReplyKind.Action)
                {
                    Remember(reply.Kind==TrainerReplyKind.Talk ? ConversationOutcome.Talk : reply.Kind==TrainerReplyKind.Clarify ? ConversationOutcome.Clarified : ConversationOutcome.Refused);
                    Stage=reply.Kind==TrainerReplyKind.Talk ? FixtureStage.Completed : FixtureStage.Refused; Message=reply.Text; Speak(Message); return;
                }
                var c=adapter.Context;
                pending=JsonUtility.ToJson(new Proposal { requestId=request.ToString("D"),generation=c.Generation.ToString("D"),
                    robot=c.RobotId,application=c.ApplicationId,instance=c.InstanceId,action=reply.Action });
                if(reply.ExerciseId!=null) pending=pending.Replace("\"parameters\":{}","\"parameters\":{\"id\":"+OpenAiTrainerProvider.Quote(reply.ExerciseId)+"}");
                announcement=reply.Text;
                Stage=FixtureStage.Announcing; elapsed=0;
                Message=announcement;
                Speak(Message);
            }
            else if(Stage==FixtureStage.Announcing && elapsed>=.5)
            {
                bool queued=inbox.Enqueue(pending); pending=null;
                if(!queued) Remember(ConversationOutcome.Rejected);
                Stage=queued ? FixtureStage.AwaitingResult : FixtureStage.Refused;
                Message=queued ? "Waiting for validated command feedback…" : "Command queue refused the response.";
            }
            if(Stage==FixtureStage.AwaitingResult || Stage==FixtureStage.Acting)
            {
                var result=gateway.FindResult(request);
                if(result==null) return;
                if(result.Phase==ActionPhase.Completed) { Remember(ConversationOutcome.Completed); Stage=FixtureStage.Completed; Message="The simulated preview completed."; Speak(Message); }
                else if(result.Phase==ActionPhase.Accepted || result.Phase==ActionPhase.Running)
                { Stage=FixtureStage.Acting; Message="The simulated preview is active; completion is not yet confirmed."; }
                else { Remember(result.Phase==ActionPhase.Rejected ? ConversationOutcome.Rejected : ConversationOutcome.Failed); Stage=FixtureStage.Refused; Message="The preview did not complete: "+result.Code; Speak(Message); }
            }
        }
    }
}
