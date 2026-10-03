using System;
using System.Collections.Generic;
using System.Linq;

namespace RobotHub
{
    // Development action profiles; trainer motion/routine catalogs will extend app-owned definitions later.
    public static class PreviewActionProfiles
    {
        public const string NarrationRevision="catalog-announcements-v2";
        static readonly Dictionary<string,string[]> profiles=new Dictionary<string,string[]> {
            ["reachy/personal-trainer"]=new[]{"elbow-preset","shoulder_mobility","side_reach","alternating_elbows","front_reach","celebrate","demonstrate_exercise","repeat_last","pause","resume","stop"},
            ["spot/exercise-trainer"]=new[]{"left","center","right","body-demo","walk-1","walk-2","walk-3","go_to_station","run_walk_round","pace-slow","pace-normal","set_pace","pause","resume","stop"}
        };
        public static IReadOnlyCollection<string> For(SessionContext context)
        {
            if(context.Backend!=Backend.Simulated || !profiles.TryGetValue(context.RobotId+"/"+context.ApplicationId,out var actions))
                throw new ArgumentException("No simulation action profile for this application.");
            return Array.AsReadOnly(actions);
        }
        // App catalog registration is centralized here; shared speech/gateway logic uses descriptors only.
        public static Simulation.ExerciseDescription Exercise(SessionContext context,string id) =>
            context.RobotId=="reachy" && context.ApplicationId=="personal-trainer" && context.Backend==Backend.Simulated
                ? Applications.Reachy.ReachyExerciseCatalog.Find(id) : null;
        // Execution intent is application-authored, not free model prose. No extra route/sequence promises.
        public static string Announcement(SessionContext context,string action,string exerciseId=null)
        {
            if(!For(context).Contains(action)) throw new ArgumentException("Unsupported announcement action.");
            if(context.RobotId=="reachy")
            {
                var exercise=Exercise(context,action=="demonstrate_exercise" ? exerciseId : action);
                if(exercise!=null) return "In simulation, I will "+exercise.Description+". This is a robot animation, not an assessment of your movement.";
                if(action=="repeat_last") return "I will repeat the last fully completed exercise in this simulation.";
            }
            switch(action)
            {
                case "elbow-preset": return "I will request the elbow-preset preview in simulation.";
                case "left": return "I will request a simulated move to LEFT.";
                case "center": return "I will request a simulated move to CENTER.";
                case "right": return "I will request a simulated move to RIGHT.";
                case "walk-1": case "walk-2": case "walk-3":
                    return "In simulation, I will walk "+action[5]+" round"+(action[5]=='1'?"":"s")+". Each round goes from CENTER to LEFT, through CENTER to RIGHT, then back to CENTER. Start at CENTER. You can pause or stop at any time.";
                case "pace-slow": return "I will set the simulated walking pace to slow.";
                case "pace-normal": return "I will set the simulated walking pace to normal.";
                case "body-demo": return "I will request the body-motion preview in simulation. It requires the robot to be at CENTER.";
                case "pause": return "I will request a pause in simulation.";
                case "resume": return "I will request an explicit resume in simulation.";
                case "stop": return "I will stop this simulation.";
                default: throw new ArgumentException("No text preview for this action.");
            }
        }
    }
}
