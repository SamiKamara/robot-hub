namespace RobotHub.Applications.Reachy
{
    // Application-authored order and announcements; the robot provider owns the
    // motions. These existing simulation motions remain physically unqualified.
    public static class ReachyMicroBreakCatalog
    {
        public const string Id = "desk_break";
        static readonly RoutinePlan deskBreak = new RoutinePlan(Id, "Short desk break", new[]
        {
            new RoutineStep("elbow-preset", "First, I will demonstrate an elbow bend and return to rest. You can watch or skip it."),
            new RoutineStep("shoulder_mobility", "Next, I will demonstrate a shoulder movement and return to rest. You can watch or skip it."),
            new RoutineStep("alternating_elbows", "Finally, I will bend one elbow, then the other, and return to rest. You can watch or skip it.")
        });

        public static RoutinePlan Find(string id) => id == Id ? deskBreak : null;
    }
}
