using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        bool headphonesConfirmed, showAudioOptions;
        void DrawVoice(ITrainerRuntime trainer=null)
        {
            var session=trainer ?? (ITrainerRuntime)this.session;
            DrawVoiceControls(session);
        }
        void DrawVoiceControls(ITrainerRuntime session)
        {
            GUILayout.Space(10);
            // Off remains usable during recording, requests, instructions and movement.
            bool wanted=GUILayout.Toggle(providerSettings.VoiceEnabled,"Voice on · automatic English turns");
            if(wanted!=providerSettings.VoiceEnabled)
            {
                bool saved=providerSettings.SaveVoiceEnabled(wanted);
                if(!wanted)
                {
                    try { session.DisableVoice(); }
                    catch { sessionError="Audio cleanup unresolved. Use STOP / retry shutdown before another session."; }
                }
                else if(saved && liveProvider && !regressionMode && !isolatedSettings && session.TrainerAdapter.Accepting && !session.Dialogue.Busy)
                    session.EnableVoice(new OpenAiAudioProvider(providerSettings.Credential),true);
            }
            GUILayout.Label(providerSettings.VoiceStatus,body);
            if(session.Voice==null)
            {
                if(!liveProvider) GUILayout.Label("Voice needs the saved OpenAI key and OpenAI live provider. Local fixture stays offline.",body);
                else if(providerSettings.VoiceEnabled)
                {
                    GUI.enabled=session.TrainerAdapter.Accepting && !session.Dialogue.Busy && !regressionMode && !isolatedSettings;
                    if(GUILayout.Button("Start automatic voice",button)) session.EnableVoice(new OpenAiAudioProvider(providerSettings.Credential),true);
                    GUI.enabled=true;
                }
                return;
            }
            var voice=session.Voice;
            GUILayout.Label(voice.Status,body);
            GUILayout.Label("Input: "+voice.SelectedDevice+"\nOutput: "+voice.SelectedOutputName,body);
            GUILayout.Label("Audio is sent to OpenAI after a quiet gap. Listening pauses during replies. Speech pauses movement; Resume is explicit.",body);
            if(!string.IsNullOrEmpty(voice.Transcript)) GUILayout.Label("Heard: "+voice.Transcript,body);
            showAudioOptions=GUILayout.Toggle(showAudioOptions,"Audio options / manual recording");
            if(!showAudioOptions) return;
            GUI.enabled=session.TrainerAdapter.Accepting && !voice.InputBusy && !voice.OutputBusy && !session.Dialogue.Busy;
            bool automatic=GUILayout.Toggle(voice.AutomaticEnabled,"Automatic listening");
            if(automatic!=voice.AutomaticEnabled) voice.SetAutomaticListening(automatic);
            if(GUILayout.Button(voice.UsesWindowsDevices ? "Refresh / retry microphones" : "Recheck room noise",button)) voice.RefreshDevices();
            if(voice.Devices.Length>0)
            {
                int selected=voice.SelectedInputIndex;
                int choice=GUILayout.SelectionGrid(selected,voice.Devices,1);
                if(choice!=selected) voice.SelectDevice(choice);
            }
            if(GUILayout.Button("Refresh outputs",button)) voice.RefreshOutputs();
            var names=System.Array.ConvertAll(voice.Outputs,d=>d.Name);
            int output=System.Array.FindIndex(voice.Outputs,d=>d.Id==voice.SelectedOutputId);
            if(names.Length>0)
            {
                int choice=GUILayout.SelectionGrid(output,names,1);
                if(choice!=output) { voice.SelectOutput(choice); headphonesConfirmed=false; }
            }
            if(GUILayout.Button("Test selected output",button)) voice.TestOutput();
            GUI.enabled=true;
            GUILayout.Label("Endpoints stay selected for this session. A missing input suspends listening. An unavailable output blocks speech and following motion.",body);
            GUILayout.Label(voice.InputStatus,body);
            GUI.enabled=session.TrainerAdapter.Accepting && session.Dialogue.CanSubmit && !voice.InputBusy && !voice.OutputBusy;
            if(GUILayout.Button("Record a turn manually",button)) voice.StartRecording();
            GUI.enabled=voice.Recording;
            if(GUILayout.Button("Finish & send audio",button)) voice.FinishRecording();
            if(GUILayout.Button("Discard recording",button)) voice.DiscardRecording();
            GUI.enabled=true;
            if(voice.UsesWindowsDevices) {
                GUI.enabled=session.TrainerAdapter.Accepting && !voice.InputBusy && !voice.OutputBusy && !session.Dialogue.Busy;
                headphonesConfirmed=GUILayout.Toggle(headphonesConfirmed,"Headphones for optional local STOP listening");
                if(!headphonesConfirmed && voice.StopListening) voice.DisableStopListening();
                GUI.enabled=GUI.enabled && headphonesConfirmed && !voice.StopListening;
                if(GUILayout.Button("Enable local STOP listening",button)) voice.EnableStopListening();
                GUI.enabled=voice.StopListening;
                if(GUILayout.Button("Disable local STOP listening",button)) voice.DisableStopListening();
                GUI.enabled=true;
                GUILayout.Label(voice.StopStatus,body);
                GUILayout.Label("Local STOP uses Windows English speech input and can miss speech. The STOP button remains available.",body);
            }
            GUILayout.Label(string.Format("Last audio stages: STT {0:F2}s · TTS {1:F2}s · playback {2:F2}s",voice.LastTranscriptionSeconds,voice.LastSynthesisSeconds,voice.LastPlaybackSeconds),body);
        }
    }
}
