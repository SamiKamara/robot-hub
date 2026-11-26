using System;
using System.Collections.Generic;

namespace RobotHub.Robots.Spot
{
    // Authored simulation geometry only. Never a calibration or physical speed limit.
    public sealed class SpotRoom
    {
        public const string Frame = "simulation-room-x-right-y-up-z-forward";
        public const string Revision = "spot-room-v2";
        public readonly float Left, Center, Right, ArrivalTolerance;
        public readonly double LegTimeout;
        readonly HashSet<string> routes;
        public bool Validated { get; }
        public bool HardwareValidated => false;
        public SpotRoom(float left=-.40f, float center=0, float right=.40f, float tolerance=.02f,
            double legTimeout=15, IEnumerable<string> allowedRoutes=null)
        {
            Left=left; Center=center; Right=right; ArrivalTolerance=tolerance; LegTimeout=legTimeout;
            routes=new HashSet<string>(allowedRoutes ?? new[]{"LEFT>CENTER","CENTER>LEFT","CENTER>RIGHT","RIGHT>CENTER"});
            Validated=Finite(left) && Finite(center) && Finite(right) && Finite(tolerance) &&
                center==0 && left>=-2.4f && left<=-.40f && right>=.40f && right<=2.4f &&
                tolerance>0 && tolerance<=.05f && !double.IsNaN(legTimeout) && !double.IsInfinity(legTimeout) &&
                legTimeout>=1 && legTimeout<=30;
            foreach(var route in routes)
                if(route!="LEFT>CENTER" && route!="CENTER>LEFT" && route!="CENTER>RIGHT" && route!="RIGHT>CENTER") Validated=false;
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        public static bool IsStation(string id) => id=="LEFT" || id=="CENTER" || id=="RIGHT";
        public float Position(string id) => id=="LEFT" ? Left : id=="CENTER" ? Center : id=="RIGHT" ? Right : throw new ArgumentException("Unknown station.");
        public string Station(float x)
        {
            if(!Validated || !Finite(x)) return null;
            foreach(var id in new[]{"LEFT","CENTER","RIGHT"}) if(Math.Abs(x-Position(id))<=ArrivalTolerance) return id;
            return null;
        }
        public bool Allows(string from,string to) => Validated && IsStation(from) && IsStation(to) && (from==to || routes.Contains(from+">"+to));
        public string[] Path(string from,string to)
        {
            if(!Validated || !IsStation(from) || !IsStation(to)) return null;
            if(Allows(from,to)) return new[]{to};
            if(Allows(from,"CENTER") && Allows("CENTER",to)) return new[]{"CENTER",to};
            return null;
        }
    }
}
