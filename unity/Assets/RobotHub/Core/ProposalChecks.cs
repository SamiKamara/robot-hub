using System;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class ProposalChecks
    {
        static void Check(bool value,string message) { if(!value) throw new Exception("Proposal: "+message); }
        static string Json(SessionContext context,string action) => "{\"version\":1,\"requestId\":\""+Guid.NewGuid().ToString("D")+
            "\",\"generation\":\""+context.Generation.ToString("D")+"\",\"robot\":\""+context.RobotId+
            "\",\"application\":\""+context.ApplicationId+"\",\"instance\":\"local\",\"backend\":\"simulated\",\"action\":\""+action+"\",\"parameters\":{}}";
        public static void Run()
        {
            bool unknown=false;
            try { PreviewActionProfiles.For(new SessionContext("reachy","unknown","local",Backend.Simulated)); }
            catch(ArgumentException) { unknown=true; }
            Check(unknown,"unknown application acquired action capabilities");
            foreach(string bad in new[]{"", "null", "[]", "{} trailing", "{\"a\":1,}", "{\"a\":1,\"a\":2}",
                "{\"a\":1,\"\\u0061\":2}", "{\"a\":NaN}", "{\"a\":Infinity}", "{\"a\":1e999}", "{\"a\":1.0}",
                "{\"a\":01}", "{\"a\":+1}", "{\"a\":2147483648}", "{\"a\":true}", "{\"a\":{\"b\":{}}}",
                "{\"a\":\"\\x20\"}", "{\"a\":\"\\ud800\"}", "{\"a\":\"line\nfeed\"}", new string(' ',4097)})
                Check(!ProposalJson.TryParse(bad,out _),"malformed/unsupported JSON accepted");
            Check(ProposalJson.TryParse(" {\"a\":\"\\u0061\\n\",\"b\":-2} ",out var parsed) &&
                Equals(parsed["a"],"a\n") && Equals(parsed["b"],-2),"supported JSON decoding");
            foreach(string robot in new[]{"reachy","spot"})
            {
                var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"local",Backend.Simulated);
                SimulatedAdapter adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context);
                var gate=new CommandGateway(adapter); var inbox=new ProposalInbox(gate);
                string valid=Json(context,SimulationChecks.MotionCommand(robot));
                Check(inbox.Enqueue("{bad") && inbox.DrainOne()==null && inbox.LastCode=="invalid-json" && adapter.State==ActivityState.Idle,"invalid queue item dispatched");
                Check(inbox.Enqueue(valid) && inbox.DrainOne().Phase==ActionPhase.Accepted,"parsed motion failed");
                adapter.Tick(.8); float frozen=adapter.MotionValue;
                Check(inbox.Enqueue(valid),"queued late result");
                inbox.PriorityStop();
                Check(inbox.DrainOne()==null && !inbox.Enqueue(valid),"stop did not clear/close queue");
                adapter.Tick(2); Check(adapter.MotionValue==frozen,"late queue restarted motion");

                adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context);
                gate=new CommandGateway(adapter); inbox=new ProposalInbox(gate);
                for(int i=0;i<8;i++) Check(inbox.Enqueue(valid),"queue capacity too small");
                Check(!inbox.Enqueue(valid),"queue capacity unbounded");
                inbox.PriorityStop(); Check(inbox.DrainOne()==null && adapter.MotionValue==0,"processing-stage stop dispatched motion");

                adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context);
                gate=new CommandGateway(adapter); inbox=new ProposalInbox(gate); inbox.Enqueue(valid);
                adapter.Disconnect(); gate.Poll();
                Check(inbox.DrainOne()==null && !inbox.Enqueue(valid),"disconnect retained queued provider reply");
            }
            Debug.Log("HUB_PROPOSAL_PASS: restricted JSON, duplicate fields, bounded inbox and priority cancellation.");
        }
    }
}
