using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace RobotHub
{
    public sealed class SpeechEndpoint
    {
        public readonly string Id, Name;
        public SpeechEndpoint(string id,string name) { Id=id; Name=name; }
    }
    public interface ISpeechOutput : IDisposable
    {
        SpeechEndpoint[] Devices { get; }
        string SelectedId { get; }
        string SelectedName { get; }
        void Refresh();
        void Select(string id);
        bool Available { get; }
        Task Play(byte[] pcm);
        void Stop();
    }
    // Windows host endpoints only. A stable endpoint ID is pinned until explicit selection.
    // No microphone, loopback capture, system-default changes, or automatic fallback.
    public sealed class WindowsSpeechOutput : ISpeechOutput
    {
        MMDeviceEnumerator enumerator;
        MMDevice endpoint;
        WasapiOut player;
        RawSourceWaveStream stream;
        TaskCompletionSource<bool> completion;
        bool disposed;
        public SpeechEndpoint[] Devices { get; private set; }=Array.Empty<SpeechEndpoint>();
        public string SelectedId { get; private set; }
        public string SelectedName { get; private set; }="No output selected";
        public WindowsSpeechOutput()
        {
            try
            {
                enumerator=new MMDeviceEnumerator(); Refresh();
                using(var initial=enumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia)) Select(initial.ID);
            }
            catch { /* UI remains available for refresh/selection; never silently fall back. */ }
        }
        public void Refresh()
        {
            if(disposed) throw new ObjectDisposedException(nameof(WindowsSpeechOutput));
            if(enumerator==null) enumerator=new MMDeviceEnumerator();
            var result=new List<SpeechEndpoint>();
            foreach(var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active))
                using(device) result.Add(new SpeechEndpoint(device.ID,device.FriendlyName));
            Devices=result.ToArray();
        }
        public void Select(string id)
        {
            if(disposed || completion!=null) throw new InvalidOperationException("Output busy.");
            using(var device=enumerator.GetDevice(id))
            {
                if(device.DataFlow!=DataFlow.Render || device.State!=DeviceState.Active) throw new InvalidOperationException("Output unavailable.");
                SelectedId=device.ID; SelectedName=device.FriendlyName;
            }
        }
        public bool Available
        {
            get
            {
                if(disposed || enumerator==null || SelectedId==null) return false;
                try
                {
                    using(var device=enumerator.GetDevice(SelectedId))
                        return device.State==DeviceState.Active && !device.AudioEndpointVolume.Mute && device.AudioEndpointVolume.MasterVolumeLevelScalar>0;
                }
                catch { return false; }
            }
        }
        public Task Play(byte[] pcm)
        {
            if(disposed || completion!=null || !Available) throw new InvalidOperationException("Selected output unavailable or muted.");
            SpeechPcm.Decode(pcm); // enforce the same bounded 24 kHz mono PCM contract
            var result=new TaskCompletionSource<bool>(); completion=result;
            try
            {
                endpoint=enumerator.GetDevice(SelectedId);
                player=new WasapiOut(endpoint,AudioClientShareMode.Shared,true,100);
                var mix=endpoint.AudioClient.MixFormat;
                stream=new RawSourceWaveStream(new MemoryStream(ConvertToMix(pcm,mix),false),mix);
                var currentStream=stream;
                player.PlaybackStopped+=(sender,args)=>
                {
                    // Captured completion belongs only to this playback, even if callback arrives after stop.
                    if(result.Task.IsCompleted) return;
                    if(args.Exception!=null || currentStream.Position<currentStream.Length)
                        result.TrySetException(new InvalidOperationException("Selected output playback failed."));
                    else result.TrySetResult(true);
                };
                player.Init(stream); player.Play(); return result.Task;
            }
            catch { Stop(); throw; }
        }
        internal static byte[] ConvertToMix(byte[] pcm,WaveFormat mix)
        {
            SpeechPcm.Decode(pcm);
            var subtype=(mix as WaveFormatExtensible)?.SubFormat;
            bool floating=mix.Encoding==WaveFormatEncoding.IeeeFloat || subtype==new Guid("00000003-0000-0010-8000-00aa00389b71");
            bool integer=mix.Encoding==WaveFormatEncoding.Pcm || subtype==new Guid("00000001-0000-0010-8000-00aa00389b71");
            if(mix.SampleRate<8000 || mix.SampleRate>192000 || mix.Channels<1 || mix.Channels>8 ||
                (!floating && !integer) || (floating && mix.BitsPerSample!=32) ||
                (integer && mix.BitsPerSample!=16 && mix.BitsPerSample!=24 && mix.BitsPerSample!=32))
                throw new NotSupportedException("Unsupported output mix format.");
            using(var input=new RawSourceWaveStream(new MemoryStream(pcm,false),new WaveFormat(SpeechPcm.Rate,16,1)))
            using(var memory=new MemoryStream())
            using(var writer=new BinaryWriter(memory))
            {
                var resampler=new WdlResamplingSampleProvider(input.ToSampleProvider(),mix.SampleRate);
                var samples=new float[512]; int count;
                while((count=resampler.Read(samples,0,samples.Length))>0)
                {
                    for(int i=0;i<count;i++) for(int channel=0;channel<mix.Channels;channel++)
                    {
                        // Mono to front left/right; remaining surround channels stay silent.
                        float sample=channel<2 ? Math.Max(-1,Math.Min(1,samples[i])) : 0;
                        if(floating) writer.Write(sample);
                        else
                        {
                            long value=(long)(sample*((1L<<(mix.BitsPerSample-1))-1));
                            for(int b=0;b<mix.BitsPerSample/8;b++) writer.Write((byte)(value>>(8*b)));
                        }
                    }
                    if(memory.Length>128*1024*1024) throw new InvalidOperationException("Output buffer limit.");
                }
                return memory.ToArray();
            }
        }
        public void Stop()
        {
            completion?.TrySetCanceled(); completion=null;
            // WasapiOut.Stop joins its playback thread and flushes the audio client.
            player?.Dispose(); player=null; stream?.Dispose(); stream=null; endpoint?.Dispose(); endpoint=null;
        }
        public void Dispose()
        {
            if(disposed) return;
            disposed=true; Stop(); enumerator?.Dispose(); enumerator=null;
        }
    }
}
