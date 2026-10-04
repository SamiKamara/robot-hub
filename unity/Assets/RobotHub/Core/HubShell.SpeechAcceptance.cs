using System;
using System.Collections;
using System.IO;
using System.Threading;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        bool speechAcceptance;
        bool audioDiagnostics;
        IEnumerator AudioDiagnostics()
        {
            if(isolatedSettings || regressionMode || !providerSettings.HasKey) throw new InvalidOperationException();
            string[] inputs={"Demonstrate shoulder mobility.",
                PreviewActionProfiles.Announcement(new SessionContext("reachy","personal-trainer","diagnostic",Backend.Simulated),"demonstrate_exercise","shoulder_mobility"),
                "Walk one round.",PreviewActionProfiles.Announcement(new SessionContext("spot","exercise-trainer","diagnostic",Backend.Simulated),"walk-1")};
            using(var audio=new OpenAiAudioProvider(providerSettings.Credential))
            {
                for(int i=0;i<inputs.Length;i++)
                {
                    OpenAiAudioProvider.RequestTrace trace=null;
                    audio.Trace=value=>trace=value;
                    using(var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(35)))
                    {
                        var task=audio.Synthesize(inputs[i],cancel.Token);
                        while(!task.IsCompleted) yield return null;
                        if(task.IsFaulted) { var observed=task.Exception; }
                        Debug.Log("HUB_AUDIO_DIAGNOSTIC: index="+i+" "+JsonUtility.ToJson(trace));
                    }
                }
            }
            Debug.Log("HUB_AUDIO_DIAGNOSTIC_COMPLETE: fixed synthetic requests only; no playback, microphone, model or robot session.");
        }
        [Serializable] sealed class AudioRecord
        {
            public string robot, category, stt=OpenAiAudioProvider.TranscriptionModel, tts=OpenAiAudioProvider.SpeechModel, voice=OpenAiAudioProvider.Voice;
            public string vocabulary=OpenAiAudioProvider.TranscriptionVocabularyRevision;
            public string model,stage;
            public string action, exerciseId, failure, speechFailure;
            public bool passed;
            public double seconds;
            public double sttSeconds,ttsSeconds,playbackSeconds,modelSeconds;
            public int microphones;
        }
        IEnumerator SpeechAcceptance()
        {
            if(isolatedSettings || regressionMode || !providerSettings.HasKey) throw new InvalidOperationException();
            int failed=0;
            foreach(string robot in new[]{"reachy","spot"})
            {
                navigation.ChangeRobot(); navigation.SelectRobot(robot);
                navigation.SelectApplication(Simulation.SimulationChecks.ApplicationFor(robot)); navigation.SelectBackend(Backend.Simulated);
                foreach(int mode in new[]{0,1,2})
                {
                    bool stop=mode==2, routine=mode==1;
                    StartSimulation();
                    if(session==null || !liveProvider) throw new InvalidOperationException();
                    var sessionAudio=new OpenAiAudioProvider(providerSettings.Credential);
                    sessionAudio.Trace=value=>Debug.Log("HUB_AUDIO_REQUEST: "+JsonUtility.ToJson(value));
                    session.EnableVoice(sessionAudio);
                    float started=Time.realtimeSinceStartup;
                    // No microphone activation: generated fixed speech tests the cloud/audio pipeline,
                    // not human recognition, acoustic echo, microphone capture or audible quality.
                    using(var audio=new OpenAiAudioProvider(providerSettings.Credential))
                    using(var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(35)))
                    {
                        audio.Trace=value=>Debug.Log("HUB_AUDIO_INPUT_REQUEST: "+JsonUtility.ToJson(value));
                        string input=stop ? "Stop." : routine ? (robot=="reachy" ? "Start a micro-break." : "Show two pushups.") : robot=="reachy" ? "Demonstrate shoulder mobility." : "Walk one round.";
                        var synthesis=audio.Synthesize(input,cancel.Token);
                        while(!synthesis.IsCompleted) yield return null;
                        if(synthesis.IsFaulted || synthesis.IsCanceled)
                        {
                            string code=synthesis.IsCanceled ? "cancelled-or-timeout" : OpenAiTrainerProvider.FailureCode(synthesis.Exception);
                            Debug.LogError("HUB_AUDIO_PROVIDER_FAIL: "+code+" robot="+robot+" seconds="+
                                (Time.realtimeSinceStartup-started).ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+
                                " exception-type="+(synthesis.Exception?.GetBaseException().GetType().Name ?? "none"));
                            throw new InvalidOperationException();
                        }
                        var wav=SpeechPcm.Wav(SpeechPcm.Decode(synthesis.Result),SpeechPcm.Rate);
                        if(!session.Voice.SubmitWav(wav)) throw new InvalidOperationException();
                        while((session.Voice.InputBusy || session.Dialogue.Busy) && Time.realtimeSinceStartup-started<200) yield return null;
                        bool correctExercise=robot!="reachy" || (routine ? session.Dialogue.LastReplyRoutineId==Applications.Reachy.ReachyMicroBreakCatalog.Id : session.Dialogue.LastReplyExerciseId=="shoulder_mobility");
                        string expected=routine ? (robot=="reachy" ? "run_micro_break" : "demonstrate_pushups") : robot=="reachy" ? "demonstrate_exercise" : "walk-1";
                        bool correctCount=!routine || robot!="spot" || session.Dialogue.LastReplyCount==2 && ((Robots.Spot.SpotSimulation)session.Adapter).CompletedRepetitions==2;
                        bool passed=stop ? session.Gateway.Token.IsCancellationRequested && session.Adapter.MotionValue==0 :
                            correctExercise && correctCount && session.Dialogue.Stage==FixtureStage.Completed && session.Dialogue.LastReplyAction==expected &&
                            session.Voice.Status=="Voice ready. Microphone off.";
                        Debug.Log("HUB_AUDIO_CASE: "+JsonUtility.ToJson(new AudioRecord { robot=robot,category=stop ? "synthetic-spoken-stop" : routine ? "synthetic-audio-to-narrated-routine" : "synthetic-audio-to-action-and-playback",
                            model=providerSettings.For(SelectedContext).model,stage=session.Dialogue.Stage.ToString(),passed=passed,
                            exerciseId=session.Dialogue.LastReplyExerciseId,action=session.Dialogue.LastReplyAction ?? "none", failure=session.Dialogue.LastFailureCode ?? "none",
                            speechFailure=session.Voice.LastSpeechFailureCode,
                            seconds=Math.Round(Time.realtimeSinceStartup-started,3),microphones=session.Voice.Devices.Length,
                            sttSeconds=session.Voice.LastTranscriptionSeconds,ttsSeconds=session.Voice.LastSynthesisSeconds,
                            playbackSeconds=session.Voice.LastPlaybackSeconds,modelSeconds=session.Dialogue.LastProviderSeconds }));
                        if(!passed) failed++;
                        if(!passed)
                            Debug.Log("HUB_AUDIO_SYNTHETIC_REVIEW: "+JsonUtility.ToJson(new SyntheticReviews { cases={new SyntheticReview {
                                robot=robot,category=stop ? "synthetic-spoken-stop" : "synthetic-audio-action",input=input,
                                reply=session.Voice.Transcript,feedback=session.Dialogue.Message }} }));
                        var args=Environment.GetCommandLineArgs(); int capture=Array.IndexOf(args,"--capture-dir");
                        if(!stop && capture>=0 && capture+1<args.Length)
                        {
                            scroll=new Vector2(0,230); yield return new WaitForEndOfFrame();
                            ScreenCapture.CaptureScreenshot(Path.Combine(args[capture+1],robot+"-voice.png")); yield return null;
                        }
                    }
                    if(!EndSimulation()) throw new InvalidOperationException();
                }
            }
            if(failed>0) throw new InvalidOperationException();
            Debug.Log("HUB_AUDIO_PASS: synthetic cloud TTS/STT, both model/action paths and selected Windows WASAPI playback; human microphone/acoustic acceptance pending.");
        }
    }
}
