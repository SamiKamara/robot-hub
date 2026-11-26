using System;
using System.Collections.Generic;
using RobotHub.Applications.Spot;
using RobotHub.Robots.Spot;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class SpotRoutineChecks
    {
        static void Check(bool value,string code) { if(!value) throw new Exception("Spot routines: "+code); }
        static SpotSimulation Create(SpotRoom room=null) => new SpotSimulation(
            new SessionContext("spot","exercise-trainer","routine-test",Backend.Simulated),room);
        static void Step(SpotSimulation model,int ticks=5000) { for(int i=0;i<ticks;i++) model.Tick(.02); }
        static void Bounds(SpotSimulation model)
        {
            Check(model.BodyOffset>=SpotBodyCatalog.PushupDepth-.00001f && model.BodyOffset<=.00001f,"push-up offset bound");
            Check(model.CompletedRepetitions>=0 && model.CompletedRepetitions<=model.RequestedRepetitions,"robot repetition count bound");
        }
        public static void Run()
        {
            var ids=new HashSet<string>();
            foreach(var item in SpotBodyCatalog.All)
                Check(ids.Add(item.Id) && !item.HardwareValidated && item.Description.Length>0,"catalog identity/provenance");
            Check(ids.Count==4 && SpotBodyCatalog.Find("body-demo").Repetitions==1,"catalog commands");
            foreach(int count in new[]{-1,0,4,int.MaxValue})
            {
                bool refused=false; try { SpotBodyCatalog.CommandFor(count); } catch(ArgumentOutOfRangeException) { refused=true; }
                Check(refused,"catalog count bound");
            }
            double repetition = SpotBodyCatalog.RepetitionDuration;
            Check(SpotBodyCatalog.PushupOffset(0)==0 && SpotBodyCatalog.PushupOffset(repetition)==0 &&
                Math.Abs(SpotBodyCatalog.PushupOffset(repetition/2)-SpotBodyCatalog.PushupDepth)<.00001f &&
                Math.Abs(SpotBodyCatalog.PushupOffset(1)+SpotBodyCatalog.PushupHeightRate)<.00001f,
                "authored push-up rate, depth and endpoints");
            Check(SpotBodyCatalog.CelebrationOffset(.6)>0 && SpotBodyCatalog.CelebrationOffset(2.4)==0,"separate celebration pose");

            foreach(int count in new[]{1,2,3}) using(var model=Create())
            {
                Check(model.Execute(model.Context,SpotBodyCatalog.CommandFor(count)),"bounded push-up start");
                for(int i=0;i<1000 && model.State==ActivityState.Executing;i++)
                {
                    model.Tick(.02); Bounds(model); Check(model.Position==0 && model.Station=="CENTER","body demo moved station");
                }
                Check(model.Phase==ActionPhase.Completed && model.CompletedRepetitions==count && model.BodyOffset==0,"full repetition completion");
                foreach(string invalid in new[]{"pushups-0","pushups-4","pushups--1","pushups-1.5","pushups-999"})
                    Check(!model.Execute(model.Context,invalid) && model.CompletedRepetitions==count,"invalid body count started/reset");
                Check(model.Execute(model.Context,"pushups-1") && model.CompletedRepetitions==0,"new command did not reset counts");
            }
            foreach(string station in new[]{"left","right"}) using(var model=Create())
            {
                Check(model.Execute(model.Context,station),"off-center setup"); Step(model);
                Check(!model.Execute(model.Context,"pushups-1") && !model.Execute(model.Context,"celebrate"),"body routine outside CENTER");
            }
            using(var model=Create())
            {
                Check(model.Execute(model.Context,"celebrate"),"celebration start");
                bool raised=false;
                for(int i=0;i<200 && model.State==ActivityState.Executing;i++)
                {
                    model.Tick(.02); raised|=model.BodyOffset>0;
                    Check(model.BodyOffset>=0 && model.BodyOffset<=SpotBodyCatalog.CelebrationHeight+.00001f && model.CompletedRepetitions==0,"celebration counted push-ups");
                }
                Check(raised && model.Phase==ActionPhase.Completed && model.BodyOffset==0,"celebration endpoint");
            }
            using(var model=Create())
            {
                model.Execute(model.Context,"pushups-3"); Step(model,300);
                Check(model.CompletedRepetitions==1 && model.BodyOffset<0,"partial repetition setup");
                float held=model.BodyOffset;
                Check(model.Pause(),"body pause"); Step(model,400);
                Check(model.BodyOffset==held && model.CompletedRepetitions==1,"pause advanced partial repetition");
                Check(model.Resume(),"explicit body resume"); Step(model);
                Check(model.CompletedRepetitions==3 && model.Phase==ActionPhase.Completed,"resume lost partial repetition");
            }
            foreach(bool paused in new[]{false,true}) using(var model=Create())
            {
                model.Execute(model.Context,"pushups-3"); Step(model,80); if(paused) model.Pause();
                float held=model.BodyOffset; model.InvalidateLocalization(); Check(!model.Resume(),"unlocalized body resume"); Step(model);
                Check(model.State==ActivityState.Fault && model.BodyOffset==held && model.CompletedRepetitions==0,"localization loss moved/counts");
            }
            foreach(string recovery in new[]{"center","right"}) using(var model=Create())
            {
                model.Execute(model.Context,"pushups-3"); Step(model,300);
                float held=model.BodyOffset; Check(model.Skip() && model.Phase==ActionPhase.Interrupted,"body skip"); Step(model,300);
                Check(model.BodyOffset==held && model.CompletedRepetitions==1,"skip counted partial/returned body");
                foreach(string command in new[]{"pushups-1","celebrate","walk-1"})
                    Check(!model.Execute(model.Context,command),"nonneutral body action accepted");
                Check(model.Execute(model.Context,recovery) && model.BodyOffset==held && model.CompletedRepetitions==0,"explicit body recovery/reset");
                for(int i=0;i<500 && model.State==ActivityState.Executing;i++)
                {
                    float before=model.BodyOffset,position=model.Position; model.Tick(.02);
                    Check(Math.Abs(model.BodyOffset-before)<=SpotBodyCatalog.NeutralRecoveryRate*.0201f,"body recovery teleported");
                    if(before!=0) Check(model.Position==position,"station travel before neutral body");
                }
                Check(model.Phase==ActionPhase.Completed && model.BodyOffset==0 && model.Station==recovery.ToUpperInvariant(),"station recovery completion");
            }
            foreach(string recovery in new[]{"left","center","right"}) using(var model=Create())
            {
                model.Execute(model.Context,"walk-2"); Step(model,70);
                float held=model.Position; Check(model.Station==null && model.Skip() && model.Skip(),"repeated route skip"); Step(model,200);
                Check(model.Position==held && !model.Execute(model.Context,"walk-1"),"held route restarted automatically");
                Check(model.Execute(model.Context,recovery) && model.Destination=="LEFT" && model.Position==held,"recovery invented edge/teleported");
                for(int i=0;i<1200 && model.State==ActivityState.Executing;i++)
                {
                    float before=model.Position; model.Tick(.02);
                    Check(Math.Abs(model.Position-before)<=model.Pace*.0201f,"route recovery speed bound");
                }
                Check(model.Phase==ActionPhase.Completed && model.Station==recovery.ToUpperInvariant(),"explicit route recovery");
            }
            using(var model=Create(new SpotRoom(allowedRoutes:new[]{"CENTER>LEFT"})))
            {
                model.Execute(model.Context,"left"); Step(model,70); model.Skip();
                Check(!model.Execute(model.Context,"center") && model.Execute(model.Context,"left"),"held route invented reverse edge");
                Step(model); Check(model.Station=="LEFT" && model.Phase==ActionPhase.Completed,"held directed endpoint recovery");
            }

            foreach(bool body in new[]{false,true}) using(var model=Create())
            {
                model.EnableStepAnnouncements(); model.Execute(model.Context,body?"pushups-3":"walk-1");
                int announcements=0;
                for(int i=0;i<2500 && model.State==ActivityState.Executing;i++)
                {
                    if(model.WaitingForAnnouncement)
                    {
                        announcements++; float x=model.Position,y=model.BodyOffset; int reps=model.CompletedRepetitions;
                        Check(!string.IsNullOrEmpty(model.StepAnnouncement),"missing step narration"); Step(model,60);
                        Check(model.Position==x && model.BodyOffset==y && model.CompletedRepetitions==reps,"step moved before narration");
                        if(announcements==1)
                        {
                            Check(model.Pause() && !model.ReleaseAnnouncedStep(),"paused narration released motion");
                            Check(model.Resume(),"paused narrated step resume");
                        }
                        Check(model.ReleaseAnnouncedStep() && !model.ReleaseAnnouncedStep(),"step release correlation");
                    }
                    model.Tick(.02); if(body) Bounds(model);
                }
                Check(announcements==(body?3:4) && model.Phase==ActionPhase.Completed && !model.WaitingForAnnouncement && model.StepAnnouncement==null,"each leg/repetition announcement");
                Check(body?model.CompletedRepetitions==3:model.CompletedRounds==1,"sequenced action accounting");
            }
            using(var model=Create())
            {
                model.EnableStepAnnouncements(); model.Execute(model.Context,"pushups-2");
                Check(model.Skip() && !model.WaitingForAnnouncement && model.StepAnnouncement==null && !model.ReleaseAnnouncedStep(),"skip retained narrated child");
                Check(model.Execute(model.Context,"walk-1") && model.WaitingForAnnouncement,"new narrated route start");
                model.Stop(); Step(model); Check(!model.WaitingForAnnouncement && model.StepAnnouncement==null && !model.ReleaseAnnouncedStep() && model.Position==0,"late narration after stop");
            }
            using(var model=Create())
            {
                model.EnableStepAnnouncements(); model.Execute(model.Context,"pushups-1"); model.InvalidateLocalization();
                Check(!model.ReleaseAnnouncedStep() && model.State==ActivityState.Fault && model.BodyOffset==0,"unlocalized narrated release");
            }
            Debug.Log("HUB_SPOT_ROUTINES_PASS: bounded authored body previews, complete robot repetition counts, CENTER/neutral gate, pause/localization faults, skip pose holds, explicit directed/neutral recovery and every-leg/repetition narration gates.");
        }
    }
}
