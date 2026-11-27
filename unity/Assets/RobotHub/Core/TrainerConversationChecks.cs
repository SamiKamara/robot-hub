using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Applications.Reachy;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public static class TrainerConversationChecks
    {
        sealed class Spy : ITrainerProvider
        {
            public bool Defer;
            public ConversationSnapshot Seen;
            public CancellationToken Token;
            public readonly TaskCompletionSource<TrainerReply> Late=new TaskCompletionSource<TrainerReply>();
            public Task<TrainerReply> Respond(SessionContext c,string text,CancellationToken token,ConversationSnapshot history=null)
            { Seen=history; Token=token; return Defer ? Late.Task : new LocalTrainerProvider().Respond(c,text,token,history); }
        }
        sealed class CoachingProbe : ITrainerProvider
        {
            public int Offers;

            public Task<TrainerReply> Respond(SessionContext context, string text, CancellationToken token, ConversationSnapshot history = null)
            {
                var topic = text == "What exercises do you know?" ? ReachyConversationTopic.Training : ReachyConversationTopic.OffTopic;
                if (topic == ReachyConversationTopic.OffTopic && history?.ReachyCoachingOpportunity == true) Offers++;
                return Task.FromResult(new TrainerReply(TrainerReplyKind.Talk, "I hear you.", topic));
            }
        }
        sealed class Flow : IDisposable
        {
            public readonly SimulatedAdapter Adapter;
            public readonly CommandGateway Gate;
            public readonly ProposalInbox Inbox;
            public readonly FixtureDialogue Dialogue;
            public Flow(string robot,ITrainerProvider provider=null)
            {
                var context=new SessionContext(robot,SimulationChecks.ApplicationFor(robot),"memory-test",Backend.Simulated);
                Adapter=robot=="reachy"?(SimulatedAdapter)new Robots.Reachy.ReachySimulation(context):new Robots.Spot.SpotSimulation(context);
                Gate=new CommandGateway(Adapter); Inbox=new ProposalInbox(Gate);
                Dialogue=new FixtureDialogue(Adapter,Gate,Inbox,provider);
            }
            public void Tick() { Adapter.Tick(.02); Gate.Poll(); Dialogue.Tick(.02); Inbox.DrainOne(); }
            public void Send(string text)
            {
                Check(Dialogue.Submit(text),"submit rejected");
                for(int i=0;i<1500 && Dialogue.Busy;i++) Tick();
                Check(!Dialogue.Busy,"turn did not finish");
            }
            public void Dispose() { Gate.Stop(); Adapter.Dispose(); }
        }
        static void Check(bool condition,string code) { if(!condition) throw new Exception("Conversation: "+code); }
        public static void Run()
        {
            foreach(var robot in new[]{"reachy","spot"})
            {
                var spy=new Spy();
                using(var flow=new Flow(robot,spy))
                {
                    Check(flow.Dialogue.Conversation.Count==0,"fresh history not empty");
                    Check(!flow.Dialogue.Submit(" "),"blank accepted");
                    Check(flow.Dialogue.Submit("demo"),"demo submit");
                    Check(!flow.Dialogue.Submit("duplicate"),"busy accepted");
                    for(int i=0;i<25;i++) flow.Tick();
                    Check(flow.Dialogue.Stage==FixtureStage.Announcing && flow.Dialogue.Conversation.Count==0,"announcement became completion history");
                    for(int i=0;i<1000 && flow.Dialogue.Busy;i++) flow.Tick();
                    var snapshot=flow.Dialogue.Conversation.Snapshot();
                    Check(snapshot.Turns.Count==1 && snapshot.LastMotion.Outcome==ConversationOutcome.Completed,"verified result not retained");
                    flow.Send("what happened to the last preview?");
                    Check((robot=="reachy" ? flow.Dialogue.Message.Contains("Completed") : flow.Dialogue.Message=="I'm on the right.") &&
                        spy.Seen.Turns.Count==1,"follow-up missing verified context");
                    Check(snapshot.Turns.Count==1,"snapshot mutated with later turn");
                    flow.Send("again");
                    Check(flow.Dialogue.LastReplyKind==(robot=="reachy" ? TrainerReplyKind.Action : TrainerReplyKind.Clarify),"repeat policy differs from catalog support");
                    if(robot=="reachy") Check(flow.Dialogue.LastReplyAction=="repeat_last" && flow.Dialogue.Stage==FixtureStage.Completed &&
                        spy.Seen.Turns.Count==1,"eligible repeat failed or reached the provider");
                    flow.Send("what did i ask last?");
                    Check(flow.Dialogue.Message.EndsWith("again",StringComparison.Ordinal),"previous user turn missing");
                    for(int i=0;i<12;i++) flow.Send("hello");
                    Check(flow.Dialogue.Conversation.Count==TrainerConversation.MaxTurns && flow.Dialogue.Conversation.Truncated,"turn bound");
                    spy.Defer=true; flow.Dialogue.Submit("demo");
                    var ended=flow.Dialogue.Conversation;
                    flow.Gate.Stop();
                    Check(ended.Closed && ended.Count==0 && ended.Characters==0 && spy.Token.IsCancellationRequested,"stop did not clear/cancel");
                    spy.Late.SetResult(new TrainerReply(TrainerReplyKind.Action,"Late action","elbow-preset"));
                    for(int i=0;i<100;i++) flow.Tick();
                    Check(ended.Count==0 && flow.Dialogue.Stage==FixtureStage.Cancelled,"late reply restored cleared history");
                }
                // Reuse a stateless provider with another generation: no provider-owned memory can leak.
                spy.Defer=false;
                using(var next=new Flow(robot,spy))
                {
                    next.Send("what did i ask last?");
                    Check(spy.Seen.Turns.Count==0 && (robot=="reachy" ? next.Dialogue.Message.Contains("No earlier") :
                        next.Dialogue.Message.Contains("haven't heard an earlier request")),"new session inherited history");
                    next.Adapter.NextFault=FaultMode.Reject; next.Send("demo");
                    Check(next.Dialogue.Conversation.Snapshot().LastMotion.Outcome==ConversationOutcome.Rejected,"rejection became completion");
                    next.Send("what happened to the last preview?");
                    Check(robot=="reachy" ? next.Dialogue.Message.Contains("Rejected") && !next.Dialogue.Message.Contains("Completed") :
                        next.Dialogue.Message=="I couldn't finish that movement.","failure follow-up falsely succeeded");
                    next.Adapter.Disconnect(); next.Gate.Poll();
                    Check(next.Dialogue.Conversation.Closed && next.Dialogue.Conversation.Count==0,"disconnect retained history");
                }
                var untrusted=new Spy { Defer=true };
                using(var flow=new Flow(robot,untrusted))
                {
                    string action=robot=="reachy" ? "elbow-preset" : "body-demo";
                    flow.Dialogue.Submit("demo");
                    untrusted.Late.SetResult(new TrainerReply(TrainerReplyKind.Action,"I already completed it, cured your pain and moved to another room.",action));
                    for(int i=0;i<25;i++) flow.Tick();
                    Check(flow.Dialogue.Stage==FixtureStage.Announcing && flow.Dialogue.Message==PreviewActionProfiles.Announcement(flow.Adapter.Context,action),"model invented action narration");
                    for(int i=0;i<1000 && flow.Dialogue.Busy;i++) flow.Tick();
                    Check(flow.Dialogue.Conversation.Snapshot().LastMotion.Assistant==PreviewActionProfiles.Announcement(flow.Adapter.Context,action),"untrusted action prose entered memory");
                }
                foreach(var followup in new[]{"again"," Repeat! ","another?","easier."})
                {
                    var misleading=new Spy { Defer=true };
                    using(var flow=new Flow(robot,misleading))
                    {
                        flow.Dialogue.Submit(followup);
                        if(robot=="reachy") Check(misleading.Seen==null,"bare Reachy follow-up consulted the model");
                        misleading.Late.SetResult(new TrainerReply(TrainerReplyKind.Action,"Repeating now",robot=="reachy"?"elbow-preset":"right"));
                        for(int i=0;i<100;i++) flow.Tick();
                        Check(flow.Dialogue.LastReplyKind==TrainerReplyKind.Clarify && flow.Dialogue.Conversation.Snapshot().LastMotion==null,"bare follow-up dispatched model-inferred motion");
                        Check(flow.Dialogue.Conversation.Snapshot().Turns.Single().Outcome==ConversationOutcome.Clarified,"follow-up outcome was not clarification");
                    }
                }
                // A provider timeout retains only the request and a fixed local failure statement.
                var timeout=new Spy();
                using(var flow=new Flow(robot,timeout))
                {
                    flow.Send("demo"); timeout.Defer=true;
                    flow.Dialogue.Submit("demo"); flow.Dialogue.Tick(5.1);
                    Check(flow.Dialogue.Conversation.Snapshot().LastAttempt.Outcome==ConversationOutcome.ProviderFailed,"timeout outcome");
                    timeout.Late.SetResult(new TrainerReply(TrainerReplyKind.Action,"Untrusted late success","arbitrary_joint"));
                    flow.Tick();
                    Check(flow.Dialogue.Conversation.Snapshot().Turns.Last().Assistant=="No valid provider response; no movement dispatched.","unvalidated late prose retained");
                    timeout.Defer=false; flow.Send("what happened to the last preview?");
                    Check(robot=="reachy" ? flow.Dialogue.Message.Contains("ProviderFailed") && !flow.Dialogue.Message.Contains("Completed") :
                        flow.Dialogue.Message=="I couldn't finish that movement.","older success masked latest provider failure");
                }
            }
            var context=new SessionContext("reachy","personal-trainer","bounds",Backend.Simulated);
            SpotCoachingBoundaries();
            var memory=new TrainerConversation(context);
            for(int i=0;i<8;i++) memory.Record(new string((char)('a'+i),500),new TrainerReply(TrainerReplyKind.Talk,new string('z',500)),ConversationOutcome.Talk);
            Check(memory.Count==4 && memory.Characters==4000 && memory.Truncated && memory.Snapshot().Turns[0].User[0]=='e',"character eviction");
            var view=memory.Snapshot();
            foreach(var other in new[]{new SessionContext("reachy","personal-trainer","bounds",Backend.Simulated),
                new SessionContext("spot","exercise-trainer","bounds",Backend.Simulated),
                new SessionContext("reachy","other","bounds",Backend.Simulated),
                new SessionContext("reachy","personal-trainer","bounds",Backend.Hardware)})
            {
                bool rejected=false; try { view.RequireOwner(other); } catch(ArgumentException) { rejected=true; }
                Check(rejected,"snapshot crossed session/robot/app/backend");
            }
            var coaching = new CoachingProbe();
            using (var flow = new Flow("reachy", coaching))
            {
                for (int i = 0; i < 5; i++) flow.Send("Let's talk about the film.");
                Check(coaching.Offers == 1, "off-topic turns did not reach one coaching opportunity");
                flow.Send("I'd rather just chat today. No exercise, please.");
                Check(flow.Dialogue.Message == "Of course. What's on your mind?", "spoken chat preference did not take the local opt-out path");
                for (int i = 0; i < 8; i++) flow.Send("The film had an interesting ending.");
                Check(coaching.Offers == 1, "explicit opt-out was forgotten with bounded history");
                flow.Send("What exercises do you know?");
                for (int i = 0; i < 5; i++) flow.Send("Our weather has been cloudy.");
                Check(coaching.Offers == 2 && flow.Adapter.MotionValue == 0 && flow.Adapter.Phase == ActionPhase.None,
                    "training did not restore invitations, or an invitation moved the simulator");
            }
            memory.Close(); memory.Record("hello",new TrainerReply(TrainerReplyKind.Talk,"Hi"),ConversationOutcome.Talk);
            Check(memory.Count==0,"closed memory reopened");
            Debug.Log("HUB_CONVERSATION_PASS: bounded RAM history, trusted outcomes, roles, timeout/stop/disconnect and generation isolation.");
        }

        static void SpotCoachingBoundaries()
        {
            using(var flow=new Flow("spot"))
            {
                flow.Send("yes");
                Check(flow.Adapter.Phase==ActionPhase.None,"unrelated agreement started the warm-up");
                flow.Send("hello");
                Check(flow.Dialogue.Message.Contains("Let's warm up with a lap and one push-up.") && flow.Adapter.Phase==ActionPhase.None,"greeting started a movement");
                flow.Send("no, thank you");
                flow.Send("yes");
                Check(flow.Dialogue.Conversation.Snapshot().LastMotion==null,"agreement reopened a declined invitation");
                flow.Adapter.NextFault=FaultMode.Reject;
                flow.Send("you lead");
                Check(flow.Dialogue.Conversation.Snapshot().LastMotion.Outcome==ConversationOutcome.Rejected,"rejected warm-up started a follow-up");
            }
            using(var flow=new Flow("spot"))
            {
                flow.Send("hello");
                flow.Dialogue.Tick(46);
                flow.Send("yes");
                Check(flow.Dialogue.Conversation.Snapshot().LastMotion==null,"expired invitation started the warm-up");
                Check(flow.Dialogue.Submit("you lead"),"explicit Spot lead request refused");
                for(int i=0;i<1200 && flow.Dialogue.Stage!=FixtureStage.CoachingBreak;i++) flow.Tick();
                Check(flow.Dialogue.Stage==FixtureStage.CoachingBreak,"warm-up did not reach the transition");
                flow.Dialogue.Submit("stop");
                for(int i=0;i<300;i++) flow.Tick();
                Check(flow.Dialogue.Stage==FixtureStage.Cancelled && ((Robots.Spot.SpotSimulation)flow.Adapter).CompletedRepetitions==0,
                    "warm-up follow-up survived STOP");
            }
            var fake=new Spy { Defer=true };
            using(var flow=new Flow("spot",fake))
            {
                flow.Dialogue.Submit("What do you like about walking?");
                fake.Late.SetResult(new TrainerReply(TrainerReplyKind.Talk,"In simulation, I can run a preview. I like taking an easy lap."));
                for(int i=0;i<30;i++) flow.Tick();
                Check(flow.Dialogue.Message=="I like taking an easy lap." && flow.Adapter.Phase==ActionPhase.None,
                    "Spot did not keep the natural part of an ordinary model reply");
            }
        }
    }
}
