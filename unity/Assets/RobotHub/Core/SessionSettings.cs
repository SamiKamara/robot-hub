using System;
using System.Collections.Generic;

namespace RobotHub
{
    // Local preview preferences only. No credentials, transcripts, motion state or hardware defaults.
    public sealed class SessionSettings
    {
        readonly Dictionary<Tuple<string,string,Backend>, string> pace = new Dictionary<Tuple<string,string,Backend>, string>();
        static Tuple<string,string,Backend> Key(SessionContext context) =>
            Tuple.Create(context.RobotId, context.ApplicationId, context.Backend);
        public string Pace(SessionContext context) => pace.TryGetValue(Key(context), out var value) ? value : "normal";
        public void SetPace(SessionContext context, string value)
        {
            if (value != "slow" && value != "normal") throw new ArgumentException("Unknown preview pace.");
            pace[Key(context)] = value;
        }
    }
}
