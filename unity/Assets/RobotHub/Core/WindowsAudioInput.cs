using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Dsp;
using NAudio.Wave;

namespace RobotHub
{
    public sealed class InputDevice
    {
        public readonly string Id, Name;
        public readonly bool IsDefault;
        public InputDevice(string id,string name,bool isDefault=false) { Id=id; Name=name; IsDefault=isDefault; }
    }
    public interface IAudioInput : IDisposable
    {
        InputDevice[] Devices { get; }
        string SelectedId { get; }
        string SelectedName { get; }
        string Status { get; }
        bool Available { get; }
        bool Capturing { get; }
        int SampleRate { get; }
        void Refresh();
        void Select(string endpointId);
        bool Start();
        void Poll();
        float[] Drain();
        void Stop();
    }
    internal interface IWindowsInputCapture : IDisposable
    {
        WaveFormat Format { get; }
        event Action<byte[],int> Data;
        event Action Stopped;
        void Start();
    }
    internal interface IWindowsInputBackend : IDisposable
    {
        InputDevice[] Enumerate(out string defaultId);
        bool Available(string id);
        IWindowsInputCapture Open(string id);
    }
    // Only Start activates capture. All public operations belong to the creating
    // Unity thread; native callbacks copy bounded data and never call Unity APIs.
    public sealed class WindowsAudioInput : IAudioInput
    {
        readonly int ownerThread=Thread.CurrentThread.ManagedThreadId;
        readonly object bufferLock=new object();
        readonly Queue<byte[]> pending=new Queue<byte[]>();
        IWindowsInputBackend backend;
        IWindowsInputCapture capture;
        InputConverter converter;
        int queuedBytes, byteLimit, blockAlign;
        long generation, lastDataTicks;
        bool accepting, disposed, releaseFailed;
        string callbackFault;
        public InputDevice[] Devices { get; private set; }=Array.Empty<InputDevice>();
        public string SelectedId { get; private set; }
        public string SelectedName { get; private set; }="No input selected";
        public string Status { get; private set; }="Microphone off.";
        public bool Capturing { get; private set; }
        public int SampleRate => SpeechPcm.Rate;
        public WindowsAudioInput()
        {
            try { backend=new NativeInputBackend(); Refresh(); }
            catch { Status="Windows microphone endpoints unavailable."; }
        }
        internal WindowsAudioInput(IWindowsInputBackend backend)
        {
            this.backend=backend ?? throw new ArgumentNullException(nameof(backend)); Refresh();
        }
        void RequireOwner()
        {
            if(Thread.CurrentThread.ManagedThreadId!=ownerThread) throw new InvalidOperationException("Input operations require the owning thread.");
            if(disposed) throw new ObjectDisposedException(nameof(WindowsAudioInput));
        }
        public void Refresh()
        {
            RequireOwner();
            try
            {
                if(backend==null) backend=new NativeInputBackend();
                string defaultId;
                var listed=backend.Enumerate(out defaultId);
                var ordered=new List<InputDevice>();
                foreach(var device in listed) if(device.Id==defaultId)
                    ordered.Add(new InputDevice(device.Id,device.Name,true));
                foreach(var device in listed) if(device.Id!=defaultId)
                    ordered.Add(new InputDevice(device.Id,device.Name));
                Devices=ordered.ToArray();
                // Select exactly the Multimedia default initially, never an arbitrary
                // first device. Subsequent refreshes preserve the pinned endpoint ID.
                if(SelectedId==null && defaultId!=null)
                    foreach(var device in Devices) if(device.Id==defaultId)
                    { SelectedId=device.Id; SelectedName=device.Name; break; }
                if(!Capturing) Status=Available ? "Microphone off." : "Selected microphone unavailable or muted.";
            }
            catch { Devices=Array.Empty<InputDevice>(); Status="Windows microphone endpoints unavailable."; }
        }
        public void Select(string endpointId)
        {
            RequireOwner();
            if(Capturing) throw new InvalidOperationException("Input busy.");
            InputDevice selected=null;
            foreach(var device in Devices) if(device.Id==endpointId) { selected=device; break; }
            if(selected==null) throw new InvalidOperationException("Input unavailable.");
            SelectedId=selected.Id; SelectedName=selected.Name;
            Status=Available ? "Microphone off." : "Selected microphone unavailable or muted.";
        }
        public bool Available
        {
            get
            {
                if(disposed || releaseFailed || backend==null || SelectedId==null) return false;
                try { return backend.Available(SelectedId); } catch { return false; }
            }
        }
        public bool Start()
        {
            RequireOwner();
            if(Capturing && !releaseFailed) return true;
            Stop();
            if(capture!=null) return false;
            if(!Available) { Status="Selected microphone unavailable or muted."; return false; }
            try
            {
                capture=backend.Open(SelectedId);
                converter=new InputConverter(capture.Format);
                long current;
                lock(bufferLock)
                {
                    current=++generation; blockAlign=capture.Format.BlockAlign;
                    byteLimit=checked(capture.Format.SampleRate*blockAlign*2);
                    lastDataTicks=Stopwatch.GetTimestamp(); accepting=true;
                }
                capture.Data+=(data,count)=>Buffer(current,data,count);
                capture.Stopped+=()=>CaptureStopped(current);
                Capturing=true; capture.Start(); Status="Listening on selected microphone."; return true;
            }
            catch { Stop(); if(!releaseFailed) Status="Microphone could not start. Check Windows microphone access."; return false; }
        }
        void Buffer(long current,byte[] data,int count)
        {
            lock(bufferLock)
            {
                if(current!=generation || !accepting || count==0) return;
                if(data==null || count<0 || count>data.Length || count%blockAlign!=0)
                { FailBuffer("Microphone delivered invalid samples."); return; }
                if(count>byteLimit-queuedBytes)
                { FailBuffer("Microphone buffer overrun. Audio discarded."); return; }
                var copy=new byte[count]; Array.Copy(data,copy,count);
                pending.Enqueue(copy); queuedBytes+=count; lastDataTicks=Stopwatch.GetTimestamp();
            }
        }
        void FailBuffer(string message)
        {
            callbackFault=message; accepting=false; pending.Clear(); queuedBytes=0;
        }
        void CaptureStopped(long current)
        {
            lock(bufferLock) if(current==generation && accepting)
                FailBuffer("Microphone disconnected or capture stopped. Audio discarded.");
        }
        public void Poll()
        {
            RequireOwner();
            if(!Capturing) return;
            string fault; long last;
            lock(bufferLock) { fault=callbackFault; last=lastDataTicks; }
            if(fault==null && !Available) fault="Selected microphone unavailable or muted. Audio discarded.";
            if(fault==null && (Stopwatch.GetTimestamp()-last)/(double)Stopwatch.Frequency>3)
                fault="Microphone delivered no samples. Check device and Windows access.";
            if(fault!=null) { Stop(); if(!releaseFailed) Status=fault; }
        }
        public float[] Drain()
        {
            RequireOwner(); Poll();
            if(!Capturing) return Array.Empty<float>();
            byte[][] chunks;
            lock(bufferLock) { chunks=pending.ToArray(); pending.Clear(); queuedBytes=0; }
            try
            {
                var output=new List<float>();
                foreach(var chunk in chunks) output.AddRange(converter.Convert(chunk));
                Poll();
                return Capturing ? output.ToArray() : Array.Empty<float>();
            }
            catch { Stop(); if(!releaseFailed) Status="Microphone sample conversion failed. Audio discarded."; return Array.Empty<float>(); }
        }
        public void Stop()
        {
            RequireOwner();
            lock(bufferLock)
            {
                ++generation; accepting=false; pending.Clear(); queuedBytes=0; callbackFault=null;
            }
            converter=null;
            try { capture?.Dispose(); capture=null; releaseFailed=false; Capturing=false; }
            catch(InputReleasePendingException)
            {
                releaseFailed=true; Capturing=true;
                Status="Microphone release pending. Capture ownership is retained."; return;
            }
            catch
            {
                // Submission is fenced, but native ownership is unresolved. Retain
                // the capture for a cleanup retry; never open a second microphone.
                releaseFailed=true; Capturing=true;
                Status="Microphone release failed. Capture ownership is unresolved."; return;
            }
            Status="Microphone off.";
        }
        public void Dispose()
        {
            if(disposed) return;
            RequireOwner(); Stop();
            if(capture!=null) throw new InvalidOperationException("Microphone capture could not be released.");
            disposed=true;
            try { backend?.Dispose(); } catch { }
            backend=null; Devices=Array.Empty<InputDevice>(); Status="Microphone disposed.";
        }
        // Input-driven WDL retains interpolation/filter state across callback chunks
        // and main-thread drains. Every output is mono at the SpeechPcm contract rate.
        internal sealed class InputConverter
        {
            readonly WaveFormat format;
            readonly bool floating;
            readonly WdlResampler resampler=new WdlResampler();
            internal InputConverter(WaveFormat format)
            {
                this.format=format ?? throw new ArgumentNullException(nameof(format));
                var subtype=(format as WaveFormatExtensible)?.SubFormat;
                floating=format.Encoding==WaveFormatEncoding.IeeeFloat || subtype==new Guid("00000003-0000-0010-8000-00aa00389b71");
                bool integer=format.Encoding==WaveFormatEncoding.Pcm || subtype==new Guid("00000001-0000-0010-8000-00aa00389b71");
                if(format.SampleRate<8000 || format.SampleRate>192000 || format.Channels<1 || format.Channels>8 ||
                    (!floating && !integer) || (floating && format.BitsPerSample!=32) ||
                    (integer && format.BitsPerSample!=8 && format.BitsPerSample!=16 && format.BitsPerSample!=24 && format.BitsPerSample!=32) ||
                    format.BlockAlign!=format.Channels*(format.BitsPerSample/8))
                    throw new NotSupportedException("Unsupported input mix format.");
                resampler.SetMode(true,2,false); resampler.SetFilterParms();
                resampler.SetFeedMode(true); resampler.SetRates(format.SampleRate,SpeechPcm.Rate);
            }
            internal float[] Convert(byte[] bytes)
            {
                if(bytes==null || bytes.Length%format.BlockAlign!=0 || bytes.Length>format.SampleRate*format.BlockAlign*2)
                    throw new FormatException("Invalid input audio block.");
                int frames=bytes.Length/format.BlockAlign;
                if(frames==0) return Array.Empty<float>();
                float[] input; int offset;
                int prepared=resampler.ResamplePrepare(frames,1,out input,out offset);
                if(prepared!=frames) throw new InvalidOperationException("Input resampler capacity.");
                int width=format.BitsPerSample/8;
                for(int frame=0;frame<frames;frame++)
                {
                    double mono=0;
                    for(int channel=0;channel<format.Channels;channel++)
                    {
                        int index=frame*format.BlockAlign+channel*width;
                        float value;
                        if(floating) value=BitConverter.ToSingle(bytes,index);
                        else if(width==1) value=(bytes[index]-128)/128f;
                        else if(width==2) value=(short)(bytes[index]|bytes[index+1]<<8)/32768f;
                        else if(width==3)
                        {
                            int raw=bytes[index]|bytes[index+1]<<8|bytes[index+2]<<16;
                            if((raw&0x800000)!=0) raw|=unchecked((int)0xff000000);
                            value=raw/8388608f;
                        }
                        else value=BitConverter.ToInt32(bytes,index)/2147483648f;
                        if(float.IsNaN(value) || float.IsInfinity(value)) throw new FormatException("Invalid input audio sample.");
                        mono+=Math.Max(-1,Math.Min(1,value));
                    }
                    input[offset+frame]=(float)(mono/format.Channels);
                }
                // Keep one native frame in WDL. Draining until exhaustion can step
                // beyond a fractional source boundary; WDL then discards that phase
                // on the next input-driven chunk, changing duration at high rates.
                int available=frames+(int)Math.Round(resampler.GetCurrentLatency()*format.SampleRate);
                var result=new float[Math.Max(0,(int)Math.Floor((available-1)*(double)SpeechPcm.Rate/format.SampleRate))];
                int count=resampler.ResampleOut(result,0,frames,result.Length,1);
                Array.Resize(ref result,count); return result;
            }
        }
        sealed class NativeInputBackend : IWindowsInputBackend
        {
            readonly MMDeviceEnumerator enumerator=new MMDeviceEnumerator();
            public InputDevice[] Enumerate(out string defaultId)
            {
                defaultId=null;
                try { using(var device=enumerator.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Multimedia)) defaultId=device.ID; }
                catch { /* Active devices may exist without a configured default. */ }
                var result=new List<InputDevice>();
                foreach(var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture,DeviceState.Active))
                    using(device) result.Add(new InputDevice(device.ID,device.FriendlyName));
                return result.ToArray();
            }
            public bool Available(string id)
            {
                using(var device=enumerator.GetDevice(id)) return device.DataFlow==DataFlow.Capture && device.State==DeviceState.Active &&
                    !device.AudioEndpointVolume.Mute && device.AudioEndpointVolume.MasterVolumeLevelScalar>0;
            }
            public IWindowsInputCapture Open(string id) => new NativeCapture(enumerator.GetDevice(id));
            public void Dispose() => enumerator.Dispose();
        }
        sealed class NativeCapture : IWindowsInputCapture
        {
            readonly MMDevice endpoint;
            readonly WasapiCapture recorder;
            readonly CaptureRelease release;
            public WaveFormat Format => recorder.WaveFormat;
            public event Action<byte[],int> Data;
            public event Action Stopped;
            public NativeCapture(MMDevice endpoint)
            {
                this.endpoint=endpoint;
                try
                {
                    if(endpoint.DataFlow!=DataFlow.Capture || endpoint.State!=DeviceState.Active)
                        throw new InvalidOperationException("Input unavailable.");
                    recorder=new WasapiCapture(endpoint,false,100) { ShareMode=AudioClientShareMode.Shared };
                    recorder.DataAvailable+=(sender,args)=>Data?.Invoke(args.Buffer,args.BytesRecorded);
                    recorder.RecordingStopped+=(sender,args)=>Stopped?.Invoke();
                    release=new CaptureRelease(()=>
                    {
                        try { recorder.Dispose(); } finally { endpoint.Dispose(); }
                    });
                }
                catch { endpoint.Dispose(); throw; }
            }
            public void Start() => recorder.StartRecording();
            public void Dispose()
            {
                // Native Dispose contains an unbounded driver/thread join. It runs
                // outside Unity; pending ownership is retained by the wrapper.
                release.Complete();
            }
        }
        internal sealed class CaptureRelease
        {
            readonly Action dispose;
            Task task;
            internal CaptureRelease(Action dispose) { this.dispose=dispose; }
            internal bool Completed => task!=null && task.IsCompleted;
            internal void Complete()
            {
                if(task==null || task.IsFaulted || task.IsCanceled)
                {
                    task=Task.Run(dispose);
                    // Bound the initial owner wait; subsequent pending checks never
                    // wait. A stuck driver cannot block STOP/UI indefinitely.
                    if(!task.Wait(250)) throw new InputReleasePendingException();
                }
                if(!task.IsCompleted) throw new InputReleasePendingException();
                task.GetAwaiter().GetResult();
            }
        }
        internal sealed class InputReleasePendingException : InvalidOperationException
        {
            internal InputReleasePendingException() : base("Microphone release pending.") { }
        }
    }
}
