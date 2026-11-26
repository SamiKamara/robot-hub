using System;
using System.Collections.Generic;

namespace RobotHub.Applications.Spot
{
    public sealed class SpotBodyRoutine
    {
        public readonly string Id, Label, Description;
        public readonly int Repetitions;
        public readonly double Duration;
        public bool HardwareValidated => false;
        public bool IsPushup => Repetitions > 0;
        internal SpotBodyRoutine(string id,string label,string description,int repetitions,double duration)
        { Id=id; Label=label; Description=description; Repetitions=repetitions; Duration=duration; }
    }

    // App-authored schematic offsets, never motor targets, balance/contact proof,
    // human repetition counts or physical safety limits. No choreography is reused.
    public static class SpotBodyCatalog
    {
        public const string Revision="spot-body-preview-v2";
        public const int MaxRepetitions=3;
        public const float PushupDepth=-.05f;
        public const float PushupHeightRate=.02f;
        public const double RepetitionDuration=-2.0 * PushupDepth / PushupHeightRate;
        public const double CelebrationDuration=2.4;
        public const float CelebrationHeight=.04f;
        public const float NeutralRecoveryRate=.1f;
        public const string Authorship="Robot Hub thesis implementation: authored kinematic body preview; no vendor choreography reused.";
        public static readonly IReadOnlyList<SpotBodyRoutine> All=Array.AsReadOnly(new[]{
            Pushup(1),Pushup(2),Pushup(3),
            new SpotBodyRoutine("celebrate","Brief body celebration",
                "Two small authored upward body gestures at CENTER, then neutral; simulation only.",0,CelebrationDuration)});
        static SpotBodyRoutine Pushup(int count) => new SpotBodyRoutine("pushups-"+count,
            "Demonstrate "+count+" push-up-like robot repetition"+(count==1?"":"s"),
            "Lower and raise the simulated robot body once per repetition at CENTER. Counts describe robot demonstrations, never observed human exercise.",
            count,count*RepetitionDuration);
        public static SpotBodyRoutine Find(string id)
        {
            if(id=="body-demo") return All[0]; // Retained P02 single-repetition preview command.
            foreach(var entry in All) if(entry.Id==id) return entry;
            return null;
        }
        public static string CommandFor(int count)
        {
            if(count<1 || count>MaxRepetitions) throw new ArgumentOutOfRangeException(nameof(count));
            return "pushups-"+count;
        }
        public static float PushupOffset(double repetitionSeconds)
        {
            if(!Finite(repetitionSeconds)) throw new ArgumentOutOfRangeException(nameof(repetitionSeconds));
            if(repetitionSeconds<=0 || repetitionSeconds>=RepetitionDuration) return 0;
            return -(float)(PushupHeightRate*Math.Min(repetitionSeconds,RepetitionDuration-repetitionSeconds));
        }
        public static float CelebrationOffset(double seconds)
        {
            if(!Finite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            if(seconds<=0 || seconds>=CelebrationDuration) return 0;
            double cycle=seconds%(CelebrationDuration/2);
            return (float)(CelebrationHeight*Math.Sin(Math.PI*cycle/(CelebrationDuration/2)));
        }
        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
