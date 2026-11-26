using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using RobotHub.Hardware;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        HardwareSettings hardwareSettings;
        HardwareSession hardwareSession => coordinator.Active as HardwareSession;
        HardwareConnection hardwareConnection;
        string hardwareRobot, robotPassword = "", numericError;
        string lastHardwareFailure = "", lastHardwareFailureRobot;
        bool advancedHardware;
        readonly Dictionary<string,string> hardwareNumbers = new Dictionary<string,string>();
        IHardwareProvider SelectedHardwareProvider => navigation.Robot?.Factory() as IHardwareProvider;
        [Serializable] sealed class H1Artifact { public string sha256; }
        string H1ArtifactHash()
        {
            try { return JsonUtility.FromJson<H1Artifact>(File.ReadAllText(Path.Combine(Path.GetDirectoryName(Application.dataPath),"artifact.json"))).sha256; }
            catch { return "unavailable"; }
        }
        void RetainHardwareFailure(HardwareSession session)
        {
            if(session == null || string.IsNullOrEmpty(session.FailureDetail)) return;
            lastHardwareFailure=session.FailureDetail; lastHardwareFailureRobot=session.Context.RobotId;
        }
        void LoadHardwareSettings()
        {
            if(hardwareRobot==navigation.Robot.Id && hardwareConnection!=null) return;
            hardwareRobot=navigation.Robot.Id; hardwareConnection=hardwareSettings.Load(hardwareRobot);
            if(hardwareRobot=="reachy") Robots.Reachy.ReachyProvider.SetDefaultConnection(hardwareConnection,Path.GetDirectoryName(Application.dataPath));
            hardwareNumbers.Clear(); robotPassword=""; numericError=null;
        }
        void StartHardware()
        {
            if(Testing || isolatedSettings || regressionMode || !EndSimulation()) return;
            LoadHardwareSettings();
            var provider=SelectedHardwareProvider;
            if(provider==null) { sessionError="Hardware provider unavailable."; return; }
            if(string.IsNullOrWhiteSpace(hardwareConnection.host) || string.IsNullOrWhiteSpace(hardwareConnection.instance))
            { sessionError="Enter the robot instance and endpoint."; return; }
            try
            {
                // Snapshot: active physical bounds cannot change when settings are edited later.
                var configuration=JsonUtility.FromJson<HardwareConnection>(JsonUtility.ToJson(hardwareConnection));
                configuration.networkPlan=WiredNetwork.Capture(configuration);
                var context=new SessionContext(hardwareRobot,navigation.Application.Id,configuration.instance,Backend.Hardware);
                string script=Path.Combine(Path.GetDirectoryName(Application.dataPath),"HardwareBridges",provider.BridgeScript);
                string evidence=Path.Combine(ProviderSettings.DefaultRoot,"H1",context.Generation.ToString("N")+".jsonl");
                coordinator.Start(()=>new HardwareSession(context,configuration,new HardwareProcessTransport(script),()=>Time.realtimeSinceStartupAsDouble,evidence,H1ArtifactHash()));
                if(hardwareSession==null) { sessionError=coordinator.Error; return; }
                string secret=string.IsNullOrEmpty(robotPassword) ? hardwareSettings.Password(hardwareRobot) : robotPassword;
                try { hardwareSession.Start(configuration.username,secret); }
                finally { robotPassword=""; secret=null; }
                sessionError=null;
            }
            catch { sessionError="Hardware startup failed. Review the runtime and endpoint; use disconnect to clean up."; }
        }
        string HardwareField(string label,string value)
        {
            GUILayout.Label(label,body);
            return GUILayout.TextField(value ?? "",4096,GUILayout.Height(28));
        }
        double HardwareNumber(string label,string key,double value)
        {
            if(!hardwareNumbers.TryGetValue(key,out var text)) text=value.ToString("R",CultureInfo.InvariantCulture);
            text=HardwareField(label,text); hardwareNumbers[key]=text;
            if(string.IsNullOrWhiteSpace(text)) { numericError="Fill the numeric profile fields before saving a reviewed profile."; return value; }
            if(!double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var parsed) || !HardwareProfile.Finite(parsed))
            { numericError="Enter finite numbers using a decimal point."; return value; }
            return parsed;
        }
        void DrawHardwareSettings()
        {
            LoadHardwareSettings();
            var provider=SelectedHardwareProvider;
            if(provider==null) { GUILayout.Label("No operator hardware adapter registered.",body); return; }
            DrawTrainerPreparation();
            GUILayout.Space(16);
            GUILayout.Label("Diagnostic operator preparation · H1 pending · Dialogue and voice disabled",body);
            hardwareConnection.instance=HardwareField("Robot instance label",hardwareConnection.instance);
            hardwareConnection.host=HardwareField("Endpoint (observed lab address; editable)",hardwareConnection.host);
            hardwareConnection.prefer_ethernet=GUILayout.Toggle(hardwareConnection.prefer_ethernet,"Check Ethernet first when connecting (recommended)");
            hardwareConnection.ethernet_host=HardwareField("Optional Ethernet endpoint override (blank discovers automatically)",hardwareConnection.ethernet_host);
            GUILayout.Label(hardwareRobot=="reachy" && hardwareConnection.prefer_ethernet &&
                !string.IsNullOrWhiteSpace(hardwareConnection.ethernet_host)
                ? "This Reachy connection requires the configured Ethernet endpoint. Hub waits up to two minutes for the cable and joint readback."
                : "Ethernet is verified before the saved endpoint. A direct cable needs compatible IPv4 settings on PC and robot. No connection switching happens during a session.",body);
            if(hardwareRobot=="reachy" && hardwareConnection.prefer_ethernet)
                GUILayout.Label("With Ethernet connected, Reachy can take up to two minutes to publish joint positions after power-on.",body);
            hardwareConnection.python=HardwareField("Bridge Python executable (see HardwareBridges/SETUP.md)",hardwareConnection.python);
            if(provider.RequiresCredentials)
            {
                hardwareConnection.username=HardwareField("Robot username",hardwareConnection.username);
                GUILayout.Label("Robot password (masked; blank keeps saved password)",body);
                robotPassword=GUILayout.PasswordField(robotPassword,'*',4096,GUILayout.Height(28));
                if(GUILayout.Button("Remove saved robot password",button)) hardwareSettings.RemovePassword(hardwareRobot);
            }
            if(GUILayout.Button(advancedHardware ? "Hide reviewed motion profile" : "Review operator motion profile",button)) advancedHardware=!advancedHardware;
            if(provider.RequiresControlAcquisition && GUILayout.Button("Prepare H1 pitch trial: 2° at 0.4°/s (review before use)",button))
            {
                hardwareConnection.profile=hardwareConnection.profile.PrepareSpotPitchTrial();
                advancedHardware=true; hardwareNumbers.Clear();
            }
            numericError=null;
            if(advancedHardware)
            {
                var p=hardwareConnection.profile;
                if(p.preset=="h1-pitch-2deg")
                    GUILayout.Label("Proposed test: +2° pitch, about 5 s from neutral; ±5° admission envelope, maximum step 5°, completion tolerance 0.5°. These are trial settings, not calibrated mechanical limits. Review this robot/area before checking the review box.",body);
                GUILayout.Label("Fill from the actual robot and the prepared H1 procedure. Blank/unreviewed profiles allow read-only connection.",body);
                if(provider.RequiresControlAcquisition)
                    p.stand_only=GUILayout.Toggle(p.stand_only,"Motor + standard stand only (custom pitch disabled)");
                p.expected_version=HardwareField("Expected robot/API version",p.expected_version);
                if(p.stand_only && provider.RequiresControlAcquisition)
                {
                    p.joint="body_pitch"; p.units="rad"; p.preset="stand"; p.stand_preset="stand";
                    GUILayout.Label("Standard SDK stand: no custom pitch target, trajectory or calibrated pitch limits are sent.",body);
                }
                else
                {
                p.joint=HardwareField("Selected joint / body_pitch",p.joint);
                p.units=HardwareField("Joint units (SDK radians: rad)",p.units);
                p.preset=HardwareField("Reviewed preset ID",p.preset);
                p.minimum=HardwareNumber("Minimum position","min",p.minimum);
                p.maximum=HardwareNumber("Maximum position","max",p.maximum);
                p.target=HardwareNumber("Target position","target",p.target);
                p.rate=HardwareNumber("Maximum rate (rad/s)","rate",p.rate);
                p.maximum_delta=HardwareNumber("Maximum single-test displacement (rad)","delta",p.maximum_delta);
                p.tolerance=HardwareNumber("Completion tolerance (rad)","tol",p.tolerance);
                }
                p.timeout=HardwareNumber("Command timeout (seconds)","timeout",p.timeout);
                p.freshness=HardwareNumber("Maximum telemetry age (seconds)","fresh",p.freshness);
                double samples=HardwareNumber("Required fresh stop samples (integer)","samples",p.stop_samples);
                if(samples<0 || samples>100 || samples!=Math.Floor(samples)) numericError="Stop samples must be a bounded whole number.";
                else p.stop_samples=(int)samples;
                if(provider.RequiresControlAcquisition)
                {
                    p.expected_serial=HardwareField("Expected actual robot serial",p.expected_serial);
                    p.sdk_version=HardwareField("Reviewed SDK version",p.sdk_version);
                    bool external=GUILayout.Toggle(p.emergency_mode=="external","Independent external power cutoff (empty SDK E-stop endpoint list)");
                    p.emergency_mode=external ? "external" : "endpoint";
                    p.estop_config_id=HardwareField("Observed E-stop configuration ID (may be empty in external-cutoff mode)",p.estop_config_id);
                    if(external) p.external_stop_description=HardwareField("Independent cutoff mechanism and operator",p.external_stop_description);
                    else p.estop_endpoint_id=HardwareField("Independent E-stop endpoint ID",p.estop_endpoint_id);
                    p.stop_mode=HardwareField("Reviewed stop mode (safe_power_off)",p.stop_mode);
                    p.stop_velocity_tolerance=HardwareNumber("Stopped velocity tolerance (SDK units)","stopvel",p.stop_velocity_tolerance);
                    p.estop_verified=GUILayout.Toggle(p.estop_verified,"Independent emergency shutdown is available under SDK ownership");
                    p.power_on_reviewed=GUILayout.Toggle(p.power_on_reviewed,"Motor startup reviewed: normal supported pose, clear area, external shutdown ready");
                }
                else
                {
                    p.expected_joint_fingerprint=HardwareField("Expected joint-map fingerprint",p.expected_joint_fingerprint);
                    p.stop_tolerance=HardwareNumber("STOP stability tolerance (rad)","stoptol",p.stop_tolerance);
                    p.stop_interval=HardwareNumber("STOP sample interval (seconds)","stopinterval",p.stop_interval);
                }
                p.identity_reviewed=GUILayout.Toggle(p.identity_reviewed,"Actual robot identity and version reviewed");
                p.stop_reviewed=GUILayout.Toggle(p.stop_reviewed,"Robot-specific stop and emergency procedure reviewed");
                p.reviewed=GUILayout.Toggle(p.reviewed,p.stand_only ? "Standard stand scope, monitoring criteria and starting pose prepared with operator" :
                    "Preset, numeric limits and starting pose reviewed with operator");
                if(!p.IsReviewed(out var reason)) GUILayout.Label(reason,body);
            }
            GUI.enabled=numericError==null && !isolatedSettings && !regressionMode && !Testing;
            if(GUILayout.Button("Save hardware settings on this device",button))
            { if(hardwareSettings.Save(hardwareRobot,hardwareConnection,robotPassword)) robotPassword=""; }
            GUILayout.Label(hardwareSettings.Status,body);
            if(hardwareConnection.profile.stand_only)
                GUILayout.Label("Prepared scope: motor startup and standard SDK stand only. Custom body-pitch test is disabled.",body);
            if(numericError!=null) GUILayout.Label(numericError,body);
            GUILayout.Label("Connect reads identity and state. It does not take control, restart, power on or move the robot.",body);
            if(lastHardwareFailureRobot==hardwareRobot && !string.IsNullOrEmpty(lastHardwareFailure))
                GUILayout.Label("Previous connection failure: "+lastHardwareFailure,body);
            if(GUILayout.Button("Connect / Read state",button)) StartHardware();
            GUI.enabled=true;
        }
        void DrawHardwareSession()
        {
            var owned=hardwareSession;
            GUILayout.BeginArea(new Rect(36,24,Screen.width-72,Screen.height-48));
            GUILayout.Label(navigation.Robot.Name+" operator hardware",subtitle);
            GUILayout.Label(navigation.Application.Name+" · "+owned.Context.InstanceId+" · Hardware · No AI/voice",body);
            GUI.backgroundColor=new Color(.8f,.2f,.18f);
            if(GUILayout.Button(coordinator.Closing ? "STOP / Retry verified stop" : "STOP",button))
            { owned.RetryStop(); EndSimulation(); }
            GUI.backgroundColor=new Color(.20f,.33f,.43f);
            if(hardwareSession==null) { GUILayout.EndArea(); return; }
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label(owned.Feedback,body);
            GUILayout.Label(owned.Summary,body);
            if(!string.IsNullOrEmpty(owned.NetworkStatus)) GUILayout.Label(owned.NetworkStatus,body);
            if(!string.IsNullOrEmpty(owned.EvidenceStatus)) GUILayout.Label(owned.EvidenceStatus,body);
            if(sessionError!=null) GUILayout.Label(sessionError,body);
            GUI.enabled=!coordinator.Closing && owned.CanAcquire;
            if(SelectedHardwareProvider.RequiresControlAcquisition && GUILayout.Button("Acquire control (explicit handover)",button)) owned.Acquire();
            GUI.enabled=true;
            if(SelectedHardwareProvider.RequiresControlAcquisition && !owned.CanPowerOn && !owned.CanMove)
                GUILayout.Label(owned.AcquireBlockReason,body);
            GUI.enabled=!coordinator.Closing && owned.CanPowerOn;
            if(SelectedHardwareProvider.RequiresControlAcquisition && GUILayout.Button("Start motors (no stand command)",button)) owned.PowerOn();
            GUI.enabled=!coordinator.Closing && owned.CanMove;
            if(SelectedHardwareProvider.RequiresControlAcquisition && GUILayout.Button("Operator test: stand",button)) owned.Execute("stand");
            GUI.enabled=!coordinator.Closing && owned.CanExecutePreset;
            if(!owned.StandOnly && GUILayout.Button("Operator test: reviewed preset",button)) owned.Execute();
            GUI.enabled=true;
            if(!owned.StandOnly && SelectedHardwareProvider.RequiresControlAcquisition)
                GUILayout.Label(owned.PresetDescription+". One pitch attempt per H1 session after completed standard stand. Further pitch requires STOP, verified release and a new connection. Operator test: stand returns to SDK neutral; it does not rearm pitch.",body);
            if(owned.StandOnly) GUILayout.Label("Stand-only trial: custom body-pitch motion is disabled.",body);
            GUILayout.Label("H1 trial only. Trainer hardware actions remain disabled until physical qualification.",body);
            if(SelectedHardwareProvider.RequiresControlAcquisition)
                GUILayout.Label(owned.StandOnly ? "Acquire control → Start motors → Operator test: stand → STOP / safe power off." :
                    "Connect / Read state → reviewed profile and emergency shutdown → Acquire control → Start motors → Stand → reviewed pitch test → STOP / safe power off.",body);
            GUILayout.Label("STOP ends this session. An unresolved stop or release retains these controls and blocks switching.",body);
            if(SelectedHardwareProvider.RequiresControlAcquisition)
            {
                GUILayout.Label("H1 fault trials: use a NEW session with motors OFF. Acquire without Start motors, then interrupt lease check-ins below OR manually disconnect this PC from Spot for 5 seconds and restore the link. Expected: controls lock, no automatic restart, verify motor-off cleanup, release; reconnect explicitly for the next trial.",body);
                GUI.enabled=!coordinator.Closing && owned.CanTestLeaseLoss;
                if(GUILayout.Button("H1 fault test: interrupt lease check-ins (motors OFF only)",button)) owned.TestLeaseLoss();
                GUI.enabled=true;
                GUILayout.Label("Mid-motion STOP: in a separate powered trial press the reviewed pitch preset, then STOP during the slow movement. Independent radio-cutoff test is manual; record its result separately.",body);
            }
            if(GUILayout.Button("Disconnect / Complete cleanup",button)) { owned.RetryRelease(); EndSimulation(); }
            if(GUILayout.Button("End and change robot",button) && EndSimulation()) { navigation.ChangeRobot(); hardwareRobot=null; }
            GUILayout.EndScrollView(); GUILayout.EndArea();
        }

        IEnumerator HardwareSmoke()
        {
            var args=Environment.GetCommandLineArgs();
            int pythonIndex=Array.IndexOf(args,"--bridge-python");
            if(pythonIndex<0 || pythonIndex+1>=args.Length) throw new Exception("Explicit offline Python required.");
            string script=Path.Combine(Path.GetDirectoryName(Application.dataPath),"TestServices/hardware_fixture.py");
            foreach(var robot in new[]{"reachy","spot"})
            {
                var modes=new List<string>{"readonly","normal","delayed","stale","crash","release-failure","production-refusal"};
                if(robot=="spot") modes.AddRange(new[]{"startup-failure","startup-legacy-rejection","startup-delayed","power-on","power-stop","stand-only","pitch-gate","lease-loss"});
                foreach(var mode in modes)
                {
                    bool startupFailure=mode=="startup-failure" || mode=="startup-legacy-rejection";
                    bool startupDelayed=mode=="startup-delayed";
                    bool readOnly=mode=="readonly" || startupFailure || startupDelayed;
                    navigation.ChangeRobot(); navigation.SelectRobot(robot); navigation.SelectApplication(robot=="reachy" ? "personal-trainer" : "exercise-trainer");
                    navigation.SelectBackend(Backend.Hardware);
                    var config=new HardwareConnection { instance="offline-"+robot, host=mode=="production-refusal" ? "invalid endpoint / no robot" : mode, python=args[pythonIndex+1],
                        profile= readOnly || mode=="production-refusal" ? new HardwareMotionProfile() : new HardwareMotionProfile {
                            expected_version="fixture-v1", joint="fixture-joint", units="rad", preset="fixture-preset",
                            minimum=-1,maximum=1,target=.1,rate=.1,timeout=3,freshness=2,tolerance=.01,
                            reviewed=true,identity_reviewed=true,stop_reviewed=true,estop_verified=true,
                            power_on_reviewed=mode=="power-on" || mode=="power-stop" } };
                    if(mode=="stand-only")
                    {
                        var p=config.profile;
                        p.stand_only=true;p.power_on_reviewed=true;p.expected_serial="SYNTHETIC-SERIAL";p.sdk_version="synthetic-sdk";
                        p.joint="body_pitch";p.units="rad";p.preset="stand";p.stand_preset="stand";
                        p.emergency_mode="external";p.external_stop_description="Synthetic independent radio cutoff";p.stop_mode="safe_power_off";
                        p.stop_velocity_tolerance=.01;p.stop_samples=2;
                        p.minimum=p.maximum=p.target=p.rate=p.maximum_delta=p.tolerance=0;
                    }
                    var context=new SessionContext(robot,navigation.Application.Id,config.instance,Backend.Hardware);
                    coordinator=new SessionCoordinator();
                    string selectedScript=mode=="production-refusal" ? Path.Combine(Path.GetDirectoryName(Application.dataPath),"HardwareBridges",SelectedHardwareProvider.BridgeScript) : script;
                    coordinator.Start(()=>new HardwareSession(context,config,new HardwareProcessTransport(selectedScript),()=>Time.realtimeSinceStartupAsDouble));
                    hardwareSession.Start("","");
                    float began=Time.realtimeSinceStartup;
                    float deadline=Time.realtimeSinceStartup+8;
                    bool sawStartupProgress=false;
                    while(string.IsNullOrEmpty(hardwareSession.Summary) && string.IsNullOrEmpty(hardwareSession.FailureDetail) && Time.realtimeSinceStartup<deadline)
                    {
                        hardwareSession.Poll();
                        if(string.IsNullOrEmpty(hardwareSession.Summary) && hardwareSession.StartupStage!="process") sawStartupProgress=true;
                        yield return null;
                    }
                    var current=hardwareSession;
                    string failureBeforeCleanup=current.FailureDetail;
                    if(startupFailure)
                    {
                        string expectedStage=mode=="startup-failure" ? "directory" : "validation";
                        string expectedCode=mode=="startup-failure" ? "rpc_timeout" : "invalid_configuration";
                        if(string.IsNullOrEmpty(failureBeforeCleanup) || current.StartupStage!=expectedStage || current.StartupErrorCode!=expectedCode ||
                            !string.IsNullOrEmpty(current.Summary) || current.CanMove || current.CanAcquire || Time.realtimeSinceStartup-began>=5 ||
                            !current.Feedback.Contains(failureBeforeCleanup) || current.Feedback.Contains("fixture-private"))
                            throw new Exception("Startup failure was lost, delayed or granted readiness: "+mode+" "+current.Feedback);
                    }
                    if(startupDelayed && (!sawStartupProgress || string.IsNullOrEmpty(current.Summary) ||
                        !string.IsNullOrEmpty(current.FailureDetail) || current.CanMove || current.CanAcquire || current.StartupStage!="time_sync"))
                        throw new Exception("Delayed startup progress/generation isolation/read-only state failed: "+current.Feedback);
                    int captureIndex=Array.IndexOf(args,"--capture-dir");
                    string captureDirectory=captureIndex>=0 ? args[captureIndex+1] : null;
                    if(mode=="readonly" && captureDirectory!=null)
                    {
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(captureDirectory,robot+"-hardware-readonly.png")); yield return null;
                    }
                    if(!readOnly && mode!="stale" && mode!="production-refusal")
                    {
                        if(robot=="spot") current.Acquire();
                        if(mode=="lease-loss")
                        {
                            deadline=Time.realtimeSinceStartup+5;
                            while(!current.CanTestLeaseLoss && Time.realtimeSinceStartup<deadline) { current.Poll();yield return null; }
                            if(!current.TestLeaseLoss() || current.CanMove || current.CanPowerOn || current.TestLeaseLoss())
                                throw new Exception("Packaged motors-off lease test did not lock admission.");
                        }
                        if(mode=="power-on" || mode=="power-stop" || mode=="stand-only")
                        {
                            deadline=Time.realtimeSinceStartup+5;
                            while(!current.CanPowerOn && Time.realtimeSinceStartup<deadline) { current.Poll(); yield return null; }
                            if(!current.CanPowerOn || !current.PowerOn() || current.CanMove || current.PowerOn())
                                throw new Exception("Explicit fixture motor startup failed or replayed: "+current.Feedback);
                        }
                        deadline=Time.realtimeSinceStartup+5;
                        if(mode!="power-stop" && mode!="lease-loss")
                        {
                            while(!current.CanMove && Time.realtimeSinceStartup<deadline) { current.Poll(); yield return null; }
                            if(mode=="stand-only" && (current.CanExecutePreset || current.Execute("fixture-preset")))
                                throw new Exception("Stand-only fixture exposed calibrated pitch motion.");
                            if(mode=="pitch-gate")
                            {
                                if(current.CanExecutePreset || current.Execute()) throw new Exception("Pitch admitted before stand.");
                                if(!current.Execute("stand")) throw new Exception("Explicit stand unavailable.");
                                deadline=Time.realtimeSinceStartup+5;
                                while(!current.CanExecutePreset && Time.realtimeSinceStartup<deadline) {current.Poll();yield return null;}
                            }
                            if(!current.CanMove || !current.Execute()) throw new Exception("Fixture preset unavailable: "+robot+"/"+mode+" "+current.Feedback);
                        }
                        yield return new WaitForSecondsRealtime(.1f);
                        if(mode=="pitch-gate")
                        {
                            deadline=Time.realtimeSinceStartup+5;
                            while(!current.CanMove && Time.realtimeSinceStartup<deadline) {current.Poll();yield return null;}
                            if(!current.CanMove || current.CanExecutePreset || current.Execute())
                                throw new Exception("Packaged pitch completion/permissive telemetry rearmed the one-trial session.");
                        }
                        if(mode=="normal" && captureDirectory!=null)
                        {
                            yield return new WaitForEndOfFrame();
                            ScreenCapture.CaptureScreenshot(Path.Combine(captureDirectory,robot+"-hardware-executing.png")); yield return null;
                        }
                    }
                    bool closed=EndSimulation();
                    if(!closed && (!coordinator.Closing || coordinator.Active!=current)) throw new Exception("Closing lost hardware ownership.");
                    if(mode=="crash" && captureDirectory!=null)
                    {
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(captureDirectory,robot+"-hardware-stop-unverified.png")); yield return null;
                    }
                    deadline=Time.realtimeSinceStartup+7;
                    while(!closed && Time.realtimeSinceStartup<deadline) { current.Poll(); closed=EndSimulation(); yield return null; }
                    if(mode=="crash" || mode=="release-failure" || mode=="stale")
                    {
                        if(closed && mode!="stale") throw new Exception("Unverified control was released: "+mode);
                        // Fixtures have no external hardware; retain the assertion but abandon the test-only coordinator.
                        coordinator=new SessionCoordinator();
                    }
                    else if(!closed) throw new Exception("Hardware fixture cleanup incomplete: "+mode+" "+current.Feedback);
                    if(mode=="power-stop" && (current.CanMove || current.CanPowerOn)) throw new Exception("Late power completion restored a stopped session.");
                    if(startupFailure && (current.FailureDetail!=failureBeforeCleanup || !current.Feedback.Contains(failureBeforeCleanup) ||
                        lastHardwareFailure!=failureBeforeCleanup || lastHardwareFailureRobot!=robot || coordinator.Active!=null || coordinator.Closing))
                        throw new Exception("Read-only cleanup erased the session/shell startup failure: "+mode);
                    Debug.Log("HUB_HARDWARE_CASE_PASS: "+robot+"/"+mode);
                }
            }
            HardwareSessionChecks.Run();
            Debug.Log("HUB_HARDWARE_PASS: relocated managed transport, startup rejection/progress/failure retention, read-only, Closing, delayed stop, stale data, crash and release refusal; no robots.");
        }
    }
}
