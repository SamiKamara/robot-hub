using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class SpeechChecks
    {
        sealed class Output : ISpeechOutput
        {
            public SpeechEndpoint[] Devices => new[]{new SpeechEndpoint("first","First"),new SpeechEndpoint("second","Second")};
            public string SelectedId { get; private set; }="first";
            public string SelectedName => SelectedId;
            public bool Available { get; set; }=true;
            public TaskCompletionSource<bool> Completion=new TaskCompletionSource<bool>();
            public int Stops;
            public void Refresh() { }
            public void Select(string id) { SelectedId=id; }
            public Task Play(byte[] pcm) => Completion.Task;
            public void Stop() { Stops++; }
            public void Dispose() { Stop(); }
        }
        sealed class StopSource : IStopRecognizer
        {
            public event Action Recognized;
            public bool Running { get; set; }
            public void Start() { Running=true; }
            public Action Snapshot() => Recognized;
            public void Dispose() { Running=false; }
        }
        sealed class Speech : ITrainerSpeech
        {
            public TaskCompletionSource<bool> Result=new TaskCompletionSource<bool>();
            public int Calls;
            public CancellationToken Token;
            public Task Speak(string text,CancellationToken token) { Calls++; Token=token; return Result.Task; }
        }
        sealed class Audio : IAudioProvider
        {
            public TaskCompletionSource<string> Result=new TaskCompletionSource<string>();
            public CancellationToken Token;
            public Task<string> Transcribe(byte[] wav,CancellationToken token) { Token=token; return Result.Task; }
            public Task<byte[]> Synthesize(string text,CancellationToken token) { throw new InvalidOperationException(); }
            public void Dispose() { }
        }
        sealed class Http : HttpMessageHandler
        {
            public int Calls;
            public bool Valid;
            public HttpStatusCode Status=HttpStatusCode.OK;
            public string Transcript="{\"text\":\"Stop.\",\"usage\":{\"seconds\":1.5}}";
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
            {
                Calls++;
                var body=await request.Content.ReadAsStringAsync();
                bool transcription=request.RequestUri.AbsolutePath=="/v1/audio/transcriptions";
                Valid=request.RequestUri.Host=="api.openai.com" && request.Headers.Authorization.Parameter=="dummy-audio-key" &&
                    (transcription ? body.Contains("gpt-4o-mini-transcribe") && body.Contains("turn.wav") && body.Contains(OpenAiAudioProvider.TranscriptionVocabulary) : body.Contains("gpt-4o-mini-tts") && body.Contains("pcm"));
                return new HttpResponseMessage(Status) { Content=transcription ? (HttpContent)new StringContent(Transcript) : new ByteArrayContent(new byte[SpeechPcm.Rate/2]) };
            }
        }
        sealed class WaitingStream : Stream
        {
            public bool Closed;
            public override bool CanRead=>true;
            public override bool CanSeek=>false;
            public override bool CanWrite=>false;
            public override long Length=>throw new NotSupportedException();
            public override long Position { get=>throw new NotSupportedException(); set=>throw new NotSupportedException(); }
            public override async Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token)
            { await Task.Delay(Timeout.Infinite,token).ConfigureAwait(false); return 0; }
            protected override void Dispose(bool disposing) { Closed=true; base.Dispose(disposing); }
            public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
            public override void Flush()=>throw new NotSupportedException();
            public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
            public override void SetLength(long value)=>throw new NotSupportedException();
            public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        }
        sealed class WaitingHttp : HttpMessageHandler
        {
            public bool BeforeHeaders;
            public int Calls;
            public readonly WaitingStream Body=new WaitingStream();
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
            {
                Calls++;
                if(BeforeHeaders) await Task.Delay(Timeout.Infinite,token).ConfigureAwait(false);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content=new StreamContent(Body) };
            }
        }
        static void DeadlineChecks()
        {
            foreach(bool headers in new[]{true,false}) foreach(bool callerCancel in new[]{true,false})
            {
                var handler=new WaitingHttp { BeforeHeaders=headers };
                using(var api=new OpenAiAudioProvider("dummy-audio-key",handler,TimeSpan.FromMilliseconds(callerCancel?5000:80)))
                using(var cancel=new CancellationTokenSource())
                {
                    OpenAiAudioProvider.RequestTrace trace=null; api.Trace=value=>trace=value;
                    if(callerCancel) cancel.CancelAfter(80);
                    bool expected=false;
                    try { api.Synthesize("Fixed test.",cancel.Token).GetAwaiter().GetResult(); }
                    catch(OperationCanceledException) { expected=callerCancel; }
                    catch(TimeoutException) { expected=!callerCancel; }
                    Check(expected && handler.Calls==1,"deadline/caller cancellation classification or unexpected retry");
                    Check(trace!=null && trace.phase==(headers?"headers":"body") && trace.bytes==0 &&
                        trace.failure==(callerCancel?"caller-cancelled":"audio-request-timeout"),"sanitized timeout phase");
                    Check(headers || handler.Body.Closed,"timed-out body not released");
                }
            }
        }
        static void Check(bool value,string message) { if(!value) throw new Exception("Speech: "+message); }
        static void Tick(SimulatedAdapter adapter,CommandGateway gate,ProposalInbox inbox,FixtureDialogue dialogue,int count)
        { for(int i=0;i<count;i++) { adapter.Tick(.02); gate.Poll(); dialogue.Tick(.02); inbox.DrainOne(); } }
        public static void Run()
        {
            DeadlineChecks();
            var testPcm=new byte[SpeechPcm.Rate];
            for(int i=0;i<testPcm.Length;i+=2) { testPcm[i]=0; testPcm[i+1]=32; }
            var converted=WindowsSpeechOutput.ConvertToMix(testPcm,NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000,8));
            Check(Math.Abs(converted.Length/(48000.0*8*4)-.5)<.01,"output resampling duration");
            int frame=converted.Length/64*32;
            Check(BitConverter.ToSingle(converted,frame)>.1f && BitConverter.ToSingle(converted,frame)==BitConverter.ToSingle(converted,frame+4),"mono front-channel mapping");
            for(int channel=2;channel<8;channel++) Check(BitConverter.ToSingle(converted,frame+channel*4)==0,"surround channel unexpectedly nonzero");
            bool invalidMix=false;
            try { WindowsSpeechOutput.ConvertToMix(testPcm,new NAudio.Wave.WaveFormat(48000,16,9)); }
            catch(NotSupportedException) { invalidMix=true; }
            Check(invalidMix,"unsupported output mix accepted");
            foreach(string robot in new[]{"reachy","spot"}) foreach(int ticks in new[]{1,25,70}) foreach(bool listenerLost in new[]{false,true})
            {
                var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"local-stop",Backend.Simulated);
                using(var adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context))
                {
                    var gate=new CommandGateway(adapter); var inbox=new ProposalInbox(gate); var dialogue=new FixtureDialogue(adapter,gate,inbox);
                    if(ticks==25) dialogue.AttachSpeech(new Speech());
                    var source=new StopSource();
                    using(var listener=new SessionStopListener(gate,source))
                    {
                        dialogue.Submit("demo"); Tick(adapter,gate,inbox,dialogue,ticks);
                        var expected=ticks==1 ? FixtureStage.Processing : ticks==25 ? FixtureStage.Announcing : FixtureStage.Acting;
                        Check(dialogue.Stage==expected,"local stop setup stage");
                        var delayed=source.Snapshot();
                        if(listenerLost) source.Running=false; else delayed();
                        listener.Tick(); double held=adapter.MotionValue;
                        delayed(); listener.Tick(); Tick(adapter,gate,inbox,dialogue,200);
                        Check(gate.Token.IsCancellationRequested && dialogue.Stage==FixtureStage.Cancelled && adapter.MotionValue==held && !source.Running,"local stop/late callback isolation");
                    }
                }
            }
            var samples=new float[SpeechPcm.Rate]; samples[0]=1; samples[1]=-1;
            var wav=SpeechPcm.Wav(samples,SpeechPcm.Rate);
            Check(wav.Length==44+samples.Length*2 && wav[0]=='R' && wav[8]=='W',"WAV encoding");
            Check(SpeechPcm.Decode(new byte[]{0,128,255,127}.Pad())[0]==-1,"PCM signed decoding");
            bool bad=false; try { SpeechPcm.Decode(new byte[3]); } catch(FormatException) { bad=true; } Check(bad,"malformed PCM accepted");
            var http=new Http();
            using(var api=new OpenAiAudioProvider("dummy-audio-key",http))
            {
                Check(api.Transcribe(wav,CancellationToken.None).GetAwaiter().GetResult()=="Stop." && http.Valid,"transcription envelope/multipart");
                Check(api.Synthesize("A \"test\".\n",CancellationToken.None).GetAwaiter().GetResult().Length>0 && http.Valid,"speech request");
                var cancel=new CancellationTokenSource(); cancel.Cancel(); int calls=http.Calls;
                try { api.Transcribe(wav,cancel.Token).GetAwaiter().GetResult(); } catch(OperationCanceledException) { }
                Check(http.Calls==calls,"cancelled audio reached network");
                http.Status=HttpStatusCode.Unauthorized; bad=false;
                try { api.Synthesize("hello",CancellationToken.None).GetAwaiter().GetResult(); }
                catch(Exception e) { bad=OpenAiTrainerProvider.FailureCode(e)=="http-401"; }
                Check(bad && http.Calls==calls+1,"audio HTTP error/no retry");
                http.Status=HttpStatusCode.OK; http.Transcript="{\"text\":\"\"}"; bad=false;
                try { api.Transcribe(wav,CancellationToken.None).GetAwaiter().GetResult(); } catch(FormatException) { bad=true; }
                Check(bad,"empty transcript accepted");
                http.Transcript="{\"text\":\""+new string('x',513)+"\"}"; bad=false;
                try { api.Transcribe(wav,CancellationToken.None).GetAwaiter().GetResult(); } catch(FormatException) { bad=true; }
                Check(bad,"oversized transcript accepted");
            }
            foreach(string robot in new[]{"reachy","spot"}) foreach(bool fail in new[]{false,true})
            {
                var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"speech-test",Backend.Simulated);
                using(var adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context))
                {
                    var gate=new CommandGateway(adapter); var inbox=new ProposalInbox(gate); var dialogue=new FixtureDialogue(adapter,gate,inbox); var speech=new Speech();
                    dialogue.AttachSpeech(speech); dialogue.Submit("demo"); Tick(adapter,gate,inbox,dialogue,100);
                    Check(dialogue.Stage==FixtureStage.Announcing && adapter.Phase==ActionPhase.None && speech.Calls==1,"motion preceded speech completion");
                    if(fail) speech.Result.SetException(new InvalidOperationException()); else speech.Result.SetResult(true);
                    Tick(adapter,gate,inbox,dialogue,1200);
                    Check(fail ? dialogue.Stage==FixtureStage.Refused && adapter.Phase==ActionPhase.None : dialogue.Stage==FixtureStage.Completed && speech.Calls>=2,"speech result gate");
                    gate.Stop();
                }
            }
            var c=new SessionContext("reachy","personal-trainer","late-audio",Backend.Simulated);
            using(var adapter=new Robots.Reachy.ReachySimulation(c))
            {
                var gate=new CommandGateway(adapter); var inbox=new ProposalInbox(gate); var dialogue=new FixtureDialogue(adapter,gate,inbox); var speech=new Speech();
                dialogue.AttachSpeech(speech); dialogue.Submit("demo"); Tick(adapter,gate,inbox,dialogue,40); gate.Stop(); speech.Result.SetResult(true);
                Tick(adapter,gate,inbox,dialogue,100);
                Check(speech.Token.IsCancellationRequested && adapter.MotionValue==0 && dialogue.Conversation.Count==0,"late playback dispatched motion");
            }
            foreach(bool stop in new[]{true,false})
            {
                c=new SessionContext("reachy","personal-trainer","late-transcript",Backend.Simulated);
                using(var adapter=new Robots.Reachy.ReachySimulation(c))
                {
                    var gate=new CommandGateway(adapter); var inbox=new ProposalInbox(gate); var dialogue=new FixtureDialogue(adapter,gate,inbox); var audio=new Audio(); var root=new GameObject("speech checks");
                    using(var voice=new SessionVoice(dialogue,gate,audio,root.transform,new Output()))
                    {
                        voice.SubmitWav(wav); if(stop) gate.Stop(); audio.Result.SetResult(stop ? "demo" : "Stop!"); voice.Tick();
                        Tick(adapter,gate,inbox,dialogue,100);
                        Check(gate.Token.IsCancellationRequested && adapter.MotionValue==0 && dialogue.Conversation.Count==0,"late transcript or spoken stop");
                        Check(audio.Token.IsCancellationRequested,"audio cancellation not forwarded");
                    }
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
            foreach(string robot in new[]{"reachy","spot"})
            {
                var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"output-loss",Backend.Simulated);
                using(var adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context))
                {
                    var gate=new CommandGateway(adapter); var inbox=new ProposalInbox(gate); var dialogue=new FixtureDialogue(adapter,gate,inbox);
                    var output=new Output(); var root=new GameObject("output checks");
                    using(var voice=new SessionVoice(dialogue,gate,new Audio(),root.transform,output))
                    {
                        voice.SelectOutput(1); Check(voice.SelectedOutputId=="second","explicit output selection");
                        voice.TestOutput(); voice.SelectOutput(0);
                        Check(voice.OutputBusy && voice.SelectedOutputId=="second","output changed during playback");
                        Check(!voice.StartRecording(),"recording allowed during output test");
                        output.Available=false; voice.Tick();
                        Check(gate.Token.IsCancellationRequested && output.Stops>0,"lost/muted output did not stop session");
                        output.Completion.SetResult(true); voice.Tick(); Tick(adapter,gate,inbox,dialogue,100);
                        Check(adapter.MotionValue==0 && dialogue.Conversation.Count==0,"late output restarted session");
                    }
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
            Debug.Log("HUB_OUTPUT_CONTRACT_PASS: both robots pin endpoint, block changes while playing, stop on output loss and reject late playback.");
            Debug.Log("HUB_SPEECH_PASS: PCM/HTTP bounds, announcement completion/failure, stop and late audio/transcript isolation.");
        }
        static byte[] Pad(this byte[] prefix)
        { var bytes=new byte[SpeechPcm.Rate/5]; Array.Copy(prefix,bytes,prefix.Length); return bytes; }
    }
}
