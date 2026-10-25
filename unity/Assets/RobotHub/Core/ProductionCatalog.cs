namespace RobotHub
{
    public static class ProductionCatalog
    {
        public static Catalog Create() => new Catalog(new[] {
            new RobotDescriptor("reachy", "Reachy", () => new Robots.Reachy.ReachyProvider()),
            new RobotDescriptor("spot", "Spot", () => new Robots.Spot.SpotProvider())
        }, new[] {
            new ApplicationDescriptor("reachy", "personal-trainer", "Personal Trainer Software",
                () => new Applications.Reachy.PersonalTrainer.PersonalTrainerModule()),
            new ApplicationDescriptor("spot", "exercise-trainer", "Exercise Trainer Software",
                () => new Applications.Spot.ExerciseTrainer.ExerciseTrainerModule()),
            new ApplicationDescriptor("spot", "manual-control", "Manual Control",
                () => new Applications.Spot.ManualControl.ManualControlModule())
        });
    }
}
