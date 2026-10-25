namespace RobotHub.Applications.Spot.ManualControl
{
    // Operator utility, outside the thesis trainer scenarios and evaluation.
    public sealed class ManualControlModule : IApplicationModule
    {
        public string RobotId => "spot";
        public string Id => "manual-control";
    }
}
