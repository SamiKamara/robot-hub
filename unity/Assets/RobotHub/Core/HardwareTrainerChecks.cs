using System;
using System.Collections.Generic;
using System.Linq;
using RobotHub.Hardware;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class HardwareTrainerChecks
    {
        sealed class Wire : IHardwareTransport
        {
            public readonly Queue<HardwareEvent> Incoming=new Queue<HardwareEvent>();
            public readonly List<HardwareRequest> Sent=new List<HardwareRequest>();
            public bool Exited { get; set; }=true;
            public string Failure { get; set; }
            public bool ThrowSend;
            public void Start(SessionContext c,HardwareConnection p,string u,string s) { Exited=false; }
            public void Send(HardwareRequest r) { Sent.Add(r); if(ThrowSend) throw new Exception(); }
            public bool TryRead(out HardwareEvent r) { r=Incoming.Count>0 ? Incoming.Dequeue():null; return r!=null; }
            public void Dispose() { }
            public HardwareRequest Last(string op) => Sent.LastOrDefault(r=>r.op==op);
            public int Count(string op) => Sent.Count(r=>r.op==op);
        }
        sealed class Trial
        {
            public readonly Wire Wire=new Wire();
            public readonly HardwareConnection Config;
            public readonly HardwareTrainerSession Session;
            public double Time;
            long sequence;
            public Trial(string robot,HardwareNetworkPlan networkPlan=null,bool confirmSpotRestart=false)
            {
                Config=new HardwareConnection { instance="synthetic",profile=new HardwareMotionProfile { expected_version="synthetic-version",freshness=1.5 } };
                Config.networkPlan=networkPlan;
                Config.trainer.configuration_json="{\"schema\":1,\"robot\":\""+robot+"\",\"expected_version\":\"synthetic-version\",\"freshness\":1.5,\"timeout\":10}";
                Config.trainer.Review(Config.profile);
                Session=new HardwareTrainerSession(new SessionContext(robot,robot=="reachy" ? "personal-trainer":"exercise-trainer","synthetic",Backend.Hardware),Config,Wire,()=>Time,confirmSpotRestart:confirmSpotRestart);
            }
            public void State(bool owned=false,bool powered=false,bool ready=false,string generation=null,bool held=false,bool? acquireAllowed=null,bool stationary=false,double age=0)
            {
                Wire.Incoming.Enqueue(new HardwareEvent { protocol=1,kind="state",generation=generation ?? Session.Context.Generation.ToString("N"),
                    instance="synthetic",version="synthetic-version",sequence=++sequence,age_seconds=age,capability=true,
                    acquire_allowed=acquireAllowed ?? !owned,control_owned=owned,motors_on=powered,motors_off=!powered,
                    power_on_allowed=owned && !powered,trainer_ready=ready,trainer_stationary=stationary,held=held });
                Session.Update();
            }
            public void Reply(string op,string result,string kind="result",string generation=null,string code=null,string message=null)
            {
                var request=Wire.Last(op) ?? throw new Exception("No trainer request "+op);
                Wire.Incoming.Enqueue(new HardwareEvent {protocol=1,kind=kind,generation=generation ?? Session.Context.Generation.ToString("N"),request=request.request,result=result,code=code,message=message});
                Session.Update();
            }
            public void Ready()
            {
                Session.Start("",""); State();
                if(Session.Context.RobotId=="spot") { State(true); Reply("power_on","Completed"); Reply("move","Completed"); }
                Reply("trainer_prepare","Prepared"); State(true,true,true);
                Check(Session.Adapter.Accepting && Session.Dialogue!=null,"startup did not reach trainer readiness");
            }
            public void Close()
            {
                Session.CancelPending(); Reply("stop","StopVerified");
                Check(Session.TryStop(),"stop result was not drained while closing");
                Session.TryCleanup();
                Wire.Exited=true; Reply("release","Completed","released");
                Check(Session.TryCleanup(),"verified release/process exit did not complete cleanup");
            }
        }
        static void Check(bool condition,string message) { if(!condition) throw new Exception("P09 trainer: "+message); }
        public static void Run()
        {
            var fixedProfile=new HardwareTrainerProfile { configuration_json="{\"schema\":1,\"robot\":\"spot\",\"stations\":{\"mode\":\"native_fixed_40cm\"}}" };
            var fixedHardware=new HardwareMotionProfile();fixedProfile.Review(fixedHardware);
            Check(fixedProfile.FixedSpotStations && fixedProfile.Matches("spot",fixedHardware,out _),"fixed station profile not identified/reviewed");
            fixedProfile.configuration_json=fixedProfile.configuration_json.Replace("native_fixed_40cm","observed");
            Check(!fixedProfile.FixedSpotStations && !fixedProfile.Matches("spot",fixedHardware,out _),"changing navigation policy retained review");
            var paced=new Trial("spot");
            paced.Session.Start("",""); paced.State(); paced.State(true); paced.Reply("power_on","Completed");
            paced.Time=.4; paced.Reply("move","Completed");
            int beforePrepare= paced.Wire.Count("poll");
            paced.Reply("trainer_prepare","Prepared"); paced.State(true,true,true);
            paced.Time=.65; paced.Session.Update();
            Check(paced.Wire.Count("poll")==beforePrepare,"Spot polled again immediately after the preparation snapshot");
            paced.Time=.81; paced.Session.Update();
            Check(paced.Wire.Count("poll")==beforePrepare+1,"paced Spot state polling did not resume");
            paced.Close();
            var refusal=new Trial("spot");refusal.Ready();
            Check(refusal.Session.Adapter.Execute(refusal.Session.Context,"pushups-1"),"body action was not accepted for preflight");
            refusal.Reply("trainer_action","Unavailable",code:"body_clearance",message:"Body clearance at CENTER failed.");
            Check(refusal.Session.Adapter.Accepting && refusal.Session.Adapter.State==ActivityState.Idle &&
                refusal.Session.Adapter.Phase==ActionPhase.Failed && refusal.Wire.Count("stop")==0 &&
                refusal.Session.Adapter.Feedback.Contains("Body clearance"),"pre-motion body refusal discarded a usable trainer session");
            Check(refusal.Session.Adapter.Execute(refusal.Session.Context,"left"),"body refusal blocked a new action");
            refusal.Close();
            var cancelledReachy=new Trial("reachy",
                new HardwareNetworkPlan { ethernet_first=true,ethernet_host="169.254.42.1:50055" });
            cancelledReachy.Session.Start("","");
            cancelledReachy.Time=31;
            cancelledReachy.Session.Update();
            Check(cancelledReachy.Wire.Count("stop")==0,"pinned Reachy startup timed out before the wired boot window");
            cancelledReachy.Session.CancelPending();
            cancelledReachy.Wire.Incoming.Enqueue(new HardwareEvent {protocol=1,kind="error",result="Failed",
                message="Reachy connection cancelled by STOP.",generation=cancelledReachy.Session.Context.Generation.ToString("N")});
            cancelledReachy.Reply("stop","ReadOnlyClosed");
            Check(cancelledReachy.Session.TryStop() && cancelledReachy.Session.Adapter.Failure==null &&
                cancelledReachy.Wire.Count("poll")==0 && cancelledReachy.Wire.Count("trainer_prepare")==0,
                "cancelled wired startup was treated as a motion fault or polled without a connection");
            cancelledReachy.Session.TryCleanup();
            cancelledReachy.Wire.Exited=true;
            cancelledReachy.Reply("release","Completed","released");
            Check(cancelledReachy.Session.TryCleanup(),"cancelled wired startup did not release");
            foreach(string robot in new[]{"reachy","spot"}) {
                // Priority STOP may consume an in-flight poll without returning
                // its state. Cleanup must keep polling without requiring a UI retry.
                var interrupted=new Trial(robot);interrupted.Ready();
                interrupted.Time=.25;interrupted.Session.Update();
                int polls=interrupted.Wire.Count("poll");
                interrupted.Session.CancelPending();
                interrupted.Time=.5;interrupted.Session.Update();
                Check(interrupted.Wire.Count("poll")>polls,"STOP waited forever for an interrupted poll");
                Check(!interrupted.Session.TryStop() && interrupted.Wire.Count("release")==0,
                    "restarting state polling fabricated verified stop or released ownership");
                polls=interrupted.Wire.Count("poll");
                interrupted.Reply("stop","Accepted"); // The replacement poll can also be preempted before this ACK.
                interrupted.Time=.75;interrupted.Session.Update();
                Check(interrupted.Wire.Count("poll")>polls,"STOP acknowledgement retained a pre-acknowledgement lost poll");
                polls=interrupted.Wire.Count("poll");
                interrupted.Wire.Incoming.Enqueue(new HardwareEvent {protocol=1,kind="error",result="Failed",
                    generation=interrupted.Session.Context.Generation.ToString("N")});
                interrupted.Time=1;interrupted.Session.Update();
                Check(interrupted.Wire.Count("poll")>polls,"cleanup stopped polling after a read error without state");
                Check(!interrupted.Session.TryStop() && interrupted.Wire.Count("release")==0,
                    "stop ACK/error was mistaken for verified safing");
                polls=interrupted.Wire.Count("poll");
                interrupted.Session.Adapter.RetryCleanup();
                interrupted.Time=1.25;interrupted.Session.Update();
                Check(interrupted.Wire.Count("poll")>polls,"explicit cleanup retry retained a lost poll latch");
                Check(interrupted.Wire.Count("trainer_action")==0,"cleanup polling dispatched exercise motion");
                interrupted.Close();
                var t=new Trial(robot);
                Check(t.Wire.Sent.Count==0,"construction/browsing activated transport");
                AutomaticVoiceSessionChecks.CheckHardwareStartup(t.Session,false);
                t.Ready();
                AutomaticVoiceSessionChecks.CheckHardwareStartup(t.Session,true);
                Check(t.Wire.Count("trainer_prepare")==1,"preparation replayed");
                if(robot=="spot") Check(t.Wire.Count("acquire")==1 && t.Wire.Count("power_on")==1 && t.Wire.Last("move").preset=="stand","one-action startup skipped or duplicated lifecycle");
                var gateway=t.Session.Gateway;
                var proposal=gateway.Proposal(robot=="reachy" ? "elbow-preset":"right");
                Check((string)proposal["backend"]=="hardware","hardware proposal tagged simulation");
                var wrong=new Dictionary<string,object>(proposal); wrong["backend"]="simulated";
                Check(gateway.Submit(wrong).Phase==ActionPhase.Rejected,"cross-backend proposal accepted");
                Check(gateway.Submit(proposal).Phase==ActionPhase.Accepted,"shared gateway refused hardware action");
                gateway.Submit(proposal); Check(t.Wire.Count("trainer_action")==1,"duplicate model request replayed motion");
                Check(t.Session.Adapter.Pause() && !t.Session.Adapter.Resume(),"resume preceded verified physical hold");
                t.Reply("trainer_pause","Held");
                Check(t.Session.Adapter.Resume(),"explicit resume after verified hold refused");
                t.Close();
                Check(!t.Session.Adapter.Accepting && !t.Session.Adapter.Execute(t.Session.Context,"right"),"late work restarted ended session");
                t=new Trial(robot);t.Session.Start("","");
                t.State(generation:Guid.NewGuid().ToString("N"));
                Check(t.Wire.Count("trainer_prepare")==0 && t.Wire.Count("acquire")==0,"stale generation advanced startup");
                t.Session.CancelPending();t.State();
                Check(t.Wire.Count("trainer_prepare")==0 && t.Wire.Count("acquire")==0,"STOP allowed later startup stages");
                t.Close();
                t=new Trial(robot);t.Ready();t.Time=2;t.Session.Update();
                Check(!t.Session.Adapter.Accepting && t.Wire.Count("stop")==1,"expired hardware state did not cancel motion");
                t.State(true,true,true);
                Check(!t.Session.Adapter.Accepting,"fresh telemetry silently recovered a fault");t.Close();
                t=new Trial(robot);t.Ready();t.Wire.ThrowSend=true;
                t.Session.Adapter.Execute(t.Session.Context,robot=="reachy" ? "elbow-preset":"right");
                t.Wire.ThrowSend=false;t.State(true,true,true);
                Check(!t.Session.Adapter.Accepting && t.Wire.Count("trainer_action")==1,"ambiguous delivery was replayable");t.Close();
                t=new Trial(robot);
                var p=t.Config.trainer;
                Check(p.Matches(robot,t.Config.profile,out _),"unchanged reviewed profile needs reapproval");
                t.Config.profile.expected_version="changed";
                Check(!p.Matches(robot,t.Config.profile,out _),"identity/stop profile change did not invalidate review");
                t.Session.CancelPending(); // Inert test construction owns no physical control.
                Check(t.Session.TryCleanup(),"inert session cleanup failed");
                int stages=robot=="spot" ? 5:2;
                for(int stage=0;stage<stages;stage++) {
                    t=new Trial(robot);t.Session.Start("","");
                    if(stage>=1) t.State();
                    if(stage>=2) t.State(true);
                    if(stage>=3) t.Reply("power_on","Completed");
                    if(stage>=4) t.Reply("move","Completed");
                    int before=t.Wire.Sent.Count;
                    t.Session.CancelPending();
                    t.State(true,true,true);
                    Check(!t.Session.Adapter.Accepting && t.Wire.Sent.Skip(before).All(r=>r.op=="stop" || r.op=="poll"),"STOP allowed a later startup stage "+stage);
                    t.Close();
                }
                t=new Trial(robot);t.Ready();
                t.Session.Adapter.Execute(t.Session.Context,robot=="reachy" ? "elbow-preset":"right");
                t.Reply("trainer_action","Completed");t.Reply("trainer_action","Running");
                Check(t.Session.Adapter.Phase==ActionPhase.Completed && t.Wire.Count("trainer_action")==1,"late/out-of-order feedback reopened completed action");t.Close();
                t=new Trial(robot);t.Ready();t.Wire.Failure="synthetic service crash";t.Session.Update();
                Check(!t.Session.Adapter.Accepting && t.Wire.Count("stop")==1,"service crash did not retain stop responsibility");
                t.Wire.Failure=null;t.State(true,true,true);
                Check(!t.Session.Adapter.Accepting,"service recovery automatically restarted trainer");t.Close();
                t=new Trial(robot);t.Ready();
                t.Session.Adapter.Execute(t.Session.Context,robot=="reachy" ? "elbow-preset":"right");
                t.Time=56;t.State(true,true,true);
                Check(!t.Session.Adapter.Accepting && t.Session.Adapter.Failure!=null,"silent command with fresh state never timed out");t.Close();
            }
            CheckSpotTelemetryRecovery();
            CheckSpotQueuedTelemetryRecovery();
            CheckSpotInterruptedWalkStand();
            CheckSpotBodyDeadlineReconnect();
            CheckRecoverableSpotTrials();
            Debug.Log("HUB_P09_CONTRACT_PASS: one-start lifecycle, verified pause/resume and cleanup, Spot held telemetry recovery and read-only restart admission; doubles only.");
        }

        static void CheckSpotTelemetryRecovery()
        {
            var t=new Trial("spot"); t.Ready();
            var adapter=t.Session.Adapter;
            var memory=t.Session.Dialogue.Conversation;
            memory.Record("Hello",new TrainerReply(TrainerReplyKind.Talk,"Hello."),ConversationOutcome.Talk);
            Check(adapter.Execute(t.Session.Context,"right") && adapter.Pause(),"failed to arrange a paused Spot action");
            t.Reply("trainer_pause","Held");
            Check(t.Session.Dialogue.Control("skip"),"skip after verified hold refused");
            t.Reply("trainer_skip","Held",message:"Exercise skipped.");
            Check(adapter.State==ActivityState.Idle && adapter.Feedback=="Exercise skipped." && !adapter.Resume(),"skipped work was still resumable");
            t.State(true,true,true,held:true);
            t.Time=2; t.Session.Update();
            Check(adapter.WaitingForSpotTelemetry && !adapter.Accepting && !memory.Closed && memory.Count==1 &&
                t.Wire.Count("stop")==0,"temporary delay ended the held session or cleared its conversation");
            Check(t.Session.Gateway.Submit(t.Session.Gateway.Proposal("left")).Phase==ActionPhase.Rejected &&
                t.Wire.Count("trainer_action")==1 && t.Wire.Count("stop")==0,"waiting allowed movement or treated a refused action as STOP");
            t.State(true,true,true,held:true);
            Check(adapter.Accepting && !adapter.WaitingForSpotTelemetry && !adapter.Resume() && t.Wire.Count("trainer_action")==1 && memory.Count==1,
                "fresh held telemetry replayed work, cleared memory or failed to restore readiness");

            t.Wire.Incoming.Enqueue(new HardwareEvent {protocol=1,kind="telemetry_wait",generation=t.Session.Context.Generation.ToString("N")});
            t.Time=2.5; t.Session.Update();
            Check(adapter.WaitingForSpotTelemetry && !adapter.Accepting,"bridge delay did not pause controls");
            t.Time=11; t.Session.Update();
            Check(adapter.WaitingForSpotTelemetry && !adapter.Accepting && t.Wire.Count("stop")==0 && !memory.Closed,
                "verified stationary hold cut motor power during its readback window");
            t.Time=15.6; t.Session.Update();
            Check(adapter.ReconnectAfterFault && !adapter.VerifiedStopAndRelease && memory.Closed && t.Wire.Count("stop")==1,
                "prolonged delay did not request verified shutdown before reconnect");
            t.Close();
            Check(adapter.VerifiedStopAndRelease,"reconnect remained blocked after verified STOP and release");

            var restart=new Trial("spot",confirmSpotRestart:true);
            restart.Session.Start("",""); restart.State();
            var rearmed=restart.Session.Adapter;
            Check(!restart.Session.Context.Matches(t.Session.Context) && rearmed.CanConfirmRestart && restart.Session.Dialogue==null &&
                restart.Wire.Count("acquire")==0 && restart.Wire.Count("power_on")==0,"automatic reconnect started actuation or reused the old conversation");
            restart.Time=2; restart.Session.Update();
            rearmed.ConfirmRestart();
            Check(!rearmed.CanConfirmRestart && restart.Wire.Count("acquire")==0,"stale read-only state admitted a restart");
            restart.State(acquireAllowed:false);
            Check(!rearmed.CanConfirmRestart,"read-only state refused control but enabled restart");
            restart.Time=2.1; restart.State(age:1.578);
            Check(rearmed.AwaitingRestartConfirmation && !rearmed.CanConfirmRestart && restart.Wire.Count("stop")==0,
                "one stale read-only snapshot closed or armed the reconnect");
            restart.State(); rearmed.ConfirmRestart(); rearmed.ConfirmRestart();
            Check(restart.Wire.Count("acquire")==1 && restart.Wire.Count("power_on")==0,"confirmation duplicated prepare or bypassed lease acquisition");
            restart.State(true); restart.Reply("power_on","Completed"); restart.Reply("move","Completed");
            restart.Reply("trainer_prepare","Prepared"); restart.State(true,true,true);
            Check(rearmed.Accepting && restart.Session.Dialogue.Conversation.Count==0,"confirmed restart failed to reach a fresh trainer session");
            restart.Close();
        }

        static void CheckSpotQueuedTelemetryRecovery()
        {
            var t=new Trial("spot"); t.Ready();
            var adapter=t.Session.Adapter;
            t.State(true,true,true,stationary:true);
            Check(adapter.Execute(t.Session.Context,"left"),"Spot walk did not queue");
            string generation=t.Session.Context.Generation.ToString("N");
            t.Wire.Incoming.Enqueue(new HardwareEvent { protocol=1,kind="segment",generation=generation,
                request=t.Wire.Last("trainer_action").request,preset="1",message="Head left." });
            t.Session.Update();
            var sequence=(ISequencedSimulation)adapter;
            t.Time=1.6; t.Session.Update();
            Check(adapter.WaitingForSpotTelemetry && t.Wire.Count("stop")==0 && !sequence.ReleaseAnnouncedStep(),
                "a late stationary snapshot closed the session or released queued motion");
            t.Time=2;
            t.State(true,true,true,stationary:true);
            Check(adapter.Accepting && sequence.WaitingForAnnouncement && t.Wire.Count("trainer_release_step")==0,
                "fresh stationary data bypassed the segment announcement gate");
            Check(sequence.ReleaseAnnouncedStep(),"fresh segment could not be released explicitly");
            t.Wire.Incoming.Enqueue(new HardwareEvent {protocol=1,kind="telemetry_wait",generation=generation});
            t.Time=2.7; t.Session.Update();
            Check(!adapter.WaitingForSpotTelemetry && t.Wire.Count("stop")==0,"single missed read faulted a still-fresh moving session");
            t.Time=3.6; t.Session.Update();
            Check(t.Wire.Count("stop")==1 && adapter.ReconnectAfterFault && !adapter.WaitingForSpotTelemetry,
                "in-flight walking received an extended telemetry deadline");
            t.Close();
        }

        static void CheckSpotBodyDeadlineReconnect()
        {
            var t=new Trial("spot"); t.Ready();
            var adapter=t.Session.Adapter;
            Check(adapter.Execute(t.Session.Context,"pushups-1"),"body deadline test did not start");
            t.Reply("trainer_action","Failed",kind:"error",code:"body_deadline",message:"Push-up height did not settle.");
            Check(adapter.ReconnectAfterFault && !adapter.VerifiedStopAndRelease && t.Wire.Count("stop")==1 &&
                t.Wire.Count("release")==0 && adapter.Failure=="Push-up height did not settle.","body deadline skipped safing or hid the reason");
            t.Close();
            Check(adapter.VerifiedStopAndRelease && t.Wire.Count("trainer_action")==1,"body timeout replayed an exercise");
        }

        static void CheckSpotInterruptedWalkStand()
        {
            foreach(bool verified in new[]{true,false}) {
                var t=new Trial("spot"); t.Ready();
                var adapter=t.Session.Adapter;
                Check(adapter.Execute(t.Session.Context,"left"),"interrupted walk test did not start");
                t.Time=1.2;
                t.Reply("trainer_action","Running",kind:"telemetry_hold");
                Check(adapter.WaitingForTelemetryStand && !adapter.Accepting && !adapter.Resume() &&
                    adapter.State==ActivityState.Paused,"stand acknowledgment unlocked controls before verification");
                t.Time=2; t.Session.Update();
                Check(t.Wire.Count("stop")==0 && adapter.WaitingForTelemetryStand,"verified command admission did not allow stand verification");
                if(verified) {
                    t.Reply("trainer_action","Standing",kind:"telemetry_hold");
                    t.Time=5.5; t.Session.Update();
                    Check(t.Wire.Count("stop")==0 && !adapter.Accepting && !adapter.Resume(),
                        "SDK-only standing failed to preserve the bounded measured-readback wait");
                    t.State(true,true,true,held:true);
                    t.Reply("trainer_action","Held",kind:"telemetry_hold");
                    Check(!adapter.WaitingForTelemetryStand && adapter.Accepting && adapter.State==ActivityState.Paused &&
                        t.Wire.Count("trainer_resume")==0,"fresh stand feedback replayed motion or did not restore controls");
                    Check(adapter.Resume() && t.Wire.Count("trainer_resume")==1,"explicit resume after walking interruption was refused");
                } else {
                    t.Time=4.3; t.Session.Update();
                    Check(t.Wire.Count("stop")==1 && adapter.ReconnectAfterFault && !adapter.VerifiedStopAndRelease &&
                        t.Wire.Count("trainer_resume")==0,"unverified interrupted-walk stand did not request full STOP");
                }
                t.Close();
            }
        }

        static void CheckRecoverableSpotTrials()
        {
            var startup=new Trial("spot"); startup.Session.Start("",""); startup.State(); startup.State(true);
            startup.Reply("power_on","Completed");
            startup.Time=2;
            startup.Reply("move","",kind:"telemetry_wait");
            Check(startup.Wire.Count("stop")==0 && startup.Wire.Count("move")==1 && startup.Wire.Count("trainer_prepare")==0,
                "late startup read launched another stand or ended the session");
            startup.Reply("move","Completed"); startup.State(true,true,true); startup.Reply("trainer_prepare","Prepared");
            AutomaticVoiceSessionChecks.CheckSpotAudioFailure(startup.Session);

            var codes=new[]{"walk_center","action_unqualified","action_layout","action_readback","body_clearance"};
            for(int i=0;i<40;i++) {
                var code=codes[i%codes.Length];
                Check(startup.Session.Adapter.Execute(startup.Session.Context,"walk-1"),"previous refusal locked the next request");
                startup.Reply("trainer_action","Unavailable",code:code,message:"Synthetic recoverable refusal.");
                Check(startup.Session.Adapter.Accepting && startup.Session.Adapter.ActionUnavailableCode==code &&
                    startup.Wire.Count("stop")==0,"recoverable refusal caused shutdown");
            }
            Check(startup.Session.Adapter.Execute(startup.Session.Context,"center"),"return to fixed CENTER was blocked after refusal");
            startup.Reply("trainer_action","Completed");
            startup.Session.CancelPending(); startup.Reply("stop","StopVerified"); startup.Session.TryCleanup();
            var release=startup.Wire.Last("release");
            for(int attempt=0;attempt<4;attempt++) {
                startup.Reply("release","Rejected",code:"release_deferred",message:"Fresh safing evidence needed.");
                startup.Session.TryCleanup();
                Check(!startup.Session.Adapter.VerifiedStopAndRelease && startup.Wire.Count("release")==attempt+1,
                    "lease retry used old safeguarding evidence or no backoff");
                startup.Time+=2.5; startup.Session.TryCleanup();
                Check(startup.Wire.Count("release")==attempt+1,"lease retry did not wait for a new verified stop");
                startup.Reply("stop","StopVerified"); startup.Session.TryCleanup();
                Check(startup.Wire.Count("release")==Math.Min(attempt+2,4) && startup.Wire.Last("release").request==release.request,
                    "release retry exceeded its limit or changed the request ID");
            }
            Check(startup.Wire.Count("stop")==1,"recoverable lease errors replayed motor-off");
            startup.Session.Adapter.RetryCleanup(); startup.Session.TryCleanup();
            startup.Wire.Exited=true; startup.Reply("release","Completed","released");
            Check(startup.Session.TryCleanup(),"explicit cleanup retry failed after the automatic budget");
        }
    }
}
