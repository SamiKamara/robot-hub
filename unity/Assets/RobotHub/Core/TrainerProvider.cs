using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RobotHub
{
    public enum TrainerReplyKind { Action, Talk, Clarify, Refuse }
    public sealed class TrainerReply
    {
        public readonly TrainerReplyKind Kind;
        public readonly string Text, Action, ExerciseId;
        public TrainerReply(TrainerReplyKind kind,string text,string action=null,string exerciseId=null) { Kind=kind; Text=text; Action=action; ExerciseId=exerciseId; }
    }
    public interface ITrainerProvider
    {
        Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken cancellation,ConversationSnapshot history=null);
    }
    // Exact phrase fixture, deliberately not NLU. It only reads the session-owned request snapshot.
    public sealed class LocalTrainerProvider : ITrainerProvider
    {
        public const string Revision="fixture-v5";
        public static string Prompt(SessionContext context)
        {
            PreviewActionProfiles.For(context);
            var asset=Resources.Load<TextAsset>("TrainerProfiles/"+context.RobotId);
            if(asset==null) throw new InvalidOperationException("Trainer profile missing.");
            return asset.text;
        }
        public Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken cancellation,ConversationSnapshot history=null)
        {
            cancellation.ThrowIfCancellationRequested();
            PreviewActionProfiles.For(context);
            history?.RequireOwner(context);
            string input=(text ?? "").Trim().ToLowerInvariant();
            TrainerReply result;
            if(input=="what did i ask last?")
                result=new TrainerReply(TrainerReplyKind.Talk,history==null || history.Turns.Count==0 ?
                    "No earlier request is retained in this session." : "Your previous request was: "+history.Turns[history.Turns.Count-1].User);
            else if(input=="what happened to the last preview?")
            {
                var motion=history?.LastAttempt;
                result=new TrainerReply(TrainerReplyKind.Talk,motion==null ? "No prior preview attempt is retained in this session." :
                    motion.Outcome==ConversationOutcome.ProviderFailed ? "The latest provider request ended as ProviderFailed. No validated movement was dispatched for that request." :
                    "The last simulated preview attempt was "+motion.Action+". Its verified outcome was "+motion.Outcome+". This says nothing about your performance.");
            }
            else if(input=="done" || input=="i'm done" || input=="finished")
                result=new TrainerReply(TrainerReplyKind.Talk,"Thanks for letting me know. We can just talk or end here. I cannot observe your posture, repetitions or fitness.");
            else if(input=="hello" || input=="hi" || input=="just talk" || input=="let's just talk" || input=="no thanks" || input=="no exercise today, just a chat.")
                result=new TrainerReply(TrainerReplyKind.Talk,context.RobotId=="reachy" ?
                    "I am the Reachy activity-preview trainer. We can just talk, or you can request an elbow demo. You can stop at any time." :
                    "I am the Spot room-exercise preview trainer. You can request LEFT, CENTER or RIGHT in simulation, or choose to stop.");
            else if(input=="again" || input=="easier" || input=="another" || input=="repeat")
                result=new TrainerReply(TrainerReplyKind.Clarify,"Which preview would you like? Automatic repeat and exercise variations are not available yet.");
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
                    "That request is outside this local preview. I cannot assess technique, give medical advice, follow people or invent movements. Try an available preview or just talk.") :
                    new TrainerReply(TrainerReplyKind.Action,"Text announcement: I will run the "+action+" preview in simulation. You can stop at any time.",action);
            }
            if(context.RobotId=="reachy")
            {
                if(FixtureDialogue.IsRepeatRequest(input)) result=new TrainerReply(TrainerReplyKind.Clarify,"The application will check the last completed exercise for this repeat request.");
                else if(input=="celebrate" || input=="show a celebration") result=new TrainerReply(TrainerReplyKind.Action,"I will show a celebration gesture.","celebrate");
                else foreach(var exercise in Applications.Reachy.ReachyExerciseCatalog.All)
                    if(exercise.RepeatEligible && (input=="show "+exercise.Id || input=="show "+exercise.Label.ToLowerInvariant() || input=="demonstrate "+exercise.Id))
                        result=new TrainerReply(TrainerReplyKind.Action,"I will demonstrate the selected simulated exercise.","demonstrate_exercise",exercise.Id);
            }
            return Task.FromResult(result);
        }
    }
}
