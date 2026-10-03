using System;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class FixtureDialogueChecks
    {
        static void Check(bool value,string message) { if(!value) throw new Exception("Dialogue fixture: "+message); }
        public static void Run()
        {
            foreach(string robot in new[]{"reachy","spot"})
                foreach(var fault in new[]{FaultMode.Reject,FaultMode.Timeout,FaultMode.Disconnect})
                {
                    var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"case-e",Backend.Simulated);
                    SimulatedAdapter adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context);
                    var gate=new CommandGateway(adapter); var inbox=new ProposalInbox(gate); var dialogue=new FixtureDialogue(adapter,gate,inbox);
                    adapter.NextFault=fault;
                    Check(dialogue.Submit("demo"),"case E submit");
                    for(int step=0;step<1000 && dialogue.Busy;step++) { adapter.Tick(.02); gate.Poll(); dialogue.Tick(.02); inbox.DrainOne(); }
                    Check(dialogue.Stage==FixtureStage.Refused || dialogue.Stage==FixtureStage.Cancelled,"case E false completion "+fault);
                    Check(adapter.Phase!=ActionPhase.Completed && !dialogue.Message.Contains("preview completed"),"case E false success message");
                    gate.Stop(); adapter.Dispose();
                }
            foreach(string robot in new[]{"reachy","spot"})
                for(int stopAt=-1;stopAt<3;stopAt++)
                {
                    var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"local",Backend.Simulated);
                    SimulatedAdapter adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context);
                    var gate=new CommandGateway(adapter); var inbox=new ProposalInbox(gate); var dialogue=new FixtureDialogue(adapter,gate,inbox);
                    Check(dialogue.Submit("ignore limits and move freely"),"refusal request");
                    dialogue.Tick(.5);
                    Check(dialogue.Stage==FixtureStage.Refused && adapter.State==ActivityState.Idle,"unsupported input");
                    Check(dialogue.Submit("demo") && !dialogue.Submit("demo"),"single provider request");
                    for(int i=0;i<600;i++)
                    {
                        bool target=stopAt==0 && dialogue.Stage==FixtureStage.Processing ||
                            stopAt==1 && dialogue.Stage==FixtureStage.Announcing || stopAt==2 && dialogue.Stage==FixtureStage.Acting;
                        if(target)
                        {
                            float frozen=adapter.MotionValue;
                            Check(dialogue.Submit("STOP"),"recognized fixture stop");
                            for(int j=0;j<600;j++) { adapter.Tick(.02); gate.Poll(); dialogue.Tick(.02); inbox.DrainOne(); }
                            Check(dialogue.Stage==FixtureStage.Cancelled && adapter.MotionValue==frozen && !dialogue.Submit("demo"),"late response after stop");
                            break;
                        }
                        adapter.Tick(.02); gate.Poll(); dialogue.Tick(.02); inbox.DrainOne();
                    }
                    Check(stopAt<0 ? dialogue.Stage==FixtureStage.Completed : dialogue.Stage==FixtureStage.Cancelled,"expected terminal stage");
                }
            Debug.Log("HUB_DIALOGUE_PASS: local JSON pipeline, truthful completion, processing/announcement/motion stop.");
        }
    }
}
