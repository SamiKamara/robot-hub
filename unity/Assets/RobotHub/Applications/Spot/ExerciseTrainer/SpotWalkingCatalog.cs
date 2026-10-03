using System.Collections.Generic;

namespace RobotHub.Applications.Spot
{
    // Trainer-authored route sequence. The robot provider validates and executes each leg.
    public static class SpotWalkingCatalog
    {
        public const int MaxRounds=3;
        public const string StartStation="CENTER";
        public static readonly IReadOnlyList<string> Round=System.Array.AsReadOnly(new[]{"LEFT","CENTER","RIGHT","CENTER"});
        public static string[] Sequence(int count)
        {
            if(count<1 || count>MaxRounds) throw new System.ArgumentOutOfRangeException(nameof(count));
            var result=new List<string>();
            for(int i=0;i<count;i++) result.AddRange(Round);
            return result.ToArray();
        }
    }
}
