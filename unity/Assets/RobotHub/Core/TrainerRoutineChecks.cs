using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    // Application/gateway acceptance with held speech tasks. No microphone, SDK or network.
    public static class TrainerRoutineChecks
    {
        sealed class SpeechCall
        {
            public readonly string Text;
            public readonly CancellationToken Token;
            public readonly TaskCompletionSource<bool> Completion = new TaskCompletionSource<bool>();
            public SpeechCall(string text, CancellationToken token) { Text=text; Token=token; }
        }
        sealed class Speech : ITrainerSpeech
        {
            public readonly List<SpeechCall> Calls = new List<SpeechCall>();
            public bool Automatic;
            public bool IgnoreCancellation;
            public SpeechCall Latest => Calls.Count==0 ? null : Calls[Calls.Count-1];
            public Task Speak(string text, CancellationToken token)
            {
                var call=new SpeechCall(text,token); Calls.Add(call);
                if(!IgnoreCancellation) token.Register(()=>call.Completion.TrySetCanceled());
                if(Automatic) call.Completion.TrySetResult(true);
                return call.Completion.Task;
            }
        }
        sealed class DelayedProvider : ITrainerProvider
        {
            public readonly TaskCompletionSource<TrainerReply> Reply=new TaskCompletionSource<TrainerReply>();
            public CancellationToken Token;
            public Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken token,ConversationSnapshot history=null)
            { Token=token; return Reply.Task; }
        }
        sealed class Fixture
        {
            public readonly SessionContext Context;
            public readonly SimulatedAdapter Adapter;
            public readonly CommandGateway Gate;
            public readonly Speech Voice = new Speech();
            public Fixture(string robot, bool automatic=false)
            {
                Context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"routine-acceptance",Backend.Simulated);
                Adapter=robot=="reachy" ? (SimulatedAdapter)new Robots.Reachy.ReachySimulation(Context) : new Robots.Spot.SpotSimulation(Context);
                Gate=new CommandGateway(Adapter); Gate.EnableSegmentNarration(); Gate.AttachSpeech(Voice); Voice.Automatic=automatic;
            }
            public void Tick(int count=1)
            { for(int i=0;i<count;i++) { Adapter.Tick(.02); Gate.Poll(); } }
            public void Until(Func<bool> predicate, string reason, int limit=6000)
            {
                for(int i=0;i<limit && !predicate();i++) Tick();
                Require(predicate(),reason);
            }
            public Guid Submit(string action, string routine=null, int? count=null, string exercise=null, string station=null)
            {
                var proposal=Gate.Proposal(action,routineId:routine,count:count,exerciseId:exercise,station:station);
                Require(Gate.Submit(proposal).Phase==ActionPhase.Accepted,"accepted action: "+action);
                return Guid.Parse((string)proposal["requestId"]);
            }
            public CommandResult Completed(Guid id)
            {
                Until(()=>Terminal(Gate.FindResult(id)?.Phase),"bounded terminal result");
                return Gate.FindResult(id);
            }
            public void CompleteSpeech() => Voice.Latest.Completion.TrySetResult(true);
        }
        static bool Terminal(ActionPhase? phase) => phase==ActionPhase.Completed || phase==ActionPhase.Failed ||
            phase==ActionPhase.Interrupted || phase==ActionPhase.Rejected;
        static void Require(bool condition,string message)
        { if(!condition) throw new Exception("Trainer routines: "+message); }
        static string BreakId => Applications.Reachy.ReachyMicroBreakCatalog.Id;

        public static void Run()
        {
            Validate();
            ReachySpeechAndCompletion();
            ReachyPauseAndInterrupt();
            SpotSegmentsAndRecovery();
            SpotPaceControls();
            SpotRepeatedResume();
            LocalizationAndSpeechRace();
            DialogueControls();
            EarlyDialogueCancellation();
            Debug.Log("HUB_TRAINER_ROUTINES_PASS: bounded parent results, per-step speech, pause/resume, retained walking pace controls, early cancellation, localization/speech races, skip, repeat and complete simulation scenarios.");
        }
        static void Validate()
        {
            var reachy=new Fixture("reachy");
            foreach(object parameters in new object[] { null, new Dictionary<string,object>(),
                new Dictionary<string,object>{{"id","unknown"}}, new Dictionary<string,object>{{"id",1}},
                new Dictionary<string,object>{{"id",BreakId},{"extra",true}} })
            {
                var invalid=reachy.Gate.Proposal("run_micro_break",routineId:BreakId); invalid["parameters"]=parameters;
                Require(reachy.Gate.Submit(invalid).Phase==ActionPhase.Rejected && reachy.Adapter.State==ActivityState.Idle,
                    "invalid micro-break parameters moved robot");
            }
            var stale=reachy.Gate.Proposal("run_micro_break",routineId:BreakId); stale["generation"]=Guid.NewGuid().ToString("D");
            Require(reachy.Gate.Submit(stale).Phase==ActionPhase.Rejected,"stale routine context");
            var spot=new Fixture("spot");
            Require(spot.Gate.Submit(spot.Gate.Proposal("run_micro_break",routineId:BreakId)).Phase==ActionPhase.Rejected,
                "cross-robot routine dispatch");
            foreach(object count in new object[] { -1,0,4,1.5,double.NaN,"1" })
            {
                var invalid=spot.Gate.Proposal("demonstrate_pushups",count:1);
                invalid["parameters"]=new Dictionary<string,object>{{"count",count}};
                Require(spot.Gate.Submit(invalid).Phase==ActionPhase.Rejected && spot.Adapter.State==ActivityState.Idle,
                    "invalid repetition count moved robot");
            }
            var extra=spot.Gate.Proposal("demonstrate_pushups",count:1);
            extra["parameters"]=new Dictionary<string,object>{{"count",1},{"extra",true}};
            Require(spot.Gate.Submit(extra).Phase==ActionPhase.Rejected,"extra repetition parameters");
        }
        static void ReachySpeechAndCompletion()
        {
            var f=new Fixture("reachy"); var proposal=f.Gate.Proposal("run_micro_break",routineId:BreakId);
            Guid id=Guid.Parse((string)proposal["requestId"]);
            Require(f.Gate.Submit(proposal).Phase==ActionPhase.Accepted,"micro-break parent acceptance");
            f.Tick(100);
            Require(f.Voice.Calls.Count==1 && f.Adapter.State==ActivityState.Idle && f.Adapter.MotionValue==0 &&
                !Terminal(f.Gate.FindResult(id).Phase),"parent advanced before first speech completion");
            Require(f.Gate.Submit(proposal).Phase==ActionPhase.Running && f.Voice.Calls.Count==1,"duplicate routine started second sequence");
            var conflict=f.Gate.Proposal("demonstrate_exercise",request:id,exerciseId:"front_reach");
            Require(f.Gate.Submit(conflict).Code=="request-id-conflict","routine request conflict");
            f.CompleteSpeech(); f.Until(()=>f.Voice.Calls.Count==2,"next motion announcement");
            string completed=((IExerciseSession)f.Adapter).LastCompletedExerciseId;
            Require(completed=="elbow-preset" && f.Adapter.State==ActivityState.Idle,"first child completion was not verified");
            float held=f.Adapter.MotionValue; f.Tick(100);
            Require(f.Adapter.MotionValue==held && f.Voice.Calls.Count==2 && !Terminal(f.Gate.FindResult(id).Phase),
                "second child moved before its own announcement completed");
            f.Voice.Automatic=true; f.CompleteSpeech();
            Require(f.Completed(id).Phase==ActionPhase.Completed && f.Voice.Calls.Count==3 &&
                ((IExerciseSession)f.Adapter).LastCompletedExerciseId=="alternating_elbows","complete three-motion micro-break");
            Guid repeat=f.Submit("repeat_last");
            Require(f.Completed(repeat).Phase==ActionPhase.Completed &&
                ((IExerciseSession)f.Adapter).LastCompletedExerciseId=="alternating_elbows","repeat after completed routine");

            var failed=new Fixture("reachy"); Guid failure=failed.Submit("run_micro_break",routine:BreakId); failed.Tick();
            failed.Voice.Latest.Completion.TrySetException(new InvalidOperationException("synthetic speech failure"));
            Require(failed.Completed(failure).Phase==ActionPhase.Failed && failed.Adapter.MotionValue==0 && failed.Voice.Calls.Count==1,
                "failed announcement dispatched movement or another step");
            var rejected=new Fixture("reachy",true); rejected.Adapter.NextFault=FaultMode.Reject;
            Guid rejectedId=rejected.Submit("run_micro_break",routine:BreakId);
            Require(rejected.Completed(rejectedId).Phase==ActionPhase.Failed && rejected.Voice.Calls.Count==1 &&
                ((IExerciseSession)rejected.Adapter).LastCompletedExerciseId==null,"child rejection reported completed parent");
            var disconnected=new Fixture("reachy",true); disconnected.Adapter.NextFault=FaultMode.Disconnect;
            Guid disconnectedId=disconnected.Submit("run_micro_break",routine:BreakId);
            Require(disconnected.Completed(disconnectedId).Phase==ActionPhase.Failed && disconnected.Voice.Calls.Count==1,
                "child disconnect advanced parent");
        }
        static void ReachyPauseAndInterrupt()
        {
            var f=new Fixture("reachy"); Guid id=f.Submit("run_micro_break",routine:BreakId); f.Tick(10);
            var prior=f.Voice.Latest;
            Require(f.Gate.Submit(f.Gate.Proposal("pause")).Phase==ActionPhase.Completed && prior.Token.IsCancellationRequested &&
                !f.Gate.Token.IsCancellationRequested,"pause narration did not use separate cancellation");
            f.Tick(50); Require(f.Gate.RoutinePaused && f.Adapter.MotionValue==0,"paused routine advanced");
            Require(f.Gate.Submit(f.Gate.Proposal("resume")).Phase==ActionPhase.Completed,"explicit narration resume");
            f.Until(()=>f.Voice.Calls.Count==2,"fresh announcement after resume"); f.Tick(50);
            Require(f.Adapter.MotionValue==0,"resume reused cancelled announcement");
            f.CompleteSpeech(); f.Until(()=>f.Adapter.MotionValue>5,"first exercise moving");
            Require(f.Gate.Submit(f.Gate.Proposal("pause")).Phase==ActionPhase.Completed,"pause moving routine");
            float held=f.Adapter.MotionValue; f.Tick(50); int calls=f.Voice.Calls.Count;
            Require(f.Adapter.MotionValue==held,"paused moving pose changed");
            Require(f.Gate.Submit(f.Gate.Proposal("resume")).Phase==ActionPhase.Completed,"resume moving routine");
            f.Until(()=>f.Voice.Calls.Count>calls,"moving resume needs new announcement"); f.Tick(50);
            Require(f.Adapter.MotionValue==held,"moving resume occurred before announcement completed");
            f.CompleteSpeech(); f.Until(()=>Math.Abs(f.Adapter.MotionValue-held)>.01,"announced movement resumed");
            f.Gate.Stop(); Require(f.Gate.FindResult(id).Phase==ActionPhase.Interrupted,"stop parent truthfulness");

            f=new Fixture("reachy"); id=f.Submit("run_micro_break",routine:BreakId); f.Tick(); f.CompleteSpeech();
            f.Until(()=>f.Adapter.MotionValue>5,"moving re-pause setup");
            Require(f.Gate.Submit(f.Gate.Proposal("pause")).Phase==ActionPhase.Completed,"moving re-pause initial pause");
            held=f.Adapter.MotionValue; calls=f.Voice.Calls.Count;
            Require(f.Gate.Submit(f.Gate.Proposal("resume")).Phase==ActionPhase.Completed,"moving re-pause resume request");
            f.Until(()=>f.Voice.Calls.Count>calls,"moving re-pause announcement");
            prior=f.Voice.Latest;
            Require(f.Gate.Submit(f.Gate.Proposal("pause")).Phase==ActionPhase.Completed && prior.Token.IsCancellationRequested,
                "pause during resume announcement did not cancel and hold");
            prior.Completion.TrySetResult(true); f.Tick(100);
            Require(f.Adapter.MotionValue==held && f.Gate.RoutinePaused,"late resume narration restarted re-paused motion");
            calls=f.Voice.Calls.Count;
            Require(f.Gate.Submit(f.Gate.Proposal("resume")).Phase==ActionPhase.Completed,"resume after re-paused narration");
            f.Until(()=>f.Voice.Calls.Count>calls,"fresh narration after re-pause");
            f.Voice.Latest.Completion.TrySetException(new InvalidOperationException("synthetic resume speech failure"));
            Require(f.Completed(id).Phase==ActionPhase.Failed && f.Adapter.MotionValue==held,
                "failed resume speech moved or completed routine");
            Require(f.Gate.Submit(f.Gate.Proposal("resume")).Phase==ActionPhase.Rejected,
                "standalone resume revived child after failed parent narration");
            f.Tick(100); Require(f.Adapter.MotionValue==held,"failed parent left unowned movement active");

            f=new Fixture("reachy"); id=f.Submit("run_micro_break",routine:BreakId); f.Tick(); f.CompleteSpeech();
            f.Until(()=>f.Voice.Calls.Count==2,"completed child before skip");
            prior=f.Voice.Latest; string remembered=((IExerciseSession)f.Adapter).LastCompletedExerciseId;
            Require(f.Gate.Interrupt() && prior.Token.IsCancellationRequested && !f.Gate.Token.IsCancellationRequested,
                "skip ended the whole session or left narration active");
            prior.Completion.TrySetResult(true); f.Tick(100);
            Require(f.Gate.FindResult(id).Phase==ActionPhase.Interrupted && f.Voice.Calls.Count==2 &&
                ((IExerciseSession)f.Adapter).LastCompletedExerciseId==remembered,"late skipped narration changed completed exercise");
            f.Voice.Automatic=true; Require(f.Completed(f.Submit("repeat_last")).Phase==ActionPhase.Completed,"explicit repeat after skipped routine");

            f=new Fixture("reachy"); id=f.Submit("run_micro_break",routine:BreakId); f.Tick(); prior=f.Voice.Latest;
            f.Gate.Stop(); prior.Completion.TrySetResult(true); f.Tick(200);
            Require(!f.Adapter.Accepting && f.Adapter.MotionValue==0 && f.Gate.FindResult(id).Phase==ActionPhase.Interrupted &&
                f.Gate.Submit(f.Gate.Proposal("run_micro_break",routineId:BreakId)).Phase==ActionPhase.Rejected,"late narration restarted stopped session");
        }
        static void SpotSegmentsAndRecovery()
        {
            var f=new Fixture("spot"); var adapter=(Robots.Spot.SpotSimulation)f.Adapter;
            Guid walk=f.Submit("run_walk_round",count:1); f.Tick(100);
            Require(f.Voice.Calls.Count==1 && adapter.Position==0,"walking began before first leg announcement");
            f.CompleteSpeech(); f.Until(()=>f.Voice.Calls.Count==2,"second walking leg announcement");
            float held=adapter.Position; f.Tick(100);
            Require(adapter.Position==held && adapter.CompletedRounds==0,"walking leg continued before fresh announcement");
            f.Voice.Automatic=true; f.CompleteSpeech();
            Require(f.Completed(walk).Phase==ActionPhase.Completed && adapter.CompletedRounds==1 && adapter.Station=="CENTER" &&
                f.Voice.Calls.Count==4,"complete narrated walking round");
            int before=f.Voice.Calls.Count;
            Require(f.Completed(f.Submit("demonstrate_pushups",count:3)).Phase==ActionPhase.Completed &&
                adapter.CompletedRepetitions==3 && Math.Abs(adapter.BodyOffset)<.001 && f.Voice.Calls.Count==before+3,
                "complete individually narrated bounded repetitions");
            Require(f.Completed(f.Submit("celebrate")).Phase==ActionPhase.Completed && adapter.Station=="CENTER",
                "complete Spot celebration at CENTER");

            f=new Fixture("spot",true); adapter=(Robots.Spot.SpotSimulation)f.Adapter;
            Guid partial=f.Submit("demonstrate_pushups",count:3);
            f.Until(()=>Math.Abs(adapter.BodyOffset)>.025,"partial body repetition");
            float partialOffset=adapter.BodyOffset;
            Require(f.Gate.Interrupt() && adapter.CompletedRepetitions==0 && adapter.BodyOffset==partialOffset,
                "skip counted unfinished repetition or teleported body");
            f.Tick(100); Require(adapter.BodyOffset==partialOffset && f.Gate.FindResult(partial).Phase==ActionPhase.Interrupted,
                "skipped body routine restarted automatically");
            Require(f.Completed(f.Submit("go_to_station",station:"CENTER")).Phase==ActionPhase.Completed &&
                Math.Abs(adapter.BodyOffset)<.001 && adapter.Station=="CENTER","explicit neutral recovery after partial body skip");

            f=new Fixture("spot"); adapter=(Robots.Spot.SpotSimulation)f.Adapter;
            Guid invalidated=f.Submit("run_walk_round",count:1); f.Tick();
            adapter.InvalidateLocalization(); f.Tick();
            Require(f.Gate.FindResult(invalidated).Phase!=ActionPhase.Completed && !adapter.Accepting && adapter.Position==0,
                "invalidated route resumed after pending announcement");
        }
        static void SpotPaceControls()
        {
            var f=new Fixture("spot",true); var adapter=(Robots.Spot.SpotSimulation)f.Adapter;
            var inbox=new ProposalInbox(f.Gate); var dialogue=new FixtureDialogue(f.Adapter,f.Gate,inbox);
            Guid parent=f.Submit("run_walk_round",count:2);
            f.Until(()=>adapter.Position<-.2f,"walking pace setup between CENTER and LEFT");
            string destination=adapter.Destination; float previous=adapter.Position;
            Require(destination=="LEFT" && adapter.RequestedRounds==2 && adapter.CompletedRounds==0,"walking pace setup count/destination");
            Require(dialogue.Submit("slower") && adapter.Pace==Robots.Spot.SpotSimulation.SlowPace && adapter.Position==previous &&
                adapter.Destination==destination && adapter.RequestedRounds==2 && !Terminal(f.Gate.FindResult(parent).Phase),
                "slower discarded the walking parent, destination or count");
            f.Tick(10);
            Require(Math.Abs((previous-adapter.Position)-.016f)<.002f && adapter.Destination==destination,
                "slower did not apply to the remaining current leg");
            previous=adapter.Position;
            Require(dialogue.Submit("normal pace") && adapter.Pace==Robots.Spot.SpotSimulation.NormalPace && adapter.Position==previous &&
                adapter.Destination==destination && adapter.RequestedRounds==2 && !Terminal(f.Gate.FindResult(parent).Phase),
                "normal pace discarded the walking parent, destination or count");
            f.Tick(10);
            Require(Math.Abs((previous-adapter.Position)-.030f)<.002f && adapter.CompletedRounds==0,
                "normal pace did not apply without restarting the leg");
            Require(dialogue.Submit("pause"),"walking pace pause");
            float held=adapter.Position;
            foreach(string pace in new[]{"slower","normal pace"})
            {
                Require(dialogue.Submit(pace),"pace while walking paused: "+pace); f.Tick(100);
                Require(adapter.Position==held && adapter.State==ActivityState.Paused && f.Gate.RoutinePaused &&
                    adapter.Destination==destination && adapter.RequestedRounds==2 && adapter.CompletedRounds==0 &&
                    !Terminal(f.Gate.FindResult(parent).Phase),"pace implicitly resumed or discarded paused walking: "+pace);
            }
            Require(dialogue.Submit("resume"),"explicit walking resume after paused pace change");
            f.Until(()=>Math.Abs(adapter.Position-held)>.01,"remaining walking leg resumed after narration");
            Require(f.Completed(parent).Phase==ActionPhase.Completed && adapter.CompletedRounds==2 &&
                adapter.RequestedRounds==2 && adapter.Station=="CENTER" && !f.Gate.Token.IsCancellationRequested,
                "pace controls failed to complete the original remaining walking count");
            f.Gate.Stop();
        }
        static void SpotRepeatedResume()
        {
            foreach(bool repause in new[]{false,true})
            {
                var f=new Fixture("spot"); f.Voice.IgnoreCancellation=true;
                var adapter=(Robots.Spot.SpotSimulation)f.Adapter;
                Guid parent=f.Submit("run_walk_round",count:2); f.Tick(); f.CompleteSpeech();
                f.Until(()=>adapter.Position<-.2f,"repeated Resume mid-leg setup");
                Require(f.Gate.Submit(f.Gate.Proposal("pause")).Phase==ActionPhase.Completed,"repeated Resume initial pause");
                float held=adapter.Position; string destination=adapter.Destination;
                var first=f.Gate.Proposal("resume");
                Require(f.Gate.Submit(first).Phase==ActionPhase.Completed,"first narrated Resume accepted");
                f.Until(()=>f.Voice.Calls.Count==2,"first held resume narration");
                var pending=f.Voice.Latest;
                var second=f.Gate.Proposal("resume");
                Require(!Equals(first["requestId"],second["requestId"]) &&
                    f.Gate.Submit(second).Phase==ActionPhase.Rejected,"second distinct Resume bypassed pending speech");
                f.Tick(100);
                Require(adapter.Position==held && adapter.State==ActivityState.Paused && f.Gate.RoutinePaused &&
                    adapter.Destination==destination && adapter.RequestedRounds==2 && adapter.CompletedRounds==0 &&
                    !Terminal(f.Gate.FindResult(parent).Phase) && f.Voice.Calls.Count==2 &&
                    !pending.Token.IsCancellationRequested && !pending.Completion.Task.IsCompleted,
                    "rejected repeated Resume moved, discarded parent/count or replaced valid first speech");
                if(repause)
                {
                    Require(f.Gate.Submit(f.Gate.Proposal("pause")).Phase==ActionPhase.Completed &&
                        pending.Token.IsCancellationRequested,"re-pause after repeated Resume did not cancel narration");
                    Require(pending.Completion.TrySetResult(true),"re-pause late speech fake completion");
                    f.Tick(100);
                    Require(adapter.Position==held && adapter.State==ActivityState.Paused && f.Gate.RoutinePaused &&
                        f.Voice.Calls.Count==2 && adapter.RequestedRounds==2 && adapter.CompletedRounds==0,
                        "late speech after repeated Resume/re-pause restarted or discarded walking");
                    Require(f.Gate.Submit(f.Gate.Proposal("resume")).Phase==ActionPhase.Completed,"fresh Resume after re-pause");
                    f.Until(()=>f.Voice.Calls.Count==3,"fresh resume narration after re-pause");
                    pending=f.Voice.Latest; f.Tick(50);
                    Require(adapter.Position==held && !pending.Token.IsCancellationRequested,
                        "fresh re-pause Resume reused old completed narration");
                }
                Require(pending.Completion.TrySetResult(true),"valid pending resume speech completion");
                f.Until(()=>Math.Abs(adapter.Position-held)>.01,"valid narrated Resume releases held walking once");
                Require(Math.Abs((held-adapter.Position)-.014f)<.002f && adapter.RequestedRounds==2 &&
                    adapter.CompletedRounds==0 && adapter.Destination==destination && !Terminal(f.Gate.FindResult(parent).Phase),
                    "valid Resume advanced duplicate work or changed original parent/count/destination");
                f.Voice.Automatic=true;
                Require(f.Completed(parent).Phase==ActionPhase.Completed && adapter.CompletedRounds==2 &&
                    adapter.RequestedRounds==2 && adapter.Station=="CENTER" && !f.Gate.Token.IsCancellationRequested,
                    "repeated Resume prevented original walking parent from completing exactly its requested rounds");
                f.Gate.Stop();
            }
        }
        static void LocalizationAndSpeechRace()
        {
            foreach(bool resuming in new[]{false,true}) foreach(bool speechFails in new[]{false,true})
            {
                var f=new Fixture("spot"); f.Voice.IgnoreCancellation=true;
                var adapter=(Robots.Spot.SpotSimulation)f.Adapter;
                Guid parent=f.Submit("run_walk_round",count:1); f.Tick(30);
                if(resuming)
                {
                    f.CompleteSpeech(); f.Until(()=>adapter.Position<-.2f,"localization/resume race setup");
                    Require(f.Gate.Submit(f.Gate.Proposal("pause")).Phase==ActionPhase.Completed,
                        "localization/resume race initial pause");
                    Require(f.Gate.Submit(f.Gate.Proposal("resume")).Phase==ActionPhase.Completed,
                        "localization/resume race explicit resume");
                    f.Tick(30);
                    Require(adapter.State==ActivityState.Paused && f.Gate.Narrating,
                        "localization/resume race did not hold pending narration");
                }
                var speech=f.Voice.Latest; int calls=f.Voice.Calls.Count; float held=adapter.Position;
                adapter.InvalidateLocalization();
                adapter.Tick(.02); // The adapter fails before the gateway receives the completed speech task.
                if(speechFails) speech.Completion.TrySetException(new InvalidOperationException("synthetic simultaneous speech failure"));
                else speech.Completion.TrySetResult(true);
                f.Gate.Poll();
                Require(f.Gate.FindResult(parent).Phase==ActionPhase.Failed && f.Gate.Token.IsCancellationRequested &&
                    !f.Gate.Narrating && !adapter.Accepting && adapter.Position==held,
                    "localization loss with "+(resuming ? "resume" : "segment")+" speech "+(speechFails ? "fault" : "completion")+" left an active parent/narration");
                speech.Completion.TrySetResult(true); f.Tick(100);
                Require(adapter.Position==held && f.Voice.Calls.Count==calls &&
                    f.Gate.Submit(f.Gate.Proposal("resume")).Phase==ActionPhase.Rejected,
                    "late localization-race speech or bare Resume restarted motion");
            }
        }
        static void TickDialogue(Fixture f,FixtureDialogue dialogue,ProposalInbox inbox,int count=1)
        { for(int i=0;i<count;i++) { f.Tick(); dialogue.Tick(.02); inbox.DrainOne(); } }
        static void UntilDialogue(Fixture f,FixtureDialogue dialogue,ProposalInbox inbox,Func<bool> predicate,string reason)
        {
            for(int i=0;i<400 && !predicate();i++) TickDialogue(f,dialogue,inbox);
            Require(predicate(),reason);
        }
        static TrainerReply RoutineReply(string robot) => robot=="reachy"
            ? new TrainerReply(TrainerReplyKind.Action,"Late micro-break must not dispatch.","run_micro_break",routineId:BreakId)
            : new TrainerReply(TrainerReplyKind.Action,"Late repetitions must not dispatch.","demonstrate_pushups",count:3);
        static void EarlyDialogueCancellation()
        {
            foreach(string robot in new[]{"reachy","spot"}) foreach(string intent in new[]{"pause","done","finished"})
            {
                var f=new Fixture(robot); var inbox=new ProposalInbox(f.Gate); var provider=new DelayedProvider();
                var dialogue=new FixtureDialogue(f.Adapter,f.Gate,inbox,provider);
                Require(dialogue.Submit("start a break") && dialogue.Stage==FixtureStage.Processing,
                    "early Processing cancellation setup");
                long revision=dialogue.Revision;
                Require(dialogue.Submit(intent) && provider.Token.IsCancellationRequested && dialogue.Revision>revision,
                    "early Processing request was not discarded: "+robot+"/"+intent);
                Require(!dialogue.Submit("resume"),"bare Resume revived discarded Processing request: "+intent);
                provider.Reply.TrySetResult(RoutineReply(robot)); TickDialogue(f,dialogue,inbox,150);
                Require(f.Adapter.State==ActivityState.Idle && f.Adapter.MotionValue==0 && f.Voice.Calls.Count==0 &&
                    !dialogue.Busy && !f.Gate.Token.IsCancellationRequested,
                    "stale provider completion restarted discarded request: "+robot+"/"+intent);
                if(intent!="pause") Require(dialogue.LastReplyKind==TrainerReplyKind.Talk && dialogue.LastReplyAction==null,
                    "pending finish intent did not remain talk-only: "+intent);
                f.Gate.Stop();

                f=new Fixture(robot); f.Voice.IgnoreCancellation=true; inbox=new ProposalInbox(f.Gate);
                dialogue=new FixtureDialogue(f.Adapter,f.Gate,inbox); dialogue.AttachSpeech(f.Voice);
                Require(dialogue.Submit(robot=="reachy" ? "micro-break" : "pushups 3"),"early Announcing cancellation submit");
                UntilDialogue(f,dialogue,inbox,()=>dialogue.Stage==FixtureStage.Announcing && f.Voice.Calls.Count==1,
                    "early Announcing cancellation setup");
                var oldSpeech=f.Voice.Latest; revision=dialogue.Revision; f.Voice.Automatic=true;
                Require(dialogue.Submit(intent) && oldSpeech.Token.IsCancellationRequested && dialogue.Revision>revision,
                    "initial action speech was not discarded: "+robot+"/"+intent);
                Require(!dialogue.Submit("resume"),"bare Resume revived discarded Announcing request: "+intent);
                Require(oldSpeech.Completion.TrySetResult(true),"late speech fake unexpectedly honored cancellation");
                TickDialogue(f,dialogue,inbox,150);
                Require(f.Adapter.State==ActivityState.Idle && f.Adapter.MotionValue==0 && !dialogue.Busy &&
                    f.Voice.Calls.Count==(intent=="pause" ? 1 : 2) && !f.Gate.Token.IsCancellationRequested,
                    "late initial speech completion dispatched discarded action: "+robot+"/"+intent);
                if(intent!="pause") Require(dialogue.LastReplyKind==TrainerReplyKind.Talk && dialogue.LastReplyAction==null,
                    "announcing finish intent did not remain talk-only: "+intent);
                f.Gate.Stop();
            }
        }
        static void DialogueControls()
        {
            foreach(string robot in new[]{"reachy","spot"}) foreach(string intent in new[]{"skip","just talk","easier","another","pause"})
            {
                var f=new Fixture(robot,true); var inbox=new ProposalInbox(f.Gate); var dialogue=new FixtureDialogue(f.Adapter,f.Gate,inbox);
                string input=robot=="reachy" ? "micro-break" : "pushups 3";
                Require(dialogue.Submit(input),"dialogue routine submit");
                for(int i=0;i<400 && dialogue.Stage!=FixtureStage.Acting;i++)
                { f.Tick(); dialogue.Tick(.02); inbox.DrainOne(); }
                Require(dialogue.Stage==FixtureStage.Acting && dialogue.Submit(intent),"mid-action coordinator intent rejected: "+robot+"/"+intent);
                for(int i=0;i<100;i++) { f.Tick(); dialogue.Tick(.02); inbox.DrainOne(); }
                Require(!f.Gate.Token.IsCancellationRequested,"coordinator intent ended session: "+intent);
                if(intent=="pause")
                {
                    Require(f.Gate.RoutinePaused,"dialogue pause did not hold sequence");
                    Require(dialogue.Submit("resume"),"dialogue explicit resume rejected");
                }
                else if(intent=="skip" || intent=="just talk")
                    Require(f.Adapter.State==ActivityState.Idle && !dialogue.Busy,"dialogue abandonment left queued work active");
                else Require(f.Gate.RoutinePaused || f.Adapter.State==ActivityState.Idle,
                    "ambiguous variation continued activity instead of holding/clarifying");
                f.Gate.Stop();
            }
            foreach(string intent in new[]{"skip","just talk"})
            {
                var f=new Fixture("reachy",true); var inbox=new ProposalInbox(f.Gate); var provider=new DelayedProvider();
                var dialogue=new FixtureDialogue(f.Adapter,f.Gate,inbox,provider);
                Require(dialogue.Submit("start a break") && dialogue.Stage==FixtureStage.Processing,
                    "late provider setup");
                Require(dialogue.Submit(intent) && provider.Token.IsCancellationRequested,
                    "coordinator intent did not cancel pending provider: "+intent);
                provider.Reply.TrySetResult(new TrainerReply(TrainerReplyKind.Action,"Late action must not dispatch.","run_micro_break",routineId:BreakId));
                for(int i=0;i<150;i++) { f.Tick(); dialogue.Tick(.02); inbox.DrainOne(); }
                Require(f.Adapter.MotionValue==0 && f.Adapter.State==ActivityState.Idle && f.Voice.Calls.Count==0 &&
                    !f.Gate.Token.IsCancellationRequested,"late pre-interruption provider restarted a sequence: "+intent);
                f.Gate.Stop();
            }
        }
    }
}
