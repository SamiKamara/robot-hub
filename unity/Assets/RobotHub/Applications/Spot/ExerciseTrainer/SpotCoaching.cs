using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace RobotHub.Applications.Spot.ExerciseTrainer
{
    internal sealed class SpotCoaching
    {
        internal const string WarmupWalk = "walk-1";
        internal const string WarmupBody = "demonstrate_pushups";
        internal const double TransitionSeconds = 3;
        readonly StartupExerciseInvitation startup = new StartupExerciseInvitation("Hi, I'm Spot. Let's warm up with a lap and one push-up. Ready?");
        bool leadingWalk;

        internal string Greet() => startup.Offer();

        internal void Tick(double seconds) => startup.Tick(seconds);
        internal void Cancel() { startup.Expire(); leadingWalk = false; }
        internal bool FinishWalk(string action)
        {
            bool follow = leadingWalk && action == WarmupWalk;
            leadingWalk = false;
            return follow;
        }

        internal static bool ChatOnly(string intent) => intent == "let's chat" || intent == "i just want to talk" ||
            intent == "can we just talk" || intent == "i'd rather just talk";

        internal TrainerReply Reply(string intent)
        {
            bool accepted = startup.TakeReply(intent)==true;
            bool asksToLead = intent == "you lead" || intent == "take the lead" || intent == "can you lead" || intent == "lead me" || intent == "let's train" ||
                intent == "let's exercise" || intent == "start a workout" || intent == "start the workout" ||
                intent == "start the warm-up" || intent == "start a warm-up" || intent == "let's warm up";
            if (asksToLead || accepted)
            {
                leadingWalk = true;
                return new TrainerReply(TrainerReplyKind.Action, SpotTrainerSpeech.Announcement(WarmupWalk), WarmupWalk);
            }
            if (intent == "hi" || intent == "hello")
            {
                string greeting = Greet();
                if (greeting != null) return new TrainerReply(TrainerReplyKind.Talk, greeting);
            }
            if (StartupExerciseInvitation.Affirms(intent)) return new TrainerReply(TrainerReplyKind.Talk, "I'm here when you're ready. What would you like to do?");
            return null;
        }
    }

    internal static class SpotTrainerSpeech
    {
        static readonly Regex Technical = new Regex(@"\b(?:simulations?|simulated|simulator|previews?|back[- ]?ends?|adapters?|telemetry|sdk|api|llm|(?:language|ai) model|virtual robot|as an ai|verified (?:robot state|feedback)|(?:configured|authored) (?:route|layout|routine)|providerfailed)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Sentences = new Regex(@"(?<=[.!?])\s+|\r?\n");

        internal static bool Applies(SessionContext context) => context.RobotId == "spot" && context.ApplicationId == "exercise-trainer";

        internal static string NaturalReply(TrainerReplyKind kind, string text)
        {
            if (!Technical.IsMatch(text)) return text;
            string clean = string.Join(" ", Sentences.Split(text).Select(sentence => sentence.Trim())
                .Where(sentence => sentence.Length != 0 && !Technical.IsMatch(sentence)));
            if (clean.Length != 0) return clean;
            return kind == TrainerReplyKind.Refuse ? "I can't do that with you." : "What would you like to do next?";
        }

        internal static string Announcement(string action, int? count = null)
        {
            switch (action)
            {
                case "left": return "Let's head left.";
                case "center": return "Let's come back to the middle.";
                case "right": return "Let's head right.";
                case "walk-1": return "Let's take a lap. Keep the path clear.";
                case "walk-2": return "Let's take two laps.";
                case "walk-3": return "Let's take three laps.";
                case "pace-slow": return "Let's take it slower.";
                case "pace-normal": return "Let's go back to our usual pace.";
                case "body-demo": case "pushups-1": return "Let's do one push-up.";
                case "pushups-2": return "Let's do two push-ups.";
                case "pushups-3": return "Let's do three push-ups.";
                case "demonstrate_pushups": return Announcement("pushups-" + count);
                case "celebrate": return "Let's celebrate.";
                case "pause": return "Let's pause here.";
                case "resume": return "Let's pick up here.";
                case "stop": return "Let's stop here.";
                default: throw new ArgumentException("Unknown Spot trainer action.");
            }
        }

        internal static string Completion(string action)
        {
            switch (action)
            {
                case "walk-1": case "walk-2": case "walk-3": return "Back in the middle. How was that pace for you?";
                case "body-demo": case "demonstrate_pushups": case "pushups-1": case "pushups-2": case "pushups-3":
                    return "That's it. How did that feel?";
                case "left": return "I'm on the left.";
                case "right": return "I'm on the right.";
                case "center": return "I'm back in the middle.";
                case "pace-slow": return "Let's keep it easy on the next lap.";
                case "pace-normal": return "Let's use our usual pace next time.";
                default: return "There we go.";
            }
        }
    }
}
