using System;
using System.Collections.Generic;
using RobotHub.Simulation;
using RobotHub.Applications.Spot;
using UnityEngine;

namespace RobotHub.Robots.Spot
{
    public sealed class SpotSimulation : SimulatedAdapter, IPaceControl, IWalkingSession
    {
        static readonly SimulationCommand[] commands = {
            new SimulationCommand("left", "Go to LEFT"), new SimulationCommand("center", "Go to CENTER"),
            new SimulationCommand("right", "Go to RIGHT"), new SimulationCommand("walk-1", "Walk 1 round"),
            new SimulationCommand("walk-2", "Walk 2 rounds"), new SimulationCommand("walk-3", "Walk 3 rounds"),
            new SimulationCommand("body-demo", "Body-motion preview") };
        public override IReadOnlyList<SimulationCommand> Commands => commands;
        public SpotRoom Room { get; }
        public float Position { get; private set; }
        public float BodyOffset { get; private set; }
        public float Pace { get; private set; } = .7f;
        public bool Localized { get; private set; } = true;
        public int CompletedRounds { get; private set; }
        public int RequestedRounds { get; private set; }
        public string Destination => (State==ActivityState.Executing || State==ActivityState.Paused) && route!=null && leg<route.Length ? route[leg] : null;
        public string Station => Localized ? Room.Station(Position) : null;
        string[] route;
        int leg;
        double legElapsed;
        public override float MotionValue => Position + BodyOffset;
        public override string Telemetry => $"Simulated position: {Position:F2} m · Station: {(Localized ? Station ?? "between stations" : "unlocalized")}\n"+
            $"Body offset: {BodyOffset:F2} m · Pace: {Pace:F2} m/s\n"+
            $"Next: {Destination ?? "none"} · Rounds: {CompletedRounds}/{RequestedRounds}\n"+
            "One round: CENTER > LEFT > CENTER > RIGHT > CENTER\n"+
            $"Room: {SpotRoom.Revision} · Localized: {Localized} · Simulation only";
        public SpotSimulation(SessionContext context,SpotRoom room=null) : base(context, "spot") { Room=room ?? new SpotRoom(); }
        public void InvalidateLocalization() { Localized=false; }
        public bool SetPace(string level)
        {
            if (!Accepting || !Localized || !Room.Validated || (level != "slow" && level != "normal")) return false;
            Pace = level == "slow" ? .35f : .7f; return true;
        }
        protected override bool ReadyToContinue(out string reason)
        {
            reason="Room/localization invalidated. Pose held; start a new simulation.";
            return Localized && Room.Validated;
        }
        protected override bool CanStart(string command, out string reason)
        {
            if(!ReadyToContinue(out reason)) return false;
            reason="Action requires a localized station and neutral body; rounds start at CENTER.";
            if(Math.Abs(BodyOffset)>.001 || Station==null) return false;
            if(command=="body-demo") return Station=="CENTER";
            if(command=="left" || command=="center" || command=="right") return Room.Path(Station,command.ToUpperInvariant())!=null;
            if(command=="walk-1" || command=="walk-2" || command=="walk-3")
                return Station=="CENTER" && Room.Allows("CENTER","LEFT") && Room.Allows("LEFT","CENTER") &&
                    Room.Allows("CENTER","RIGHT") && Room.Allows("RIGHT","CENTER");
            reason="Unknown Spot action."; return false;
        }
        protected override void Begin(string command)
        {
            leg=0; legElapsed=0; CompletedRounds=0; RequestedRounds=0; route=null;
            if(command=="body-demo") return;
            if(command.StartsWith("walk-",StringComparison.Ordinal))
            {
                RequestedRounds=command[5]-'0'; route=SpotWalkingCatalog.Sequence(RequestedRounds);
            }
            else route=Room.Path(Station,command.ToUpperInvariant());
        }
        protected override bool Advance(double seconds)
        {
            if (activeCommand == "body-demo")
            {
                BodyOffset = elapsed >= 3 ? 0 : (float)(-.15 * Math.Sin(elapsed / 3 * Math.PI));
                return elapsed >= 3;
            }
            legElapsed+=seconds;
            if(legElapsed>Room.LegTimeout) { Fail("Simulated route timed out. Pose held; start a new simulation."); return false; }
            float target=Room.Position(route[leg]);
            Position = Mathf.MoveTowards(Position,target,Pace*(float)seconds);
            // Arrival is checked against simulated pose, not a duration-based success timer.
            if(Math.Abs(Position-target)>Room.ArrivalTolerance) return false;
            // Keep actual pose; the next leg begins here (no teleport to a waypoint).
            leg++; legElapsed=0;
            if(RequestedRounds>0 && leg%SpotWalkingCatalog.Round.Count==0) CompletedRounds++;
            return leg==route.Length;
        }
    }

