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
            public Trial(string robot,HardwareNetworkPlan networkPlan=null)
            {
                Config=new HardwareConnection { instance="synthetic",profile=new HardwareMotionProfile { expected_version="synthetic-version",freshness=1.5 } };
                Config.networkPlan=networkPlan;
                Config.trainer.configuration_json="{\"schema\":1,\"robot\":\""+robot+"\",\"expected_version\":\"synthetic-version\",\"freshness\":1.5,\"timeout\":10}";
                Config.trainer.Review(Config.profile);
                Session=new HardwareTrainerSession(new SessionContext(robot,robot=="reachy" ? "personal-trainer":"exercise-trainer","synthetic",Backend.Hardware),Config,Wire,()=>Time);
            }
            public void State(bool owned=false,bool powered=false,bool ready=false,string generation=null)
            {
                Wire.Incoming.Enqueue(new HardwareEvent { protocol=1,kind="state",generation=generation ?? Session.Context.Generation.ToString("N"),
                    instance="synthetic",version="synthetic-version",sequence=++sequence,age_seconds=0,capability=true,
                    acquire_allowed=!owned,control_owned=owned,motors_on=powered,motors_off=!powered,
                    power_on_allowed=owned && !powered,trainer_ready=ready });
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
            Debug.Log("HUB_P09_CONTRACT_PASS: neutral gateway, one-start lifecycle, review reuse/invalidation, duplicate/context isolation, verified pause/resume, Closing cleanup and no fault restart; doubles only.");
        }
    }
}
