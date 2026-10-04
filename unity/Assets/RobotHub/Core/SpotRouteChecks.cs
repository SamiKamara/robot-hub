using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Robots.Spot;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class SpotRouteChecks
    {
        static void Check(bool value,string code) { if(!value) throw new Exception("Spot routes: "+code); }
        static SpotSimulation Create(SpotRoom room=null) => new SpotSimulation(new SessionContext("spot","exercise-trainer","route-test",Backend.Simulated),room);
        static void Step(SpotSimulation model,int count=5000) { for(int i=0;i<count;i++) model.Tick(.02); }
        sealed class DeferredSpeech : ITrainerSpeech
        {
            public readonly TaskCompletionSource<bool> Done=new TaskCompletionSource<bool>();
            public Task Speak(string text,CancellationToken token) => Done.Task;
        }
        public static void Run()
        {
            foreach(var room in new[]{new SpotRoom(left:float.NaN),new SpotRoom(center:1),new SpotRoom(tolerance:0),
                new SpotRoom(right:float.PositiveInfinity),new SpotRoom(legTimeout:double.NaN),
                new SpotRoom(allowedRoutes:new[]{"LEFT>RIGHT"})})
            using(var model=Create(room)) Check(!model.Execute(model.Context,"left") && !room.HardwareValidated,"invalid configuration moved");
            using(var model=Create(new SpotRoom(allowedRoutes:new[]{"CENTER>LEFT"})))
                Check(!model.Execute(model.Context,"walk-1") && !model.Execute(model.Context,"right"),"missing directed route");
            foreach(string pace in new[]{"slow","normal"}) foreach(int count in new[]{1,2,3})
            using(var model=Create())
            {
                model.SetPace(pace); var gate=new CommandGateway(model); var id=Guid.NewGuid();
                var proposal=gate.Proposal("run_walk_round",id,count:count);
                Check(gate.Submit(proposal).Phase==ActionPhase.Accepted,"typed round start");
                string[] expected={"LEFT","CENTER","RIGHT","CENTER"}; int transitions=0; string previous=model.Destination;
                for(int i=0;i<5000 && model.State==ActivityState.Executing;i++)
                {
                    var x=model.Position; model.Tick(.02); gate.Poll();
                    Check(Math.Abs(model.Position-x)<=model.Pace*.0201f,"speed bound");
                    if(previous!=model.Destination)
                    {
                        Check(previous==expected[transitions%4] && model.Station==previous,"route/arrival order");
                        transitions++; previous=model.Destination;
                    }
                }
                Check(transitions==4*count && model.CompletedRounds==count && model.Station=="CENTER" && model.Phase==ActionPhase.Completed,"round completion");
                var held=model.Position; Check(gate.Submit(proposal).Phase==ActionPhase.Completed && model.Position==held,"duplicate restarted round");
                Check(gate.Submit(gate.Proposal("run_walk_round",id,count:count==3?1:3)).Code=="request-id-conflict","count fingerprint");
            }
            using(var model=Create())
            {
                var gate=new CommandGateway(model);
                foreach(object count in new object[]{0,-1,4,1.5,1.0,"1",true,null,double.NaN,int.MaxValue})
                {
                    var p=gate.Proposal("run_walk_round"); p["parameters"]=new Dictionary<string,object>{{"count",count}};
                    Check(gate.Submit(p).Phase==ActionPhase.Rejected && model.Position==0,"invalid count");
                }
                foreach(object station in new object[]{"left","KITCHEN","",null,12})
                {
                    var p=gate.Proposal("go_to_station"); p["parameters"]=new Dictionary<string,object>{{"id",station}};
                    Check(gate.Submit(p).Phase==ActionPhase.Rejected,"invalid station");
                }
                foreach(string station in new[]{"LEFT","RIGHT","CENTER"})
                {
                    Check(gate.Submit(gate.Proposal("go_to_station",station:station)).Phase==ActionPhase.Accepted,"station start");
                    Step(model); gate.Poll(); Check(model.Station==station && model.Phase==ActionPhase.Completed,"station arrival");
                    if(station!="CENTER") Check(!model.Execute(model.Context,"walk-1"),"round started outside CENTER");
                }
            }
            foreach(int interruptAt in new[]{1,100,310,600,900}) foreach(bool stop in new[]{false,true})
            using(var model=Create())
            {
                model.Execute(model.Context,"walk-3"); Step(model,interruptAt);
                var x=model.Position; int rounds=model.CompletedRounds; var destination=model.Destination;
                if(stop) model.Stop(); else model.Pause();
                Step(model,1000); Check(model.Position==x && model.CompletedRounds==rounds,"interruption advanced round");
                if(stop) Check(!model.Resume() && !model.Execute(model.Context,"walk-1"),"stop restart");
                else
                {
                    Check(model.SetPace("slow") && model.Destination==destination && model.Resume(),"explicit resume state");
                    Step(model); Check(model.CompletedRounds==3 && model.Phase==ActionPhase.Completed,"pause lost route state");
                }
            }
            foreach(bool paused in new[]{false,true}) using(var model=Create())
            {
                model.Execute(model.Context,"walk-2"); Step(model,60); if(paused) model.Pause();
                float x=model.Position; model.InvalidateLocalization(); Check(!model.Resume(),"invalid resume accepted"); Step(model);
                Check(model.State==ActivityState.Fault && model.Position==x && model.CompletedRounds==0,"localization loss resumed motion");
            }
            using(var model=Create(new SpotRoom(legTimeout:1)))
            {
                model.Execute(model.Context,"walk-1"); Step(model,100);
                Check(model.State==ActivityState.Fault && model.CompletedRounds==0,"timeout reported arrival");
                float x=model.Position; Step(model); Check(x==model.Position,"timeout restarted");
            }
            foreach(var fault in new[]{FaultMode.Reject,FaultMode.Disconnect,FaultMode.Timeout,FaultMode.Latency,FaultMode.StaleReply})
            using(var model=Create())
            {
                model.NextFault=fault; model.Execute(model.Context,"walk-1"); Step(model);
                Check(fault==FaultMode.Latency || fault==FaultMode.StaleReply ? model.CompletedRounds==1 : model.CompletedRounds==0,"fault round accounting");
            }
            foreach(bool fail in new[]{false,true}) using(var model=Create())
            {
                var gate=new CommandGateway(model); var inbox=new ProposalInbox(gate); var flow=new FixtureDialogue(model,gate,inbox); var speech=new DeferredSpeech();
                flow.AttachSpeech(speech); flow.Submit("walk one round");
                for(int i=0;i<100;i++) { model.Tick(.02); flow.Tick(.02); inbox.DrainOne(); }
                Check(flow.Stage==FixtureStage.Announcing && model.Position==0,"speech gate moved early");
                if(fail) speech.Done.SetException(new Exception()); else speech.Done.SetResult(true);
                for(int i=0;i<1500;i++) { model.Tick(.02); flow.Tick(.02); inbox.DrainOne(); }
                Check(fail ? model.CompletedRounds==0 && flow.Stage==FixtureStage.Refused : model.CompletedRounds==1 && flow.Stage==FixtureStage.Completed,"speech completion gate");
                gate.Stop();
            }
            Debug.Log("HUB_SPOT_ROUTES_PASS: validated room/edges, typed stations/counts, 1-3 rounds at both paces, arrival, timeout, pause/resume/stop, localization loss and speech gate.");
        }
    }
}
