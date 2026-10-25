using System;
using System.Collections;
using System.IO;
using RobotHub.Hardware;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        IEnumerator TrainerSmoke()
        {
            var args=Environment.GetCommandLineArgs();
            int python=Array.IndexOf(args,"--bridge-python"),capture=Array.IndexOf(args,"--capture-dir");
            if(python<0 || python+1>=args.Length) throw new Exception("An explicit isolated SDK-double runtime is required.");
            string root=Path.GetDirectoryName(Application.dataPath);
            foreach(string robot in new[]{"reachy","spot"}) {
                navigation.ChangeRobot();navigation.SelectRobot(robot);navigation.SelectApplication(robot=="reachy" ? "personal-trainer":"exercise-trainer");navigation.SelectBackend(Backend.Hardware);
                var config=new HardwareConnection { instance="synthetic",host="synthetic-only",python=args[python+1],profile=new HardwareMotionProfile {
                    expected_version=robot=="spot" ? "5.2.0":"reachy1-generation-2023",freshness=.5,timeout=6,
                    expected_serial="SYNTHETIC-SERIAL",sdk_version="5.2.0",joint="body_pitch",units="rad",preset="stand",stand_preset="stand",
                    stand_only=true,power_on_reviewed=true,reviewed=true,identity_reviewed=true,stop_reviewed=true,estop_verified=true,
                    stop_mode="safe_power_off",stop_velocity_tolerance=.001,stop_samples=2,
                    estop_config_id="synthetic-config",estop_endpoint_id="synthetic-independent-estop" } };
                config.trainer.configuration_json=File.ReadAllText(Path.Combine(root,"HardwareBridges","trainer-fixture-"+robot+".json"));
                config.trainer.Review(config.profile);
                hardwareConnection=config;hardwareRobot=robot;liveProvider=false;
                var context=new SessionContext(robot,navigation.Application.Id,config.instance,Backend.Hardware);
                coordinator.Start(()=>new HardwareTrainerSession(context,config,new HardwareProcessTransport(Path.Combine(root,"TestServices/trainer_fixture.py")),()=>Time.realtimeSinceStartupAsDouble));
                hardwareTrainer.Start("synthetic","synthetic");
                double deadline=Time.realtimeSinceStartupAsDouble+20;
                while(hardwareTrainer?.Dialogue==null && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                if(hardwareTrainer?.Adapter.Accepting!=true) throw new Exception("Packaged "+robot+" startup failed: "+hardwareTrainer?.Adapter.Failure+" "+sessionError);
                var trainer=hardwareTrainer;
                if(capture>=0) { yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(args[capture+1],"p09-"+robot+"-ready.png"));yield return null; }
                string[] requests=robot=="reachy" ? new[]{"micro-break","repeat","show side_reach","show front_reach","celebrate"} :
                    new[]{"walk one round","pushups 3","celebrate"};
                foreach(string text in requests) {
                    if(!trainer.Dialogue.Submit(text)) throw new Exception("Packaged trainer refused "+robot+"/"+text);
                    deadline=Time.realtimeSinceStartupAsDouble+100;
                    while(trainer.Dialogue.Busy && Time.realtimeSinceStartupAsDouble<deadline && trainer.Adapter.Failure==null) yield return null;
                    if(trainer.Dialogue.Stage!=FixtureStage.Completed || trainer.Adapter.Failure!=null)
                        throw new Exception("Packaged trainer action did not complete: "+robot+"/"+text+" "+trainer.Dialogue.Message+" "+trainer.Adapter.Failure);
                    Debug.Log("HUB_P09_CASE_PASS: "+robot+"/"+text);
                }
                // A new in-flight request is interrupted before cleanup. Both the
                // transport and the real bridge's stop/release path run while Closing.
                trainer.Dialogue.Submit(robot=="reachy" ? "show front_reach":"go right");
                yield return new WaitForSecondsRealtime(1);
                bool ended=EndSimulation();deadline=Time.realtimeSinceStartupAsDouble+20;
                while(!ended && Time.realtimeSinceStartupAsDouble<deadline) { yield return null; ended=EndSimulation(); }
                if(!ended || coordinator.Active!=null) throw new Exception("Packaged trainer Closing cleanup failed: "+robot+" "+trainer.Adapter.Failure+" "+sessionError);
                Debug.Log("HUB_P09_CASE_PASS: "+robot+"/Closing stop and release");
            }
            Debug.Log("HUB_P09_PACKAGED_PASS: both real trainer bridges/neutral Unity runtime; SDK doubles with sockets disabled; no physical robots or cloud/audio.");
        }
    }
}
