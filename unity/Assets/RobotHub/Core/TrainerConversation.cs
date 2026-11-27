using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RobotHub.Applications.Reachy;

namespace RobotHub
{
    public enum ConversationOutcome { Talk, Clarified, Refused, Completed, Rejected, Failed, ProviderFailed, Interrupted }

    public sealed class ConversationTurn
    {
        public string User { get; }
        public string Assistant { get; }
        public string Action { get; }
        public string ExerciseId { get; }
        public string RoutineId { get; }
        public int? Count { get; }
        public ConversationOutcome Outcome { get; }
        internal ConversationTurn(string user,string assistant,string action,ConversationOutcome outcome,string exerciseId=null,string routineId=null,int? count=null)
        { User=user; Assistant=assistant; Action=action; Outcome=outcome; ExerciseId=exerciseId; RoutineId=routineId; Count=count; }
    }

    // Immutable per-request view. Providers never own or mutate the session's memory.
    public sealed class ConversationSnapshot
    {
        readonly SessionContext owner;
        public IReadOnlyList<ConversationTurn> Turns { get; }
        public bool Truncated { get; }
        internal bool? ReachyCoachingOpportunity { get; }
        internal ConversationSnapshot(SessionContext owner,IEnumerable<ConversationTurn> turns,bool truncated,bool? reachyCoachingOpportunity)
        { this.owner=owner; Turns=Array.AsReadOnly(turns.ToArray()); Truncated=truncated; ReachyCoachingOpportunity=reachyCoachingOpportunity; }
        public void RequireOwner(SessionContext context)
        { if(!owner.Matches(context)) throw new ArgumentException("Conversation belongs to another session."); }
        public ConversationTurn LastMotion => Turns.LastOrDefault(t=>t.Action!=null);
        public ConversationTurn LastAttempt => Turns.LastOrDefault(t=>t.Action!=null || t.Outcome==ConversationOutcome.ProviderFailed);
        // Only locally validated action IDs/enums enter the instruction channel. Never raw dialogue text.
        internal string OutcomeSummary()
        {
            var text=new StringBuilder("Retained session exchanges: "+Turns.Count+". Older exchanges discarded: "+Truncated+".\n");
            for(int i=0;i<Turns.Count;i++)
                text.Append("Exchange ").Append(i+1).Append(": proposed action=").Append(Turns[i].Action ?? "none")
                    .Append("; initiated by=").Append(Turns[i].User==null ? "Spot" : "user")
                    .Append("; exercise id=").Append(Turns[i].ExerciseId ?? "none").Append("; routine id=").Append(Turns[i].RoutineId ?? "none")
                    .Append("; robot repetition count=").Append(Turns[i].Count?.ToString() ?? "none").Append("; verified dialogue outcome=").Append(Turns[i].Outcome).Append(".\n");
            return text.ToString();
        }
    }

    // RAM only. No serialization, files, transcript logs or provider-side conversation IDs.
    public sealed class TrainerConversation
    {
        public const string Revision="session-memory-v2-routines";
        public const int MaxTurns=6, MaxCharacters=4096;
        readonly SessionContext owner;
        readonly List<ConversationTurn> turns=new List<ConversationTurn>();
        readonly ReachyCoachingCadence reachyCoaching;
        public int Count => turns.Count;
        public int Characters { get; private set; }
        public bool Truncated { get; private set; }
        public bool Closed { get; private set; }
        public TrainerConversation(SessionContext owner)
        {
            this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
            if (owner.RobotId == "reachy" && owner.ApplicationId == "personal-trainer")
                reachyCoaching = new ReachyCoachingCadence();
        }
        public ConversationSnapshot Snapshot()
        {
            if(Closed) throw new InvalidOperationException("Conversation ended.");
            return new ConversationSnapshot(owner,turns,Truncated,reachyCoaching?.CanOffer);
        }
        internal void Record(string user,TrainerReply reply,ConversationOutcome outcome)
        {
            if(Closed) return;
            if(string.IsNullOrWhiteSpace(user) || user.Length>512) throw new ArgumentException("Invalid user turn.");
            AddTurn(user,reply,outcome);
        }
        internal void RecordTrainerAction(TrainerReply reply,ConversationOutcome outcome)
        {
            if(Closed) return;
            if(owner.RobotId!="spot" || reply?.Kind!=TrainerReplyKind.Action)
                throw new ArgumentException("A Spot trainer action is required.");
            AddTurn(null,reply,outcome);
        }
        void AddTurn(string user,TrainerReply reply,ConversationOutcome outcome)
        {
            if(reply==null ||
                string.IsNullOrWhiteSpace(reply.Text) || reply.Text.Length>600 || !Enum.IsDefined(typeof(ConversationOutcome),outcome))
                throw new ArgumentException("Invalid conversation exchange.");
            if(reply.Action!=null && !PreviewActionProfiles.For(owner).Contains(reply.Action))
                throw new ArgumentException("Unknown conversation action.");
            if(reply.ExerciseId!=null && (reply.Action!="demonstrate_exercise" || PreviewActionProfiles.Exercise(owner,reply.ExerciseId)?.RepeatEligible!=true))
                throw new ArgumentException("Unknown conversation exercise.");
            if(reply.RoutineId!=null && (reply.Action!="run_micro_break" || owner.RobotId!="reachy" || Applications.Reachy.ReachyMicroBreakCatalog.Find(reply.RoutineId)==null))
                throw new ArgumentException("Unknown conversation routine.");
            if(reply.Count.HasValue && (reply.Action!="demonstrate_pushups" || owner.RobotId!="spot" || reply.Count<1 || reply.Count>3))
                throw new ArgumentException("Invalid conversation repetitions.");
            turns.Add(new ConversationTurn(user,reply.Text,reply.Action,outcome,reply.ExerciseId,reply.RoutineId,reply.Count));
            reachyCoaching?.Observe(reply, outcome);
            Characters+=(user?.Length ?? 0)+reply.Text.Length;
            while(turns.Count>MaxTurns || Characters>MaxCharacters)
            {
                Characters-=(turns[0].User?.Length ?? 0)+turns[0].Assistant.Length;
                turns.RemoveAt(0); Truncated=true;
            }
        }
        public void Close() { turns.Clear(); Characters=0; Truncated=false; Closed=true; }
    }
}
