using System;
using System.IO;
using RobotHub.Hardware;
using RobotHub.Robots.Reachy;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        HardwareTrainerSession hardwareTrainer => coordinator.Active as HardwareTrainerSession;
        bool showTrainerPreparation;
        bool useReachyAudio;
        void DrawTrainerPreparation()
        {
            if(hardwareConnection.trainer==null) hardwareConnection.trainer=new HardwareTrainerProfile();
            var trainer=hardwareConnection.trainer;
            GUILayout.Label("Hardware trainer · prepared operator trial / qualified actions",body);
            if(lastHardwareFailureRobot==hardwareRobot && !string.IsNullOrEmpty(lastHardwareFailure))
                GUILayout.Label("Previous hardware failure: "+lastHardwareFailure,body);
            if(hardwareRobot=="spot") GUILayout.Label(trainer.FixedSpotStations ?
                "Start here as CENTER. LEFT and RIGHT stay 40 cm on the initial sides. Spot obstacle avoidance is on. Walking uses no Hub grid check." :
                "Place Spot at CENTER facing the intended forward direction. LEFT and RIGHT are discovered automatically; no coordinate or map entry.",body);
            if(hardwareRobot=="spot" && trainer.AllowsUnknownPushupCells)
                GUILayout.Label("Operator push-ups allow unknown obstacle cells. Spot must be at CENTER with four feet supported and no detected obstacle in the clearance area.",body);
            if(hardwareRobot=="reachy" && trainer.AllowsSpeechGestures)
                GUILayout.Label("Speech gestures are enabled. Reachy starts them from its calibrated resting pose while speaking.",body);
            if(hardwareRobot=="reachy" && trainer.operator_trial && !trainer.Matches(hardwareRobot,hardwareConnection.profile,out _))
                GUILayout.Label("Start uses the built-in Reachy 2023 arm profile and enables speech gestures.",body);
            else if(trainer.Matches(hardwareRobot,hardwareConnection.profile,out var reason))
                GUILayout.Label(trainer.operator_trial ? "Saved operator profile ready for automatic checks. Physical acceptance remains open." : "Participant profile: only actions accepted for this exact configuration are available.",body);
            else GUILayout.Label(reason,body);
            GUI.enabled=!Testing && !regressionMode && !isolatedSettings;
            if(hardwareRobot=="reachy") {
                useReachyAudio=GUILayout.Toggle(useReachyAudio,"Use Reachy's microphone and speaker");
                if(useReachyAudio) {
                    hardwareConnection.username=HardwareField("Reachy SSH username",string.IsNullOrEmpty(hardwareConnection.username) ? "reachy" : hardwareConnection.username);
                    GUILayout.Label("SSH password (blank uses saved password or SSH key)",body);
                    robotPassword=GUILayout.PasswordField(robotPassword,'*',4096,GUILayout.Height(28));
                }
            }
            if(GUILayout.Button("Start hardware trainer",button)) StartHardwareTrainer();
            GUI.enabled=true;
            showTrainerPreparation=GUILayout.Toggle(showTrainerPreparation,"Prepare / repair saved trainer profile");
            if(!showTrainerPreparation) return;
            GUILayout.Label("Prepare once for this robot and operating context. Review calibrated values and the independent shutdown. Reusing unchanged settings requires no repeated approval. Review does not award H2 acceptance.",body);
            if(GUILayout.Button(hardwareRobot=="spot" ? "Load fixed 40 cm trainer configuration" : "Load trainer configuration draft",button)) {
                try {
                    string path=Path.Combine(Path.GetDirectoryName(Application.dataPath),"HardwareBridges","trainer-"+hardwareRobot+".example.json");
                    trainer.configuration_json=File.ReadAllText(path).Replace("__EXPECTED_VERSION__",hardwareConnection.profile.expected_version)
                        .Replace("__JOINT_FINGERPRINT__",hardwareConnection.profile.expected_joint_fingerprint);
                } catch { sessionError="Trainer configuration draft is missing from this build."; }
            }
            GUILayout.Label(hardwareRobot=="reachy" ? "Reachy: fill measured joint bounds, rest, signed spans, rates and displacement. Zero draft values deliberately block actuation." :
                "Spot: built-in station/body values are proposed operator-trial policies to qualify, not measured hardware limits. CENTER/side coordinates are never entered here.",body);
            if(hardwareRobot=="reachy")
                GUILayout.Label("Set \"speech_gestures\": true in the configuration below to include speech gestures in the reviewed profile.",body);
            trainer.configuration_json=GUILayout.TextArea(trainer.configuration_json ?? "",20000,GUILayout.Height(240));
            trainer.operator_trial=GUILayout.Toggle(trainer.operator_trial,"Operator trial (does not require prior H2 pass; no participant acceptance awarded)");
            if(GUILayout.Button("Save reviewed trainer configuration on this device",button)) {
                trainer.Review(hardwareConnection.profile);
                if(hardwareSettings.Save(hardwareRobot,hardwareConnection,robotPassword)) robotPassword="";
            }
        }
        void StartHardwareTrainer()
        {
            if(Testing || isolatedSettings || regressionMode || !EndSimulation()) return;
            LoadHardwareSettings();
            var provider=SelectedHardwareProvider;
            if(provider==null) { sessionError="Hardware provider unavailable."; return; }
            try {
                var config=JsonUtility.FromJson<HardwareConnection>(JsonUtility.ToJson(hardwareConnection));
                string root=Path.GetDirectoryName(Application.dataPath);
                if(hardwareRobot=="reachy") Robots.Reachy.ReachyProvider.PrepareTrainerConnection(config,root);
                string reason="Trainer configuration is missing.";
                if(config.trainer==null || !config.trainer.Matches(hardwareRobot,config.profile,out reason)) {
                    sessionError=reason;
                    return;
                }
                config.networkPlan=WiredNetwork.Capture(config);
                var context=new SessionContext(hardwareRobot,navigation.Application.Id,config.instance,Backend.Hardware);
                var preference=providerSettings.For(context);
                liveProvider=preference.live && (hardwareRobot!="reachy" || providerSettings.HasKey);
                if(liveProvider && !providerSettings.HasKey) { sessionError="Save the OpenAI key or select Local fixture in Settings."; return; }
                string script=Path.Combine(root,"HardwareBridges",provider.BridgeScript);
                string evidence=Path.Combine(ProviderSettings.DefaultRoot,"Trainer",context.Generation.ToString("N")+".jsonl");
                bool robotAudio=hardwareRobot=="reachy" && useReachyAudio;
                string secret=robotAudio || provider.RequiresCredentials ?
                    (string.IsNullOrEmpty(robotPassword) ? hardwareSettings.Password(hardwareRobot) : robotPassword) : null;
                var devices=robotAudio ? new ReachyAudioConnection(root,config.username,secret,
                    Path.Combine(ProviderSettings.DefaultRoot,"Hardware","reachy-audio-known-hosts")) : null;
                try {
                    if(!coordinator.Start(()=>new HardwareTrainerSession(context,config,new HardwareProcessTransport(script),()=>Time.realtimeSinceStartupAsDouble,
                        liveProvider ? new OpenAiTrainerProvider(providerSettings.Credential,preference.model) : null,evidence) { ReachyAudio=devices })) { sessionError=coordinator.Error; return; }
                    hardwareTrainer.Start(provider.RequiresCredentials ? config.username : null,provider.RequiresCredentials ? secret : null);
                }
                finally { robotPassword=""; }
                sessionError=null;
            } catch { sessionError="Trainer startup could not begin. Review the saved runtime/profile and complete cleanup."; }
        }
        void DrawHardwareTrainer()
        {
            var trainer=hardwareTrainer;
            GUILayout.BeginArea(new Rect(36,24,Screen.width-72,Screen.height-48));
            GUILayout.Label(navigation.Robot.Name+" hardware trainer",subtitle);
            GUILayout.Label(navigation.Application.Name+" · "+trainer.Context.InstanceId+" · Hardware · "+(liveProvider ? "OpenAI" : "Local fixture")+
                (trainer.Adapter.OperatorTrial ? " · Operator trial" : " · Per-action H2 qualification"),body);
            if(trainer.Context.RobotId=="reachy") GUILayout.Label(trainer.ReachyAudio==null ? "Audio · Computer" : "Audio · Reachy",body);
            GUI.backgroundColor=new Color(.8f,.2f,.18f);
            if(GUILayout.Button(coordinator.Closing ? "STOP / Retry verified cleanup" : "STOP / End trainer",button)) {
                if(coordinator.Closing) trainer.Adapter.RetryCleanup();
                EndSimulation();
            }
            GUI.backgroundColor=new Color(.20f,.33f,.43f);
            if(hardwareTrainer==null) { GUILayout.EndArea(); return; }
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label(trainer.Adapter.Stage,subtitle);
            GUILayout.Label(trainer.Adapter.Summary,body);
            if(!string.IsNullOrEmpty(trainer.Adapter.NetworkStatus)) GUILayout.Label(trainer.Adapter.NetworkStatus,body);
            GUILayout.Label(trainer.Adapter.Failure ?? trainer.Adapter.Feedback,body);
            if(!string.IsNullOrEmpty(trainer.Adapter.StopDetail)) GUILayout.Label(trainer.Adapter.StopDetail,body);
            if(sessionError!=null) GUILayout.Label(sessionError,body);
            if(trainer.Dialogue!=null) {
                GUI.enabled=!coordinator.Closing && trainer.Adapter.Accepting;
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("Pause",button)) trainer.Dialogue.Control("pause");
                if(GUILayout.Button("Resume",button)) trainer.Dialogue.Control("resume");
                if(GUILayout.Button("Skip",button)) trainer.Dialogue.Control("skip");
                GUILayout.EndHorizontal();
                if(GUILayout.Button("Just talk",button)) trainer.Dialogue.Submit("just talk");
                GUILayout.Label(trainer.Dialogue.Message,body);
                GUILayout.Label(trainer.Gateway.RoutineMessage,body);
                fixtureInput=GUILayout.TextField(fixtureInput,512);
                GUI.enabled=GUI.enabled && trainer.Dialogue.CanSubmit && trainer.Voice?.InputBusy!=true;
                if(GUILayout.Button("Send",button)) { trainer.Dialogue.Submit(fixtureInput); fixtureInput=""; }
                GUI.enabled=true;
                if(!coordinator.Closing) DrawVoice(trainer);
            }
            if(GUILayout.Button("End trainer and return to library",button) && EndSimulation()) navigation.Back();
            if(GUILayout.Button("End trainer and change robot",button) && EndSimulation()) navigation.ChangeRobot();
            GUILayout.EndScrollView(); GUILayout.EndArea();
        }
    }
}
