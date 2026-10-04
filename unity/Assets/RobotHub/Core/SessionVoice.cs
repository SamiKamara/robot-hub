using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RobotHub
{
    // Main-thread-owned, explicitly enabled per session. No automatic microphone start.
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
        Task outputPlayback;
        float outputDuration,healthCheck;
        public SpeechEndpoint[] Outputs => speaker.Devices;
        public string SelectedOutputId => speaker.SelectedId;
        public string SelectedOutputName => speaker.SelectedName;
        public bool OutputBusy => playback!=null;
        public void RefreshOutputs()
        { if(closed || InputBusy || dialogue.Busy || OutputBusy) return; try { speaker.Refresh(); } catch { Status="Output devices unavailable. Check Windows audio settings."; } }
        public void SelectOutput(int index)
        {
            if(closed || InputBusy || dialogue.Busy || OutputBusy || index<0 || index>=Outputs.Length) return;
            try { speaker.Select(Outputs[index].Id); DisableStopListening(); Status="Output selected. Test it before continuing; re-enable local STOP only with headphones."; }
            catch { Status="Selected output unavailable. Refresh and select a device."; }
        }
        public void TestOutput()
        {
            if(closed || InputBusy || dialogue.Busy || OutputBusy) return;
            try
            {
                var bytes=new byte[SpeechPcm.Rate];
                for(int i=0;i<bytes.Length/2;i++)
                { short sample=(short)(1800*Math.Sin(2*Math.PI*440*i/SpeechPcm.Rate)*Math.Min(1,i/240.0)*Math.Min(1,(bytes.Length/2-i)/240.0)); bytes[2*i]=(byte)sample; bytes[2*i+1]=(byte)(sample>>8); }
                playback=new TaskCompletionSource<bool>(); Observe(playback.Task); BeginOutput(bytes); Status="Playing a short test tone on the selected output.";
            }
            catch { FailSpeech(); }
        }
        Task<string> transcription;
        Task<byte[]> synthesis;
        TaskCompletionSource<bool> playback;
        AudioClip recording;
        string microphone;
        float recordStart,operationStart,playStart;
        int lastPosition;
        bool closed,playing;
        SessionStopListener stopListener;
        public bool StopListening => stopListener?.Running==true;
        public string StopStatus { get; private set; }="Local stop listening is off.";
        public double LastTranscriptionSeconds { get; private set; }
        public double LastSynthesisSeconds { get; private set; }
        public double LastPlaybackSeconds { get; private set; }
        public void EnableStopListening()
        {
            if(closed || InputBusy || dialogue.Busy || OutputBusy || stopListener!=null) return;
            try { stopListener=new SessionStopListener(gateway,new WindowsStopRecognizer()); StopStatus="Listening locally for STOP on the Windows speech input. Keep headphones on."; }
            catch { StopStatus="Local stop unavailable. Check Windows English speech/input settings; use the STOP button."; }
        }
        public void DisableStopListening()
        { stopListener?.Dispose(); stopListener=null; StopStatus="Local stop listening is off."; }
        void AudioConfigurationChanged(bool deviceChanged)
        { if(!closed && deviceChanged) { gateway.Stop(); Status="Audio device changed. Session stopped; verify devices and start a new session."; } }
        public bool Recording => recording!=null;
        public bool InputBusy => Recording || transcription!=null;
        public string Status { get; private set; }="Voice ready. Microphone off.";
        public string Transcript { get; private set; }="";
        public string[] Devices { get; private set; }=Array.Empty<string>();
        public string SelectedDevice => microphone;
        public SessionVoice(FixtureDialogue dialogue,CommandGateway gateway,IAudioProvider provider,Transform parent,ISpeechOutput outputDevice=null)
        {
            this.dialogue=dialogue; this.gateway=gateway; this.provider=provider;
            root=new GameObject("Session voice"); root.transform.SetParent(parent);
            speaker=outputDevice ?? new WindowsSpeechOutput();
            dialogue.AttachSpeech(this);
            stopped=gateway.Token.Register(Close);
            AudioSettings.OnAudioConfigurationChanged+=AudioConfigurationChanged;
            RefreshDevices();
        }
        public void RefreshDevices()
        {
            if(closed || InputBusy || dialogue.Busy) return;
            Devices=Microphone.devices;
            if(!Devices.Contains(microphone)) microphone=Devices.FirstOrDefault();
        }
        public void SelectDevice(int index)
        {
            if(closed || InputBusy || dialogue.Busy || index<0 || index>=Devices.Length) return;
            microphone=Devices[index];
        }
        public bool StartRecording()
        {
            if(closed || InputBusy || !dialogue.CanSubmit || OutputBusy) return false;
            if(dialogue.Stage==FixtureStage.Acting && !gateway.RoutinePaused) dialogue.Control("pause");
            inputRevision=dialogue.Revision;
            Transcript="";
            // Never silently switch to another microphone when the selected device vanishes.
            if(microphone==null || !Microphone.devices.Contains(microphone))
            { Status="Selected microphone unavailable. Connect it or refresh and select a device."; return false; }
            try
            {
                recording=Microphone.Start(microphone,false,SpeechPcm.MaxSeconds,SpeechPcm.Rate);
                if(recording==null) throw new InvalidOperationException();
                recordStart=Time.realtimeSinceStartup; lastPosition=0;
                Status="Listening in English (maximum 15 seconds). Finish & send when ready."; return true;
            }
            catch { ReleaseRecording(); Status="Microphone could not start. Check Windows microphone access."; return false; }
        }
        public void FinishRecording()
        {
            if(!Recording || closed) return;
            try
            {
                int position=Math.Max(lastPosition,Microphone.GetPosition(microphone));
                Microphone.End(microphone);
                if(position<recording.frequency/4 || position>recording.samples) throw new FormatException();
                var interleaved=new float[position*recording.channels];
                if(!recording.GetData(interleaved,0)) throw new FormatException();
                var mono=new float[position]; double energy=0;
                for(int i=0;i<position;i++)
                {
                    for(int ch=0;ch<recording.channels;ch++) mono[i]+=interleaved[i*recording.channels+ch]/recording.channels;
                    energy+=mono[i]*mono[i];
                }
                if(Math.Sqrt(energy/position)<.003) { Status="No usable speech level detected. Nothing sent."; return; }
                SubmitWav(SpeechPcm.Wav(mono,recording.frequency),true);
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
            transcription=provider.Transcribe(wav,cancellation.Token);
            Observe(transcription); operationStart=Time.realtimeSinceStartup;
            Status="Transcribing English audio…"; return true;
        }
        public void DiscardRecording()
        { if(!Recording) return; ReleaseRecording(); Status="Recording discarded. Nothing sent."; }
        void ReleaseRecording()
        {
            if(recording==null) return;
            Microphone.End(microphone); UnityEngine.Object.Destroy(recording); recording=null;
        }
        static void Observe(Task task) { task.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted); }
        public Task Speak(string text,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(closed || Recording || transcription!=null || playback!=null) throw new InvalidOperationException("Audio busy.");
            playback=new TaskCompletionSource<bool>();
            LastSpeechFailureCode="none";
            speechCancellation=CancellationTokenSource.CreateLinkedTokenSource(token,cancellation.Token);
            var interruption=new SpeechInterruption(); speechInterruption=interruption;
            speechInterrupted=speechCancellation.Token.Register(()=>interruption.Cancelled=true);
            try { synthesis=provider.Synthesize(text,speechCancellation.Token); Observe(synthesis); }
            catch(Exception e) { LastSpeechFailureCode=OpenAiTrainerProvider.FailureCode(e); CancelSpeechRequest(); playback.TrySetException(e); var failed=playback.Task; playback=null; return failed; }
            operationStart=Time.realtimeSinceStartup; Status="Preparing AI-generated speech…";
            return playback.Task;
        }
        public void Tick()
        {
            if(closed) return;
            if(speechInterruption?.Cancelled==true)
            {
                synthesis=null; ReleaseOutput(); playback?.TrySetCanceled(); playback=null;
                CancelSpeechRequest(); Status="Speech interrupted. Session audio remains available.";
            }
            stopListener?.Tick();
            if(closed) return;
            if(Time.realtimeSinceStartup>=healthCheck)
            {
                healthCheck=Time.realtimeSinceStartup+.25f;
                if(speaker.SelectedId!=null && !speaker.Available)
                { FailAndStop("Selected output disconnected, muted or unavailable. Session stopped; check devices."); return; }
            }
            if(Recording)
            {
                int position=Microphone.GetPosition(microphone);
                lastPosition=Math.Max(lastPosition,position);
                if(Time.realtimeSinceStartup-recordStart>2 && lastPosition==0)
                { DiscardRecording(); Status="Microphone delivered no samples. Check device/access."; }
                else if(Time.realtimeSinceStartup-recordStart>=SpeechPcm.MaxSeconds-.1f)
                { DiscardRecording(); Status="15-second recording limit reached. Nothing sent; try a shorter turn."; }
                else if(lastPosition>0 && !Microphone.IsRecording(microphone))
                { DiscardRecording(); Status="Microphone disconnected or stopped. Recording discarded."; }
            }
            if(transcription!=null)
            {
                if(!transcription.IsCompleted)
                { if(Time.realtimeSinceStartup-operationStart>35) FailAndStop("Transcription timed out. Session stopped."); return; }
                var task=transcription; transcription=null;
                LastTranscriptionSeconds=Time.realtimeSinceStartup-operationStart;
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
                { if(Time.realtimeSinceStartup-operationStart>35) FailSpeech("request-timeout"); return; }
                var task=synthesis; synthesis=null;
                LastSynthesisSeconds=Time.realtimeSinceStartup-operationStart;
                if(task.IsCanceled || task.IsFaulted) { FailSpeech(task.IsCanceled ? "cancelled" : OpenAiTrainerProvider.FailureCode(task.Exception)); return; }
                try
                {
                    BeginOutput(task.Result);
                    Status="Speaking (AI-generated voice). Microphone off.";
                }
                catch { FailSpeech(); }
            }
            if(playing && Time.realtimeSinceStartup-playStart>.1f)
            {
                float elapsed=Time.realtimeSinceStartup-playStart;
                if(elapsed>outputDuration+3) { FailSpeech(); return; }
                if(outputPlayback.IsCompleted)
                {
                    if(outputPlayback.IsFaulted || outputPlayback.IsCanceled || elapsed<outputDuration-.15f) { FailSpeech(); return; }
                    ReleaseOutput(); CancelSpeechRequest(); playback.TrySetResult(true); playback=null;
                    LastPlaybackSeconds=elapsed;
                    Status="Voice ready. Microphone off.";
                }
            }
        }
        void BeginOutput(byte[] pcm)
        {
            outputDuration=(float)pcm.Length/(SpeechPcm.Rate*2);
            outputPlayback=speaker.Play(pcm); Observe(outputPlayback);
            playing=true; playStart=Time.realtimeSinceStartup;
        }
        void ReleaseOutput()
        { speaker.Stop(); outputPlayback=null; playing=false; }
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
        void FailAndStop(string status) { gateway.Stop(); Status=status; }
        void Close()
        {
            if(closed) return;
            closed=true; DisableStopListening();
            AudioSettings.OnAudioConfigurationChanged-=AudioConfigurationChanged;
            try { cancellation.Cancel(); } catch(AggregateException) { }
            CancelSpeechRequest();
            ReleaseRecording(); ReleaseOutput();
            playback?.TrySetCanceled(); playback=null; transcription=null; synthesis=null; Transcript="";
            Status="Voice stopped. Microphone off; session audio cleared.";
        }
        public void Dispose()
        {
            Close(); stopped.Dispose(); speaker.Dispose(); provider.Dispose(); cancellation.Dispose();
            if(Application.isPlaying) UnityEngine.Object.Destroy(root); else UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
