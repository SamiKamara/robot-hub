using System;
using System.Collections.Generic;
using System.Linq;
using RobotHub.Applications.Spot.ExerciseTrainer;

namespace RobotHub
{
    // Development action profiles; trainer motion/routine catalogs will extend app-owned definitions later.
    public static class PreviewActionProfiles
    {
        public const string NarrationRevision="routine-announcements-v5-spot-coaching";
        static readonly Dictionary<string,string[]> profiles=new Dictionary<string,string[]> {
            ["reachy/personal-trainer"]=new[]{"elbow-preset","shoulder_mobility","side_reach","alternating_elbows","front_reach","celebrate","demonstrate_exercise","repeat_last","run_micro_break","micro-break","pause","resume","stop"},
            ["spot/exercise-trainer"]=new[]{"left","center","right","body-demo","pushups-1","pushups-2","pushups-3","demonstrate_pushups","celebrate","walk-1","walk-2","walk-3","go_to_station","run_walk_round","pace-slow","pace-normal","set_pace","pause","resume","stop"}
        };
        public static IReadOnlyCollection<string> For(SessionContext context)
        {
            if(!profiles.TryGetValue(context.RobotId+"/"+context.ApplicationId,out var actions))
                throw new ArgumentException("No simulation action profile for this application.");
            return Array.AsReadOnly(actions);
        }
        // App catalog registration is centralized here; shared speech/gateway logic uses descriptors only.
        public static Simulation.ExerciseDescription Exercise(SessionContext context,string id) =>
            context.RobotId=="reachy" && context.ApplicationId=="personal-trainer"
                ? Applications.Reachy.ReachyExerciseCatalog.Find(id) : null;
        // Execution intent is application-authored, not free model prose. No extra route/sequence promises.
        public static string Announcement(SessionContext context,string action,string exerciseId=null,string routineId=null,int? count=null)
        {
            if(!For(context).Contains(action)) throw new ArgumentException("Unsupported announcement action.");
            if(SpotTrainerSpeech.Applies(context)) return SpotTrainerSpeech.Announcement(action,count);
            if(context.Backend==Backend.Hardware) return Hardware.HardwareTrainerText.Announcement(context,action,exerciseId,routineId,count);
            if(context.RobotId=="reachy")
            {
                var announcement=Applications.Reachy.ReachyExerciseCatalog.Announcement(action,exerciseId,routineId);
                if(announcement!=null) return announcement;
            }
            switch(action)
            {
                case "elbow-preset": return "I will request the elbow-preset preview in simulation.";
                case "pause": return "I will request a pause in simulation.";
                case "resume": return "I will request an explicit resume in simulation.";
                case "stop": return "I will stop this simulation.";
                default: throw new ArgumentException("No text preview for this action.");
            }
        }
    }
}
