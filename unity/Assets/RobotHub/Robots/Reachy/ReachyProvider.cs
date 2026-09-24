using System;
using System.Collections.Generic;
namespace RobotHub.Robots.Reachy
{
    public sealed class ReachyProvider : IRobotProvider, Simulation.ISimulationProvider
    {
        public string Id => "reachy";
        public IReadOnlyCollection<string> Capabilities => new[] { "simulation-preview" };
        public string UnavailableReason(Backend backend) => backend == Backend.Simulated
            ? ""
            : "Reachy hardware is unavailable. Adapter and robot qualification are pending.";
        public Simulation.SimulatedAdapter CreateSimulation(SessionContext context) => new ReachySimulation(context);
        public Simulation.SimulationVisual CreateVisual(UnityEngine.Transform parent, Simulation.SimulatedAdapter adapter)
            => new ReachyVisual(parent, (ReachySimulation)adapter);
    }
}
