using System;
using System.Collections.Generic;
namespace RobotHub.Robots.Reachy
{
    public sealed class ReachyProvider : IRobotProvider, Simulation.ISimulationProvider, Hardware.IHardwareProvider
    {
        public string Id => "reachy";
        public IReadOnlyCollection<string> Capabilities => new[] { "simulation-preview" };
        public string UnavailableReason(Backend backend) => backend == Backend.Simulated
            ? ""
            : "Prepared hardware trainer / operator diagnostics. Participant actions require individual H2 qualification.";
        public string BridgeScript => "reachy_bridge.py";
        public bool RequiresCredentials => false;
        public bool RequiresControlAcquisition => false;
        public Simulation.SimulatedAdapter CreateSimulation(SessionContext context) => new ReachySimulation(context);
        public Simulation.SimulationVisual CreateVisual(UnityEngine.Transform parent, Simulation.SimulatedAdapter adapter)
            => new ReachyVisual(parent, (ReachySimulation)adapter);
    }
}
