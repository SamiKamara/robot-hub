using System;

namespace RobotHub
{
    public interface IManagedSession
    {
        SessionContext Context { get; }
        // Idempotent. Cancel session-owned work before attempting verified stop/cleanup.
        void CancelPending();
        bool TryStop();
        bool TryCleanup();
    }

    public sealed class SessionCoordinator
    {
        readonly SessionServices services;
        public SessionCoordinator(SessionServices services = null) { this.services = services ?? new SessionServices(); }
        public IManagedSession Active { get; private set; }
        public bool Closing { get; private set; }
        public string Error { get; private set; }
        public bool Accepts(SessionContext context) => !Closing && Active != null && Active.Context.Matches(context);
        public void PollServices()
        {
            if (Active == null || Closing) return;
            string failure;
            try { failure = services.Failure; } catch { failure = "Service monitoring failed."; }
            if (failure == null) return;
            End(); Error = failure + (Error == null ? "" : " / " + Error);
        }

        // Factory constructs inert resources only; a throwing factory owns its partial cleanup.
        public bool Start(Func<IManagedSession> factory)
        {
            if (!End()) return false;
            try
            {
                Active = factory() ?? throw new InvalidOperationException("Session factory returned null.");
                services.Start(Active.Context);
                Error = null; return true;
            }
            catch (Exception e)
            {
                string startup = "Session startup failed: " + e.Message;
                bool ended = End();
                Error = startup + (ended ? "" : " / " + Error); return false;
            }
        }
        public bool End()
        {
            if (Active == null) { Closing = false; return true; }
            Closing = true; // Reject callbacks even when cancellation/stop throws.
            Exception cancellationError = null;
            try { Active.CancelPending(); }
            catch (Exception e) { cancellationError = e; }
            try { services.CancelPending(); }
            catch (Exception e) { cancellationError = e; }
            try
            {
                if (!Active.TryStop()) { Error = "Stop unverified. Session retained; retry stop."; return false; }
                if (cancellationError != null)
                { Error = "Cancellation unresolved: " + cancellationError.Message; return false; }
                if (!services.TryCleanup()) { Error = "Service cleanup unresolved. Session retained."; return false; }
                if (!Active.TryCleanup()) { Error = "Cleanup unresolved. Session retained; retry cleanup."; return false; }
                Active = null; Closing = false; Error = null; return true;
            }
            catch (Exception e) { Error = "Shutdown unresolved: " + e.Message; return false; }
        }
    }
}
