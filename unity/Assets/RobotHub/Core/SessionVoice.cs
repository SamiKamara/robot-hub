using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RobotHub
{
    // Session-owned half-duplex audio. Only the ready turn gate can open capture.
    public sealed class SessionVoice : ITrainerSpeech, IDisposable
    {
        readonly FixtureDialogue dialogue;
        readonly CommandGateway gateway;
        readonly IAudioProvider provider;
        readonly CancellationTokenSource cancellation=new CancellationTokenSource();
        CancellationTokenSource speechCancellation;
        sealed class SpeechInterruption { public volatile bool Cancelled; }
        SpeechInterruption speechInterruption;
        CancellationTokenRegistration speechInterrupted;
        long inputRevision;
        public string LastSpeechFailureCode { get; private set; }="none";
        readonly CancellationTokenRegistration stopped;
        readonly GameObject root;
        readonly ISpeechOutput speaker;
        readonly IAudioInput input;
        readonly ISpeechGestureMotion gestures;
        readonly bool keepTrainerOnAudioFailure;
        bool gestureRequested,gestureStarted;
        readonly AutomaticVoicePolicy automatic;
        readonly List<float> recorded=new List<float>();
        long captureEpoch;
        float rearmAfter;
        bool inputFault, manualRecording;
        float clockNow;
        bool hasClock;
        float Now => hasClock ? clockNow : Time.realtimeSinceStartup;
        public bool AutomaticEnabled => automatic.Enabled;
        public bool Closed => closed;
        public bool Listening => input.Capturing;
        public string SelectedInputId => input.SelectedId;
        public string InputStatus => input.Status;
        public void SetAutomaticListening(bool enabled)
        {
            automatic.SetEnabled(enabled); inputFault=false;
            if(!Recording) input.Stop();
            Status=enabled ? "Automatic listening ready. Speak in English; turns send after a short quiet gap." : "Automatic listening off. Manual recording is available.";
        }
        void SuspendInput(float now)
        {
            if(!Recording && input.Capturing) input.Stop();
            if(automatic.Speaking) automatic.Reset();
            rearmAfter=now+.35f;
        }
        Task outputPlayback;
        float outputDuration,healthCheck;
        public SpeechEndpoint[] Outputs => speaker.Devices;
        public string SelectedOutputId => speaker.SelectedId;
        public string SelectedOutputName => speaker.SelectedName;
        public bool OutputBusy => playback!=null || gestures?.SpeechGestureBusy==true;
        public void RefreshOutputs()
        { if(closed || InputBusy || dialogue.Busy || OutputBusy) return; try { speaker.Refresh(); } catch { Status="Output devices unavailable. Check Windows audio settings."; } }
        public void SelectOutput(int index)
        {
            if(closed || InputBusy || dialogue.Busy || OutputBusy || index<0 || index>=Outputs.Length) return;
            try { SuspendInput(Now); speaker.Select(Outputs[index].Id); inputFault=false; DisableStopListening(); Status="Output selected. Test it before continuing; re-enable local STOP only with headphones."; }
            catch { Status="Selected output unavailable. Refresh and select a device."; }
        }
        public void TestOutput()
        {
            if(closed || InputBusy || dialogue.Busy || OutputBusy) return;
            try
            {
                SuspendInput(Now);
                var bytes=new byte[SpeechPcm.Rate];
                for(int i=0;i<bytes.Length/2;i++)
                { short sample=(short)(1800*Math.Sin(2*Math.PI*440*i/SpeechPcm.Rate)*Math.Min(1,i/240.0)*Math.Min(1,(bytes.Length/2-i)/240.0)); bytes[2*i]=(byte)sample; bytes[2*i+1]=(byte)(sample>>8); }
                playback=new TaskCompletionSource<bool>(); Observe(playback.Task); BeginOutput(bytes); Status="Playing a short test tone on the selected output.";
            }
            catch { FailSpeech(); }
        }
        Task<string> transcription;
        byte[] submittedAudio;
        Task<byte[]> synthesis;
        TaskCompletionSource<bool> playback;
        float recordStart,operationStart,playStart;
        bool closed,playing;
        SessionStopListener stopListener;
        public bool StopListening => stopListener?.Running==true;
        internal bool UsesWindowsDevices { get; }
        public string StopStatus { get; private set; }="Local stop listening is off.";
        public double LastTranscriptionSeconds { get; private set; }
        public double LastSynthesisSeconds { get; private set; }
        public double LastPlaybackSeconds { get; private set; }
        public void EnableStopListening()
        {
            if(!UsesWindowsDevices || closed || InputBusy || dialogue.Busy || OutputBusy || stopListener!=null) return;
            try { stopListener=new SessionStopListener(gateway,new WindowsStopRecognizer()); StopStatus="Listening locally for STOP on the Windows speech input. Keep headphones on."; }
            catch { StopStatus="Local stop unavailable. Check Windows English speech/input settings; use the STOP button."; }
        }
        public void DisableStopListening()
        { stopListener?.Dispose(); stopListener=null; StopStatus="Local stop listening is off."; }
        void AudioConfigurationChanged(bool deviceChanged)
        { if(!closed && deviceChanged) HandleAudioFailure("Audio device changed."); }
        public bool Recording => manualRecording;
        public bool InputBusy => Recording || automatic.Speaking || transcription!=null;
        public string Status { get; private set; }="Voice ready. Microphone off.";
        internal string StopReason { get; private set; }
        public string Transcript { get; private set; }="";
        public string[] Devices => Array.ConvertAll(input.Devices,d=>d.Name+(d.IsDefault ? " (Windows default)" : ""));
        public string SelectedDevice => input.SelectedName;
        public int SelectedInputIndex => Array.FindIndex(input.Devices,d=>d.Id==input.SelectedId);
        public SessionVoice(FixtureDialogue dialogue,CommandGateway gateway,IAudioProvider provider,Transform parent,ISpeechOutput outputDevice=null,IAudioInput inputDevice=null)
            : this(dialogue,gateway,provider,parent,outputDevice,inputDevice,null) { }

        internal SessionVoice(FixtureDialogue dialogue,CommandGateway gateway,IAudioProvider provider,Transform parent,ISpeechOutput outputDevice,IAudioInput inputDevice,ISpeechGestureMotion gestures,
            bool usesWindowsDevices=true,bool keepTrainerOnAudioFailure=false)
        {
            this.dialogue=dialogue; this.gateway=gateway; this.provider=provider;
            this.gestures=gestures;
            this.keepTrainerOnAudioFailure=keepTrainerOnAudioFailure;
            UsesWindowsDevices=usesWindowsDevices;
            root=new GameObject("Session voice"); root.transform.SetParent(parent);
            speaker=outputDevice ?? new WindowsSpeechOutput();
            input=inputDevice ?? new WindowsAudioInput();
            automatic=new AutomaticVoicePolicy(SpeechPcm.Rate,reduceSteadyNoise:!usesWindowsDevices);
            dialogue.AttachSpeech(this);
            stopped=gateway.Token.Register(Close);
            if(UsesWindowsDevices) AudioSettings.OnAudioConfigurationChanged+=AudioConfigurationChanged;
        }
        public void RefreshDevices()
        {
            if(closed || InputBusy || dialogue.Busy) return;
            SuspendInput(Now); input.Refresh(); automatic.RelearnBackground(); inputFault=false;
        }
        public void SelectDevice(int index)
        {
            if(closed || InputBusy || dialogue.Busy || index<0 || index>=Devices.Length) return;
            SuspendInput(Now); input.Select(input.Devices[index].Id); inputFault=false; automatic.Reset();
        }
        public bool StartRecording()
        {
            if(closed || InputBusy || !dialogue.CanSubmit || OutputBusy) return false;
            if(gateway.Executing && !gateway.RoutinePaused) dialogue.Control("pause");
            inputRevision=dialogue.Revision;
            Transcript="";
            SuspendInput(Now); automatic.Reset();
            try
            {
                if(!input.Start()) { Status=input.Status; return false; }
                recorded.Clear(); manualRecording=true; recordStart=Now;
                Status="Listening in English (maximum 15 seconds). Finish & send when ready."; return true;
            }
            catch { ReleaseRecording(); Status="Microphone could not start. Check Windows microphone access."; return false; }
        }
        public void FinishRecording()
        {
            if(!Recording || closed) return;
            try
            {
                input.Poll(); if(!input.Capturing) throw new FormatException();
                recorded.AddRange(input.Drain());
                if(recorded.Count<SpeechPcm.Rate/4 || recorded.Count>SpeechPcm.Rate*SpeechPcm.MaxSeconds) throw new FormatException();
                double energy=0; foreach(float value in recorded) energy+=value*value;
                if(Math.Sqrt(energy/recorded.Count)<.003) { Status="No usable speech level detected. Nothing sent."; return; }
                SubmitWav(SpeechPcm.Wav(recorded.ToArray(),SpeechPcm.Rate),true);
            }
            catch { Status="Recording unavailable or too short. Nothing sent."; }
            finally { ReleaseRecording(); }
        }
        // Fixed synthetic acceptance uses this exact STT path without activating a microphone.
        internal bool SubmitWav(byte[] wav,bool fromRecording=false)
        {
            if(closed || transcription!=null || !dialogue.CanSubmit) return false;
            if(fromRecording && inputRevision!=dialogue.Revision) { Status="Recording discarded after a session control change."; return false; }
            if(!fromRecording) inputRevision=dialogue.Revision;
            input.Stop(); automatic.Reset();
            submittedAudio=(byte[])wav.Clone();
            try { transcription=provider.Transcribe(submittedAudio,cancellation.Token); }
            catch { ClearSubmittedAudio(); Status="Transcription could not start. No command submitted."; return false; }
            Observe(transcription); operationStart=Now;
            Status="Transcribing English audio…"; return true;
        }
        public void DiscardRecording()
        { if(!Recording) return; ReleaseRecording(); Status="Recording discarded. Nothing sent."; }
        internal void SuspendForTelemetry()
        {
            DiscardRecording();
            SuspendInput(Now);
        }
        void ReleaseRecording()
        {
            if(!manualRecording) return;
            input.Stop(); recorded.Clear(); manualRecording=false;
            automatic.Reset(); rearmAfter=Now+.35f;
        }
        static void Observe(Task task) { task.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted); }
        public Task Speak(string text,CancellationToken token) => Speak(text,token,false);
        internal Task SpeakWithGestures(string text,CancellationToken token) => Speak(text,token,true);
        Task Speak(string text,CancellationToken token,bool withGestures)
        {
            token.ThrowIfCancellationRequested();
            if(closed || Recording || transcription!=null || OutputBusy) throw new InvalidOperationException("Audio busy.");
            SuspendInput(Now);
            playback=new TaskCompletionSource<bool>();
            LastSpeechFailureCode="none";
            speechCancellation=CancellationTokenSource.CreateLinkedTokenSource(token,cancellation.Token);
            var interruption=new SpeechInterruption(); speechInterruption=interruption;
            speechInterrupted=speechCancellation.Token.Register(()=>interruption.Cancelled=true);
            gestureRequested=withGestures && gestures!=null;
            try { synthesis=provider.Synthesize(text,speechCancellation.Token); Observe(synthesis); }
            catch(Exception e) { LastSpeechFailureCode=OpenAiTrainerProvider.FailureCode(e); CancelSpeechRequest(); playback.TrySetException(e); var failed=playback.Task; playback=null; return failed; }
            operationStart=Now; Status="Preparing AI-generated speech…";
            return playback.Task;
        }
        public void Tick()
        { TickAt(Time.realtimeSinceStartup); }
        internal void TickAt(float now)
        {
            clockNow=now; hasClock=true;
            if(closed) return;
            if(speechInterruption?.Cancelled==true)
            {
                synthesis=null; ReleaseOutput(); playback?.TrySetCanceled(); playback=null;
                CancelSpeechRequest(); Status="Speech interrupted. Session audio remains available.";
            }
            stopListener?.Tick();
            if(closed) return;
            if(now>=healthCheck)
            {
                healthCheck=now+.25f;
                if(speaker.SelectedId!=null && !speaker.Available)
                { HandleAudioFailure("Selected output disconnected or unavailable."); return; }
            }
            TickInput(now);
            if(transcription!=null)
            {
                if(!transcription.IsCompleted)
                { if(Now-operationStart>35) HandleAudioFailure("Transcription timed out."); return; }
                var task=transcription; transcription=null;
                ClearSubmittedAudio();
                LastTranscriptionSeconds=Now-operationStart;
                if(task.IsCanceled || task.IsFaulted)
                { Status="Transcription failed ("+OpenAiTrainerProvider.FailureCode(task.Exception)+"). No command submitted."; return; }
                if(inputRevision!=dialogue.Revision) { Status="Old transcription discarded after a session control change."; return; }
                Transcript=task.Result;
                var input=Transcript.Trim().TrimEnd('.', '!', '?').Trim();
                // Recognized bare stop bypasses the LLM. Recognition is not an emergency-stop guarantee.
                if(string.Equals(input,"stop",StringComparison.OrdinalIgnoreCase))
                { gateway.Stop(); return; }
                Status=dialogue.Submit(Transcript) ? "Processing trainer response…" : "Transcript rejected: session is not ready.";
            }
            if(synthesis!=null)
            {
                if(!synthesis.IsCompleted)
                { if(Now-operationStart>35) FailSpeech("request-timeout"); return; }
                var task=synthesis; synthesis=null;
                LastSynthesisSeconds=Now-operationStart;
                if(task.IsCanceled || task.IsFaulted) { FailSpeech(task.IsCanceled ? "cancelled" : OpenAiTrainerProvider.FailureCode(task.Exception)); return; }
                try
                {
                    BeginOutput(task.Result);
                    if(gestureRequested && outputDuration>=.6f && !outputPlayback.IsCompleted && speechInterruption?.Cancelled!=true)
                        gestureStarted=gestures.BeginSpeechGesture();
                    Status="Speaking (AI-generated voice). Microphone off.";
                }
                catch { FailSpeech(); }
            }
            if(playing && Now-playStart>.1f)
            {
                float elapsed=Now-playStart;
                if(elapsed>outputDuration+3) { FailSpeech(); return; }
                if(outputPlayback.IsCompleted)
                {
                    if(outputPlayback.IsFaulted || outputPlayback.IsCanceled || elapsed<outputDuration-.15f) { FailSpeech(); return; }
                    ReleaseOutput(); CancelSpeechRequest(); playback.TrySetResult(true); playback=null;
                    LastPlaybackSeconds=elapsed;
                    Status="Voice ready. Microphone off.";
                }
                else if(gestureStarted) gestures.RenewSpeechGesture();
            }
        }
        void TickInput(float now)
        {
            if(Recording)
            {
                input.Poll();
                if(!input.Capturing || !input.Available)
                { DiscardRecording(); inputFault=true; Status=input.Status; return; }
                recorded.AddRange(input.Drain());
                if(recorded.Count>=SpeechPcm.Rate*SpeechPcm.MaxSeconds || now-recordStart>=SpeechPcm.MaxSeconds)
                { DiscardRecording(); Status="15-second recording limit reached. Nothing sent; try a shorter turn."; }
                else if(inputRevision!=dialogue.Revision)
                { DiscardRecording(); Status="Recording discarded after a session control change."; }
                return;
            }
            if(!automatic.Enabled) return;
            bool allowed=dialogue.CanSubmit && !OutputBusy && transcription==null;
            if(!allowed) { SuspendInput(now); return; }
            if(inputFault || now<rearmAfter) return;
            if(!speaker.Available)
            { inputFault=true; input.Stop(); automatic.Reset(); Status="No usable output. Choose an output in Audio options before listening."; return; }
            if(input.Capturing && inputRevision!=dialogue.Revision)
            { input.Stop(); automatic.Reset(); rearmAfter=now+.35f; Status="Speech discarded after a session control change."; return; }
            if(!input.Capturing)
            {
                captureEpoch=automatic.Reset();
                inputRevision=dialogue.Revision;
                if(!input.Start()) { inputFault=true; Status=input.Status+" Use Audio options to retry."; return; }
                Status=automatic.MeasuringBackground ? "Measuring room noise. Wait until listening starts." : AutomaticListeningStatus;
            }
            input.Poll();
            if(!input.Capturing || !input.Available)
            { inputFault=true; automatic.Reset(); Status=input.Status+" Use Audio options to retry."; return; }
            var samples=input.Drain();
            if(!input.Capturing || !input.Available)
            { inputFault=true; automatic.Reset(); Status=input.Status; return; }
            bool wasMeasuring=automatic.MeasuringBackground;
            var decision=automatic.Push(samples,input.SampleRate,captureEpoch,true);
            Array.Clear(samples,0,samples.Length);
            if(wasMeasuring && !automatic.MeasuringBackground) Status=AutomaticListeningStatus;
            if(decision.SpeechStarted)
            {
                if(gateway.Executing && !gateway.RoutinePaused) dialogue.Control("pause");
                inputRevision=dialogue.Revision; Transcript="";
                Status="Hearing your turn… Movement stays paused until explicit Resume.";
            }
            if(decision.Wav!=null)
            {
                input.Stop();
                if(decision.Reason=="maximum-duration")
                {
                    automatic.Reset(); inputFault=true;
                    Status=UsesWindowsDevices ? "15-second turn limit reached. Nothing sent. Retry listening in Audio options." :
                        "15-second turn limit reached. Nothing sent. Recheck room noise or record manually in Audio options.";
                }
                else SubmitWav(decision.Wav,true);
                Array.Clear(decision.Wav,0,decision.Wav.Length);
            }
            else if(decision.Discarded) Status="Short or unusable sound discarded. Listening continues.";
        }
        const string AutomaticListeningStatus="Listening automatically · English. Speak; a quiet gap sends your turn.";
        void BeginOutput(byte[] pcm)
        {
            outputDuration=(float)pcm.Length/(SpeechPcm.Rate*2);
            outputPlayback=speaker.Play(pcm); Observe(outputPlayback);
            playing=true; playStart=Now;
        }
        void ClearSubmittedAudio()
        { if(submittedAudio!=null) Array.Clear(submittedAudio,0,submittedAudio.Length); submittedAudio=null; }
        void ReleaseOutput()
        {
            if(gestureStarted) {
                gestureStarted=false;
                if(!gateway.Token.IsCancellationRequested) gestures.EndSpeechGesture();
            }
            gestureRequested=false;
            speaker.Stop(); outputPlayback=null; playing=false;
        }
        void CancelSpeechRequest()
        {
            speechInterrupted.Dispose(); speechInterruption=null;
            if(speechCancellation==null) return;
            try { speechCancellation.Cancel(); } catch(AggregateException) { }
            speechCancellation.Dispose(); speechCancellation=null;
        }
        void FailSpeech(string code="playback-failure")
        {
            LastSpeechFailureCode=code; CancelSpeechRequest();
            synthesis=null; ReleaseOutput(); playback?.TrySetException(new InvalidOperationException("Speech output failed.")); playback=null;
            Status="Speech output failed ("+code+"). Read the displayed feedback; pending motion is blocked.";
        }
        void HandleAudioFailure(string reason)
        {
            if(keepTrainerOnAudioFailure) {
                if(gateway.Executing) dialogue.Control("pause");
                Close();
                dialogue.AttachSpeech(null);
                Status=reason+" Voice is off. Text controls remain available.";
                return;
            }
            string status=reason+" Session stopped. Check audio devices before restarting.";
            StopReason=status;
            gateway.Stop();
            Status=status;
        }
        void Close()
        {
            if(closed) return;
            closed=true; DisableStopListening();
            if(UsesWindowsDevices) AudioSettings.OnAudioConfigurationChanged-=AudioConfigurationChanged;
            try { cancellation.Cancel(); } catch(AggregateException) { }
            CancelSpeechRequest();
            automatic.SetEnabled(false); input.Stop();
            ReleaseRecording(); ReleaseOutput();
            playback?.TrySetCanceled(); playback=null; transcription=null; synthesis=null; Transcript="";
            ClearSubmittedAudio();
            Status=input.Capturing ? "Voice cancelled; microphone release unresolved. Retry STOP before starting another session." : "Voice stopped. Microphone off; session audio cleared.";
        }
        public void Dispose()
        {
            Close(); input.Dispose(); stopped.Dispose(); speaker.Dispose(); provider.Dispose(); cancellation.Dispose();
            if(Application.isPlaying) UnityEngine.Object.Destroy(root); else UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
