using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        bool headphonesConfirmed, showAudioOptions;
        void DrawVoice(ITrainerRuntime session)
        {
            GUILayout.Space(14);
            PageHeading("Voice");
            // Off remains usable during recording, requests, instructions and movement.
            bool wanted=CheckBox(providerSettings.VoiceEnabled,"Voice on · automatic English turns");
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
            var voice=session.Voice;
            StatusPanel(ref voiceStatusScroll, Lines(providerSettings.VoiceStatus, voice?.Status,
                !string.IsNullOrEmpty(voice?.Transcript) ? "Heard: " + voice.Transcript : null,
                voice == null ? null : "Input: " + voice.SelectedDevice + "\nOutput: " + voice.SelectedOutputName,
                voice == null && !liveProvider ? "Voice needs the saved OpenAI key and OpenAI live provider. Local fixture stays offline." : null), 122);
            if(voice==null)
            {
                if(liveProvider && providerSettings.VoiceEnabled)
                {
                    GUI.enabled=session.TrainerAdapter.Accepting && !session.Dialogue.Busy && !regressionMode && !isolatedSettings;
                    if(ActionButton("Start automatic voice")) session.EnableVoice(new OpenAiAudioProvider(providerSettings.Credential),true);
                    GUI.enabled=true;
                }
                return;
            }
            if(voice.Closed) {
                GUI.enabled=liveProvider && providerSettings.VoiceEnabled && session.TrainerAdapter.Accepting && !session.Dialogue.Busy;
                if(ActionButton("Retry voice")) session.DisableVoice();
                GUI.enabled=true;
                return;
            }
            GUILayout.Label("Audio is sent to OpenAI after a quiet gap. Listening pauses during replies. Speech pauses movement. Resume explicitly.",caption);
            showAudioOptions=CheckBox(showAudioOptions,"Audio options / manual recording");
            if(!showAudioOptions) return;
            GUI.enabled=session.TrainerAdapter.Accepting && !voice.InputBusy && !voice.OutputBusy && !session.Dialogue.Busy;
            bool automatic=CheckBox(voice.AutomaticEnabled,"Automatic listening");
            if(automatic!=voice.AutomaticEnabled) voice.SetAutomaticListening(automatic);
            if(ActionButton(voice.UsesWindowsDevices ? "Refresh / retry microphones" : "Recheck room noise", 244)) voice.RefreshDevices();
            if(voice.Devices.Length>0)
            {
                int selected=voice.SelectedInputIndex;
                int choice=ChoiceGrid(selected,voice.Devices,1,FormWidth,52);
                if(choice!=selected) voice.SelectDevice(choice);
            }
            if(ActionButton("Refresh outputs")) voice.RefreshOutputs();
            var names=System.Array.ConvertAll(voice.Outputs,d=>d.Name);
            int output=System.Array.FindIndex(voice.Outputs,d=>d.Id==voice.SelectedOutputId);
            if(names.Length>0)
            {
                int choice=ChoiceGrid(output,names,1,FormWidth,52);
                if(choice!=output) { voice.SelectOutput(choice); headphonesConfirmed=false; }
            }
            if(ActionButton("Test selected output")) voice.TestOutput();
            GUI.enabled=true;
            GUILayout.Label("Endpoints stay selected for this session. A missing input suspends listening. An unavailable output blocks speech and following motion.",body);
            StatusPanel(ref inputStatusScroll, voice.InputStatus, 74);
            GUI.enabled=session.TrainerAdapter.Accepting && session.Dialogue.CanSubmit && !voice.InputBusy && !voice.OutputBusy;
            if(ActionButton("Record a turn manually")) voice.StartRecording();
            GUI.enabled=voice.Recording;
            if(ActionButton("Finish & send audio")) voice.FinishRecording();
            if(ActionButton("Discard recording")) voice.DiscardRecording();
            GUI.enabled=true;
            if(voice.UsesWindowsDevices) {
                GUI.enabled=session.TrainerAdapter.Accepting && !voice.InputBusy && !voice.OutputBusy && !session.Dialogue.Busy;
                headphonesConfirmed=CheckBox(headphonesConfirmed,"Headphones for optional local STOP listening");
                if(!headphonesConfirmed && voice.StopListening) voice.DisableStopListening();
                GUI.enabled=GUI.enabled && headphonesConfirmed && !voice.StopListening;
                if(ActionButton("Enable local STOP listening")) voice.EnableStopListening();
                GUI.enabled=voice.StopListening;
                if(ActionButton("Disable local STOP listening")) voice.DisableStopListening();
                GUI.enabled=true;
                StatusPanel(ref stopStatusScroll, voice.StopStatus, 74);
                GUILayout.Label("Local STOP uses Windows English speech input and can miss speech. The STOP button remains available.",body);
            }
            GUILayout.Label(string.Format("Last audio stages: STT {0:F2}s · TTS {1:F2}s · playback {2:F2}s",voice.LastTranscriptionSeconds,voice.LastSynthesisSeconds,voice.LastPlaybackSeconds),body);
        }
    }
}
