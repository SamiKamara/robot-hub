using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Applications.Reachy;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    // Complete half-duplex turns with injected devices/providers and a model clock.
    // Samples and replies are fixed doubles; this does not qualify human acoustics.
    public static class AutomaticVoiceSessionChecks
    {
        sealed class Input : IAudioInput
        {
            readonly Queue<float[]> pending=new Queue<float[]>();
            int generation;
            public int Starts, Stops;
            public bool Disposed;
            public InputDevice[] Devices => new[]{new InputDevice("default-input","Default input double",true)};
            public string SelectedId => "default-input";
            public string SelectedName => "Default input double";
            public string Status => Available ? "Input double ready." : "Input double unavailable.";
            public bool Available { get; set; }=true;
            public bool Capturing { get; private set; }
            public int SampleRate => SpeechPcm.Rate;
            public void Refresh() { }
            public void Select(string id) { if(id!=SelectedId) throw new ArgumentException(); }
            public bool Start()
            {
                if(Disposed || !Available) return false;
                if(!Capturing) { pending.Clear(); generation++; Capturing=true; Starts++; }
                return true;
            }
            public void Poll() { if(Capturing && !Available) Stop(); }
            public void Put(float[] samples) { if(Capturing && !Disposed) pending.Enqueue((float[])samples.Clone()); }
            public Action<float[]> Callback()
            {
                int current=generation;
                return samples=> { if(current==generation) Put(samples); };
            }
            public float[] Drain()
            {
                if(!Capturing) return Array.Empty<float>();
                var result=new float[pending.Sum(p=>p.Length)]; int offset=0;
                while(pending.Count>0) { var block=pending.Dequeue(); Array.Copy(block,0,result,offset,block.Length); offset+=block.Length; }
                return result;
            }
            public void Stop() { Stops++; generation++; Capturing=false; pending.Clear(); }
            public void Dispose() { Stop(); Disposed=true; }
        }
        sealed class Output : ISpeechOutput
        {
            public sealed class Playback
            {
                public readonly TaskCompletionSource<bool> Completion=new TaskCompletionSource<bool>();
                public readonly float Began;
                public Playback(float began) { Began=began; }
            }
            readonly Func<float> clock;
            public readonly List<Playback> Calls=new List<Playback>();
            public bool Playing, Disposed;
            public Output(Func<float> clock) { this.clock=clock; }
            public SpeechEndpoint[] Devices => new[]{new SpeechEndpoint("default-output","Default output double")};
            public string SelectedId => "default-output";
            public string SelectedName => "Default output double";
            public bool Available => !Disposed;
            public void Refresh() { }
            public void Select(string id) { if(id!=SelectedId) throw new ArgumentException(); }
            public Task Play(byte[] pcm)
            { var call=new Playback(clock()); Calls.Add(call); Playing=true; return call.Completion.Task; }
            public void FinishReady(float now)
            { if(Playing && Calls.Count>0 && now-Calls[Calls.Count-1].Began>=.26f) Calls[Calls.Count-1].Completion.TrySetResult(true); }
            public void Stop() { Playing=false; }
            public void Dispose() { Stop(); Disposed=true; }
        }
        sealed class Audio : IAudioProvider
        {
            public sealed class Transcription
            {
                public readonly byte[] Wav;
                public readonly CancellationToken Token;
                public readonly bool CapturingAtSubmit;
                public readonly TaskCompletionSource<string> Completion=new TaskCompletionSource<string>();
                public Transcription(byte[] wav,CancellationToken token,bool capturing) { Wav=wav; Token=token; CapturingAtSubmit=capturing; }
            }
            readonly Func<bool> capturing;
            public readonly List<Transcription> Calls=new List<Transcription>();
            public readonly List<string> Spoken=new List<string>();
            public int Synthesis;
            public bool Disposed;
            public Audio(Func<bool> capturing) { this.capturing=capturing; }
            public Task<string> Transcribe(byte[] wav,CancellationToken token)
            {
                // Deliberately retain the transferred buffer until task completion.
                // A real asynchronous HTTP content serializer may read it later too.
                var call=new Transcription(wav,token,capturing()); Calls.Add(call); return call.Completion.Task;
            }
            public Task<byte[]> Synthesize(string text,CancellationToken token)
            { Synthesis++; Spoken.Add(text); return Task.FromResult(new byte[SpeechPcm.Rate/2]); }
            public void Dispose() { Disposed=true; }
        }
        sealed class Trainer : ITrainerProvider
        {
            public sealed class Call
            {
                public readonly CancellationToken Token;
                public readonly TaskCompletionSource<TrainerReply> Completion=new TaskCompletionSource<TrainerReply>();
                public Call(CancellationToken token) { Token=token; }
            }
            public readonly List<Call> Calls=new List<Call>();
            public bool Delayed;
            public TrainerReply Reply=new TrainerReply(TrainerReplyKind.Talk,"Fixed synthetic conversation reply; no movement.");
            public Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken token,ConversationSnapshot history=null)
            { var call=new Call(token); Calls.Add(call); if(!Delayed) call.Completion.TrySetResult(Reply); return call.Completion.Task; }
        }
        sealed class Fixture : IDisposable
        {
            public readonly Input Input=new Input();
            public readonly Output Output;
            public readonly Audio Audio;
            public readonly Trainer Trainer=new Trainer();
            public readonly SimulatedAdapter Adapter;
            public readonly CommandGateway Gate;
            public readonly ProposalInbox Inbox;
            public readonly FixtureDialogue Dialogue;
            public readonly SessionVoice Voice;
            public float Now;
            public bool FinishOutput=true;
            readonly GameObject parent;
            public Fixture(string robot="reachy",bool offerAtStartup=false)
            {
                var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"automatic-voice-double",Backend.Simulated);
                Adapter=new SimulationProvider().CreateSimulation(context); Gate=new CommandGateway(Adapter); Inbox=new ProposalInbox(Gate);
                Dialogue=new FixtureDialogue(Adapter,Gate,Inbox,Trainer); Output=new Output(()=>Now); Audio=new Audio(()=>Input.Capturing);
                if(robot=="reachy" && !offerAtStartup)
                {
                    // The other voice checks attach audio after a text turn.
                    Require(Dialogue.Submit("no thanks"),"text turn before attaching audio");
                    Dialogue.Tick(.5);
                }
                parent=new GameObject("Automatic voice doubles"); Voice=new SessionVoice(Dialogue,Gate,Audio,parent.transform,Output,Input);
                Voice.TickAt(0); Voice.SetAutomaticListening(true);
            }
            public void Step(float seconds=.02f)
            {
                Now+=seconds; if(FinishOutput) Output.FinishReady(Now);
                Voice.TickAt(Now); Adapter.Tick(seconds); Gate.Poll(); Dialogue.Tick(seconds); Inbox.DrainOne();
            }
            public void Steps(int count) { for(int i=0;i<count;i++) Step(); }
            public void Until(Func<bool> predicate,string reason,int limit=400)
            { for(int i=0;i<limit && !predicate();i++) Step(); Require(predicate(),reason); }
            public void Feed(float[] samples)
            {
                int frame=SpeechPcm.Rate/50;
                for(int offset=0;offset<samples.Length;offset+=frame)
                {
                    int count=Math.Min(frame,samples.Length-offset); var block=new float[count]; Array.Copy(samples,offset,block,0,count);
                    Input.Put(block); Step();
                }
            }
            public void Dispose()
            {
                Voice.Dispose(); Gate.Stop(); Adapter.Dispose();
                if(Application.isPlaying) UnityEngine.Object.Destroy(parent); else UnityEngine.Object.DestroyImmediate(parent);
            }
        }
        sealed class TinyVisual : SimulationVisual
        {
            public override Bounds Bounds => new Bounds(Vector3.zero,Vector3.one);
            public override float DisplayedMotionValue => 0;
            public override void Refresh() { }
            public override void Dispose() { }
        }
        sealed class SimulationProvider : ISimulationProvider
        {
            public SimulatedAdapter CreateSimulation(SessionContext context) => context.RobotId=="reachy"
                ? (SimulatedAdapter)new Robots.Reachy.ReachySimulation(context) : new Robots.Spot.SpotSimulation(context);
            public SimulationVisual CreateVisual(Transform parent,SimulatedAdapter adapter) => new TinyVisual();
        }
        static void Require(bool condition,string message)
        { if(!condition) throw new Exception("Automatic voice session: "+message); }
        static float[] Samples(double seconds,bool speech)
        {
            var result=new float[(int)Math.Round(seconds*SpeechPcm.Rate)];
            if(speech) for(int i=0;i<result.Length;i++) result[i]=(float)(.03*Math.Sin(2*Math.PI*240*i/SpeechPcm.Rate));
            return result;
        }
        static void ValidWav(byte[] wav)
        {
            Require(wav!=null && wav.Length>44 && wav[0]=='R' && wav[1]=='I' && wav[2]=='F' && wav[3]=='F' &&
                BitConverter.ToInt32(wav,24)==SpeechPcm.Rate && BitConverter.ToInt32(wav,40)==wav.Length-44 &&
                wav.Skip(44).Any(b=>b!=0),"deferred transcription received erased/invalid PCM WAV ownership");
        }
        public static void Run()
        {
            NaturalTurnAndEchoGate();
            SpotLeadsWarmup();
            ReachyOffersDeskBreak();
            SpeechPausesMovement();
            CaptureAndTranscriptCancellation();
            LimitAndInputRetry();
            DisableVoiceOwnership();
            ReadyStartup();
            Debug.Log("HUB_AUTOMATIC_VOICE_SESSION_PASS: ready startup for both modules, passive half-duplex capture, silence-ended WAV ownership, output echo-tail, paused movement, revision/stop isolation and voice-off provider/device cleanup; injected doubles only.");
        }
        static void ReachyOffersDeskBreak()
        {
            foreach(string answer in new[]{"Yes, please.","Not now.","late answer","stop"})
            using(var f=new Fixture(offerAtStartup:true))
            {
                f.Until(()=>f.Audio.Spoken.Count==1 && f.Voice.Listening,"Reachy did not offer a desk break on voice startup");
                Require(f.Audio.Spoken[0]==ReachyMicroBreakCatalog.StartupGreeting && f.Adapter.Phase==ActionPhase.None && f.Adapter.MotionValue==0,
                    "Reachy started moving before a reply");
                if(answer=="late answer") f.Step(46);
                f.Feed(Samples(.3,true)); f.Feed(Samples(.84,false));
                Require(f.Audio.Calls.Count==1,"Reachy did not hear the answer to its desk break offer");
                f.Audio.Calls[0].Completion.SetResult(answer=="late answer" ? "Yes, please." : answer);
                f.Step();
                f.Until(()=>!f.Dialogue.Busy,"Reachy did not finish the desk break turn", 1800);
                if(answer=="Yes, please.")
                {
                    var outcome=f.Dialogue.Conversation.Snapshot().LastMotion;
                    var plan=ReachyMicroBreakCatalog.Find(ReachyMicroBreakCatalog.Id);
                    Require(outcome?.Action=="run_micro_break" && outcome.RoutineId==plan.Id && outcome.Outcome==ConversationOutcome.Completed &&
                        plan.Steps.All(step=>f.Audio.Spoken.Contains(step.Announcement)) && f.Trainer.Calls.Count==0,
                        "Reachy's accepted desk break did not run all three authored movements locally");
                }
                else
                {
                    Require(f.Adapter.MotionValue==0 && f.Trainer.Calls.Count==0,"a cancelled, declined or expired desk break started motion");
                    if(answer=="stop") Require(f.Gate.Token.IsCancellationRequested,"the offer intercepted priority STOP");
                    else Require(f.Dialogue.Conversation.Snapshot().LastMotion==null,"a declined or expired offer produced a movement");
                }
                Require(f.Audio.Spoken.Count(line=>line==ReachyMicroBreakCatalog.StartupGreeting)==1,"Reachy repeated its opening offer");
            }
        }
        static void SpotLeadsWarmup()
        {
            foreach(bool interrupt in new[]{false,true})
            using(var f=new Fixture("spot"))
            {
                var spot=(Robots.Spot.SpotSimulation)f.Adapter;
                f.Until(()=>f.Audio.Spoken.Count==1 && f.Voice.Listening,"Spot did not offer a warm-up on voice startup");
                Require(f.Audio.Spoken[0].Contains("Let's warm up with a lap and one push-up.") && spot.MotionValue==0 && spot.Phase==ActionPhase.None,
                    "Spot moved before the user answered its offer");
                f.Feed(Samples(.3,true)); f.Feed(Samples(.84,false));
                Require(f.Audio.Calls.Count==1,"Spot did not capture the warm-up answer");
                f.Audio.Calls[0].Completion.SetResult("Yes, please.");
                f.Until(()=>f.Dialogue.Stage==FixtureStage.CoachingBreak && f.Voice.Listening,"Spot did not finish and announce the first lap",1400);
                Require(spot.CompletedRounds==1 && spot.CompletedRepetitions==0 && spot.Station=="CENTER","Spot warm-up step order");
                if(interrupt)
                {
                    f.Feed(Samples(.3,true)); f.Feed(Samples(.84,false));
                    Require(f.Audio.Calls.Count==2,"Spot did not hear the interruption between exercises");
                    f.Audio.Calls[1].Completion.SetResult("Not now.");
                    f.Steps(500);
                    Require(!f.Dialogue.Busy && spot.CompletedRepetitions==0,"Spot continued after the user spoke in the break");
                }
                else
                {
                    f.Until(()=>!f.Dialogue.Busy,"Spot did not continue its own warm-up",900);
                    var last=f.Dialogue.Conversation.Snapshot().LastMotion;
                    Require(spot.CompletedRepetitions==1 && last.User==null && last.Action=="demonstrate_pushups" && last.Outcome==ConversationOutcome.Completed &&
                        f.Trainer.Calls.Count==0 && f.Audio.Spoken.Last()=="That's it. How did that feel?", "Spot did not finish its authored coaching sequence");
                    Require(f.Audio.Spoken.Contains("Let's do one push-up.") && f.Audio.Spoken.Contains("Let's head left."),
                        "Spot did not use the shared movement cues");
                }
                Require(f.Audio.Spoken.All(line=>!line.Contains("simulation") && !line.Contains("preview") && !line.Contains("adapter")),
                    "Spot spoke system wording during the warm-up");
            }
        }
        static void NaturalTurnAndEchoGate()
        {
            using(var f=new Fixture())
            {
                f.Step(); Require(f.Voice.Listening && !f.Voice.InputBusy && f.Input.Starts==1,"passive ready capture appeared busy or did not start");
                f.Feed(Samples(1,false)); Require(f.Audio.Calls.Count==0 && !f.Voice.InputBusy,"room silence submitted a turn");
                f.Feed(Samples(.3,true)); Require(f.Voice.InputBusy && f.Audio.Calls.Count==0,"incomplete spoken turn submitted early");
                f.Feed(Samples(.84,false));
                Require(f.Audio.Calls.Count==1 && f.Voice.InputBusy && !f.Input.Capturing && !f.Audio.Calls[0].CapturingAtSubmit,
                    "completed automatic turn did not close capture before transcription");
                ValidWav(f.Audio.Calls[0].Wav); f.Steps(10); ValidWav(f.Audio.Calls[0].Wav);
                f.Audio.Calls[0].Completion.TrySetResult("hello");
                f.Until(()=>f.Dialogue.Stage==FixtureStage.Completed && f.Output.Calls.Count==1 && !f.Voice.OutputBusy && f.Voice.Listening,
                    "automatic transcription/dialogue/playback did not rearm after the completed reply");
                Require(f.Trainer.Calls.Count==1 && !f.Voice.InputBusy && f.Adapter.State==ActivityState.Idle,"talk turn moved or remained busy");
            }
            using(var f=new Fixture())
            {
                f.FinishOutput=false; f.Step(); int starts=f.Input.Starts; var oldCapture=f.Input.Callback();
                Task reply=f.Voice.Speak("Fixed output-gate probe.",f.Gate.Token); f.Step();
                Require(!f.Input.Capturing && f.Voice.OutputBusy && f.Output.Playing,"TTS/output failed to close passive capture");
                oldCapture(Samples(1,true)); f.Steps(16);
                Require(f.Input.Starts==starts && f.Audio.Calls.Count==0 && !f.Input.Capturing,"playback/late capture entered a new audio turn");
                f.Output.Calls[0].Completion.TrySetResult(true); f.Step();
                Require(reply.IsCompleted && !f.Voice.OutputBusy && !f.Input.Capturing,"output completion skipped the echo-tail hold");
                f.Step(.34f); Require(!f.Input.Capturing && f.Input.Starts==starts,"capture reopened within .35-second echo tail");
                f.Step(.02f); Require(f.Input.Capturing && f.Input.Starts==starts+1 && !f.Voice.InputBusy,"capture did not rearm after echo tail");
            }
        }
        static void SpeechPausesMovement()
        {
            using(var f=new Fixture())
            {
                f.Trainer.Reply=new TrainerReply(TrainerReplyKind.Action,"Fixed motion request.","elbow-preset");
                Require(f.Dialogue.Submit("demo"),"speech/movement pause setup");
                f.Until(()=>f.Dialogue.Stage==FixtureStage.Acting && f.Adapter.MotionValue>5 && f.Voice.Listening,"moving action ready to hear a turn");
                f.Feed(Samples(.04,true)); float held=f.Adapter.MotionValue;
                Require(f.Adapter.State==ActivityState.Paused && f.Gate.RoutinePaused && f.Voice.InputBusy,"speech onset did not pause moving activity");
                f.Feed(Samples(.28,true)); f.Feed(Samples(.84,false));
                Require(f.Audio.Calls.Count==1 && f.Adapter.MotionValue==held,"capturing the new voice turn resumed movement");
                f.Audio.Calls[0].Completion.TrySetResult("pause"); f.Steps(70);
                Require(f.Adapter.MotionValue==held && f.Adapter.State==ActivityState.Paused && f.Voice.Listening &&
                    !f.Gate.Token.IsCancellationRequested,"completed voice input silently resumed paused work");
                f.Voice.SetAutomaticListening(false);
                Require(f.Dialogue.Control("resume"),"explicit movement resume after voice turn");
                f.Steps(10); Require(Math.Abs(f.Adapter.MotionValue-held)>.01,"explicit Resume did not remain available");
            }
        }
        static void CaptureAndTranscriptCancellation()
        {
            foreach(bool disable in new[]{false,true}) using(var f=new Fixture())
            {
                f.Step(); var old=f.Input.Callback(); f.Feed(Samples(.16,true));
                if(disable) f.Voice.SetAutomaticListening(false); else f.Dialogue.Control("skip");
                old(Samples(1,true)); f.Steps(70);
                Require(f.Audio.Calls.Count==0 && !f.Voice.InputBusy,"disabled/revised partial turn was submitted");
                if(disable) { Require(!f.Input.Capturing,"automatic disable left capture running"); f.Voice.SetAutomaticListening(true); }
                f.Until(()=>f.Voice.Listening,"explicitly re-enabled capture did not recover");
                old(Samples(1,true)); f.Feed(Samples(1,false));
                Require(f.Audio.Calls.Count==0,"late capture replayed into a newer turn");
                f.Feed(Samples(.3,true)); f.Feed(Samples(.84,false));
                Require(f.Audio.Calls.Count==1,"new turn unusable after disabled/revised capture");
                f.Dialogue.Control("skip"); f.Audio.Calls[0].Completion.TrySetResult("demo"); f.Steps(70);
                Require(f.Voice.Transcript=="" && f.Trainer.Calls.Count==0 && f.Audio.Synthesis==0 && f.Adapter.MotionValue==0,
                    "late transcription after revision change dispatched an action");
            }
            foreach(bool submitted in new[]{false,true}) using(var f=new Fixture())
            {
                f.Step(); var old=f.Input.Callback(); f.Feed(Samples(submitted?.3:.16,true));
                if(submitted) f.Feed(Samples(.84,false));
                f.Gate.Stop(); old(Samples(1,true));
                if(submitted) f.Audio.Calls[0].Completion.TrySetResult("demo"); f.Steps(70);
                Require(!f.Input.Capturing && !f.Voice.AutomaticEnabled && !f.Adapter.Accepting && f.Adapter.MotionValue==0 &&
                    f.Trainer.Calls.Count==0 && f.Audio.Synthesis==0,"session STOP allowed late capture/transcription or reopened input");
            }
        }
        static void LimitAndInputRetry()
        {
            using(var f=new Fixture())
            {
                f.Step(); f.Feed(Samples(16,true)); int starts=f.Input.Starts; f.Steps(70);
                Require(f.Audio.Calls.Count==0 && !f.Voice.Listening && !f.Voice.InputBusy && f.Input.Starts==starts,
                    "15-second automatic turn limit uploaded partial audio or restarted itself");
                f.Voice.RefreshDevices(); f.Until(()=>f.Voice.Listening,"explicit retry after turn limit");
                f.Feed(Samples(.3,true)); f.Feed(Samples(.84,false)); Require(f.Audio.Calls.Count==1,"turn-limit retry remained unusable");
            }
            using(var f=new Fixture())
            {
                f.Step(); f.Feed(Samples(.16,true)); f.Input.Available=false; f.Step(); int starts=f.Input.Starts;
                f.Input.Available=true; f.Steps(70);
                Require(!f.Voice.Listening && f.Audio.Calls.Count==0 && f.Input.Starts==starts,"input loss submitted or silently restarted partial audio");
                f.Voice.RefreshDevices(); f.Until(()=>f.Voice.Listening,"explicit retry after input loss");
                f.Feed(Samples(1,false)); Require(f.Audio.Calls.Count==0,"input-loss retry replayed old partial speech");
            }
        }
        static void DisableVoiceOwnership()
        {
            foreach(string pending in new[]{"transcription","provider","playback"})
            {
                float now=0; var input=new Input(); var output=new Output(()=>now); var audio=new Audio(()=>input.Capturing);
                var trainer=new Trainer { Delayed=true };
                var context=new SessionContext("reachy","personal-trainer","disable-automatic-voice",Backend.Simulated);
                using(var session=new SimulationSession(new SimulationProvider(),context,trainer))
                {
                    Require(session.Dialogue.Submit("no thanks"),"text turn before enabling voice for device ownership checks");
                    session.Step(.5);
                    session.EnableVoice(audio,true,output,input); var voice=session.Voice; voice.TickAt(0);
                    Action tick=()=> { now+=.02f; voice.TickAt(now); session.Step(.02); };
                    tick(); var oldCapture=input.Callback(); Task speech=null;
                    if(pending=="playback") { speech=voice.Speak("Fixed deferred playback.",session.Gateway.Token); tick(); }
                    else
                    {
                        foreach(bool voiced in new[]{true,false})
                        {
                            var samples=Samples(voiced?.3:.84,voiced); int frame=SpeechPcm.Rate/50;
                            for(int offset=0;offset<samples.Length;offset+=frame)
                            { int count=Math.Min(frame,samples.Length-offset); var block=new float[count]; Array.Copy(samples,offset,block,0,count); input.Put(block); tick(); }
                        }
                        Require(audio.Calls.Count==1,"voice-off pending transcription setup");
                        if(pending=="provider")
                        {
                            audio.Calls[0].Completion.TrySetResult("demo");
                            for(int i=0;i<30 && trainer.Calls.Count==0;i++) tick();
                            Require(trainer.Calls.Count==1 && session.Dialogue.Stage==FixtureStage.Processing,"voice-off pending provider setup");
                        }
                    }
                    session.DisableVoice(); oldCapture(Samples(1,true));
                    if(pending=="transcription")
                    { Require(audio.Calls[0].Token.IsCancellationRequested,"voice Off did not cancel pending STT"); audio.Calls[0].Completion.TrySetResult("demo"); }
                    if(pending=="provider")
                    { Require(trainer.Calls[0].Token.IsCancellationRequested,"voice Off did not cancel pending provider"); trainer.Calls[0].Completion.TrySetResult(new TrainerReply(TrainerReplyKind.Action,"Late action.","elbow-preset")); }
                    if(pending=="playback")
                    { Require(speech.IsCanceled && !output.Playing,"voice Off did not cancel playback"); output.Calls[0].Completion.TrySetResult(true); }
                    for(int i=0;i<70;i++) tick();
                    Require(session.Voice==null && input.Disposed && output.Disposed && audio.Disposed && !input.Capturing &&
                        session.Adapter.State==ActivityState.Idle && session.Adapter.MotionValue==0 && !session.Gateway.Token.IsCancellationRequested,
                        "voice Off lost device/provider ownership, allowed late work or ended the simulation");
                    trainer.Delayed=false; trainer.Reply=new TrainerReply(TrainerReplyKind.Talk,"Fresh text-only reply.");
                    Require(session.Dialogue.Submit("hello"),"voice Off left text dialogue unusable");
                    for(int i=0;i<30;i++) session.Step(.02);
                    Require(session.Dialogue.Stage==FixtureStage.Completed && session.Adapter.MotionValue==0,"text-only reply after voice Off failed");
                }
            }
        }
        internal static void CheckHardwareStartup(ITrainerRuntime session,bool ready)
        {
            string directory=Path.Combine(Path.GetTempPath(),"robot-hub-auto-start-"+Guid.NewGuid().ToString("N"));
            try {
                var settings=new ProviderSettings(directory,()=>true);
                Require(settings.SaveKey("dummy-p09-voice"),"P09 dummy key setup");
                var input=new Input(); var output=new Output(()=>0); var audio=new Audio(()=>input.Capturing); int factories=0;
                bool started=AutomaticVoiceStartup.Start(session,settings,true,true,()=> { factories++; return audio; },output,input);
                Require(started==ready && factories==(ready ? 1 : 0),"hardware voice did not obey measured trainer readiness");
                if(ready) {
                    session.Voice.TickAt(0);
                    Require(input.Capturing && audio.Calls.Count==0,"hardware ready voice did not listen passively");
                    if(session.Context.RobotId=="reachy")
                    {
                        session.Dialogue.Tick(0);
                        Require(audio.Spoken.SequenceEqual(new[]{ReachyMicroBreakCatalog.StartupGreeting}) && session.TrainerAdapter.State==ActivityState.Idle,
                            "ready Reachy hardware did not offer the desk break while idle");
                    }
                    settings.SaveVoiceEnabled(false);session.DisableVoice();
                    Require(!input.Capturing && !AutomaticVoiceStartup.Start(session,settings,true,true,()=>audio,output,input),"hardware voice Off did not persist");
                } else { input.Dispose();output.Dispose();audio.Dispose(); }
            }
            finally {
                string absolute=Path.GetFullPath(directory);
                Require(Path.GetDirectoryName(absolute)==Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) &&
                    Path.GetFileName(absolute).StartsWith("robot-hub-auto-start-"),"P09 voice cleanup escaped temporary directory");
                if(Directory.Exists(absolute)) Directory.Delete(absolute,true);
            }
        }
        internal static void CheckSpotAudioFailure(ITrainerRuntime session)
        {
            var input=new Input(); var output=new Output(()=>0); var audio=new Audio(()=>input.Capturing);
            session.EnableVoice(audio,false,output,input);
            var voice=session.Voice;
            Require(voice!=null,"Spot audio timeout test requires ready voice");
            voice.TickAt(0);
            var wav=SpeechPcm.Wav(Samples(.4,true),SpeechPcm.Rate);
            Require(voice.SubmitWav(wav) && audio.Calls.Count==1,"Spot audio timeout setup");
            voice.TickAt(36);
            Require(voice.Closed && !session.Gateway.Token.IsCancellationRequested &&
                session.TrainerAdapter.Accepting && audio.Calls[0].Token.IsCancellationRequested,
                "a Spot audio timeout stopped the trainer or left audio in flight");
            audio.Calls[0].Completion.TrySetResult("walk one round");
            Require(session.Dialogue.Submit("hello"),"Spot text unavailable after audio timeout");
            session.Dialogue.Tick(.5);
            Require(session.Dialogue.Stage==FixtureStage.Completed && session.TrainerAdapter.State==ActivityState.Idle,
                "late Spot transcription dispatched work or text stopped replying");
            session.DisableVoice();
        }
        static void ReadyStartup()
        {
            string directory=Path.Combine(Path.GetTempPath(),"robot-hub-auto-start-"+Guid.NewGuid().ToString("N"));
            try
            {
                var settings=new ProviderSettings(directory,()=>true);
                Require(settings.VoiceEnabled && !settings.HasKey && settings.SaveKey("dummy-"+Guid.NewGuid().ToString("N")),
                    "isolated ready-start dummy credential setup");
                foreach(string robot in new[]{"reachy","spot"})
                {
                    var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"automatic-startup-double",Backend.Simulated);
                    var input=new Input(); var output=new Output(()=>0); var audio=new Audio(()=>input.Capturing); int factories=0;
                    using(var session=new SimulationSession(new SimulationProvider(),context,new Trainer()))
                    {
                        Require(settings.For(context).live && AutomaticVoiceStartup.Start(session,settings,settings.For(context).live,true,
                            ()=> { factories++; return audio; },output,input) && factories==1 && session.Voice.AutomaticEnabled && input.Starts==0,
                            "ready simulation did not attach default automatic voice: "+robot);
                        session.Voice.TickAt(0);
                        Require(input.Capturing && !session.Voice.InputBusy && audio.Calls.Count==0 && output.Calls.Count==0,
                            "ready automatic voice did not listen passively: "+robot);
                        Require(!AutomaticVoiceStartup.Start(session,settings,true,true,()=> { factories++; return audio; },output,input) && factories==1,
                            "duplicate startup replaced an owned voice/device: "+robot);
                    }
                }
                foreach(string denied in new[]{"live-off","ineligible","voice-off","no-key","busy","ended"})
                {
                    var context=new SessionContext("reachy","personal-trainer","automatic-startup-refusal",Backend.Simulated);
                    var input=new Input(); var output=new Output(()=>0); var audio=new Audio(()=>input.Capturing); int factories=0;
                    if(denied=="voice-off") Require(settings.SaveVoiceEnabled(false),"voice-off ready-start preference setup");
                    var selected=denied=="no-key" ? new ProviderSettings(Path.Combine(directory,"empty-store"),()=>true) : settings;
                    using(var session=new SimulationSession(new SimulationProvider(),context,new Trainer { Delayed=true }))
                    {
                        if(denied=="busy") Require(session.Dialogue.Submit("hello"),"busy ready-start setup");
                        if(denied=="ended") session.Gateway.Stop();
                        Require(!AutomaticVoiceStartup.Start(session,selected,denied!="live-off",denied!="ineligible",
                            ()=> { factories++; return audio; },output,input) && session.Voice==null && factories==0 && input.Starts==0 &&
                            audio.Calls.Count==0 && output.Calls.Count==0,"denied startup opened devices/provider: "+denied);
                    }
                    input.Dispose(); output.Dispose(); audio.Dispose();
                    if(denied=="voice-off") Require(settings.SaveVoiceEnabled(true),"ready-start voice preference restoration");
                }
            }
            finally
            {
                string actual=Path.GetFullPath(directory);
                string temporary=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
                Require(Path.GetDirectoryName(actual)==temporary && Path.GetFileName(actual).StartsWith("robot-hub-auto-start-",StringComparison.Ordinal),
                    "isolated startup cleanup left its named temporary directory");
                if(Directory.Exists(actual)) Directory.Delete(actual,true);
            }
        }
    }
}
