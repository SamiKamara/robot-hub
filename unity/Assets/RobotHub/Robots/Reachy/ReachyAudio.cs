using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace RobotHub.Robots.Reachy
{
    internal sealed class ReachyAudioConnection
    {
        [Serializable] sealed class ConnectionWire
        {
            public string host, source, username, password, knownHosts;
        }

        readonly string python, script, username, password, knownHosts;

        public ReachyAudioConnection(string buildRoot,string username,string password,string knownHosts)
        {
            var bridges=Path.Combine(buildRoot,"HardwareBridges");
            python=Path.Combine(bridges,"ReachyPython","python.exe");
            script=Path.Combine(bridges,"reachy_audio.py");
            this.username=string.IsNullOrWhiteSpace(username) ? "reachy" : username.Trim();
            this.password=password ?? "";
            this.knownHosts=knownHosts;
        }

        public ReachyAudioJob Start(string endpoint,string source,byte[] pcm=null,Action<Stream> capture=null)
        {
            int portSeparator=endpoint?.LastIndexOf(':') ?? -1;
            var wire=new ConnectionWire { host=portSeparator>0 ? endpoint.Substring(0,portSeparator) : endpoint,
                source=source ?? "",username=username,password=password,knownHosts=knownHosts };
            if(string.IsNullOrWhiteSpace(wire.host)) throw new InvalidOperationException("Reachy audio requires a verified robot connection.");
            var info=new ProcessStartInfo(python,"-B -I -u \""+script+"\" "+(capture==null ? "play" : "capture")) {
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true,
                RedirectStandardOutput=true, RedirectStandardError=true
            };
            return new ReachyAudioJob(info,Encoding.UTF8.GetBytes(JsonUtility.ToJson(wire)+"\n"),pcm,capture);
        }
    }

    internal sealed class ReachyAudioJob : IDisposable
    {
        readonly object processLock=new object();
        Process child;
        public Task<int> Completion { get; }

        public ReachyAudioJob(ProcessStartInfo info,byte[] header,byte[] pcm,Action<Stream> capture)
        {
            try { child=Process.Start(info) ?? throw new IOException("Reachy audio runtime unavailable."); }
            catch { Array.Clear(header,0,header.Length); throw; }
            var process=child;
            Completion=Task.Run(()=> {
                try {
                    process.BeginErrorReadLine();
                    using(var stdin=process.StandardInput.BaseStream) {
                        stdin.Write(header,0,header.Length);
                        Array.Clear(header,0,header.Length);
                        if(pcm!=null) stdin.Write(pcm,0,pcm.Length);
                    }
                    capture?.Invoke(process.StandardOutput.BaseStream);
                    process.WaitForExit();
                    return process.ExitCode;
                }
                finally {
                    Array.Clear(header,0,header.Length);
                    lock(processLock) {
                        Kill(process);
                        process.Dispose();
                        child=null;
                    }
                }
            });
            Completion.ContinueWith(task=> { var observed=task.Exception; },TaskContinuationOptions.OnlyOnFaulted);
        }

        static void Kill(Process process)
        {
            try { if(process!=null && !process.HasExited) process.Kill(); }
            catch(InvalidOperationException) { }
            catch(System.ComponentModel.Win32Exception) { }
        }

        public void Dispose() { lock(processLock) Kill(child); }

        public static string Failure(Task<int> completion)
        {
            switch(completion.Status==TaskStatus.RanToCompletion ? completion.Result : -1) {
                case 10: return "Reachy rejected the SSH login. Check the saved username and password or SSH key.";
                case 11: return "Reachy's SSH host key changed. Verify the robot before updating its known host key.";
                case 12: return "Reachy's ReSpeaker is unavailable. Check the robot audio device.";
                default: return "Reachy audio connection was lost or could not start. Check the selected route and SSH service.";
            }
        }
    }

    internal sealed class ReachyMicrophone : IAudioInput
    {
        const string Id="reachy-mic";
        readonly ReachyAudioConnection connection;
        readonly string endpoint,source;
        Capture capture;
        bool disposed,failed;

        sealed class Capture
        {
            const int BufferBytes=SpeechPcm.Rate*2*2;
            readonly byte[] buffer=new byte[BufferBytes];
            int count;
            bool stopped;
            public bool Overflow { get; private set; }
            public long LastData { get; private set; }=Stopwatch.GetTimestamp();
            public ReachyAudioJob Job;

            public void Read(Stream input)
            {
                var block=new byte[4096];
                try {
                    for(int length;(length=input.Read(block,0,block.Length))!=0;) {
                        lock(buffer) {
                            if(stopped) return;
                            if(count+length>buffer.Length) { Overflow=true; return; }
                            Buffer.BlockCopy(block,0,buffer,count,length);
                            count+=length;
                            LastData=Stopwatch.GetTimestamp();
                        }
                    }
                } finally { Array.Clear(block,0,block.Length); }
            }

            public bool TimedOut()
            {
                lock(buffer) return Overflow || Stopwatch.GetTimestamp()-LastData>6*Stopwatch.Frequency;
            }

            public float[] Drain()
            {
                lock(buffer) {
                    var samples=new float[count/2];
                    for(int i=0;i<samples.Length;i++) samples[i]=(short)(buffer[2*i]|buffer[2*i+1]<<8)/32768f;
                    int used=samples.Length*2;
                    bool partial=(count&1)!=0;
                    byte last=partial ? buffer[used] : (byte)0;
                    Array.Clear(buffer,0,count);
                    buffer[0]=last;
                    count=partial ? 1 : 0;
                    return samples;
                }
            }

            public void Stop()
            {
                lock(buffer) { stopped=true; Array.Clear(buffer,0,count); count=0; }
                Job?.Dispose();
            }
        }

        public ReachyMicrophone(ReachyAudioConnection connection,string endpoint,string source)
        { this.connection=connection; this.endpoint=endpoint; this.source=source; }
        public InputDevice[] Devices { get; }=new[] { new InputDevice(Id,"Reachy microphone") };
        public string SelectedId => Id;
        public string SelectedName => Devices[0].Name;
        public string Status { get; private set; }="Reachy microphone off.";
        public bool Available => !disposed && !failed;
        public bool Capturing => capture!=null;
        public int SampleRate => SpeechPcm.Rate;
        public void Refresh() { if(!disposed && !Capturing) { failed=false; Status="Reachy microphone off."; } }
        public void Select(string endpointId) { if(endpointId!=Id) throw new ArgumentException("Unknown Reachy audio device."); }

        public bool Start()
        {
            if(!Available) return false;
            if(Capturing) return true;
            var next=new Capture();
            try {
                next.Job=connection.Start(endpoint,source,capture:next.Read);
                capture=next;
                Status="Capturing from Reachy's microphone.";
                return true;
            }
            catch { failed=true; Status="Reachy audio runtime could not start."; return false; }
        }

        public void Poll()
        {
            if(capture==null) return;
            var completion=capture.Job.Completion;
            if(!completion.IsCompleted && !capture.TimedOut()) return;
            Stop();
            failed=true;
            Status=completion.IsCompleted ? ReachyAudioJob.Failure(completion) : "No recent audio from Reachy's microphone.";
        }

        public float[] Drain() => capture?.Drain() ?? Array.Empty<float>();
        public void Stop() { capture?.Stop(); capture=null; if(!failed) Status="Reachy microphone off."; }
        public void Dispose() { Stop(); disposed=true; }
    }

    internal sealed class ReachySpeaker : ISpeechOutput
    {
        const string Id="reachy-speaker";
        readonly ReachyAudioConnection connection;
        readonly string endpoint,source;
        ReachyAudioJob playback;
        bool disposed;

        public ReachySpeaker(ReachyAudioConnection connection,string endpoint,string source)
        { this.connection=connection; this.endpoint=endpoint; this.source=source; }
        public SpeechEndpoint[] Devices { get; }=new[] { new SpeechEndpoint(Id,"Reachy speaker") };
        public string SelectedId => Id;
        public string SelectedName => Devices[0].Name;
        public bool Available => !disposed && !string.IsNullOrEmpty(endpoint);
        public void Refresh() { }
        public void Select(string id) { if(id!=Id) throw new ArgumentException("Unknown Reachy audio device."); }

        public async Task Play(byte[] pcm)
        {
            if(!Available || playback!=null) throw new InvalidOperationException("Reachy speaker is unavailable or busy.");
            if(pcm==null || pcm.Length<SpeechPcm.Rate/5 || pcm.Length>SpeechPcm.MaxOutputBytes || pcm.Length%2!=0)
                throw new FormatException("Invalid PCM audio.");
            var job=connection.Start(endpoint,source,pcm);
            playback=job;
            if(await job.Completion.ConfigureAwait(false)!=0) throw new IOException(ReachyAudioJob.Failure(job.Completion));
        }

        public void Stop() { playback?.Dispose(); playback=null; }
        public void Dispose() { Stop(); disposed=true; }
    }
}
