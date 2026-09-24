using System;
using System.Collections.Generic;

namespace RobotHub
{
    // Development action profiles; trainer motion/routine catalogs will extend app-owned definitions later.
    public static class PreviewActionProfiles
    {
        static readonly Dictionary<string,string[]> profiles=new Dictionary<string,string[]> {
            ["reachy/personal-trainer"]=new[]{"elbow-preset","pause","resume","stop"},
            ["spot/exercise-trainer"]=new[]{"left","center","right","body-demo","set_pace","pause","resume","stop"}
        };
        public static IReadOnlyCollection<string> For(SessionContext context)
        {
            if(context.Backend!=Backend.Simulated || !profiles.TryGetValue(context.RobotId+"/"+context.ApplicationId,out var actions))
                throw new ArgumentException("No simulation action profile for this application.");
            return Array.AsReadOnly(actions);
        }
    }
}
