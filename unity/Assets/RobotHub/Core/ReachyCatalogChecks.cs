using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Applications.Reachy;
using RobotHub.Robots.Reachy;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class ReachyCatalogChecks
    {
        sealed class DeferredSpeech : ITrainerSpeech
        {
            public readonly TaskCompletionSource<bool> Done=new TaskCompletionSource<bool>();
            public string LastLine { get; private set; }
            public Task Speak(string text,CancellationToken token) { LastLine=text; return Done.Task; }
        }
        static ReachySimulation Create() => new ReachySimulation(new SessionContext("reachy","personal-trainer","catalog-test",Backend.Simulated));
        static void Check(bool condition,string reason) { if(!condition) throw new Exception("Reachy catalog: "+reason); }
        static void Advance(ReachySimulation model,int steps=500) { for(int i=0;i<steps;i++) model.Tick(.02); }
        public static void Run()
        {
            Check(ReachyExerciseCatalog.All.Count>=5 && ReachyExerciseCatalog.All.Count<=8,"catalog size");
            Check(ReachyExerciseCatalog.All.Select(x=>x.Id).Distinct().Count()==ReachyExerciseCatalog.All.Count,"duplicate ID");
            foreach(var exercise in ReachyExerciseCatalog.All)
            {
                foreach(Backend backend in new[]{Backend.Simulated,Backend.Hardware})
                {
                    var context=new SessionContext("reachy","personal-trainer","narration-test",backend);
                    string line=PreviewActionProfiles.Announcement(context,exercise.Id);
                    Check(line==exercise.Description && line.IndexOf("assess",StringComparison.OrdinalIgnoreCase)<0 &&
                        line.IndexOf("skip or stop",StringComparison.OrdinalIgnoreCase)<0,"exercise-specific narration "+exercise.Id);
                }
                var previous=exercise.At(0).Values;
                Check(previous.All(v=>v==0) && exercise.At(exercise.Duration).Values.All(v=>v==0),"reference endpoints");
                for(double time=.01;time<=exercise.Duration;time+=.01)
                {
                    var pose=exercise.At(time).Values;
                    for(int joint=0;joint<pose.Length;joint++)
                    {
                        Check(Math.Abs(pose[joint])<=ReachyExerciseCatalog.MaxOffset,"offset bound "+exercise.Id);
                        Check(Math.Abs(pose[joint]-previous[joint])/.01<=ReachyExerciseCatalog.MaxDegreesPerSecond,"rate bound "+exercise.Id);
                    }
                    previous=pose;
                }
                using(var model=Create())
                {
                    Check(model.Execute(model.Context,exercise.Id),"start "+exercise.Id); Advance(model,75);
                    Check(model.MotionValue>.1,"invisible motion "+exercise.Id);
                    model.Pause(); var held=model.MotionValue; Advance(model,50); Check(model.MotionValue==held,"pause changed pose");
                    model.Resume(); Advance(model);
                    Check(model.Phase==ActionPhase.Completed && model.MotionValue==0,"completion/reference pose");
                    Check(model.LastCompletedExerciseId==(exercise.RepeatEligible?exercise.Id:null),"repeat eligibility");
                }
                foreach(int stopAt in new[]{1,75,150}) using(var model=Create())
                {
                    model.Execute(model.Context,exercise.Id); Advance(model,stopAt); model.Stop(); var held=model.MotionValue; Advance(model);
                    Check(model.MotionValue==held && model.LastCompletedExerciseId==null && !model.Execute(model.Context,"repeat_last"),"stop queued/repeated unfinished exercise");
                }
            }
            using(var model=Create())
            {
                var gate=new CommandGateway(model);
                Check(gate.Submit(gate.Proposal("repeat_last")).Phase==ActionPhase.Rejected,"repeat before completion");
                foreach(object id in new object[]{"unknown","celebrate","right",1,null})
                {
                    var proposal=gate.Proposal("demonstrate_exercise"); proposal["parameters"]=new Dictionary<string,object>{{"id",id}};
                    Check(gate.Submit(proposal).Phase==ActionPhase.Rejected && model.MotionValue==0,"invalid exercise parameter");
                }
                var request=Guid.NewGuid();
                Check(gate.Submit(gate.Proposal("demonstrate_exercise",request,exerciseId:"side_reach")).Phase==ActionPhase.Accepted,"typed exercise");
                Check(gate.Submit(gate.Proposal("demonstrate_exercise",request,exerciseId:"front_reach")).Code=="request-id-conflict","parameter fingerprint");
                Advance(model); gate.Poll();
                Check(model.LastCompletedExerciseId=="side_reach","selected exercise identity");
                model.Execute(model.Context,"celebrate"); Advance(model);
                Check(model.LastCompletedExerciseId=="side_reach","celebration replaced exercise");
                model.NextFault=FaultMode.Reject; model.Execute(model.Context,"front_reach");
                Check(model.LastCompletedExerciseId=="side_reach","rejected exercise became repeatable");
                Check(model.Execute(model.Context,"repeat_last"),"repeat accepted"); Advance(model);
                Check(model.LastCompletedExerciseId=="side_reach" && model.Phase==ActionPhase.Completed,"repeat wrong exercise"); gate.Stop();
            }
            foreach(bool fail in new[]{false,true}) using(var model=Create())
            {
                var gate=new CommandGateway(model); var inbox=new ProposalInbox(gate); var dialogue=new FixtureDialogue(model,gate,inbox); var speech=new DeferredSpeech();
                dialogue.AttachSpeech(speech); dialogue.Submit("show shoulder_mobility");
                for(int i=0;i<100;i++) { model.Tick(.02); dialogue.Tick(.02); inbox.DrainOne(); }
                Check(dialogue.Stage==FixtureStage.Announcing && model.MotionValue==0 && model.LastCompletedExerciseId==null,"motion before announcement");
                Check(speech.LastLine==ReachyExerciseCatalog.Find("shoulder_mobility").Description,"spoken catalogue announcement");
                if(fail) speech.Done.SetException(new Exception()); else speech.Done.SetResult(true);
                for(int i=0;i<600;i++) { model.Tick(.02); dialogue.Tick(.02); inbox.DrainOne(); }
                Check(fail ? dialogue.Stage==FixtureStage.Refused && model.LastCompletedExerciseId==null :
                    dialogue.Stage==FixtureStage.Completed && model.LastCompletedExerciseId=="shoulder_mobility","catalog speech result gate");
                if(!fail) Check(speech.LastLine=="And back to rest.","confirmed completion cue");
                gate.Stop();
            }
            using(var fresh=Create()) Check(fresh.LastCompletedExerciseId==null,"repeat state survived reset");
            Debug.Log("HUB_REACHY_CATALOG_PASS: six authored motions, range/rate/reference pose, typed IDs, repeat eligibility, pause/stop and speech gate.");
        }
    }
}
