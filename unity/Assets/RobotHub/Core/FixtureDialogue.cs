using System;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using RobotHub.Simulation;
using RobotHub.Applications.Reachy;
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
        readonly ITrainerAdapter adapter;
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
        bool pendingOptOut;
        TrainerReply pendingReply;
        long providerStarted;
        public double LastProviderSeconds { get; private set; }
        ITrainerSpeech speech;
        Task speaking;
        bool pendingGestureSpeech;
        CancellationTokenSource speechCancellation;
        public long Revision { get; private set; }
        bool GestureBusy => (adapter as ISpeechGestureMotion)?.SpeechGestureBusy==true;
        public bool CanSubmit => !gateway.Token.IsCancellationRequested && !Speaking && !GestureBusy && !gateway.Narrating && Stage!=FixtureStage.Processing && Stage!=FixtureStage.Announcing && Stage!=FixtureStage.AwaitingResult;
        public bool Speaking => speaking!=null;
        public void AttachSpeech(ITrainerSpeech output)
        {
            if(Busy || gateway.Token.IsCancellationRequested) throw new InvalidOperationException("Speech requires an idle active dialogue.");
            speech=output;
            gateway.AttachSpeech(output);
        }
        void Speak(string text,bool withGestures=false)
        {
            if(speech==null) return;
            CancelSpeech(); speechCancellation=CancellationTokenSource.CreateLinkedTokenSource(gateway.Token);
            pendingGestureSpeech=withGestures && adapter is ISpeechGestureMotion;
            try {
                speaking=(withGestures && speech is SessionVoice voice ? voice.SpeakWithGestures(text,speechCancellation.Token) :
                    speech.Speak(text,speechCancellation.Token)) ?? Task.FromException(new InvalidOperationException());
            }
            catch { speaking=Task.FromException(new InvalidOperationException("Speech could not start.")); }
            speaking.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted);
        }
        public TrainerConversation Conversation { get; }
        public FixtureStage Stage { get; private set; } = FixtureStage.Ready;
        internal TrainerReplyKind? LastReplyKind { get; private set; }
        internal string LastReplyAction { get; private set; }
        internal string LastReplyExerciseId { get; private set; }
        internal string LastReplyRoutineId { get; private set; }
        internal int? LastReplyCount { get; private set; }
        internal string LastFailureCode { get; private set; }
        internal bool ProviderPending => response!=null && !response.IsCompleted;
        public string Message { get; private set; } = "Local phrase fixture: try hello, demo, just talk, easier or stop. No AI or audio.";
        public bool Busy => Speaking || Stage==FixtureStage.Processing || Stage==FixtureStage.Announcing || Stage==FixtureStage.AwaitingResult || Stage==FixtureStage.Acting;
        public FixtureDialogue(ITrainerAdapter adapter,CommandGateway gateway,ProposalInbox inbox,ITrainerProvider provider=null)
        {
            this.adapter=adapter; this.gateway=gateway; this.inbox=inbox;
            gateway.EnableSegmentNarration();
            Conversation=new TrainerConversation(adapter.Context);
            this.provider=provider ?? new LocalTrainerProvider();
            providerTimeout=this.provider is OpenAiTrainerProvider ? 25 : 5;
            if(this.provider is OpenAiTrainerProvider) Message="Live OpenAI: sends current text and recent session turns. STOP clears session memory.";
            LocalTrainerProvider.Prompt(adapter.Context); // Fail explicitly if the packaged app profile is missing.
            gateway.Token.Register(()=> { Revision++; Conversation.Close(); pendingUser=null; pendingReply=null; announcement=null; CancelRequest(); CancelSpeech(); pending=null; response=null; Stage=FixtureStage.Cancelled; Message="Cancelled. Session memory cleared. Start a new session to continue."; });
        }
        void CancelSpeech()
        {
            if(speechCancellation!=null)
            {
                try { speechCancellation.Cancel(); } catch(AggregateException) { }
                speechCancellation.Dispose(); speechCancellation=null;
            }
            speaking=null;
            pendingGestureSpeech=false;
        }
        public bool Control(string intent)
        {
            if(gateway.Token.IsCancellationRequested) return false;
            Revision++;
            if(intent=="pace-slow" || intent=="pace-normal")
            {
                var paceResult=gateway.Submit(gateway.Proposal("set_pace",pace:intent=="pace-slow" ? "slow" : "normal"));
                Message=paceResult.Phase==ActionPhase.Completed ? "Walking pace changed. A paused action still needs explicit Resume." : "Pace change refused.";
                return paceResult.Phase==ActionPhase.Completed;
            }
            if(intent=="pause" && (Stage==FixtureStage.Processing || Stage==FixtureStage.Announcing || Stage==FixtureStage.AwaitingResult || GestureBusy || Speaking && pendingGestureSpeech))
            {
                Control("skip");
                Message="Paused. The pending request was discarded; choose a new action explicitly to continue.";
                return true;
            }
            if(intent=="pause" || intent=="resume")
            {
                var result=gateway.Submit(gateway.Proposal(intent));
                Message=result.Phase==ActionPhase.Completed ? (intent=="pause" ? "Paused. Resume explicitly or skip; no automatic restart." : "Resume requested; readiness and narration precede further motion.") : "Control refused: "+result.Code;
                return result.Phase==ActionPhase.Completed;
            }
            CancelRequest(); CancelSpeech(); pending=null; response=null; inbox.DiscardPending();
            if(pendingUser!=null) Remember(ConversationOutcome.Interrupted);
            gateway.Interrupt(); Stage=FixtureStage.Completed;
            Message="Skipped. Partial activity discarded; no next movement queued. You can choose another action or just talk.";
            return true;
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
            if(string.IsNullOrWhiteSpace(text) || text.Length>512) return false;
            string intent=text.Trim().TrimEnd('.','!','?').Trim().ToLowerInvariant();
            bool justTalk=intent=="just talk" || intent=="let's just talk";
            bool localOptOut=justTalk || intent=="no thanks" || intent=="done" || intent=="finished" || intent=="i'm done";
            if(intent=="stop") { inbox.PriorityStop(); return true; }
            if(intent=="pause" || intent=="resume" || intent=="skip") return Control(intent);
            if(gateway.Token.IsCancellationRequested) return false;
            if(GestureBusy && !Speaking) return false;
            if(adapter is IPaceControl && (Stage==FixtureStage.Acting || gateway.RoutinePaused || adapter.State==ActivityState.Executing) &&
                (intent=="slower" || intent=="slow pace" || intent=="normal pace"))
                return Control(intent=="normal pace" ? "pace-normal" : "pace-slow");
            if(Busy || adapter.State!=ActivityState.Idle || gateway.Narrating)
            {
                // An explicit replacement/refusal abandons both current work and future steps.
                // Other requests while a provider/announcement is pending are not queued.
                if(localOptOut || intent=="easier" || intent=="another") Control("skip");
                else if(Stage==FixtureStage.Acting && !Speaking && !gateway.Narrating) Control("skip");
                else return false;
            }
            Revision++;
            request=Guid.NewGuid(); elapsed=0;
            LastReplyKind=null; LastReplyAction=null; LastReplyExerciseId=null; LastReplyRoutineId=null; LastReplyCount=null; LastFailureCode=null;
            pendingUser=text; pendingReply=null; pendingOptOut=localOptOut && !justTalk;
            providerStarted=System.Diagnostics.Stopwatch.GetTimestamp();
            CancelRequest(); requestCancellation=new CancellationTokenSource();
            try
            {
                var localReply=localOptOut
                    ? adapter.Context.RobotId=="reachy"
                        ? new TrainerReply(TrainerReplyKind.Talk, LocalTrainerProvider.ReachyOptOut(justTalk), ReachyConversationTopic.OptOut)
                        : new TrainerReply(TrainerReplyKind.Talk, "We can just talk or end here. I cannot observe your posture, repetitions or fitness. No exercise is queued.")
                    : ReachyFollowup(intent);
                response=localReply!=null ? Task.FromResult(localReply) :
                    provider.Respond(adapter.Context,text,requestCancellation.Token,Conversation.Snapshot());
                response?.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted);
            }
            catch(Exception e) { LastFailureCode=OpenAiTrainerProvider.FailureCode(e); CancelRequest(); Remember(ConversationOutcome.ProviderFailed); Stage=FixtureStage.Refused; Message="Provider failed ("+LastFailureCode+"); no movement requested."; return false; }
            Stage=FixtureStage.Processing; Message="Preparing the trainer response…"; return true;
        }
        TrainerReply ReachyFollowup(string intent)
        {
            if(!(adapter is IExerciseSession reachy)) return null;
            if(IsRepeatRequest(intent))
                return new TrainerReply(TrainerReplyKind.Action,"Let's go through that one again.","repeat_last");
            if(intent!="easier" && intent!="another") return null;

            string previous=reachy.LastCompletedExerciseId;
            if(previous==null)
                return new TrainerReply(TrainerReplyKind.Clarify,"Which movement did you have in mind?");
            string choice=intent=="easier" ? "elbow-preset" : previous=="shoulder_mobility" ? "alternating_elbows" : "shoulder_mobility";
            return new TrainerReply(TrainerReplyKind.Action,"Let's try this one.","demonstrate_exercise",choice);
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
                CancelSpeech();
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
                    (reply.Action=="demonstrate_exercise" ? PreviewActionProfiles.Exercise(adapter.Context,reply.ExerciseId)?.RepeatEligible!=true : reply.ExerciseId!=null) ||
                    (reply.Action=="run_micro_break" ? adapter.Context.RobotId!="reachy" || Applications.Reachy.ReachyMicroBreakCatalog.Find(reply.RoutineId)==null : reply.RoutineId!=null) ||
                    (reply.Action=="demonstrate_pushups" ? adapter.Context.RobotId!="spot" || !reply.Count.HasValue || reply.Count<1 || reply.Count>3 : reply.Count!=null))
                { LastFailureCode="invalid-proposal"; Remember(ConversationOutcome.ProviderFailed); Stage=FixtureStage.Refused; Message="Invalid provider response; no movement requested."; return; }
                var reachy=adapter as IExerciseSession;
                if(reachy==null && IsUnqualifiedFollowup(pendingUser))
                    reply=new TrainerReply(TrainerReplyKind.Clarify,"Please name the exercise or preview you want; I will not choose a variation automatically.");
                if(reply.Action=="repeat_last" && reachy?.LastCompletedExerciseId==null)
                    reply=new TrainerReply(TrainerReplyKind.Clarify,reachy!=null ? "We haven't finished a movement yet. Want to start with an elbow bend?" :
                        "There is no fully completed exercise to repeat in this session. Please choose an exercise first.");
                if(reply.Kind==TrainerReplyKind.Action)
                    reply=new TrainerReply(reply.Kind,PreviewActionProfiles.Announcement(adapter.Context,reply.Action,reply.ExerciseId,reply.RoutineId,reply.Count),reply.Action,reply.ExerciseId,reply.RoutineId,reply.Count);
                LastReplyKind=reply.Kind; LastReplyAction=reply.Action; LastReplyExerciseId=reply.ExerciseId;
                LastReplyRoutineId=reply.RoutineId; LastReplyCount=reply.Count;
                pendingReply=reply;
                if(reply.Kind!=TrainerReplyKind.Action)
                {
                    Remember(reply.Kind==TrainerReplyKind.Talk ? ConversationOutcome.Talk : reply.Kind==TrainerReplyKind.Clarify ? ConversationOutcome.Clarified : ConversationOutcome.Refused);
                    Stage=reply.Kind==TrainerReplyKind.Talk ? FixtureStage.Completed : FixtureStage.Refused; Message=reply.Text;
                    Speak(Message,withGestures:reply.Kind==TrainerReplyKind.Talk && !pendingOptOut); return;
                }
                var c=adapter.Context;
                pending=JsonUtility.ToJson(new Proposal { requestId=request.ToString("D"),generation=c.Generation.ToString("D"),
                    robot=c.RobotId,application=c.ApplicationId,instance=c.InstanceId,backend=c.Backend==Backend.Hardware ? "hardware" : "simulated",action=reply.Action });
                if(reply.ExerciseId!=null) pending=pending.Replace("\"parameters\":{}","\"parameters\":{\"id\":"+OpenAiTrainerProvider.Quote(reply.ExerciseId)+"}");
                if(reply.RoutineId!=null) pending=pending.Replace("\"parameters\":{}","\"parameters\":{\"id\":"+OpenAiTrainerProvider.Quote(reply.RoutineId)+"}");
                if(reply.Count.HasValue) pending=pending.Replace("\"parameters\":{}","\"parameters\":{\"count\":"+reply.Count.Value+"}");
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
                if(result.Phase==ActionPhase.Completed)
                {
                    string action=pendingReply?.Action;
                    Remember(ConversationOutcome.Completed);
                    Stage=FixtureStage.Completed;
                    Message=adapter.Context.RobotId=="reachy" ? Applications.Reachy.ReachyExerciseCatalog.Completion(action) :
                        adapter.Context.Backend==Backend.Hardware ? "Robot feedback confirmed completion." : "The simulated preview completed.";
                    Speak(Message);
                }
                else if(result.Phase==ActionPhase.Accepted || result.Phase==ActionPhase.Running)
                { Stage=FixtureStage.Acting; Message=gateway.RoutineMessage.Length>0 ? gateway.RoutineMessage : "The requested action is active; completion is not yet confirmed. You can pause, skip, replace it or just talk."; }
                else
                {
                    bool rejected=result.Phase==ActionPhase.Rejected;
                    Remember(rejected ? ConversationOutcome.Rejected : ConversationOutcome.Failed);
                    Stage=FixtureStage.Refused;
                    Message="The preview did not complete: "+result.Code;
                    Speak(adapter.Context.RobotId=="reachy" ?
                        (rejected ? "I couldn't start that movement." : "I couldn't finish that movement.") : Message);
                }
            }
        }
    }
}
