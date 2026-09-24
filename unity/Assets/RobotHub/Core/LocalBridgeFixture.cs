using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace RobotHub
{
    // Test-only process transport. Never use fixture exit as evidence of physical stop.
    public sealed class LocalBridgeFixture : ISessionService, IMonitoredSessionService
    {
        readonly string python, script, mode;
        Process process;
        string generation;
        volatile bool ready, stopped, protocolFault, cancelling, writeFault;
        readonly Stopwatch elapsed = new Stopwatch();
        public bool Ready => ready && !protocolFault && !cancelling;
        public bool Exited => process == null || process.HasExited;
        public string Failure
        {
            get
            {
                if (cancelling) return null;
                if (protocolFault || writeFault) return "Local bridge protocol failure.";
                if (process != null && process.HasExited) return "Local bridge exited unexpectedly.";
                if (!ready && elapsed.Elapsed.TotalSeconds > 5) return "Local bridge readiness timed out.";
                return null;
            }
        }
        public LocalBridgeFixture(string python, string script, string mode)
        {
            if (!File.Exists(python) || !File.Exists(script)) throw new ArgumentException("Explicit fixture runtime/script missing.");
            if (mode != "normal" && mode != "crash" && mode != "stale") throw new ArgumentException("Invalid fixture mode.");
            this.python=python; this.script=script; this.mode=mode;
        }
        public void Start(SessionContext context)
        {
            if (context.Backend != Backend.Simulated || process != null) throw new InvalidOperationException("Fixture requires a fresh simulation.");
            generation = context.Generation.ToString("N");
            process = new Process { StartInfo = new ProcessStartInfo {
                FileName=python, Arguments="-u \"" + script + "\" " + generation + " " + mode,
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true,
                RedirectStandardOutput=true, RedirectStandardError=true, WorkingDirectory=Path.GetDirectoryName(script)
            }};
            process.OutputDataReceived += Receive;
            process.ErrorDataReceived += (_, e) => { if(e.Data != null) protocolFault=true; };
            try
            {
                if (!process.Start()) throw new InvalidOperationException("Fixture process failed to start.");
            }
            catch { process.Dispose(); process=null; throw; }
            elapsed.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine();
        }
        void Receive(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            if (e.Data == "ready " + generation && !cancelling && !ready) ready=true;
            else if (e.Data == "stopped " + generation && cancelling) stopped=true;
            else protocolFault=true;
        }
        public void CancelPending()
        {
            if (cancelling) return;
            cancelling=true; ready=false;
            if (process == null || process.HasExited) return;
            ThreadPool.QueueUserWorkItem(_ => {
                try { process.StandardInput.WriteLine("stop " + generation); process.StandardInput.Flush(); }
                catch { writeFault=true; }
            });
        }
        public bool TryCleanup()
        {
            if (process == null) return true;
            if (!process.HasExited) return false; // No force-kill and no blocking wait on Unity thread.
            // A dead fixture has no external robot ownership. A live adapter must verify stop separately.
            process.OutputDataReceived -= Receive;
            process.Dispose(); process=null; return true;
        }
        public bool StopAcknowledged => stopped;
    }
}
