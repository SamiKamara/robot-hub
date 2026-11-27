using System;
using System.Collections;
using System.IO;
using RobotHub.Hardware;
using RobotHub.Robots.Spot;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        IEnumerator ManualSmoke() {
            scriptedSmoke=true;ManualControlChecks.Run();
            navigation.SelectRobot("spot");navigation.SelectApplication("manual-control");StartSimulation();
            if(manualSession==null || session!=null || hardwareTrainer!=null)throw new Exception("Utility started trainer services.");
            var preview=manualSession;preview.Armed=true;
            for(int i=0;i<10;i++)preview.Update(.1f,i,DriveVector.From(1,0,.5f));
            if(preview.X<=0 || preview.Heading>=0)throw new Exception("Manual preview did not move/turn.");
            preview.Sit();
            HandleManualXboxButtons(true,XboxInput.Y,true);
            if(preview.Standing)throw new Exception("Held controller button acted on initial connection.");
            HandleManualXboxButtons(true,0,true);HandleManualXboxButtons(true,XboxInput.Y,true);
            if(!preview.Standing)throw new Exception("Y did not replace the stand binding.");
            preview.Sit();HandleManualXboxButtons(true,0,false);HandleManualXboxButtons(true,XboxInput.Y,false);
            HandleManualXboxButtons(true,XboxInput.Y,true);
            if(preview.Standing)throw new Exception("Unfocused or held controller button changed posture.");
            HandleManualXboxButtons(false,0,true);HandleManualXboxButtons(true,XboxInput.Y,true);
            if(preview.Standing)throw new Exception("Held controller button acted on reconnection.");
            HandleManualXboxButtons(true,0,true);HandleManualXboxButtons(true,XboxInput.Y,true);
            var args=Environment.GetCommandLineArgs();int capture=Array.IndexOf(args,"--capture-dir"),python=Array.IndexOf(args,"--bridge-python");
            touchPinned=true;
            yield return new WaitForEndOfFrame();
            if(capture>=0) ScreenCapture.CaptureScreenshot(Path.Combine(args[capture+1],"manual-touch.png"));
            yield return null;
            touchPinned=false;
            yield return new WaitForEndOfFrame();
            if(capture>=0)ScreenCapture.CaptureScreenshot(Path.Combine(args[capture+1],"manual-keyboard.png"));
            yield return null;
            if(!EndSimulation() || !preview.TryStop())throw new Exception("Manual preview cleanup failed.");
            preview.Armed=true;float x=preview.X;preview.Update(.1f,20,DriveVector.From(1,0,0));if(preview.X!=x)throw new Exception("Late preview input moved after STOP.");
            Debug.Log("HUB_MANUAL_CASE_PASS: catalog, direct drive, input arbitration, preview, touch overlay and STOP");
            if(python<0)throw new Exception("Explicit SDK-double Python required.");
            var profile=new HardwareMotionProfile { expected_version="5.2.0",expected_serial="SYNTHETIC-SERIAL",sdk_version="5.2.0",
                joint="body_pitch",units="rad",preset="stand",stand_preset="stand",stand_only=true,power_on_reviewed=true,
                reviewed=true,identity_reviewed=true,stop_reviewed=true,estop_verified=true,timeout=6,freshness=.5,
                stop_mode="safe_power_off",stop_velocity_tolerance=.001,stop_samples=2,estop_config_id="synthetic-config",estop_endpoint_id="synthetic-independent-estop" };
            var config=new HardwareConnection { instance="SYNTHETIC-SERIAL",host="synthetic",python=args[python+1],profile=profile,
                manual=new ManualControlProfile { reviewed=true,identity="SYNTHETIC-SERIAL/5.2.0" } };
            var context=new SessionContext("spot","manual-control",config.instance,Backend.Hardware);
            string script=Path.Combine(Path.GetDirectoryName(Application.dataPath),"TestServices/manual_fixture.py");
            coordinator.Start(()=>new ManualSession(context,new HardwareSession(context,config,new HardwareProcessTransport(script),()=>Time.realtimeSinceStartupAsDouble,
                capture>=0 ? Path.Combine(args[capture+1],"manual-fixture-trace.jsonl") : null),config.manual));
            var physical=manualSession;physical.Hardware.Start("synthetic","synthetic");
            double deadline=Time.realtimeSinceStartupAsDouble+15;
            while(!physical.Hardware.CanAcquire && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(!physical.Hardware.CanAcquire || physical.Hardware.CanManualDrive)throw new Exception("Manual connect not read-only: "+physical.Feedback);
            HandleManualXboxButtons(true,0,true);HandleManualXboxButtons(true,XboxInput.A,true);
            if(physical.Hardware.DanceActive || physical.Preparing || !physical.Hardware.CanAcquire)
                throw new Exception("A started a dance or preparation from read-only connection.");
            physical.Preparing=true;
            while(!physical.Ready && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(!physical.Ready)throw new Exception("Manual preparation failed: "+physical.Feedback+" / "+physical.Hardware.Gate?.State+" / "+physical.Hardware.Summary);
            long before=physical.Hardware.ManualAccepted;
            if(!physical.Hardware.ManualDrive(.1f,0,0))throw new Exception("Manual command refused.");
            while(physical.Hardware.ManualAccepted==before && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(physical.Hardware.ManualAccepted==before)throw new Exception("Manual command was not acknowledged.");
            Debug.Log("HUB_MANUAL_CASE_PASS: relocated real bridge, read-only connect, lease, stand and bounded drive");
            yield return new WaitForEndOfFrame();
            if(capture>=0) ScreenCapture.CaptureScreenshot(Path.Combine(args[capture+1],"manual-dance.png"));
            yield return null;
            while(physical.Ready && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(physical.Ready || !physical.Feedback.Contains("paused",StringComparison.OrdinalIgnoreCase))
                throw new Exception("Missing transient input pause: "+physical.Feedback);
            while(!physical.Ready && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(!physical.Ready || coordinator.Closing || !string.IsNullOrEmpty(physical.Hardware.FailureDetail))
                throw new Exception("Manual motion did not recover after a transient timeout: "+physical.Feedback);
            Debug.Log("HUB_MANUAL_CASE_PASS: expired input and transient telemetry pause recover with motors on");
            physical.Armed=true;
            HandleManualXboxButtons(true,0,true);HandleManualXboxButtons(true,XboxInput.B,true);
            if(!physical.Hardware.DanceActive || !physical.Armed || physical.Hardware.ManualDrive(.1f,0,0))
                throw new Exception("Dance failed to start or did not block competing velocity.");
            while(physical.Hardware.DanceActive && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            while(!physical.CanPlayDance && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(physical.Hardware.DanceFeedback!="Dance completed. Spot is standing." || !physical.Ready || !physical.Armed)
                throw new Exception("Dance did not return to ready and retain unlocked controls: "+physical.Hardware.DanceFeedback);
            HandleManualXboxButtons(true,XboxInput.B,true);
            if(physical.Hardware.DanceActive)throw new Exception("Holding B restarted the completed dance.");
            Debug.Log("HUB_MANUAL_CASE_PASS: Xbox B dance upload, execute, completion, held-button refusal and motion arbitration");
            deadline=Time.realtimeSinceStartupAsDouble+40;
            HandleManualXboxButtons(true,0,true);HandleManualXboxButtons(true,XboxInput.B,true);
            if(!physical.Hardware.DanceActive)throw new Exception("Fallback dance did not start from B.");
            while(physical.Hardware.DanceActive && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            while(!physical.Ready && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(physical.Hardware.DanceFeedback!="Dance completed. Spot is standing." || !physical.Ready || !physical.Armed)
                throw new Exception("Fallback dance did not verify its final stand: "+physical.Hardware.DanceFeedback);
            Debug.Log("HUB_MANUAL_CASE_PASS: packaged built-in dance runs without the Choreography license");
            deadline=Time.realtimeSinceStartupAsDouble+5;
            HandleManualXboxButtons(true,0,true);HandleManualXboxButtons(true,XboxInput.A,false);
            HandleManualXboxButtons(true,XboxInput.A,true);
            if(physical.Hardware.DanceActive)throw new Exception("Unfocused or held A started a dance.");
            HandleManualXboxButtons(true,0,true);HandleManualXboxButtons(true,XboxInput.A,true);
            if(!physical.Hardware.DanceActive || physical.Hardware.ManualDrive(.1f,0,0))
                throw new Exception("Fun Dance V3 did not start exclusively.");
            while(physical.Hardware.DanceFeedback!="Playing Spot Fun Dance V3." && Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(!physical.Hardware.DanceActive || physical.Hardware.DanceFeedback!="Playing Spot Fun Dance V3.")
                throw new Exception("The packaged bridge did not select Fun Dance V3.");
            HandleManualXboxButtons(true,XboxInput.B,true);
            if(physical.Hardware.DanceFeedback!="Playing Spot Fun Dance V3.")throw new Exception("B replaced an active V3 dance.");
            Debug.Log("HUB_MANUAL_CASE_PASS: Xbox A selects Fun Dance V3 exclusively with focus and prepared-session admission");
            if(!HandleManualXboxButtons(true,(ushort)(XboxInput.Back|XboxInput.A|XboxInput.B),true))
                throw new Exception("Back did not take priority over dance buttons.");
            bool ended=coordinator.Active==null;deadline=Time.realtimeSinceStartupAsDouble+12;
            while(!ended && Time.realtimeSinceStartupAsDouble<deadline) { yield return null;ended=EndSimulation(); }
            if(!ended || coordinator.Active!=null || physical.Hardware.CanManualDrive)throw new Exception("Manual verified cleanup failed: "+physical.Feedback);
            navigation.Back();navigation.SelectApplication("exercise-trainer");StartSimulation();
            if(session==null || !EndSimulation() || OpenAiTrainerProvider.RequestsStarted!=0)throw new Exception("Trainer switch or cloud isolation failed.");
            Debug.Log("HUB_MANUAL_CASE_PASS: verified stop/release, no late input, trainer switch and no cloud");
            Debug.Log("HUB_MANUAL_PASS: utility software only; no physical controller, touchscreen or robot acceptance.");
        }
    }
}
