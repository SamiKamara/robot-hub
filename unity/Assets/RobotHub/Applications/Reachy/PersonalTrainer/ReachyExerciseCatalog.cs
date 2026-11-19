using System;
using System.Collections.Generic;
using System.Linq;

namespace RobotHub.Applications.Reachy
{
    // Authored Robot Hub visualization offsets, not hardware limits or human exercise advice.
    public readonly struct ReachyPose
    {
        public readonly float LeftElbow,RightElbow,LeftPitch,RightPitch,LeftRoll,RightRoll;
        public ReachyPose(float le,float re,float lp=0,float rp=0,float lr=0,float rr=0)
        { LeftElbow=le; RightElbow=re; LeftPitch=lp; RightPitch=rp; LeftRoll=lr; RightRoll=rr; }
        public float[] Values => new[]{LeftElbow,RightElbow,LeftPitch,RightPitch,LeftRoll,RightRoll};
        public float Magnitude => (float)Math.Sqrt(Values.Sum(v=>v*v)/2);
        public static ReachyPose Lerp(ReachyPose a,ReachyPose b,float t)
        { return new ReachyPose(a.LeftElbow+(b.LeftElbow-a.LeftElbow)*t,a.RightElbow+(b.RightElbow-a.RightElbow)*t,
            a.LeftPitch+(b.LeftPitch-a.LeftPitch)*t,a.RightPitch+(b.RightPitch-a.RightPitch)*t,
            a.LeftRoll+(b.LeftRoll-a.LeftRoll)*t,a.RightRoll+(b.RightRoll-a.RightRoll)*t); }
    }
    public sealed class ReachyExercise : RobotHub.Simulation.ExerciseDescription
    {
        public readonly IReadOnlyList<ReachyPose> Poses;
        public double Duration => (Poses.Count-1)*2;
        internal ReachyExercise(string id,string label,string description,bool repeatEligible,params ReachyPose[] poses) : base(id,label,description,repeatEligible)
        { Poses=Array.AsReadOnly(poses); }
        public ReachyPose At(double seconds)
        {
            if(double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds<0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if(seconds>=Duration) return Poses[Poses.Count-1];
            int segment=(int)(seconds/2); float t=(float)(seconds/2-segment); t=t*t*(3-2*t);
            return ReachyPose.Lerp(Poses[segment],Poses[segment+1],t);
        }
    }
    public static class ReachyExerciseCatalog
    {
        public const string Revision="reachy-relaxed-motions-v3";
        public const float MaxOffset=45,MaxDegreesPerSecond=35;
        static readonly ReachyPose Rest=new ReachyPose();
        public static readonly IReadOnlyList<ReachyExercise> All=Array.AsReadOnly(new[]{
            new ReachyExercise("elbow-preset","Elbow bend","Let's start with an elbow bend. Watch as I bend both elbows, then lower my forearms.",true,Rest,new ReachyPose(45,45),Rest),
            new ReachyExercise("shoulder_mobility","Shoulder movement","Let's ease into a small shoulder movement. I'll lift out to the sides, then come back down.",true,Rest,new ReachyPose(12,12,0,0,-30,30),Rest),
            new ReachyExercise("side_reach","Side reach","Here's a side reach. I'll reach out and come back in.",true,Rest,new ReachyPose(15,0,0,0,-35,0),Rest),
            new ReachyExercise("alternating_elbows","Alternating elbows","This time, one arm at a time. Watch my left elbow, then my right.",true,Rest,new ReachyPose(35,0),new ReachyPose(0,35),Rest),
            new ReachyExercise("front_reach","Forward arm movement","Let's try a forward reach. Watch my arms come forward and lower again.",true,Rest,new ReachyPose(25,25,-30,-30),Rest),
            new ReachyExercise("celebrate","Celebration gesture","A little celebration coming up!",false,Rest,new ReachyPose(25,25,0,0,-40,40),new ReachyPose(10,10,0,0,-20,20),Rest)
        });
        public static ReachyExercise Find(string id) => All.FirstOrDefault(x=>x.Id==id);

        internal static string Announcement(string action,string exerciseId,string routineId)
        {
            if(action=="run_micro_break" && ReachyMicroBreakCatalog.Find(routineId)!=null)
                return "Let's take a short desk break. I'll show you three moves. Follow along at your own pace if you'd like.";
            if(action=="repeat_last")
                return "Sure, let's go through that one again.";
            return Find(action=="demonstrate_exercise" ? exerciseId : action)?.Description;
        }

        internal static string Completion(string action)
        {
            if(action=="run_micro_break") return "That's our desk break. How are you feeling?";
            if(action=="celebrate") return "There we go!";
            return "And back to rest.";
        }
    }
}
