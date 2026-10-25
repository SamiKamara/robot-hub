using System;
using System.Collections.Generic;
namespace RobotHub.Robots.Spot
{
    public sealed class SpotProvider : IRobotProvider, Simulation.ISimulationProvider, Hardware.IHardwareProvider
    {
        public string Id => "spot";
        public IReadOnlyCollection<string> Capabilities => new[] { "simulation-preview" };
        public string UnavailableReason(Backend backend) => backend == Backend.Simulated
            ? ""
            : "Prepared hardware trainer / operator diagnostics. Participant actions require individual H2 qualification.";
        public string BridgeScript => "spot_bridge.py";
        public bool RequiresCredentials => true;
        public bool RequiresControlAcquisition => true;
        public Simulation.SimulatedAdapter CreateSimulation(SessionContext context) => new SpotSimulation(context);
        public Simulation.SimulationVisual CreateVisual(UnityEngine.Transform parent, Simulation.SimulatedAdapter adapter)
            => new SpotVisual(parent, (SpotSimulation)adapter);
    }
}
