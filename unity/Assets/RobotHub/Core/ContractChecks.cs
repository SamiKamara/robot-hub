using System;
using System.Linq;
using UnityEngine;

namespace RobotHub
{
    // Explicitly invoked by the developer runner/smoke flag, never registers test entries in the UI.
    public static class ContractChecks
    {
        static void Check(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); }
        static void Reject(Action action)
        {
            try { action(); }
            catch (ArgumentException) { return; }
            throw new InvalidOperationException("Invalid registration/selection was accepted.");
        }
        sealed class TestProvider : IRobotProvider
        {
            public string Id => "test-robot";
            public System.Collections.Generic.IReadOnlyCollection<string> Capabilities => Array.Empty<string>();
            public string UnavailableReason(Backend backend) => "Test only";
        }
        sealed class TestModule : IApplicationModule
        {
            public string RobotId { get; }
            public string Id { get; }
            public TestModule(string robot, string id) { RobotId = robot; Id = id; }
        }
        public static void Run()
        {
            HardwareGateChecks.Run();
            HardwareSessionChecks.Run();
            HardwareTrainerChecks.Run();
            ManualControlChecks.Run();
            SessionCoordinatorChecks.Run();
            CommandGatewayChecks.Run();
            ProposalChecks.Run();
            FixtureDialogueChecks.Run();
            TrainerProviderChecks.Run();
            TrainerConversationChecks.Run();
            OpenAiProviderChecks.Run();
            SpeechChecks.Run();
            AutomaticVoicePolicyChecks.Run();
            WindowsAudioInputChecks.Run();
            AutomaticVoiceSessionChecks.Run();
            ReachyCatalogChecks.Run();
            SpotRouteChecks.Run();
            ReachyRoutineChecks.Run();
            SpotRoutineChecks.Run();
            TrainerRoutineChecks.Run();
            RoutineVoiceChecks.Run();
            ProviderSettingsChecks.Run();
            var catalog = ProductionCatalog.Create();
            Check(catalog.Robots.Count == 2 && catalog.Applications.Count == 3, "Production catalog changed unexpectedly.");
            var nav = new CatalogNavigation(catalog);
            foreach (var robot in catalog.Robots)
            {
                nav.SelectRobot(robot.Id);
                Check(nav.Application == null, "Single-app library was skipped.");
                nav.SelectApplication(catalog.ForRobot(robot.Id).First().Id);
                Check(nav.Backend == Backend.Simulated, "Simulation must be default.");
                nav.SelectBackend(Backend.Hardware);
                Check(!string.IsNullOrEmpty(nav.Readiness), "Hardware must remain unavailable.");
                nav.Back();
                Check(nav.Robot.Id == robot.Id && nav.Application == null && nav.Backend == Backend.Simulated, "Back state leaked.");
                nav.Back();
                Check(nav.Robot == null, "Cannot return to robot library.");
            }
            Reject(() => nav.SelectRobot("missing"));
            nav.SelectRobot("reachy");
            Reject(() => nav.SelectApplication("exercise-trainer"));
            Reject(() => new Catalog(catalog.Robots.Concat(catalog.Robots), catalog.Applications));
            Reject(() => new Catalog(catalog.Robots, catalog.Applications.Concat(catalog.Applications)));
            Reject(() => new Catalog(catalog.Robots, new[] {
                new ApplicationDescriptor("missing", "app", "Unknown robot", () => new TestModule("missing", "app")) }));
            Reject(() => new Catalog(new[] { new RobotDescriptor("bad", "Bad factory", () => null) }, Array.Empty<ApplicationDescriptor>()));
            Reject(() => new Catalog(catalog.Robots, new[] {
                new ApplicationDescriptor("reachy", "app", "Bad factory", () => null) }));
            Reject(() => new Catalog(catalog.Robots, new[] {
                new ApplicationDescriptor("reachy", "app", "Unsupported capability", () => new TestModule("reachy", "app"), "flight") }));
            var extended = new Catalog(catalog.Robots.Concat(new[] {
                new RobotDescriptor("test-robot", "Test robot", () => new TestProvider()) }),
                catalog.Applications.Concat(new[] {
                    new ApplicationDescriptor("reachy", "second-app", "Second app", () => new TestModule("reachy", "second-app")),
                    new ApplicationDescriptor("test-robot", "test-app", "Test app", () => new TestModule("test-robot", "test-app")) }));
            var extraNav = new CatalogNavigation(extended);
            extraNav.SelectRobot("reachy"); extraNav.SelectApplication("second-app");
            extraNav.SelectRobot("test-robot"); extraNav.SelectApplication("test-app");
            Check(extended.ForRobot("reachy").Count() == 2 && catalog.Robots.Count == 2, "Extension leaked into production.");
            var first = new SessionContext("reachy", "personal-trainer", "sim-1", Backend.Simulated);
            var second = new SessionContext("reachy", "personal-trainer", "sim-1", Backend.Simulated);
            Check(first.Matches(first) && !first.Matches(second) && !first.Matches(null), "Session generation not isolated.");

            // Limited imported-component smoke: construction and public API, not joint dynamics or stopping.
            var probe = new GameObject("Imported JointController compatibility probe");
            try
            {
                probe.AddComponent<ArticulationBody>();
                var joint = probe.AddComponent<JointController>();
                joint.SetSpeedLimit(10); joint.RotateTo(0); joint.IsCompliant(true);
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
            Debug.Log("HUB_CONTRACT_PASS: navigation, validation, extensions, session identity, JointController API.");
        }
    }
}
