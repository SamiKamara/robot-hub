using System;
using System.Collections.Generic;
using Stopwatch=System.Diagnostics.Stopwatch;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using UnityEngine;

namespace RobotHub
{
    public static class WindowsAudioInputChecks
    {
        sealed class Capture : IWindowsInputCapture
        {
            public WaveFormat Format { get; set; }=WaveFormat.CreateIeeeFloatWaveFormat(48000,2);
            public event Action<byte[],int> Data;
            public event Action Stopped;
            public bool Started, Disposed, FailStart, FailDispose;
            public void Start() { if(FailStart) throw new InvalidOperationException("Private device error"); Started=true; }
            public void Dispose() { if(FailDispose) throw new InvalidOperationException("Private release error"); Disposed=true; Stopped?.Invoke(); }
            public void Send(byte[] bytes,int count=-1) => Data?.Invoke(bytes,count<0?bytes.Length:count);
            public void End() => Stopped?.Invoke();
            public Action<byte[],int> DataSnapshot() => Data;
            public Action StopSnapshot() => Stopped;
        }
        sealed class Backend : IWindowsInputBackend
        {
            public InputDevice[] Devices={new InputDevice("first","First"),new InputDevice("default","Default")};
            public string Default="default";
            public readonly HashSet<string> Usable=new HashSet<string>{"first","default"};
            public readonly List<Capture> Opened=new List<Capture>();
            public bool FailStart, Disposed;
            public InputDevice[] Enumerate(out string defaultId) { defaultId=Default; return Devices; }
            public bool Available(string id) => Usable.Contains(id);
            public IWindowsInputCapture Open(string id)
            { var capture=new Capture { FailStart=FailStart }; Opened.Add(capture); return capture; }
            public void Dispose() { Disposed=true; }
        }
        static void Check(bool value,string message) { if(!value) throw new Exception("Windows audio input: "+message); }
        static byte[] FloatBlock(int frames,float left=.5f,float right=.5f)
        {
            var bytes=new byte[frames*8];
            for(int i=0;i<frames;i++)
            { Array.Copy(BitConverter.GetBytes(left),0,bytes,i*8,4); Array.Copy(BitConverter.GetBytes(right),0,bytes,i*8+4,4); }
            return bytes;
        }
        static void EndpointChecks()
        {
            var backend=new Backend();
            using(var input=new WindowsAudioInput(backend))
            {
                Check(input.SelectedId=="default" && input.Devices[0].Id=="default" && input.Devices[0].IsDefault &&
                    !input.Capturing && backend.Opened.Count==0,"default identity/order or constructor activated capture");
                backend.Default="first"; input.Refresh();
                Check(input.SelectedId=="default" && input.Devices[0].Id=="first","refresh silently followed changed Windows default");
                backend.Usable.Remove("default"); input.Refresh();
                Check(!input.Available && !input.Start() && backend.Opened.Count==0 && input.SelectedId=="default","missing/muted endpoint fell back");
                input.Select("first"); Check(input.SelectedId=="first" && input.Start(),"explicit device selection");
                bool refused=false;
                try { input.Select("default"); } catch(InvalidOperationException) { refused=true; }
                Check(refused && input.SelectedId=="first","selection changed during capture");
                input.Stop(); refused=false;
                try { input.Select("unknown"); } catch(InvalidOperationException) { refused=true; }
                Check(refused && input.SelectedId=="first","unknown endpoint silently selected");
            }
            Check(backend.Disposed && backend.Opened[0].Disposed,"endpoint/capture not disposed");
            backend=new Backend { Default=null };
            using(var input=new WindowsAudioInput(backend))
                Check(input.SelectedId==null && !input.Available && !input.Start() && backend.Opened.Count==0,"no-default endpoint fell back to first device");
        }
        static void LifecycleChecks()
        {
            var backend=new Backend();
            using(var input=new WindowsAudioInput(backend))
            {
                Check(input.Start() && input.Start() && backend.Opened.Count==1,"duplicate start opened another capture");
                var first=backend.Opened[0]; var staleData=first.DataSnapshot(); var staleStop=first.StopSnapshot();
                var bytes=FloatBlock(4800); first.Send(bytes); Array.Clear(bytes,0,bytes.Length);
                var samples=input.Drain();
                Check(samples.Length>2300 && samples.Length<2500 && samples[samples.Length/2]>.49f && input.SampleRate==SpeechPcm.Rate,
                    "callback bytes were not copied or resampled to mono24k");
                Check(input.Drain().Length==0,"drained samples replayed");
                first.Send(FloatBlock(480)); input.Stop();
                Check(!input.Capturing && first.Disposed && input.Drain().Length==0,"stop kept buffered audio/capture");
                Check(input.Start(),"restart failed");
                staleData(FloatBlock(4800),4800*8); staleStop(); input.Poll();
                Check(input.Capturing && input.Drain().Length==0,"old callbacks contaminated new capture");
                var second=backend.Opened[1]; second.Send(FloatBlock(480)); backend.Usable.Clear(); input.Poll();
                Check(!input.Capturing && second.Disposed && input.Drain().Length==0 && input.Status.Contains("muted"),"muted input not discarded/stopped");
                backend.Usable.Add("default"); Check(input.Start(),"unmuted input failed");
                backend.Opened[2].Send(FloatBlock(480)); backend.Opened[2].End(); input.Poll();
                Check(!input.Capturing && input.Drain().Length==0 && input.Status.Contains("discarded"),"unexpected stop submitted partial audio");
                Check(input.Start(),"overflow setup");
                backend.Opened[3].Send(FloatBlock(48000)); backend.Opened[3].Send(FloatBlock(48000)); backend.Opened[3].Send(FloatBlock(1));
                input.Poll(); Check(!input.Capturing && input.Drain().Length==0 && input.Status.Contains("overrun"),"bounded buffer silently dropped/replayed audio");
                Check(input.Start(),"invalid sample setup"); backend.Opened[4].Send(new byte[7]); input.Poll();
                Check(!input.Capturing && input.Drain().Length==0 && input.Status.Contains("invalid"),"misaligned callback accepted");
                backend.FailStart=true;
                Check(!input.Start() && backend.Opened[5].Disposed && !input.Capturing && !input.Status.Contains("Private"),"failed start leaked resources/device exception");
                bool wrongThread=false;
                var worker=new Thread(()=> { try { input.Drain(); } catch(InvalidOperationException) { wrongThread=true; } });
                worker.Start(); worker.Join(); Check(wrongThread,"input drain accepted a non-owner thread");
                backend.FailStart=false; Check(input.Start(),"release-failure setup");
                var unresolved=backend.Opened[6]; unresolved.FailDispose=true; unresolved.Send(FloatBlock(480)); input.Stop();
                Check(input.Capturing && !input.Available && !input.Start() && backend.Opened.Count==7 && input.Drain().Length==0 &&
                    input.Status.Contains("unresolved"),"failed release lost ownership or opened a second microphone");
                bool releaseRejected=false;
                try { input.Dispose(); } catch(InvalidOperationException) { releaseRejected=true; }
                Check(releaseRejected && !backend.Disposed,"dispose claimed unresolved capture released");
                unresolved.FailDispose=false; input.Stop();
                Check(!input.Capturing && unresolved.Disposed && input.Available,"failed release cleanup did not recover");
            }
        }
        static void ConversionChecks()
        {
            foreach(int rate in new[]{8000,24000,44100,48000,96000,192000})
            {
                var format=WaveFormat.CreateIeeeFloatWaveFormat(rate,2);
                var bytes=FloatBlock(rate/2,.6f,.2f);
                var whole=new WindowsAudioInput.InputConverter(format).Convert(bytes);
                var streaming=new WindowsAudioInput.InputConverter(format); var joined=new List<float>();
                int chunkFrames=Math.Max(1,rate/113);
                for(int at=0;at<bytes.Length;)
                {
                    int count=Math.Min(chunkFrames*8,bytes.Length-at); var chunk=new byte[count]; Array.Copy(bytes,at,chunk,0,count);
                    joined.AddRange(streaming.Convert(chunk)); at+=count;
                }
                Check(Math.Abs(whole.Length-SpeechPcm.Rate/2)<8 && whole.Length==joined.Count,"resampling rate/duration or chunk discontinuity: "+rate+" Hz, "+whole.Length+"/"+joined.Count);
                for(int i=0;i<whole.Length;i++) Check(Math.Abs(whole[i]-joined[i])<.0001f,"filter/interpolation state reset at a callback boundary");
                Check(Math.Abs(whole[whole.Length/2]-.4)<.005,"stereo downmix");
                for(int frame=0;frame<bytes.Length/8;frame++)
                {
                    float tone=(float)Math.Sin(2*Math.PI*517*frame/rate);
                    Array.Copy(BitConverter.GetBytes(tone*.5f),0,bytes,frame*8,4);
                    Array.Copy(BitConverter.GetBytes(tone*.25f),0,bytes,frame*8+4,4);
                }
                whole=new WindowsAudioInput.InputConverter(format).Convert(bytes);
                streaming=new WindowsAudioInput.InputConverter(format); joined.Clear();
                for(int at=0;at<bytes.Length;)
                {
                    int count=Math.Min(chunkFrames*8,bytes.Length-at); var chunk=new byte[count]; Array.Copy(bytes,at,chunk,0,count);
                    joined.AddRange(streaming.Convert(chunk)); at+=count;
                }
                Check(whole.Length==joined.Count,"tone duration changed at callback boundaries");
                for(int i=0;i<whole.Length;i++) Check(Math.Abs(whole[i]-joined[i])<.0001f,"tone phase/filter discontinuity at callback boundaries");
            }
            foreach(int bits in new[]{8,16,24,32})
            {
                var bytes=new byte[2400*(bits/8)];
                for(int i=0;i<2400;i++)
                {
                    if(bits==8) bytes[i]=192;
                    else bytes[i*(bits/8)+(bits/8)-1]=64;
                }
                var result=new WindowsAudioInput.InputConverter(new WaveFormat(24000,bits,1)).Convert(bytes);
                Check(Math.Abs(result[result.Length/2]-.5)<.001,"PCM signed/endian conversion "+bits);
            }
            var mono=new WindowsAudioInput.InputConverter(WaveFormat.CreateIeeeFloatWaveFormat(24000,1));
            bool rejected=false;
            try { mono.Convert(BitConverter.GetBytes(float.NaN)); } catch(FormatException) { rejected=true; }
            Check(rejected,"non-finite microphone sample accepted");
            rejected=false;
            try { new WindowsAudioInput.InputConverter(new WaveFormat(48000,16,9)); } catch(NotSupportedException) { rejected=true; }
            Check(rejected,"unsupported channel count accepted");
            var wav=SpeechPcm.Wav(new WindowsAudioInput.InputConverter(WaveFormat.CreateIeeeFloatWaveFormat(48000,2)).Convert(FloatBlock(48000)),SpeechPcm.Rate);
            Check(BitConverter.ToInt32(wav,24)==SpeechPcm.Rate && BitConverter.ToInt16(wav,22)==1,"normalized capture incompatible with WAV contract");
        }
        static void ReleaseWaitChecks()
        {
            using(var unblock=new ManualResetEventSlim(false))
            {
                int calls=0;
                var release=new WindowsAudioInput.CaptureRelease(()=> { Interlocked.Increment(ref calls); unblock.Wait(); });
                var clock=Stopwatch.StartNew(); bool pending=false;
                try { release.Complete(); } catch(WindowsAudioInput.InputReleasePendingException) { pending=true; }
                Check(pending && clock.Elapsed.TotalSeconds<.6,"stuck native release blocked owner indefinitely");
                clock.Restart(); pending=false;
                try { release.Complete(); } catch(WindowsAudioInput.InputReleasePendingException) { pending=true; }
                Check(pending && clock.Elapsed.TotalSeconds<.1 && calls==1,"pending release waited again or started a duplicate disposal");
                unblock.Set();
                Check(SpinWait.SpinUntil(()=>release.Completed,1000),"background release did not finish");
                release.Complete(); Check(calls==1,"completed release retried");
            }
        }
        public static void Run()
        {
            EndpointChecks(); LifecycleChecks(); ConversionChecks(); ReleaseWaitChecks();
            Debug.Log("HUB_WINDOWS_INPUT_OFFLINE_PASS: fake endpoints/capture only; no microphone activated.");
        }
        // Read-only packaged probe. Root may call this independently of capture tests.
        public static void RunWindowsEnumeration()
        {
            string expected=null;
            using(var enumerator=new MMDeviceEnumerator())
            {
                try { using(var device=enumerator.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Multimedia)) expected=device.ID; }
                catch { }
            }
            using(var input=new WindowsAudioInput())
            {
                Check(!input.Capturing && input.SelectedId==expected,"host default capture ID mismatch or enumeration activated microphone");
                if(expected!=null) Check(input.Devices.Length>0 && input.Devices[0].Id==expected && input.Devices[0].IsDefault,"host default not first");
                Debug.Log("HUB_WINDOWS_INPUT_ENUMERATION_PASS: default identity checked; microphone off; devices="+input.Devices.Length);
            }
        }
    }
}
