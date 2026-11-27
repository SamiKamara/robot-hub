using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RobotHub.Applications.Reachy;
using RobotHub.Applications.Spot.ExerciseTrainer;
using UnityEngine;

namespace RobotHub
{
    public enum TrainerReplyKind { Action, Talk, Clarify, Refuse }
    public sealed class TrainerReply
    {
        public readonly TrainerReplyKind Kind;
        public readonly string Text, Action, ExerciseId, RoutineId;
        public readonly int? Count;
        internal ReachyConversationTopic ReachyTopic { get; }
        public TrainerReply(TrainerReplyKind kind,string text,string action=null,string exerciseId=null,string routineId=null,int? count=null)
        { Kind=kind; Text=text; Action=action; ExerciseId=exerciseId; RoutineId=routineId; Count=count; }
        internal TrainerReply(TrainerReplyKind kind, string text, ReachyConversationTopic reachyTopic) : this(kind, text)
        { ReachyTopic = reachyTopic; }
    }
    public interface ITrainerProvider
    {
        Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken cancellation,ConversationSnapshot history=null);
    }
    // Exact phrase fixture, deliberately not NLU. It only reads the session-owned request snapshot.
    public sealed class LocalTrainerProvider : ITrainerProvider
    {
        public const string Revision="fixture-v8-spot-coaching";
        internal static string ReachyOptOut(bool justTalk) =>
            justTalk ? "Of course. What's on your mind?" : "All right. We'll leave the exercises there.";
        public static string Prompt(SessionContext context)
        {
            PreviewActionProfiles.For(context);
            var asset=Resources.Load<TextAsset>("TrainerProfiles/"+context.RobotId+(context.Backend==Backend.Hardware ? "-hardware" : ""));
            if(asset==null) throw new InvalidOperationException("Trainer profile missing.");
            return asset.text;
        }
        public Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken cancellation,ConversationSnapshot history=null)
        {
            cancellation.ThrowIfCancellationRequested();
            PreviewActionProfiles.For(context);
            history?.RequireOwner(context);
            string input=(text ?? "").Trim().ToLowerInvariant();
            bool spot=SpotTrainerSpeech.Applies(context);
            TrainerReply result;
            if(input=="what did i ask last?")
            {
                var lastUser=history?.Turns.LastOrDefault(turn=>turn.User!=null);
                result=new TrainerReply(TrainerReplyKind.Talk,lastUser==null ?
                    (spot ? "I haven't heard an earlier request from you." : "No earlier request is retained in this session.") : "Your previous request was: "+lastUser.User);
            }
            else if(input=="what happened to the last preview?")
            {
                var motion=history?.LastAttempt;
                result=new TrainerReply(TrainerReplyKind.Talk,spot ? (motion==null ? "We haven't started a movement yet." :
                    motion.Outcome==ConversationOutcome.Completed ? SpotTrainerSpeech.Completion(motion.Action) : "I couldn't finish that movement.") :
                    motion==null ? "No prior preview attempt is retained in this session." :
                    motion.Outcome==ConversationOutcome.ProviderFailed ? "The latest provider request ended as ProviderFailed. No validated movement was dispatched for that request." :
                    "The last simulated preview attempt was "+motion.Action+". Its verified outcome was "+motion.Outcome+". This says nothing about your performance.");
            }
            else if(input=="done" || input=="i'm done" || input=="finished")
                result=new TrainerReply(TrainerReplyKind.Talk,context.RobotId=="reachy" ? ReachyOptOut(false) :
                    "Thanks for letting me know. We can just talk or call it a day.");
            else if(input=="hello" || input=="hi" || input=="just talk" || input=="let's just talk" || input=="no thanks" || input=="no exercise today, just a chat.")
                result=new TrainerReply(TrainerReplyKind.Talk,context.RobotId=="reachy" ?
                    (input=="hello" || input=="hi" ? "Hi, I'm Reachy. How are you feeling today?" : ReachyOptOut(input!="no thanks")) :
                    (input=="hello" || input=="hi" ? "Hi there. How are you doing?" : "Of course. What's on your mind?"));
            else if(input=="again" || input=="easier" || input=="another" || input=="repeat")
                result=new TrainerReply(TrainerReplyKind.Clarify,context.RobotId=="reachy" ? "Which movement did you have in mind?" :
                    "Would you like another lap or a push-up demonstration?");
            else
            {
                string action=null;
                if(context.RobotId=="reachy" && (input=="demo" || input=="show me a demo" || input=="show the elbow preview" ||
                    input=="could you demonstrate the elbow movement?" || input=="i'd like to see the elbow preview, please.")) action="elbow-preset";
                if(context.RobotId=="spot")
                {
                    if(input=="walk one round" || input=="walk 1 round" || input=="one more round") action="walk-1";
                    if(input=="walk two rounds" || input=="walk 2 rounds") action="walk-2";
                    if(input=="walk three rounds" || input=="walk 3 rounds") action="walk-3";
                    if(input=="slower" || input=="slow pace") action="pace-slow";
                    if(input=="normal pace") action="pace-normal";
                    if(input=="demo" || input=="show me a demo" || input=="go right" || input=="go to right") action="right";
                    if(input=="go left" || input=="go to left") action="left";
                    if(input=="go center" || input=="go to center") action="center";
                    if(input=="body preview" || input=="show the body preview") action="body-demo";
                    if(input=="please head to the left station.") action="left";
                    if(input=="return to the center station, please.") action="center";
                    if(input=="move over to the right station.") action="right";
                    if(input=="show the body-motion preview at center.") action="body-demo";
                }
                result=action==null ? new TrainerReply(TrainerReplyKind.Refuse,
                    context.RobotId=="reachy" ?
                        (input.Contains("posture") || input.Contains("technique") ? "I can't see your form from here." : "I can't help with that request.") :
                        (input.Contains("posture") || input.Contains("technique") ? "I can't see your form from here." : "I can't do that with you.")) :
                    new TrainerReply(TrainerReplyKind.Action,"Text announcement: I will run the "+action+" preview in simulation. You can stop at any time.",action);
            }
            if(context.RobotId=="reachy")
            {
                if(input=="micro-break" || input=="start a break" || input=="run micro break" || input=="start micro-break")
                    result=ReachyMicroBreakCatalog.StartReply();
                else if(FixtureDialogue.IsRepeatRequest(input)) result=new TrainerReply(TrainerReplyKind.Clarify,"The application will check the last completed exercise for this repeat request.");
                else if(input=="celebrate" || input=="show a celebration") result=new TrainerReply(TrainerReplyKind.Action,"I will show a celebration gesture.","celebrate");
                else foreach(var exercise in Applications.Reachy.ReachyExerciseCatalog.All)
                    if(exercise.RepeatEligible && (input=="show "+exercise.Id || input=="show "+exercise.Label.ToLowerInvariant() || input=="demonstrate "+exercise.Id))
                        result=new TrainerReply(TrainerReplyKind.Action,"I will demonstrate the selected simulated exercise.","demonstrate_exercise",exercise.Id);
            }
            else if(context.RobotId=="spot")
            {
                if(input=="celebrate") result=new TrainerReply(TrainerReplyKind.Action,"I will show a celebration.","celebrate");
                for(int n=1;n<=3;n++)
                    if(input=="pushups "+n || input=="show "+n+" pushups" || input=="pushups-"+n)
                        result=new TrainerReply(TrainerReplyKind.Action,"I will show the requested body routine.","demonstrate_pushups",count:n);
            }
            if(spot && result.Kind==TrainerReplyKind.Action)
                result=new TrainerReply(result.Kind,SpotTrainerSpeech.Announcement(result.Action,result.Count),result.Action,count:result.Count);
            else if(context.Backend==Backend.Hardware)
                result=new TrainerReply(result.Kind,result.Text.Replace("in simulation","with the prepared robot").Replace("simulated preview","robot action").Replace("simulated exercise","robot exercise").Replace("simulated robot","robot"),result.Action,result.ExerciseId,result.RoutineId,result.Count);
            return Task.FromResult(result);
        }
    }
}
