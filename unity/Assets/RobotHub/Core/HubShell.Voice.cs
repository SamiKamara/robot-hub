using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        bool headphonesConfirmed;
        void DrawVoice()
        {
            GUILayout.Space(10);
            if(session.Voice==null)
            {
                GUILayout.Label("English voice preview · selectable Windows output",body);
                GUILayout.Label("Finish & send uploads your audio to OpenAI. Replies use an AI-generated voice. This app does not save recordings.",body);
                GUI.enabled=liveProvider && !regressionMode && !isolatedSettings && session.Adapter.Accepting && !session.Dialogue.Busy;
                if(GUILayout.Button("Enable voice for this session",button))
                    session.EnableVoice(new OpenAiAudioProvider(providerSettings.Credential));
                GUI.enabled=true;
                if(!liveProvider) GUILayout.Label("Select OpenAI live in Settings to enable voice.",body);
                return;
            }
            var voice=session.Voice;
            GUILayout.Label(voice.StopListening ? voice.Status.Replace("Microphone off","Turn recorder off") : voice.Status,body);
            GUILayout.Label("English · AI-generated voice · Output: "+voice.SelectedOutputName,body);
            GUI.enabled=session.Adapter.Accepting && !voice.InputBusy && !voice.OutputBusy && !session.Dialogue.Busy;
            if(GUILayout.Button("Refresh outputs",button)) voice.RefreshOutputs();
            var outputNames=System.Array.ConvertAll(voice.Outputs,d=>d.Name);
            int selected=System.Array.FindIndex(voice.Outputs,d=>d.Id==voice.SelectedOutputId);
            if(outputNames.Length>0)
            {
                int choice=GUILayout.SelectionGrid(selected,outputNames,1);
                if(choice!=selected) { voice.SelectOutput(choice); headphonesConfirmed=false; }
            }
            if(GUILayout.Button("Test selected output",button)) voice.TestOutput();
            GUI.enabled=true;
            GUILayout.Label("Output is fixed for this session. Missing or muted output stops the session; no automatic speaker fallback.",body);
            GUILayout.Label(voice.StopStatus,body);
            GUI.enabled=session.Adapter.Accepting && !voice.InputBusy && !voice.OutputBusy && !session.Dialogue.Busy;
            headphonesConfirmed=GUILayout.Toggle(headphonesConfirmed,"I am using headphones (required for local STOP listening)");
            if(!headphonesConfirmed && voice.StopListening) voice.DisableStopListening();
            GUI.enabled=GUI.enabled && headphonesConfirmed && !voice.StopListening;
            if(GUILayout.Button("Enable local STOP listening",button)) voice.EnableStopListening();
            GUI.enabled=voice.StopListening;
            if(GUILayout.Button("Disable local STOP listening",button)) voice.DisableStopListening();
            GUI.enabled=true;
            GUILayout.Label("Local STOP uses Windows speech input, which may differ from the recording microphone below. English Windows speech support is required.",body);
            GUILayout.Label(string.Format("Last audio stages: STT {0:F2}s · TTS {1:F2}s · playback {2:F2}s",voice.LastTranscriptionSeconds,voice.LastSynthesisSeconds,voice.LastPlaybackSeconds),body);
            GUILayout.Label(string.Format("Last trainer response: {0:F2}s",session.Dialogue.LastProviderSeconds),body);
            if(!string.IsNullOrEmpty(voice.Transcript)) GUILayout.Label("Heard: "+voice.Transcript,body);
            GUI.enabled=session.Adapter.Accepting && !voice.InputBusy && !voice.OutputBusy && !session.Dialogue.Busy;
            if(GUILayout.Button("Refresh microphones",button)) voice.RefreshDevices();
            if(voice.Devices.Length>0)
            {
                int index=System.Array.IndexOf(voice.Devices,voice.SelectedDevice);
                int choice=GUILayout.SelectionGrid(index,voice.Devices,1);
                if(choice!=index) voice.SelectDevice(choice);
            }
            GUI.enabled=session.Adapter.Accepting && session.Dialogue.CanSubmit && !voice.InputBusy && !voice.OutputBusy;
            if(GUILayout.Button("Record a turn",button)) voice.StartRecording();
            GUI.enabled=voice.Recording;
            if(GUILayout.Button("Finish & send audio",button)) voice.FinishRecording();
            if(GUILayout.Button("Discard recording",button)) voice.DiscardRecording();
            GUI.enabled=true;
            GUILayout.Label("Recording a turn pauses active movement. Resume explicitly after speaking, or request a replacement/skip. Turn recording is off during spoken instructions. Local STOP listening stays active while enabled; recognition can miss speech.",body);
        }
    }
}
