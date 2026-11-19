using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    // Exercises session audio arbitration with doubles only; no microphone activation or network.
    public static class RoutineVoiceChecks
    {
        internal sealed class Audio : IAudioProvider
        {
            public readonly List<TaskCompletionSource<byte[]>> Synthesis = new List<TaskCompletionSource<byte[]>>();
            public readonly List<CancellationToken> SpeechTokens = new List<CancellationToken>();
            public readonly TaskCompletionSource<string> Transcription = new TaskCompletionSource<string>();
            public bool Immediate;
            public int PcmBytes=SpeechPcm.Rate/2;
            public Task<byte[]> Synthesize(string text,CancellationToken token)
            {
                var source=new TaskCompletionSource<byte[]>(); Synthesis.Add(source); SpeechTokens.Add(token);
                if(Immediate) source.TrySetResult(new byte[PcmBytes]);
                // Deliberately ignore cancellation: the caller must discard late completion.
                return source.Task;
            }
            public Task<string> Transcribe(byte[] wav,CancellationToken token) => Transcription.Task;
            public void Dispose() { }
            public static byte[] Pcm() => new byte[SpeechPcm.Rate/2];
        }
        internal sealed class Output : ISpeechOutput
        {
            public readonly List<TaskCompletionSource<bool>> Playback = new List<TaskCompletionSource<bool>>();
            public int Stops;
            public bool Playing;
            public SpeechEndpoint[] Devices => new[]{new SpeechEndpoint("routine-double","Routine audio double")};
            public string SelectedId => "routine-double";
            public string SelectedName => "Routine audio double";
            public bool Available => true;
            public void Refresh() { }
            public void Select(string id) { }
            public Task Play(byte[] pcm)
            { var source=new TaskCompletionSource<bool>(); Playback.Add(source); Playing=true; return source.Task; }
            public void Stop() { Stops++; Playing=false; }
            public void Dispose() { Stop(); }
        }
        sealed class Fixture : IDisposable
        {
            public readonly Audio Provider = new Audio();
            public readonly Output Speaker = new Output();
            public readonly SimulatedAdapter Adapter;
            public readonly CommandGateway Gate;
            public readonly ProposalInbox Inbox;
            public readonly FixtureDialogue Dialogue;
            public readonly SessionVoice Voice;
            readonly GameObject parent;
            public Fixture()
            {
                var context=new SessionContext("reachy","personal-trainer","routine-voice-double",Backend.Simulated);
                Adapter=new Robots.Reachy.ReachySimulation(context); Gate=new CommandGateway(Adapter); Inbox=new ProposalInbox(Gate);
                Dialogue=new FixtureDialogue(Adapter,Gate,Inbox);
                parent=new GameObject("Routine voice checks");
                Voice=new SessionVoice(Dialogue,Gate,Provider,parent.transform,Speaker,null,Adapter as ISpeechGestureMotion);
            }
            public void Tick(int count=1)
            {
                for(int i=0;i<count;i++)
                { Voice.TickAt((float)Adapter.Clock); Adapter.Tick(.02); Gate.Poll(); Dialogue.Tick(.02); Inbox.DrainOne(); }
            }
            public void Dispose()
            {
                Voice.Dispose(); Gate.Stop(); Adapter.Dispose();
                if(Application.isPlaying) UnityEngine.Object.Destroy(parent); else UnityEngine.Object.DestroyImmediate(parent);
            }
        }
        static void Require(bool condition,string message)
        { if(!condition) throw new Exception("Routine voice: "+message); }
        public static void Run()
        {
            using(var f=new Fixture()) using(var cancellation=new CancellationTokenSource())
            {
                Task first=f.Voice.Speak("Deferred synthesis.",cancellation.Token);
                Require(f.Voice.OutputBusy && f.Speaker.Playback.Count==0,"deferred synthesis setup");
                cancellation.Cancel(); f.Voice.Tick();
                Require(first.IsCanceled && f.Provider.SpeechTokens[0].IsCancellationRequested && !f.Voice.OutputBusy &&
                    !f.Gate.Token.IsCancellationRequested && f.Adapter.Accepting,"speech synthesis cancellation ended session or left task active");
                f.Provider.Synthesis[0].TrySetResult(Audio.Pcm()); f.Voice.Tick();
                Require(f.Speaker.Playback.Count==0,"late cancelled synthesis started playback");
                f.Provider.Immediate=true;
                using(var replacement=new CancellationTokenSource())
                {
                    Task next=f.Voice.Speak("Replacement speech.",replacement.Token); f.Voice.Tick();
                    Require(f.Speaker.Playback.Count==1 && f.Speaker.Playing && !next.IsCompleted,"voice unusable after synthesis cancellation");
                    cancellation.Cancel(); f.Voice.Tick();
                    Require(f.Voice.OutputBusy && !next.IsCompleted,"old cancellation interrupted replacement speech");
                    replacement.Cancel(); f.Voice.Tick();
                    Require(next.IsCanceled && !f.Speaker.Playing && !f.Gate.Token.IsCancellationRequested,
                        "replacement speech cancellation failed");
                }
            }
            using(var f=new Fixture()) using(var cancellation=new CancellationTokenSource())
            {
                f.Provider.Immediate=true;
                Task first=f.Voice.Speak("Deferred playback.",cancellation.Token); f.Voice.Tick();
                Require(f.Speaker.Playback.Count==1 && f.Speaker.Playing && !first.IsCompleted,"deferred playback setup");
                int stops=f.Speaker.Stops;
                cancellation.Cancel(); f.Voice.Tick();
                Require(first.IsCanceled && f.Speaker.Stops>stops && !f.Speaker.Playing && !f.Voice.OutputBusy &&
                    !f.Gate.Token.IsCancellationRequested,"per-step cancellation did not stop playback independently");
                using(var replacement=new CancellationTokenSource())
                {
                    Task next=f.Voice.Speak("Speech after playback cancellation.",replacement.Token); f.Voice.Tick();
                    Require(f.Speaker.Playback.Count==2 && f.Speaker.Playing && !next.IsCompleted,"voice unusable after playback cancellation");
                    f.Speaker.Playback[0].TrySetResult(true); f.Voice.Tick();
                    Require(f.Speaker.Playback.Count==2 && f.Speaker.Playing && f.Voice.OutputBusy && !next.IsCompleted,
                        "late old playback result altered current speech");
                    replacement.Cancel(); f.Voice.Tick();
                    Require(next.IsCanceled && !f.Speaker.Playing && f.Adapter.Accepting,"current speech was not independently cancellable");
                }
            }
            using(var f=new Fixture())
            {
                byte[] wav=SpeechPcm.Wav(new float[SpeechPcm.Rate/4],SpeechPcm.Rate);
                Require(f.Voice.SubmitWav(wav) && f.Voice.InputBusy,"synthetic pending transcription setup");
                long revision=f.Dialogue.Revision;
                Require(f.Dialogue.Control("skip") && f.Dialogue.Revision!=revision,"coordinator control did not invalidate voice turn");
                f.Provider.Transcription.TrySetResult("micro-break"); f.Tick(150);
                Require(!f.Voice.InputBusy && f.Voice.Transcript=="" && f.Provider.Synthesis.Count==0 &&
                    f.Speaker.Playback.Count==0 && f.Adapter.State==ActivityState.Idle && f.Adapter.MotionValue==0 &&
                    !f.Gate.Token.IsCancellationRequested,"old transcription restarted motion after coordinator skip");
            }
            using(var f=new Fixture())
            {
                var reachy=(Robots.Reachy.ReachySimulation)f.Adapter;
                Require(f.Dialogue.Submit("hello"),"conversational speech setup");
                f.Tick(40);
                Require(f.Provider.Synthesis.Count==1 && reachy.DisplayedPose.Magnitude==0,"gesture started before audio");
                f.Provider.Synthesis[0].SetResult(new byte[SpeechPcm.Rate*4]);
                f.Tick(60);
                Require(f.Speaker.Playing && reachy.DisplayedPose.LeftElbow>18 && reachy.DisplayedPose.RightElbow>8 &&
                    Math.Abs(reachy.DisplayedPose.LeftRoll)>6 && reachy.LastCompletedExerciseId==null,
                    "playing speech failed to gesture independently of the exercise catalog");
                f.Tick(43); f.Speaker.Playback[0].SetResult(true); f.Tick(76);
                Require(!f.Speaker.Playing && reachy.DisplayedPose.Magnitude==0,"completed speech did not blend back to rest");
                f.Provider.Immediate=true; f.Provider.PcmBytes=SpeechPcm.Rate*4;
                Require(f.Dialogue.Submit("show front_reach"),"exercise announcement setup");
                f.Tick(65);
                Require(f.Speaker.Playing && reachy.DisplayedPose.Magnitude==0 && reachy.State==ActivityState.Idle,
                    "exercise announcement triggered concurrent speech or exercise movement");
                f.Dialogue.Control("skip");f.Tick(5);
                Require(f.Dialogue.Submit("just talk"),"just talk after interruption");
                f.Tick(75);
                var held=reachy.DisplayedPose.Magnitude;
                Require(held>0,"just talk did not start a gesture");
                f.Gate.Stop();f.Tick(100);
                Require(Math.Abs(reachy.DisplayedPose.Magnitude-held)<.01 && !f.Speaker.Playing && reachy.State==ActivityState.Stopped,
                    "STOP moved the visible pose or left audio running");
            }
            Debug.Log("HUB_ROUTINE_VOICE_PASS: cancellation, stale results, and Reachy gestures tied to conversational playback.");
        }
    }
}
