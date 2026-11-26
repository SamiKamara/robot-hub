using System;
using System.Collections.Generic;
using RobotHub.Simulation;
using RobotHub.Applications.Spot;
using UnityEngine;

namespace RobotHub.Robots.Spot
{
    public sealed class SpotSimulation : SimulatedAdapter, IPaceControl, IWalkingSession, ISequencedSimulation
    {
        static readonly SimulationCommand[] commands = {
            new SimulationCommand("left", "Go to LEFT"), new SimulationCommand("center", "Go to CENTER"),
            new SimulationCommand("right", "Go to RIGHT"), new SimulationCommand("walk-1", "Walk 1 round"),
            new SimulationCommand("walk-2", "Walk 2 rounds"), new SimulationCommand("walk-3", "Walk 3 rounds"),
            new SimulationCommand("body-demo", "Single push-up-like preview"),
            new SimulationCommand("pushups-1", "Demonstrate 1 robot repetition"),
            new SimulationCommand("pushups-2", "Demonstrate 2 robot repetitions"),
            new SimulationCommand("pushups-3", "Demonstrate 3 robot repetitions"),
            new SimulationCommand("celebrate", "Brief body celebration") };
        public override IReadOnlyList<SimulationCommand> Commands => commands;
        public SpotRoom Room { get; }
        public float Position { get; private set; }
        public float BodyOffset { get; private set; }
        public const float NormalPace = .15f;
        public const float SlowPace = .08f;
        public float Pace { get; private set; } = NormalPace;
        public bool Localized { get; private set; } = true;
        public int CompletedRounds { get; private set; }
        public int RequestedRounds { get; private set; }
        public int CompletedRepetitions { get; private set; }
        public int RequestedRepetitions { get; private set; }
        public bool WaitingForAnnouncement => waitingForAnnouncement && Accepting &&
            (State==ActivityState.Executing || State==ActivityState.Paused);
        public string StepAnnouncement => WaitingForAnnouncement ? stepAnnouncement : null;
        public string Destination => (State==ActivityState.Executing || State==ActivityState.Paused) && route!=null && leg<route.Length ? route[leg] : null;
        public string Station => Localized ? Room.Station(Position) : null;
        string[] route;
        string routeOrigin, heldFrom, heldTo, stepAnnouncement;
        float heldCoordinate;
        int leg;
        double legElapsed, bodyElapsed;
        bool announcementsEnabled, waitingForAnnouncement, recoveringBody;
        SpotBodyRoutine bodyRoutine;
        public override float MotionValue => Position + BodyOffset;
        public override string Telemetry => $"Simulated position: {Position:F2} m · Station: {(Localized ? Station ?? "between stations" : "unlocalized")}\n"+
            $"Body offset: {BodyOffset:F2} m · Pace: {Pace:F2} m/s\n"+
            $"Next: {Destination ?? "none"} · Rounds: {CompletedRounds}/{RequestedRounds}\n"+
            $"Robot-demonstrated repetitions: {CompletedRepetitions}/{RequestedRepetitions} · {SpotBodyCatalog.Revision}\n"+
            (WaitingForAnnouncement ? "Waiting for spoken step announcement; pose held\n" : "")+
            "One round: CENTER > LEFT > CENTER > RIGHT > CENTER\n"+
            $"Room: {SpotRoom.Revision} · Localized: {Localized} · Simulation only";
        public SpotSimulation(SessionContext context,SpotRoom room=null) : base(context, "spot") { Room=room ?? new SpotRoom(); }
        public void InvalidateLocalization() { Localized=false; }
        public void EnableStepAnnouncements() { announcementsEnabled=true; }
        public bool ReleaseAnnouncedStep()
        {
            if(!WaitingForAnnouncement || State!=ActivityState.Executing) return false;
            if(!ReadyToContinue(out var reason)) { Fail(reason); return false; }
            waitingForAnnouncement=false; stepAnnouncement=null; return true;
        }
        public bool SetPace(string level)
        {
            if (!Accepting || !Localized || !Room.Validated || (level != "slow" && level != "normal")) return false;
            Pace = level == "slow" ? SlowPace : NormalPace; return true;
        }
        protected override bool ReadyToContinue(out string reason)
        {
            reason="Room/localization invalidated. Pose held; start a new simulation.";
            return Localized && Room.Validated;
        }
        protected override bool CanStart(string command, out string reason)
        {
            if(!ReadyToContinue(out reason)) return false;
            reason="Body routines and rounds require CENTER with neutral body. A held route or body pose needs explicit station recovery.";
            if(command=="left" || command=="center" || command=="right")
            {
                string target=command.ToUpperInvariant();
                if(Station!=null) return (BodyOffset==0 || Station=="CENTER") && Room.Path(Station,target)!=null;
                return BodyOffset==0 && HasHeldRoute() && Room.Path(heldTo,target)!=null;
            }
            if(BodyOffset!=0 || Station==null) return false;
            if(SpotBodyCatalog.Find(command)!=null) return Station=="CENTER";
            if(command=="walk-1" || command=="walk-2" || command=="walk-3")
                return Station=="CENTER" && Room.Allows("CENTER","LEFT") && Room.Allows("LEFT","CENTER") &&
                    Room.Allows("CENTER","RIGHT") && Room.Allows("RIGHT","CENTER");
            reason="Unknown Spot action."; return false;
        }
        protected override void Begin(string command)
        {
            leg=0; legElapsed=0; bodyElapsed=0; CompletedRounds=0; RequestedRounds=0;
            CompletedRepetitions=0; RequestedRepetitions=0; route=null;
            waitingForAnnouncement=false; stepAnnouncement=null; recoveringBody=false;
            bodyRoutine=SpotBodyCatalog.Find(command);
            if(bodyRoutine!=null)
            {
                RequestedRepetitions=bodyRoutine.Repetitions;
                AnnounceBodyStep(); return;
            }
            if(command.StartsWith("walk-",StringComparison.Ordinal))
            {
                RequestedRounds=command[5]-'0'; route=SpotWalkingCatalog.Sequence(RequestedRounds); routeOrigin=Station;
            }
            else if(Station!=null) { routeOrigin=Station; route=Room.Path(Station,command.ToUpperInvariant()); }
            else
            {
                routeOrigin=heldFrom;
                var follow=Room.Path(heldTo,command.ToUpperInvariant());
                var recovery=new List<string>{heldTo};
                if(follow.Length>1 || follow[0]!=heldTo) recovery.AddRange(follow);
                route=recovery.ToArray();
            }
            heldFrom=heldTo=null;
            recoveringBody=BodyOffset!=0;
            if(recoveringBody) Announce("Returning the simulated robot body to neutral before station travel.");
            else AnnounceRouteLeg();
        }
        protected override bool Advance(double seconds)
        {
            if(WaitingForAnnouncement) return false;
            if(recoveringBody)
            {
                BodyOffset=Mathf.MoveTowards(BodyOffset,0,SpotBodyCatalog.NeutralRecoveryRate*(float)seconds);
                if(BodyOffset!=0) return false;
                recoveringBody=false; AnnounceRouteLeg(); return false;
            }
            if(bodyRoutine!=null) return AdvanceBody(seconds);
            legElapsed+=seconds;
            if(legElapsed>Room.LegTimeout) { Fail("Simulated route timed out. Pose held; start a new simulation."); return false; }
            float target=Room.Position(route[leg]);
            Position = Mathf.MoveTowards(Position,target,Pace*(float)seconds);
            // Arrival is checked against simulated pose, not a duration-based success timer.
            if(Math.Abs(Position-target)>Room.ArrivalTolerance) return false;
            // Keep actual pose; the next leg begins here (no teleport to a waypoint).
            leg++; legElapsed=0;
            if(RequestedRounds>0 && leg%SpotWalkingCatalog.Round.Count==0) CompletedRounds++;
            if(leg==route.Length) return true;
            AnnounceRouteLeg(); return false;
        }
        bool AdvanceBody(double seconds)
        {
            bodyElapsed+=seconds;
            if(!bodyRoutine.IsPushup)
            {
                BodyOffset=SpotBodyCatalog.CelebrationOffset(bodyElapsed);
                return bodyElapsed>=bodyRoutine.Duration;
            }
            while(bodyElapsed>=SpotBodyCatalog.RepetitionDuration)
            {
                bodyElapsed-=SpotBodyCatalog.RepetitionDuration; CompletedRepetitions++; BodyOffset=0;
                if(CompletedRepetitions==RequestedRepetitions) { bodyElapsed=0; return true; }
                if(announcementsEnabled) { bodyElapsed=0; AnnounceBodyStep(); return false; }
            }
            BodyOffset=SpotBodyCatalog.PushupOffset(bodyElapsed); return false;
        }
        void Announce(string text)
        {
            waitingForAnnouncement=announcementsEnabled;
            stepAnnouncement=announcementsEnabled ? text : null;
        }
        void AnnounceBodyStep()
        {
            Announce(bodyRoutine.IsPushup
                ? "Demonstrating robot push-up-like repetition "+(CompletedRepetitions+1)+" of "+RequestedRepetitions+": lower and raise the body."
                : "A brief simulated body celebration at CENTER, then neutral.");
        }
        void AnnounceRouteLeg() { Announce("Moving to "+route[leg]+" along the configured simulated route."); }
        bool HasHeldRoute()
        {
            if(heldFrom==null || heldTo==null || !Room.Allows(heldFrom,heldTo) || Position!=heldCoordinate) return false;
            float first=Room.Position(heldFrom),last=Room.Position(heldTo);
            return Position>=Math.Min(first,last)-Room.ArrivalTolerance && Position<=Math.Max(first,last)+Room.ArrivalTolerance;
        }
        protected override void OnSkip()
        {
            if(route!=null && leg<route.Length && Station==null)
            {
                heldFrom=leg==0 ? routeOrigin : route[leg-1]; heldTo=route[leg]; heldCoordinate=Position;
            }
            else if(route!=null || !HasHeldRoute()) heldFrom=heldTo=null;
            route=null; bodyRoutine=null; recoveringBody=false; waitingForAnnouncement=false; stepAnnouncement=null;
            legElapsed=bodyElapsed=0;
        }
    }

}
