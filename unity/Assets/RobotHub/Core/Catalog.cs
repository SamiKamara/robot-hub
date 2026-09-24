using System;
using System.Collections.Generic;
using System.Linq;

namespace RobotHub
{
    public enum Backend { Simulated, Hardware }

    public interface IRobotProvider
    {
        string Id { get; }
        IReadOnlyCollection<string> Capabilities { get; }
        string UnavailableReason(Backend backend);
    }

    public interface IApplicationModule
    {
        string RobotId { get; }
        string Id { get; }
    }

    public sealed class RobotDescriptor
    {
        public string Id { get; }
        public string Name { get; }
        public Func<IRobotProvider> Factory { get; }
        public RobotDescriptor(string id, string name, Func<IRobotProvider> factory)
        { Id = id; Name = name; Factory = factory; }
    }

    public sealed class ApplicationDescriptor
    {
        public string RobotId { get; }
        public string Id { get; }
        public string Name { get; }
        public IReadOnlyCollection<string> RequiredCapabilities { get; }
        public Func<IApplicationModule> Factory { get; }
        public ApplicationDescriptor(string robotId, string id, string name,
            Func<IApplicationModule> factory, params string[] requiredCapabilities)
        {
            RobotId = robotId; Id = id; Name = name; Factory = factory;
            RequiredCapabilities = Array.AsReadOnly((string[])requiredCapabilities.Clone());
        }
    }

    // Factories construct inert module objects only. Connections belong to a later explicit session lifecycle.
    public sealed class Catalog
    {
        public IReadOnlyList<RobotDescriptor> Robots { get; }
        public IReadOnlyList<ApplicationDescriptor> Applications { get; }
        public Catalog(IEnumerable<RobotDescriptor> robots, IEnumerable<ApplicationDescriptor> apps)
        {
            Robots = Array.AsReadOnly(robots.ToArray());
            Applications = Array.AsReadOnly(apps.ToArray());
            var robotIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var robot in Robots)
            {
                if (robot == null || !ValidId(robot.Id) || string.IsNullOrWhiteSpace(robot.Name) ||
                    robot.Factory == null || !robotIds.Add(robot.Id))
                    throw new ArgumentException("Invalid or duplicate robot registration.");
                var provider = robot.Factory();
                if (provider == null || provider.Id != robot.Id || provider.Capabilities == null)
                    throw new ArgumentException("Unresolved or mismatched robot factory: " + robot.Id);
            }
            var appIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var app in Applications)
            {
                if (app == null || !robotIds.Contains(app.RobotId) || !ValidId(app.Id) ||
                    string.IsNullOrWhiteSpace(app.Name) || app.Factory == null ||
                    !appIds.Add(app.RobotId + "/" + app.Id))
                    throw new ArgumentException("Invalid, unknown-robot or duplicate application registration.");
                var module = app.Factory();
                if (module == null || module.Id != app.Id || module.RobotId != app.RobotId)
                    throw new ArgumentException("Unresolved or mismatched application factory: " + app.Id);
                var capabilities = Robots.Single(r => r.Id == app.RobotId).Factory().Capabilities;
                if (app.RequiredCapabilities.Any(c => !capabilities.Contains(c)))
                    throw new ArgumentException("Incompatible capabilities: " + app.RobotId + "/" + app.Id);
            }
        }
        static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) &&
            id.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-');
        public IEnumerable<ApplicationDescriptor> ForRobot(string id) => Applications.Where(a => a.RobotId == id);
    }

    public sealed class CatalogNavigation
    {
        public Catalog Catalog { get; }
        public RobotDescriptor Robot { get; private set; }
        public ApplicationDescriptor Application { get; private set; }
        public Backend Backend { get; private set; } = Backend.Simulated;
        public CatalogNavigation(Catalog catalog) { Catalog = catalog; }
        public void SelectRobot(string id)
        {
            var selected = Catalog.Robots.SingleOrDefault(r => r.Id == id)
                ?? throw new ArgumentException("Unknown robot: " + id);
            Robot = selected; Application = null; Backend = Backend.Simulated;
        }
        public void SelectApplication(string id)
        {
            if (Robot == null) throw new InvalidOperationException("Select a robot first.");
            Application = Catalog.ForRobot(Robot.Id).SingleOrDefault(a => a.Id == id)
                ?? throw new ArgumentException("Unknown application for selected robot: " + id);
            Backend = Backend.Simulated;
        }
        public void SelectBackend(Backend backend)
        {
            if (Application == null || !Enum.IsDefined(typeof(Backend), backend))
                throw new InvalidOperationException("Select an application and a valid backend.");
            Backend = backend;
        }
        public void Back()
        {
            if (Application != null) Application = null;
            else Robot = null;
            Backend = Backend.Simulated;
        }
        public void ChangeRobot() { Application = null; Robot = null; Backend = Backend.Simulated; }
        public string Readiness => Robot == null ? "No robot selected." : Robot.Factory().UnavailableReason(Backend);
    }

    public sealed class SessionContext
    {
        public string RobotId { get; }
        public string ApplicationId { get; }
        public string InstanceId { get; }
        public Backend Backend { get; }
        public Guid Generation { get; } = Guid.NewGuid();
        public SessionContext(string robotId, string appId, string instanceId, Backend backend)
        {
            if (string.IsNullOrWhiteSpace(robotId) || string.IsNullOrWhiteSpace(appId) ||
                string.IsNullOrWhiteSpace(instanceId) || !Enum.IsDefined(typeof(Backend), backend))
                throw new ArgumentException("A session requires explicit robot, application, instance and backend.");
            RobotId = robotId; ApplicationId = appId; InstanceId = instanceId; Backend = backend;
        }
        public bool Matches(SessionContext other) => other != null && Generation == other.Generation &&
            RobotId == other.RobotId && ApplicationId == other.ApplicationId &&
            InstanceId == other.InstanceId && Backend == other.Backend;
    }
}
