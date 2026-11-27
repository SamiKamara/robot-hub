using System;

namespace RobotHub.Applications.Reachy
{
    internal enum ReachyConversationTopic { Unclassified, Training, OffTopic, OptOut, Neutral }

    // State belongs to one Reachy trainer session, independently of retained history.
    internal sealed class ReachyCoachingCadence
    {
        readonly Random random = new Random(Guid.NewGuid().GetHashCode());
        int offTopicTurns;
        int nextOffer;
        bool optedOut;

        internal ReachyCoachingCadence() { Reset(); }

        internal bool CanOffer => !optedOut && offTopicTurns + 1 >= nextOffer;

        internal static bool IsChatPreference(string text)
        {
            string value = (text ?? "").Trim().ToLowerInvariant().Replace('’', '\'');
            return value == "just chat" || value == "let's just chat" || value == "let's chat" || value == "can we just talk" ||
                value.StartsWith("i'd rather just chat", StringComparison.Ordinal) ||
                value.StartsWith("i'd rather just talk", StringComparison.Ordinal) ||
                value.StartsWith("i just want to chat", StringComparison.Ordinal) ||
                value.StartsWith("i just want to talk", StringComparison.Ordinal);
        }

        internal void Observe(TrainerReply reply, ConversationOutcome outcome)
        {
            if (outcome == ConversationOutcome.Interrupted || outcome == ConversationOutcome.ProviderFailed) return;
            if (reply.Kind == TrainerReplyKind.Action || reply.ReachyTopic == ReachyConversationTopic.Training)
            {
                optedOut = false;
                if (offTopicTurns != 0) Reset();
                return;
            }

            if (outcome != ConversationOutcome.Talk) return;
            if (reply.ReachyTopic == ReachyConversationTopic.OptOut)
            {
                optedOut = true;
                Reset();
            }
            else if (reply.ReachyTopic == ReachyConversationTopic.Neutral && offTopicTurns != 0)
                Reset();
            else if (reply.ReachyTopic == ReachyConversationTopic.OffTopic && !optedOut && ++offTopicTurns >= nextOffer)
                Reset();
        }

        void Reset()
        {
            offTopicTurns = 0;
            nextOffer = random.Next(3, 6);
        }
    }
}
