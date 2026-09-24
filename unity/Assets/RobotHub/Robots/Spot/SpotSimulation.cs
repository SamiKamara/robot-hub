using System;
using System.Collections.Generic;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub.Robots.Spot
{
    public sealed class SpotSimulation : SimulatedAdapter, IPaceControl
    {
        static readonly SimulationCommand[] commands = {
            new SimulationCommand("left", "Go to LEFT"), new SimulationCommand("center", "Go to CENTER"),
            new SimulationCommand("right", "Go to RIGHT"), new SimulationCommand("body-demo", "Body-motion preview") };
        public override IReadOnlyList<SimulationCommand> Commands => commands;
        public float Position { get; private set; }
        public float BodyOffset { get; private set; }
        public float Pace { get; private set; } = .7f;
        float target;
        public override float MotionValue => Position + BodyOffset;
        public override string Telemetry => $"Simulated position: {Position:F2} m\nBody offset: {BodyOffset:F2} m · Pace: {Pace:F2} m/s\nStation: {(Math.Abs(Position) < .001 ? "CENTER" : Math.Abs(Position + 2) < .001 ? "LEFT" : Math.Abs(Position - 2) < .001 ? "RIGHT" : "between stations")}";
        public SpotSimulation(SessionContext context) : base(context, "spot") { }
        public bool SetPace(string level)
        {
            if (!Accepting) return false;
            if (level != "slow" && level != "normal") return false;
            Pace = level == "slow" ? .35f : .7f; return true;
        }
        protected override bool CanStart(string command, out string reason)
        {
            reason = "Unknown Spot preview action.";
            if (command == "left" || command == "center" || command == "right") return true;
            if (command == "body-demo")
            {
                reason = "Body preview requires CENTER and a neutral body. Move to CENTER first.";
                return Math.Abs(Position) < .001 && Math.Abs(BodyOffset) < .001;
            }
            return false;
        }
        protected override void Begin(string command) { target = command == "left" ? -2 : command == "right" ? 2 : 0; }
        protected override bool Advance(double seconds)
        {
            if (activeCommand == "body-demo")
            {
                BodyOffset = elapsed >= 3 ? 0 : (float)(-.15 * Math.Sin(elapsed / 3 * Math.PI));
                return elapsed >= 3;
            }
            Position = Mathf.MoveTowards(Position, target, Pace * (float)seconds);
            return Position == target;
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
                float x = id == "LEFT" ? -2 : id == "RIGHT" ? 2 : 0;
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
