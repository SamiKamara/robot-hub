namespace RobotHub.Applications.Reachy
{
    // Application-authored order and announcements; the robot provider owns the
    // motions. These existing simulation motions remain physically unqualified.
    public static class ReachyMicroBreakCatalog
    {
        public const string Id = "desk_break";
        static readonly RoutinePlan deskBreak = new RoutinePlan(Id, "Short desk break", new[]
        {
            new RoutineStep("elbow-preset", "First, a simple elbow bend. Up and back down."),
            new RoutineStep("shoulder_mobility", "Now let's move the shoulders. A small lift out to the sides, then back down."),
            new RoutineStep("alternating_elbows", "One more move. Watch my left elbow bend, then my right.")
        });

        public static RoutinePlan Find(string id) => id == Id ? deskBreak : null;
    }
}
