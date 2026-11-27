using System;

namespace RobotHub
{
    internal sealed class StartupExerciseInvitation
    {
        readonly string greeting;
        bool offered;
        double? responseTime;

        internal StartupExerciseInvitation(string greeting) { this.greeting = greeting; }
        internal bool AwaitingReply => responseTime.HasValue;

        internal string Offer()
        {
            if (offered) return null;
            offered = true;
            responseTime = 45;
            return greeting;
        }

        internal void Tick(double seconds)
        {
            if (responseTime is double remaining && remaining > 0) responseTime = Math.Max(0, remaining - seconds);
        }

        // Keep the first late reply separate from ordinary conversation.
        internal void Expire()
        {
            if (AwaitingReply) responseTime = 0;
        }

        internal bool? TakeReply(string intent)
        {
            bool? accepted = AwaitingReply && Affirms(intent) ? responseTime > 0 : (bool?)null;
            responseTime = null;
            return accepted;
        }

        internal static string Normalize(string intent) => string.Join(" ", intent.Split(new[] {' ', ','}, StringSplitOptions.RemoveEmptyEntries));

        internal static bool Affirms(string intent) => intent == "yes" || intent == "yes please" || intent == "yeah" || intent == "yep" ||
            intent == "sure" || intent == "yeah sure" || intent == "ready" || intent == "sounds good" || intent == "that sounds good" ||
            intent == "i'm ready" || intent == "okay" || intent == "ok" || intent == "let's go" || intent == "go ahead" ||
            intent == "let's start" || intent == "let's do it" || intent == "yes let's do it" || intent == "yes let's go";

        internal static bool Declines(string intent) => intent == "no" || intent == "no thank you" || intent == "not now" ||
            intent == "maybe later" || intent == "i don't want to exercise" || intent == "no exercise today" || intent == "that's enough" ||
            intent == "don't move" || intent == "do not move";
    }
}