    public sealed class SpotVisual : SimulationVisual
    {
        readonly GameObject root, body;
        readonly Transform[] legs = new Transform[4];
        readonly SpotSimulation adapter;
        readonly List<Material> materials = new List<Material>();
        public SpotVisual(Transform parent, SpotSimulation adapter)
        {
            this.adapter = adapter;
            root = new GameObject("Spot room simulation"); root.transform.SetParent(parent, false);
            Make("Floor", PrimitiveType.Cube, new Vector3(0,-.08f,0), new Vector3(6,.1f,3), new Color(.16f,.22f,.26f), root.transform);
            Make("Rear wall", PrimitiveType.Cube, new Vector3(0,.45f,1.5f), new Vector3(6,1,.08f), new Color(.2f,.29f,.33f), root.transform);
            foreach (var id in new[] { "LEFT", "CENTER", "RIGHT" })
            {
                float x = adapter.Room.Position(id);
                Make(id, PrimitiveType.Cylinder, new Vector3(x,0,0), new Vector3(.6f,.01f,.6f), new Color(.18f,.65f,.73f), root.transform);
                var label = new GameObject(id + " label"); label.transform.SetParent(root.transform);
                label.transform.localPosition = new Vector3(x,.03f,-.7f);
                label.transform.localRotation = Quaternion.Euler(60,0,0);
                var text = label.AddComponent<TextMesh>(); text.text = id; text.characterSize = .09f;
                text.fontSize = 40; text.anchor = TextAnchor.MiddleCenter; text.color = Color.white;
            }
            Make("Route", PrimitiveType.Cube, new Vector3(0,-.005f,0), new Vector3(4,.015f,.045f), new Color(.2f,.7f,.8f), root.transform);
            body = new GameObject("Spot kinematic representation"); body.transform.SetParent(root.transform);
            Make("Body", PrimitiveType.Cube, new Vector3(0,.6f,0), new Vector3(.8f,.26f,.4f), new Color(.95f,.72f,.08f), body.transform);
            Make("Head", PrimitiveType.Cube, new Vector3(.42f,.61f,0), new Vector3(.16f,.2f,.35f), new Color(.12f,.14f,.16f), body.transform);
            for (int i=0;i<4;i++)
            {
                var leg = Make("Leg "+i, PrimitiveType.Cube, new Vector3(i<2?-.27f:.27f,.29f,i%2==0?-.24f:.24f),
                    new Vector3(.09f,.48f,.09f), new Color(.22f,.25f,.27f), body.transform);
                legs[i] = leg.transform;
            }
        }
        GameObject Make(string name, PrimitiveType type, Vector3 position, Vector3 scale, Color color, Transform parent)
        {
            var obj = GameObject.CreatePrimitive(type); obj.name = name; obj.transform.SetParent(parent,false);
            obj.transform.localPosition = position; obj.transform.localScale = scale;
            UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
            var material = new Material(Shader.Find("Standard")); material.color = color; materials.Add(material);
            obj.GetComponent<Renderer>().sharedMaterial = material; return obj;
        }
        public override Bounds Bounds => new Bounds(new Vector3(0,.55f,0),new Vector3(6,1.4f,3));
        public override float DisplayedMotionValue => body.transform.localPosition.x + body.transform.localPosition.y;
        public override void Refresh()
        {
            body.transform.localPosition = new Vector3(adapter.Position, adapter.BodyOffset,0);
            // Feet are schematic. This is not a gait/balance or contact simulation.
            for(int i=0;i<4;i++)
            {
                legs[i].localRotation = Quaternion.Euler(0,0, Mathf.Sin(adapter.Position*10+i%2*Mathf.PI)*12);
                var position = legs[i].localPosition; position.y = .29f-adapter.BodyOffset*.5f; legs[i].localPosition = position;
                var scale = legs[i].localScale; scale.y = .48f+adapter.BodyOffset; legs[i].localScale = scale;
            }
        }
        public override void Dispose()
        {
            UnityEngine.Object.Destroy(root);
            foreach(var material in materials) UnityEngine.Object.Destroy(material);
        }
    }
}
