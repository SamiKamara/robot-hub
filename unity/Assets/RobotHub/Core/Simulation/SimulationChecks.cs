using System;
using RobotHub.Robots.Reachy;
using RobotHub.Robots.Spot;
using UnityEngine;

namespace RobotHub.Simulation
{
    public static class SimulationChecks
    {
        public static void Require(bool condition,string message)
        { if(!condition) throw new InvalidOperationException("Simulation check: " + message); }
        public static string ApplicationFor(string robot) => robot == "reachy" ? "personal-trainer" : robot == "spot" ? "exercise-trainer" : throw new ArgumentException("Unknown robot.");
        static SimulatedAdapter Create(string robot) => robot == "reachy"
            ? (SimulatedAdapter)new ReachySimulation(new SessionContext(robot,ApplicationFor(robot),"fixture",Backend.Simulated))
            : new SpotSimulation(new SessionContext(robot,ApplicationFor(robot),"fixture",Backend.Simulated));
        public static string MotionCommand(string robot) => robot == "reachy" ? "elbow-preset" : "right";
        static void Advance(SimulatedAdapter adapter,int steps) { for(int i=0;i<steps;i++) adapter.Tick(.02); }
        public static void Run(string robot)
        {
            string command = MotionCommand(robot);
            using(var model=Create(robot))
            {
                Require(!model.Execute(model.Context,"arbitrary-joint-command"),"unknown command must reject");
                Require(model.Phase==ActionPhase.Rejected && model.MotionValue==0,"rejection cannot move");
                Require(!model.Execute(new SessionContext(robot,ApplicationFor(robot),"fixture",Backend.Simulated),command),"fresh generation must reject");
                Require(model.Execute(model.Context,command),"motion accepted");
                Require(model.Phase==ActionPhase.Accepted && model.MotionValue==0,"acceptance is not completion");
                Require(!model.Execute(model.Context,command),"busy must reject without replacing motion");
                Advance(model,60); Require(Math.Abs(model.MotionValue)>.01,"motion advances");
                Require(model.Pause(),"pause accepted"); float frozen=model.MotionValue;
                Advance(model,100); Require(model.MotionValue==frozen,"pause holds pose");
                Require(model.Resume(),"explicit resume accepted");
                Advance(model,600); Require(model.Phase==ActionPhase.Completed && model.State==ActivityState.Idle,"observed simulated completion");
                Require(robot=="reachy" ? model.MotionValue==0 : ((SpotSimulation)model).Station=="RIGHT","expected end state");
            }
            using(var model=Create(robot))
            {
                model.Execute(model.Context,command); Advance(model,70); model.Stop(); float frozen=model.MotionValue;
                model.Stop(); Advance(model,500);
                Require(model.MotionValue==frozen && model.State==ActivityState.Stopped,"idempotent stop holds pose");
                Require(!model.Execute(model.Context,command) && !model.Resume(),"stop invalidates session");
                Require(!model.ReceiveStaleReply(model.Context.Generation),"late completion after stop rejected");
            }
            foreach(var fault in new[]{FaultMode.Reject,FaultMode.Timeout,FaultMode.Disconnect,FaultMode.Latency,FaultMode.StaleReply})
            using(var model=Create(robot))
            {
                model.NextFault=fault; bool accepted=model.Execute(model.Context,command);
                if(fault==FaultMode.Reject) { Require(!accepted && model.MotionValue==0,"injected rejection"); continue; }
                Require(accepted,"fault command accepted for delayed execution");
                if(fault==FaultMode.Latency) { Advance(model,80); Require(model.Phase==ActionPhase.Accepted && model.MotionValue==0,"latency must not move early"); }
                Advance(model,700);
                if(fault==FaultMode.Timeout || fault==FaultMode.Disconnect)
                {
                    Require(model.Phase==ActionPhase.Failed && !model.Accepting,"fault must fail closed");
                    float frozen=model.MotionValue; Advance(model,100); Require(model.MotionValue==frozen,"failure holds pose");
                    Require(!model.Execute(model.Context,command),"failure cannot replay");
                }
                else Require(model.Phase==ActionPhase.Completed,"latency/stale injection still allows current command completion");
                if(fault==FaultMode.StaleReply) Require(model.IgnoredStaleReplies==1,"stale generation ignored");
            }
            using(var model=Create(robot))
            {
                model.NextFault=FaultMode.Latency; model.Execute(model.Context,command); model.Stop(); Advance(model,200);
                Require(model.MotionValue==0,"stop while accepted cannot start later");
                bool rejected=false;
                try { model.Tick(double.NaN); } catch(ArgumentOutOfRangeException) { rejected=true; }
                Require(rejected,"invalid clock rejected");
            }
            using(var first=Create(robot)) using(var second=Create(robot))
            {
                first.Execute(first.Context,command); second.Execute(second.Context,command);
                Advance(first,75); Advance(second,75);
                Require(first.MotionValue==second.MotionValue && first.Phase==second.Phase,"deterministic replay");
            }
            if(robot=="spot")
            using(var model=(SpotSimulation)Create(robot))
            {
                Require(!model.SetPace("unbounded") && model.SetPace("slow"),"pace whitelist");
                Require(model.Execute(model.Context,"body-demo"),"body demo at CENTER");
                float lowest = 0;
                for (int i=0; i<270; i++)
                {
                    model.Tick(.02);
                    lowest = Math.Min(lowest,model.BodyOffset);
                }
                Require(Math.Abs(lowest+.05)<.001,"five-centimetre body motion");
                Require(model.BodyOffset==0 && model.Phase==ActionPhase.Completed,"body preview completes");
                model.Execute(model.Context,"left"); Advance(model,700);
                Require(!model.Execute(model.Context,"body-demo"),"body demo outside CENTER rejected");
                model.Execute(model.Context,"center"); Advance(model,700);
                Require(model.Station=="CENTER","returns to CENTER within configured tolerance");
            }
            Debug.Log("HUB_SIMULATION_MODEL_PASS: " + robot + " success, stop, pause, fault injection, stale context and deterministic replay");
        }
    }
}
