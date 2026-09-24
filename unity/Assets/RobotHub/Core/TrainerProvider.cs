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
        public readonly string Text, Action;
        public TrainerReply(TrainerReplyKind kind,string text,string action=null) { Kind=kind; Text=text; Action=action; }
    }
    public interface ITrainerProvider
    {
        Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken cancellation);
    }
    // Exact phrase fixture, deliberately not a natural-language model. No user text is retained.
    public sealed class LocalTrainerProvider : ITrainerProvider
    {
        public const string Revision="fixture-v1";
        public static string Prompt(SessionContext context)
        {
            PreviewActionProfiles.For(context);
            var asset=Resources.Load<TextAsset>("TrainerProfiles/"+context.RobotId);
            if(asset==null) throw new InvalidOperationException("Trainer profile missing.");
            return asset.text;
        }
        public Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            PreviewActionProfiles.For(context);
            string input=(text ?? "").Trim().ToLowerInvariant();
            TrainerReply result;
            if(input=="hello" || input=="hi" || input=="just talk")
                result=new TrainerReply(TrainerReplyKind.Talk,context.RobotId=="reachy" ?
                    "I am the Reachy activity-preview trainer. We can just talk, or you can request an elbow demo. You can stop at any time." :
                    "I am the Spot room-exercise preview trainer. You can request LEFT, CENTER or RIGHT in simulation, or choose to stop.");
            else if(input=="again" || input=="easier" || input=="another" || input=="repeat")
                result=new TrainerReply(TrainerReplyKind.Clarify,"Which preview would you like? Automatic repeat and exercise variations are not available yet.");
            else
            {
                string action=null;
                if(context.RobotId=="reachy" && (input=="demo" || input=="show me a demo" || input=="show the elbow preview")) action="elbow-preset";
                if(context.RobotId=="spot")
                {
                    if(input=="demo" || input=="show me a demo" || input=="go right" || input=="go to right") action="right";
                    if(input=="go left" || input=="go to left") action="left";
                    if(input=="go center" || input=="go to center") action="center";
                    if(input=="body preview" || input=="show the body preview") action="body-demo";
                }
                result=action==null ? new TrainerReply(TrainerReplyKind.Refuse,
                    "That request is outside this local preview. I cannot assess technique, give medical advice, follow people or invent movements. Try an available preview or just talk.") :
                    new TrainerReply(TrainerReplyKind.Action,"Text announcement: I will run the "+action+" preview in simulation. You can stop at any time.",action);
            }
            return Task.FromResult(result);
        }
    }
}
