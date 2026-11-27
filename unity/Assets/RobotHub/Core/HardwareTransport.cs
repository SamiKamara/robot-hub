using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace RobotHub.Hardware
{
    [Serializable] public sealed class HardwareRequest
    {
        public int protocol = 1;
        public string op, generation, request, preset, robot, application, instance, host, username, password, trainer_json, mode;
        public float forward,left,turn;
        public long sequence;
        public double deadline;
        public HardwareMotionProfile profile;
        public HardwareNetworkPlan network;
    }
    [Serializable] public sealed class HardwareEvent
    {
        public int protocol;
        public string generation, kind, request, instance, version, result, message, summary, stage, code, preset, last_exercise;
        public long sequence;
        public double position, age_seconds;
        public double velocity, sample_stamp;
        public bool capability, control_ready, control_owned, power_on_allowed, acquire_allowed, pitch_allowed;
        public bool fault_test_allowed, motors_on, motors_off;
        public bool trainer_ready, trainer_stationary, held;
        public int revision;
        public string network_endpoint,network_source;
        public bool manual_ready;
        public string manual_dance_status, manual_prepare_reason;
        public string image,camera;
    }
    public interface IHardwareTransport : IDisposable
    {
        void Start(SessionContext context, HardwareConnection connection, string username, string password);
        void Send(HardwareRequest request);
        bool TryRead(out HardwareEvent data);
        string Failure { get; }
        bool Exited { get; }
    }

    // Child processes are session-owned. Only the explicitly selected bridge starts;
    // SDKs and credentials are never loaded by catalog browsing or ordinary simulation.
    public sealed class HardwareProcessTransport : IHardwareTransport
    {
        // JsonUtility expands null nested objects to {}. Operational messages must
        // omit connect-only profile/credential fields rather than emit fake defaults.
        [Serializable] sealed class OperationWire
        {
            public int protocol=1;
            public string op,generation,request,preset;
        }
        [Serializable] sealed class NetworkUpdateWire
        {
            public int protocol=1;
            public string op="network_update", generation;
            public HardwareNetworkPlan network;
        }
        [Serializable] sealed class GestureWire
        {
            public int protocol=1;
            public string op,generation,request;
            public double deadline;
        }
        [Serializable] sealed class ManualWire {
            public int protocol=1;
            public string op,generation,request,mode;
            public float forward,left,turn;
            public long sequence;
            public double deadline;
        }
        [Serializable] class ConnectWire {
            public int protocol=1;
            public string op="connect",generation,robot,application,instance,host,username,password,trainer_json;
            public HardwareMotionProfile profile;
            public HardwareNetworkPlan network;
        }
        [Serializable] sealed class ManualConnectWire : ConnectWire { public string manual_json; }
        string connectLine;
        readonly string script;
        sealed class ReceivedLine { public string Text; public long Timestamp; }
        readonly ConcurrentQueue<ReceivedLine> incoming = new ConcurrentQueue<ReceivedLine>();
        readonly ConcurrentQueue<string> outgoing = new ConcurrentQueue<string>();
        Process process;
        volatile bool failed;
        int writer;
        public HardwareProcessTransport(string script) { this.script = script; }
        public bool Exited => process == null || process.HasExited;
        public string Failure => failed ? "Hardware bridge transport failed." :
            process != null && process.HasExited ? "Hardware bridge exited." : null;
        public void Start(SessionContext context, HardwareConnection connection, string username, string password)
        {
            if (process != null || context.Backend != Backend.Hardware || !File.Exists(connection.python) || !File.Exists(script))
                throw new InvalidOperationException("Select an installed bridge Python runtime. See HardwareBridges/SETUP.md.");
            var candidate = new Process { StartInfo = new ProcessStartInfo {
                FileName = connection.python, Arguments = "-B -u \"" + script + "\"",
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(script)
            }};
            candidate.StartInfo.EnvironmentVariables["PYTHONUTF8"]="1";
            candidate.OutputDataReceived += OnOutput;
            // Never surface arbitrary SDK output, which can contain credentials or endpoint details.
            candidate.ErrorDataReceived += (_, e) => { if (e.Data != null) failed = true; };
            try
            {
                if (!candidate.Start()) throw new InvalidOperationException();
                process = candidate;
                process.BeginOutputReadLine(); process.BeginErrorReadLine();
                ConnectWire wire=context.ApplicationId=="manual-control" ? new ManualConnectWire { manual_json=JsonUtility.ToJson(connection.manual) } : new ConnectWire();
                wire.generation=context.Generation.ToString("N");wire.robot=context.RobotId;wire.application=context.ApplicationId;
                wire.instance=connection.instance;wire.host=connection.host;wire.username=username;wire.password=password;
                wire.profile=connection.profile;wire.trainer_json=connection.trainerWire;wire.network=connection.networkPlan;
                connectLine=JsonUtility.ToJson(wire);Send(new HardwareRequest { op="connect" });connectLine=null;
            }
            catch
            {
                if (process == null) candidate.Dispose();
                else if (Exited) { process.Dispose(); process = null; }
                throw new InvalidOperationException("Hardware bridge startup failed.");
            }
        }
        void OnOutput(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            if (e.Data.Length > 262144 || incoming.Count >= 128) { failed = true; return; }
            incoming.Enqueue(new ReceivedLine { Text=e.Data, Timestamp=Stopwatch.GetTimestamp() });
        }
        public void Send(HardwareRequest request)
        {
            if (process == null || process.HasExited || outgoing.Count >= 64) { failed = true; throw new InvalidOperationException("Bridge unavailable."); }
            outgoing.Enqueue(request.op=="connect" ? connectLine : request.op=="network_update" ? JsonUtility.ToJson(new NetworkUpdateWire {
                generation=request.generation,network=request.network
            }) : (request.op=="dance" || request.op=="dance_fun_v3" || request.op.StartsWith("speech_gesture_",StringComparison.Ordinal)) ? JsonUtility.ToJson(new GestureWire {
                op=request.op,generation=request.generation,request=request.request,deadline=request.deadline
            }) : request.op=="manual" ? JsonUtility.ToJson(new ManualWire {
                op=request.op,generation=request.generation,request=request.request,mode=request.mode,
                forward=request.forward,left=request.left,turn=request.turn,sequence=request.sequence,deadline=request.deadline
            }) : JsonUtility.ToJson(new OperationWire {
                op=request.op,generation=request.generation,request=request.request,preset=request.preset }));
            StartWriter();
        }
        void StartWriter()
        {
            if (Interlocked.CompareExchange(ref writer, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(_ => {
                try
                {
                    while (outgoing.TryDequeue(out var line))
                    { process.StandardInput.WriteLine(line); process.StandardInput.Flush(); }
                }
                catch { failed = true; }
                finally { Interlocked.Exchange(ref writer, 0); if (!outgoing.IsEmpty && !failed) StartWriter(); }
            });
        }
        public bool TryRead(out HardwareEvent data)
        {
            data = null;
            if (!incoming.TryDequeue(out var line)) return false;
            try
            {
                data = JsonUtility.FromJson<HardwareEvent>(line.Text);
                if (data == null || data.protocol != 1 || string.IsNullOrEmpty(data.kind)) throw new FormatException();
                if(data.kind=="state" || data.kind=="camera") data.age_seconds += (Stopwatch.GetTimestamp()-line.Timestamp)/(double)Stopwatch.Frequency;
            }
            catch { failed = true; data = null; }
            return true;
        }
        public void Dispose()
        {
            if (!Exited || Volatile.Read(ref writer) != 0) throw new InvalidOperationException("Bridge cleanup is pending.");
            if (process != null) { process.OutputDataReceived -= OnOutput; process.Dispose(); process = null; }
        }
    }
}
