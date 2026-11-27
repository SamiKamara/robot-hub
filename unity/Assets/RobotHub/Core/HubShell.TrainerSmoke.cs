using System;
using System.Collections;
using System.IO;
using System.Linq;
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
                if(robot=="reachy") {
                    config.host=""; config.python="";
                    Robots.Reachy.ReachyProvider.PrepareTrainerConnection(config,root);
                    if(config.host!=Robots.Reachy.ReachyProvider.DefaultEndpoint || !config.trainer.UsesReachyReference ||
                        !config.trainer.AllowsSpeechGestures || config.python!=Path.Combine(root,"HardwareBridges","ReachyPython","python.exe"))
                        throw new Exception("Packaged Reachy defaults require an existing profile or Python installation.");
                    config.python=args[python+1]; // This fixture also imports the isolated Spot SDK.
                } else {
                    config.trainer.configuration_json=File.ReadAllText(Path.Combine(root,"HardwareBridges","trainer-fixture-spot.json"));
                    config.trainer.Review(config.profile);
                }
                hardwareConnection=config;hardwareRobot=robot;liveProvider=false;
                var context=new SessionContext(robot,navigation.Application.Id,config.instance,Backend.Hardware);
                coordinator.Start(()=>new HardwareTrainerSession(context,config,new HardwareProcessTransport(Path.Combine(root,"TestServices/trainer_fixture.py")),()=>Time.realtimeSinceStartupAsDouble));
                hardwareTrainer.Start("synthetic","synthetic");
                double deadline=Time.realtimeSinceStartupAsDouble+20;
                while(hardwareTrainer?.Dialogue==null && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                if(hardwareTrainer?.Adapter.Accepting!=true) throw new Exception("Packaged "+robot+" startup failed: "+hardwareTrainer?.Adapter.Failure+" "+sessionError);
                var trainer=hardwareTrainer;
                if(capture>=0) { yield return new WaitForEndOfFrame();ScreenCapture.CaptureScreenshot(Path.Combine(args[capture+1],"p09-"+robot+"-ready.png"));yield return null; }
                if(robot=="reachy") {
                    var output=new RoutineVoiceChecks.Output();
                    trainer.EnableVoice(new RoutineVoiceChecks.Audio { Immediate=true,PcmBytes=SpeechPcm.Rate*6 },outputDevice:output);
                    if(!trainer.Dialogue.Submit("just talk")) throw new Exception("Packaged Reachy speech gesture could not start a turn.");
                    var gesture=(ISpeechGestureMotion)trainer.Adapter;
                    deadline=Time.realtimeSinceStartupAsDouble+5;
                    while(!gesture.SpeechGestureBusy && trainer.Adapter.Failure==null && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                    if(!gesture.SpeechGestureBusy || !output.Playing) throw new Exception("Packaged Reachy gesture did not follow audio start.");
                    double audioEnds=Time.realtimeSinceStartupAsDouble+3.1;
                    deadline=Time.realtimeSinceStartupAsDouble+1.5;
                    while(!trainer.Adapter.Summary.Contains("l_elbow_pitch=-0.54000") && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                    if(!trainer.Adapter.Summary.Contains("l_elbow_pitch=-0.54000") || !trainer.Adapter.Summary.Contains("r_elbow_pitch=-0.30000"))
                        throw new Exception("Packaged Reachy bridge did not produce a measured gesture pose: "+trainer.Adapter.Summary+" "+trainer.Adapter.Failure);
                    while(!trainer.Adapter.Summary.Contains("r_elbow_pitch=-0.54000") && Time.realtimeSinceStartupAsDouble<audioEnds) yield return null;
                    if(!trainer.Adapter.Summary.Contains("r_elbow_pitch=-0.54000") || !output.Playing)
                        throw new Exception("Packaged Reachy gesture did not alternate during playback.");
                    while(Time.realtimeSinceStartupAsDouble<audioEnds) yield return null;
                    output.Playback[0].SetResult(true);
                    deadline=Time.realtimeSinceStartupAsDouble+12;
                    while((gesture.SpeechGestureBusy || trainer.Dialogue.Busy) && trainer.Adapter.Failure==null && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                    if(gesture.SpeechGestureBusy || trainer.Dialogue.Busy || trainer.Adapter.Failure!=null || !trainer.Adapter.Summary.Contains("l_elbow_pitch=0.00000"))
                        throw new Exception("Packaged Reachy gesture did not settle: "+trainer.Adapter.Failure);
                    trainer.DisableVoice();
                    Debug.Log("HUB_P09_CASE_PASS: reachy/speech gesture and return");
                }
                string[] requests=robot=="reachy" ? new[]{"micro-break","repeat","show side_reach","show front_reach","celebrate"} :
                    new[]{"walk one round","you lead","pushups 3","celebrate"};
                foreach(string text in requests) {
                    if(!trainer.Dialogue.Submit(text)) throw new Exception("Packaged trainer refused "+robot+"/"+text);
                    deadline=Time.realtimeSinceStartupAsDouble+100;
                    while(trainer.Dialogue.Busy && Time.realtimeSinceStartupAsDouble<deadline && trainer.Adapter.Failure==null) yield return null;
                    if(trainer.Dialogue.Stage!=FixtureStage.Completed || trainer.Adapter.Failure!=null)
                        throw new Exception("Packaged trainer action did not complete: "+robot+"/"+text+" "+trainer.Dialogue.Message+" "+trainer.Adapter.Failure);
                    if(text=="you lead")
                    {
                        var steps=trainer.Dialogue.Conversation.Snapshot().Turns.Reverse().Take(2).ToArray();
                        if(steps.Length!=2 || steps.Any(turn=>turn.Outcome!=ConversationOutcome.Completed) ||
                            steps[1].User!=text || steps[1].Action!="walk-1" || steps[0].User!=null ||
                            steps[0].Action!="demonstrate_pushups" || steps[0].Count!=1)
                            throw new Exception("Packaged Spot warm-up did not complete a lap then the trainer-led demonstration.");
                    }
                    Debug.Log("HUB_P09_CASE_PASS: "+robot+"/"+text);
                }
                // A new in-flight request is interrupted before cleanup. Both the
                // transport and the real bridge's stop/release path run while Closing.
                trainer.Dialogue.Submit(robot=="reachy" ? "show front_reach":"go right");
                yield return new WaitForSecondsRealtime(1);
                if(robot=="reachy") trainer.Gateway.Stop(); // Same path as an internally received spoken STOP.
                else EndSimulation();
                deadline=Time.realtimeSinceStartupAsDouble+20;
                while(coordinator.Active!=null && Time.realtimeSinceStartupAsDouble<deadline) yield return null;
                if(coordinator.Active!=null) throw new Exception("Packaged trainer Closing cleanup failed: "+robot+" "+trainer.Adapter.Failure+" "+sessionError);
                Debug.Log("HUB_P09_CASE_PASS: "+robot+"/Closing stop and release");
            }
            Debug.Log("HUB_P09_PACKAGED_PASS: both real trainer bridges, SDK and audio doubles with sockets disabled.");
        }
    }
}
