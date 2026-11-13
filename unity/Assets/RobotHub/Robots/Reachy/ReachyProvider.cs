using System;
using System.Collections.Generic;
using System.IO;
using RobotHub.Hardware;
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
        internal const string DefaultEndpoint = "192.168.1.118:50055";

        internal static void SetDefaultConnection(HardwareConnection connection,string buildRoot)
        {
            if(string.IsNullOrWhiteSpace(connection.instance)) connection.instance="reachy-lab";
            var host=connection.host?.Trim();
            connection.host=string.IsNullOrEmpty(host) ? DefaultEndpoint : host.Contains(":") ? host : host+":50055";
            if(!File.Exists(connection.python)) {
                string bundled=Path.Combine(buildRoot,"HardwareBridges","ReachyPython","python.exe");
                string local=Path.Combine(ProviderSettings.DefaultRoot,"Runtimes","reachy","Scripts","python.exe");
                if(File.Exists(bundled)) connection.python=bundled;
                else if(File.Exists(local)) connection.python=local;
            }
        }

        internal static HardwareTrainerProfile DefaultTrainer(string buildRoot,HardwareMotionProfile hardware)
        {
            string path=Path.Combine(buildRoot,"HardwareBridges","trainer-reachy.reference.json");
            var profile=new HardwareTrainerProfile { configuration_json=File.ReadAllText(path) };
            profile.Review(hardware);
            return profile;
        }

        internal static void PrepareTrainerConnection(HardwareConnection connection,string buildRoot)
        {
            SetDefaultConnection(connection,buildRoot);
            if(connection.trainer==null || connection.trainer.operator_trial &&
                !connection.trainer.Matches("reachy",connection.profile,out _))
                connection.trainer=DefaultTrainer(buildRoot,connection.profile);
        }
        public Simulation.SimulatedAdapter CreateSimulation(SessionContext context) => new ReachySimulation(context);
        public Simulation.SimulationVisual CreateVisual(UnityEngine.Transform parent, Simulation.SimulatedAdapter adapter)
            => new ReachyVisual(parent, (ReachySimulation)adapter);
    }
}
