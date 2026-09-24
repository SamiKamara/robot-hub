using System;
using System.Collections.Generic;

namespace RobotHub
{
    public interface IMonitoredSessionService { string Failure { get; } }
    public interface ISessionService
    {
        // Construction is inert. Start/cancel/cleanup must be nonblocking and retry-safe.
        void Start(SessionContext context);
        void CancelPending();
        bool TryCleanup();
    }
    public sealed class SessionServices
    {
        sealed class Entry
        {
            public string Robot, Application; public Backend Backend;
            public Func<ISessionService> Factory;
        }
        readonly List<Entry> entries = new List<Entry>();
        readonly List<ISessionService> active = new List<ISessionService>();
        public string Failure
        {
            get
            {
                foreach(var service in active)
                    if(service is IMonitoredSessionService monitored && monitored.Failure != null) return monitored.Failure;
                return null;
            }
        }
        public void Register(string robot, string application, Backend backend, Func<ISessionService> factory)
        {
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            if (active.Count != 0) throw new InvalidOperationException("Cannot register during service ownership.");
            entries.Add(new Entry { Robot=robot, Application=application, Backend=backend, Factory=factory });
        }
        public void Start(SessionContext context)
        {
            if (active.Count != 0) throw new InvalidOperationException("Old services still owned.");
            foreach (var entry in entries)
            {
                if (entry.Robot != context.RobotId || entry.Application != context.ApplicationId || entry.Backend != context.Backend) continue;
                var service = entry.Factory() ?? throw new InvalidOperationException("Missing optional service.");
                active.Add(service); // Own before startup: even partially started services must be cleaned.
                service.Start(context);
            }
        }
        public void CancelPending()
        {
            Exception failure = null;
            foreach (var service in active)
                try { service.CancelPending(); } catch (Exception e) { failure = e; }
            if (failure != null) throw new InvalidOperationException("Service cancellation unresolved.", failure);
        }
        public bool TryCleanup()
        {
            bool complete = true;
            for (int i=active.Count-1; i>=0; i--)
            {
                try { if (active[i].TryCleanup()) active.RemoveAt(i); else complete = false; }
                catch { complete = false; }
            }
            return complete;
        }
    }
}
