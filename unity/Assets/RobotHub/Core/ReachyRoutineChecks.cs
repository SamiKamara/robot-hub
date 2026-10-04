using System;
using System.Collections.Generic;
using System.Linq;
using RobotHub.Applications.Reachy;
using RobotHub.Robots.Reachy;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class ReachyRoutineChecks
    {
        static ReachySimulation Create() => new ReachySimulation(new SessionContext("reachy","personal-trainer","routine-test",Backend.Simulated));
        static void Check(bool value,string reason) { if(!value) throw new Exception("Reachy routine: "+reason); }
        static bool Same(ReachyPose a,ReachyPose b) => a.Values.SequenceEqual(b.Values);
        static void Advance(ReachySimulation model,int steps=600)
        { for(int i=0;i<steps;i++) model.Tick(.02); }
        static void CheckBoundedStep(ReachySimulation model,ReachyPose before,double seconds)
        {
            model.Tick(seconds);
            var previous=before.Values; var now=model.Pose.Values;
            for(int joint=0;joint<now.Length;joint++)
            {
                Check(Math.Abs(now[joint])<=ReachyExerciseCatalog.MaxOffset+.001f,"recovery exceeded catalog offset");
                Check(Math.Abs(now[joint]-previous[joint])/seconds<=ReachyExerciseCatalog.MaxDegreesPerSecond+.001,"recovery/playback exceeded catalog rate");
            }
        }
        public static void Run()
        {
            var plan=ReachyMicroBreakCatalog.Find(ReachyMicroBreakCatalog.Id);
            Check(plan!=null && plan.Id=="desk_break" && !string.IsNullOrWhiteSpace(plan.Label),"stable bounded catalog identity");
            Check(plan.Steps.Count>=2 && plan.Steps.Count<=4,"micro-break must contain two to four motions");
            Check(plan.Steps.Select(x=>x.Command).SequenceEqual(new[]{"elbow-preset","shoulder_mobility","alternating_elbows"}),"authored motion sequence changed");
            foreach(var step in plan.Steps)
            {
                var exercise=ReachyExerciseCatalog.Find(step.Command);
                Check(exercise!=null && exercise.RepeatEligible,"routine references an invalid/celebration motion");
                Check(!string.IsNullOrWhiteSpace(step.Announcement) && step.Announcement.Length<=220,"missing or unbounded fixed instruction");
                Check(exercise.At(0).Values.All(x=>x==0) && exercise.At(exercise.Duration).Values.All(x=>x==0),"routine motion needs authored rest endpoints");
            }
            foreach(string invalid in new[]{null,"","DESK_BREAK"," desk_break","unknown","elbow-preset"})
                Check(ReachyMicroBreakCatalog.Find(invalid)==null,"unsupported routine silently selected");
            var list=plan.Steps as IList<RoutineStep>;
            if(list!=null)
            {
                bool immutable=false;
                try { list[0]=new RoutineStep("celebrate","Changed externally"); }
                catch(NotSupportedException) { immutable=true; }
                Check(immutable && plan.Steps[0].Command=="elbow-preset","routine catalog steps are mutable");
            }
            var supplied=new List<RoutineStep>{new RoutineStep("elbow-preset","Original instruction"),new RoutineStep("shoulder_mobility","Second instruction")};
            var captured=new RoutinePlan("test-snapshot","Test only",supplied);
            supplied[0]=new RoutineStep("celebrate","Mutated caller input"); supplied.Clear();
            Check(captured.Steps.Count==2 && captured.Steps[0].Command=="elbow-preset","routine plan kept caller-owned mutable steps");

            foreach(var exercise in ReachyExerciseCatalog.All)
            using(var model=Create())
            {
                Check(model.Execute(model.Context,exercise.Id),"start exercise for interruption");
                Advance(model,100); var held=model.Pose;
                Check(model.MotionValue>.1f,"interrupt test did not reach a moving pose");
                Check(model.Skip(),"skip active exercise");
                Check(model.Accepting && model.State==ActivityState.Idle && model.Phase==ActionPhase.Interrupted,"skip terminated the reusable session");
                Advance(model,100);
                Check(Same(model.Pose,held) && model.LastCompletedExerciseId==null,"skip automatically returned or completed unfinished motion");
                Check(!model.Execute(model.Context,"repeat_last") && Same(model.Pose,held),"unfinished motion became repeatable or changed held pose");
                model.NextFault=FaultMode.Reject;
                Check(!model.Execute(model.Context,"shoulder_mobility") && Same(model.Pose,held),"rejected next motion changed held pose");
                Check(model.Execute(model.Context,"shoulder_mobility") && Same(model.Pose,held),"next explicit action snapped on admission");
                double elapsed=0; bool sawRecovery=false; bool sawRest=false;
                while(model.State==ActivityState.Executing && elapsed<12)
                {
                    var before=model.Pose; CheckBoundedStep(model,before,.01); elapsed+=.01;
                    sawRecovery|=model.ReturningToRest;
                    if(sawRecovery && model.MotionValue<.02f) sawRest=true;
                }
                Check(sawRecovery && sawRest,"new action did not blend through authored rest");
                Check(elapsed>=ReachySimulation.MinimumRecoverySeconds+4 && model.Phase==ActionPhase.Completed && model.MotionValue==0,"recovery skipped/shortened playback");
                Check(model.LastCompletedExerciseId=="shoulder_mobility","only a completed eligible next motion should become repeatable");
            }
            using(var model=Create())
            {
                model.Execute(model.Context,"elbow-preset"); Advance(model);
                Check(model.LastCompletedExerciseId=="elbow-preset","initial eligible completion");
                model.Execute(model.Context,"shoulder_mobility"); Advance(model,90); model.Pause();
                var held=model.Pose; Check(model.Skip() && Same(model.Pose,held),"skip paused exercise changed pose");
                Check(model.LastCompletedExerciseId=="elbow-preset","skipped exercise replaced completed repeat state");
                Check(model.Execute(model.Context,"repeat_last") && Same(model.Pose,held),"repeat admission snapped held pose");
                Advance(model,35); Check(model.ReturningToRest,"repeat must restore held pose before original motion");
                held=model.Pose; Check(model.Skip() && Same(model.Pose,held),"skip during recovery snapped");
                Check(model.Execute(model.Context,"celebrate") && Same(model.Pose,held),"celebration restart snapped recovery");
                Advance(model);
                Check(model.Phase==ActionPhase.Completed && model.LastCompletedExerciseId=="elbow-preset","celebration/recovery replaced repeatable exercise");
                Check(model.Execute(model.Context,"repeat_last"),"repeat completed exercise after skip/celebration");
                Advance(model); Check(model.Phase==ActionPhase.Completed && model.LastCompletedExerciseId=="elbow-preset","repeat resolved to a skipped exercise");
            }
            using(var model=Create())
            {
                model.Execute(model.Context,"elbow-preset"); Advance(model,90); model.Skip();
                model.Execute(model.Context,"front_reach"); Advance(model,30); var held=model.Pose;
                model.Stop(); Advance(model);
                Check(Same(model.Pose,held) && !model.Execute(model.Context,"shoulder_mobility") && model.LastCompletedExerciseId==null,"STOP during recovery returned/restarted/completed motion");
            }
            using(var fresh=Create()) Check(fresh.LastCompletedExerciseId==null && fresh.MotionValue==0,"new session reused skipped pose or repeat history");
            Debug.Log("HUB_REACHY_ROUTINE_PASS: immutable three-motion desk break, held-pose skip, rate-bounded explicit recovery, repeated interruption and completed-only repeat history.");
        }
    }
}
