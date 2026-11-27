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
            PageHeading("Hardware trainer");
            string spotSetup = hardwareRobot != "spot" ? null :
                "Place Spot at the intended CENTER facing forward. Start checks the saved connection, prepares Spot to stand and captures the starting pose.";
            bool profileMatches = trainer.Matches(hardwareRobot, hardwareConnection.profile, out var reason);
            string profile = profileMatches ? (trainer.operator_trial
                ? "Saved operator profile ready for automatic checks. Physical acceptance remains open."
                : "Participant profile: only actions accepted for this exact configuration are available.")
                : hardwareRobot == "reachy" && trainer.operator_trial
                    ? "Start uses the built-in Reachy 2023 arm profile and enables speech gestures." : reason;
            StatusPanel(ref statusScroll, Lines(profile,
                lastHardwareFailureRobot == hardwareRobot && !string.IsNullOrEmpty(lastHardwareFailure) ? lastHardwareFailure : null,
                spotSetup,
                hardwareRobot == "reachy" && trainer.AllowsSpeechGestures ? "Speech gestures are enabled. Reachy starts them from its calibrated resting pose while speaking." : null,
                navigation.Readiness), 132);
            GUI.enabled=!Testing && !regressionMode && !isolatedSettings;
            if(hardwareRobot=="reachy") {
                useReachyAudio=CheckBox(useReachyAudio,"Use Reachy's microphone and speaker");
                if(useReachyAudio) {
                    hardwareConnection.username=HardwareField("Reachy SSH username",string.IsNullOrEmpty(hardwareConnection.username) ? "reachy" : hardwareConnection.username);
                    GUILayout.Label("SSH password (blank uses saved password or SSH key)",body);
                    robotPassword=PasswordField(robotPassword);
                }
            }
            if(ActionButton("Start hardware trainer", style: primaryButton)) StartHardwareTrainer();
            GUI.enabled=true;
            showTrainerPreparation=CheckBox(showTrainerPreparation,"Prepare / repair saved trainer profile");
            if(!showTrainerPreparation) return;
            if(hardwareRobot=="spot" && trainer.FixedSpotStations)
                GUILayout.Label("LEFT and RIGHT stay 40 cm from CENTER on the initial sides. Spot uses native obstacle avoidance while walking.", body);
            if(hardwareRobot=="spot" && trainer.AllowsUnknownPushupCells)
                GUILayout.Label("Operator push-ups allow unknown obstacle cells with a fresh grid, four-foot support at CENTER and no detected obstacle in the clearance area.", body);
            GUILayout.Label("Prepare once for this robot and operating context. Review calibrated values and the independent shutdown. Reusing unchanged settings requires no repeated approval. Review does not award H2 acceptance.",body);
            if(ActionButton(hardwareRobot=="spot" ? "Load fixed 40 cm trainer configuration" : "Load trainer configuration draft")) {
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
            trainer.configuration_json=GUILayout.TextArea(trainer.configuration_json ?? "",20000,textArea,GUILayout.Width(contentWidth),GUILayout.Height(240));
            trainer.operator_trial=CheckBox(trainer.operator_trial,"Operator trial (does not require prior H2 pass; no participant acceptance awarded)");
            if(ActionButton("Save reviewed trainer configuration on this device")) {
                trainer.Review(hardwareConnection.profile);
                if(hardwareSettings.Save(hardwareRobot,hardwareConnection,robotPassword)) robotPassword="";
            }
        }
        void StartHardwareTrainer(bool confirmSpotRestart=false)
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
                        liveProvider ? new OpenAiTrainerProvider(providerSettings.Credential,preference.model) : null,evidence,confirmSpotRestart) { ReachyAudio=devices })) { sessionError=coordinator.Error; return; }
                    hardwareTrainer.Start(provider.RequiresCredentials ? config.username : null,provider.RequiresCredentials ? secret : null);
                }
                finally { robotPassword=""; }
                sessionError=null;
            } catch { sessionError="Trainer startup could not begin. Review the saved runtime/profile and complete cleanup."; }
        }
        void DrawHardwareTrainer()
        {
            var trainer=hardwareTrainer;
            BeginPanel(PageRect(1000));
            GUILayout.BeginHorizontal();
            GUILayout.Label(navigation.Robot.Name+" hardware trainer",title);
            GUILayout.FlexibleSpace();
            if(ActionButton(coordinator.Closing ? "STOP / Retry verified cleanup" : "STOP / End trainer", 246, stopButton, 44)) {
                trainer.Adapter.CancelAutomaticReconnect();
                if(coordinator.Closing) trainer.Adapter.RetryCleanup();
                EndSimulation();
            }
            GUILayout.EndHorizontal();
            if(hardwareTrainer==null) { GUILayout.EndArea(); return; }
            StatusPanel(ref contextScroll, Lines(navigation.Application.Name + " · Hardware · " + (liveProvider ? "OpenAI" : "Local fixture") +
                (trainer.Adapter.OperatorTrial ? " · Operator trial" : " · Per-action H2 qualification"),
                "Robot instance: " + trainer.Context.InstanceId,
                trainer.Context.RobotId == "reachy" ? (trainer.ReachyAudio == null ? "Audio · Computer" : "Audio · Reachy") : null), 74);
            GUILayout.Space(12);
            BeginPageScroll();
            PageHeading("Session status");
            StatusPanel(ref statusScroll, Lines(trainer.Adapter.Stage, trainer.Adapter.Failure ??
                (trainer.Adapter.WaitingForSpotTelemetry ? "Movement is waiting for fresh Spot telemetry." : trainer.Adapter.Feedback),
                trainer.Adapter.AwaitingRestartConfirmation ? lastHardwareFailure : null,
                trainer.Adapter.StopDetail, sessionError, trainer.Adapter.Summary, trainer.Adapter.NetworkStatus), 140);
            if(trainer.Adapter.AwaitingRestartConfirmation) {
                GUI.enabled=trainer.Adapter.CanConfirmRestart;
                if(ActionButton("Restart hardware trainer", style: primaryButton)) trainer.Adapter.ConfirmRestart();
                GUI.enabled=true;
            }
            if(trainer.Dialogue!=null && !coordinator.Closing && !trainer.Adapter.EndRequested) {
                GUILayout.Space(12);
                PageHeading("Trainer dialogue");
                GUI.enabled=!coordinator.Closing && trainer.Adapter.Accepting;
                DrawTrainerControls(trainer);
                if(trainer.Adapter.ActionUnavailableCode=="walk_center") {
                    GUI.enabled=trainer.Adapter.Accepting && !trainer.Dialogue.Busy && trainer.Voice?.InputBusy!=true;
                    if(ActionButton("Return to CENTER")) trainer.Gateway.Submit(trainer.Gateway.Proposal("center"));
                    GUI.enabled=trainer.Adapter.Accepting;
                }
                StatusPanel(ref dialogueScroll, Lines(trainer.Dialogue.Message, trainer.Gateway.RoutineMessage), 98);
                GUILayout.BeginHorizontal();
                fixtureInput=TextField(fixtureInput,512,Mathf.Min(FormWidth, contentWidth - 90));
                GUI.enabled=GUI.enabled && trainer.Dialogue.CanSubmit && trainer.Voice?.InputBusy!=true;
                if(ActionButton("Send", style: primaryButton)) { trainer.Dialogue.Submit(fixtureInput); fixtureInput=""; }
                GUI.enabled=true;
                GUILayout.EndHorizontal();
                if(!coordinator.Closing) DrawVoice(trainer);
            }
            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            if(ActionButton("End trainer and return to library")) {
                trainer.Adapter.CancelAutomaticReconnect();
                if(EndSimulation()) navigation.Back();
            }
            if(ActionButton("End trainer and change robot")) {
                trainer.Adapter.CancelAutomaticReconnect();
                if(EndSimulation()) navigation.ChangeRobot();
            }
            GUILayout.EndHorizontal();
            EndPageScroll(); GUILayout.EndArea();
        }
    }
}
