using System;
using System.Collections.Generic;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class CommandGatewayChecks
    {
        static void Check(bool value,string message) { if(!value) throw new Exception("Gateway: "+message); }
        public static void Run()
        {
            foreach(string robot in new[]{"reachy","spot"})
            {
                var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"local",Backend.Simulated);
                SimulatedAdapter adapter=robot=="reachy" ? (SimulatedAdapter)new Robots.Reachy.ReachySimulation(context) : new Robots.Spot.SpotSimulation(context);
                var gate=new CommandGateway(adapter);
                string motion=SimulationChecks.MotionCommand(robot);
                foreach(string field in new[]{"robot","application","generation","instance","backend","version"})
                {
                    var bad=gate.Proposal(motion); bad[field]="wrong";
                    Check(gate.Submit(bad).Phase==ActionPhase.Rejected,"bad context "+field);
                }
                var extra=gate.Proposal(motion); extra["extra"]=1;
                Check(gate.Submit(extra).Phase==ActionPhase.Rejected,"extra field");
                foreach(object invalid in new object[]{double.NaN,double.PositiveInfinity,1,"arbitrary"})
                {
                    var bad=gate.Proposal(motion); bad["parameters"]=new Dictionary<string,object>{{"target",invalid}};
                    Check(gate.Submit(bad).Phase==ActionPhase.Rejected,"free numeric parameter");
                }
                Check(gate.Submit(gate.Proposal(robot=="reachy"?"right":"elbow-preset")).Phase==ActionPhase.Rejected,"cross robot action");
                Check(adapter.State==ActivityState.Idle,"invalid proposal moved robot");
                var request=gate.Proposal(motion);
                Check(gate.Submit(request).Phase==ActionPhase.Accepted,"acceptance");
                adapter.Tick(.7); gate.Poll(); float position=adapter.MotionValue;
                Check(gate.Submit(request).Phase==ActionPhase.Running && adapter.MotionValue==position,"duplicate dispatch");
                var conflict=new Dictionary<string,object>(request); conflict["action"]="pause";
                Check(gate.Submit(conflict).Code=="request-id-conflict" && adapter.State==ActivityState.Executing,"request ID reused with changed action");
                bool callback=false;
                gate.Token.Register(()=>{ callback=true; throw new Exception("cancel fixture"); });
                gate.Stop();
                Check(callback && gate.Token.IsCancellationRequested && !adapter.Accepting,"priority stop despite callback exception");
                adapter.Tick(4);
                Check(adapter.MotionValue==position && gate.Submit(gate.Proposal(motion)).Phase==ActionPhase.Rejected,"late provider result restarted motion");
                Check(gate.Submit(request).Phase==ActionPhase.Interrupted,"duplicate returned false completion");
                Check(gate.Submit(gate.Proposal("stop")).Phase==ActionPhase.Interrupted,"idempotent stop");
                Check(gate.Events.Length<=128,"bounded event log");

                adapter=robot=="reachy" ? (SimulatedAdapter)new Robots.Reachy.ReachySimulation(context) : new Robots.Spot.SpotSimulation(context);
                gate=new CommandGateway(adapter); request=gate.Proposal(motion); gate.Submit(request);
                for(int i=0;i<600;i++) adapter.Tick(.02);
                Check(gate.Submit(request).Phase==ActionPhase.Completed && adapter.State==ActivityState.Idle,"completion replay");
                adapter.Disconnect(); gate.Poll();
                Check(gate.Token.IsCancellationRequested && gate.Submit(gate.Proposal(motion)).Phase==ActionPhase.Rejected,"disconnect invalidation");
            }
            Debug.Log("HUB_GATEWAY_PASS: scoped validation, idempotency, completion, priority cancellation and disconnect.");
        }
    }
}
