using System;
using System.Collections.Generic;
namespace RobotHub.Robots.Spot
{
    public sealed class SpotProvider : IRobotProvider, Simulation.ISimulationProvider
    {
        public string Id => "spot";
        public IReadOnlyCollection<string> Capabilities => new[] { "simulation-preview" };
        public string UnavailableReason(Backend backend) => backend == Backend.Simulated
            ? ""
            : "Spot hardware is unavailable. SDK bridge and robot qualification are pending.";
        public Simulation.SimulatedAdapter CreateSimulation(SessionContext context) => new SpotSimulation(context);
        public Simulation.SimulationVisual CreateVisual(UnityEngine.Transform parent, Simulation.SimulatedAdapter adapter)
            => new SpotVisual(parent, (SpotSimulation)adapter);
    }
}
