using System;
using System.Collections.Generic;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub.Robots.Reachy
{
    // In-process simulated joint service. Values are visualization offsets, never hardware limits.
    public sealed class ReachySimulation : SimulatedAdapter
    {
        static readonly SimulationCommand[] commands = { new SimulationCommand("elbow-preset", "Show elbow preset") };
        public override IReadOnlyList<SimulationCommand> Commands => commands;
        public float ElbowDegrees { get; private set; }
        public override float MotionValue => ElbowDegrees;
        public override string Telemetry => $"Simulated elbow offset: {ElbowDegrees:F1}°\nPreset range: 0–45° (visualization only)";
        public ReachySimulation(SessionContext context) : base(context, "reachy") { }
        protected override bool CanStart(string command, out string reason)
        { reason = "Unknown Reachy preset."; return command == "elbow-preset"; }
        protected override void Begin(string command) { }
        protected override bool Advance(double seconds)
        {
            // Four-second authored triangle; explicit clock makes replay and cancellation deterministic.
            ElbowDegrees = (float)(45 * Math.Max(0, elapsed <= 2 ? elapsed / 2 : (4 - elapsed) / 2));
            return elapsed >= 4;
        }
    }

    public sealed class ReachyVisual : SimulationVisual
    {
        readonly GameObject root;
        readonly ReachySimulation adapter;
        readonly Transform left, right;
        readonly Quaternion leftRest, rightRest;
        Vector3 viewDirection = new Vector3(-1,.2f,0);
        public override Vector3 ViewDirection => viewDirection;
        public override float DisplayedMotionValue => Quaternion.Angle(leftRest,left.localRotation);
        public ReachyVisual(Transform parent, ReachySimulation adapter)
        {
            this.adapter = adapter;
            var prefab = Resources.Load<GameObject>("ReachyVisual/Prefabs/Reachy");
            if (prefab == null) throw new InvalidOperationException("Reachy visual asset is missing.");
            if(prefab.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                prefab.GetComponentsInChildren<ArticulationBody>(true).Length != 0)
                throw new InvalidOperationException("Reachy visual must remain isolated from source scripts and physics services.");
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                if(filter.sharedMesh==null) throw new InvalidOperationException("Reachy mesh reference is unresolved.");
            root = UnityEngine.Object.Instantiate(prefab, parent);
            root.name = "Reachy simulation visual";
            foreach (var item in root.GetComponentsInChildren<Transform>())
            {
                if (item.name == "Left Elbow Pitch") left = item;
                if (item.name == "Right Elbow Pitch") right = item;
                if (item.name == "Right Camera") viewDirection = new Vector3(item.forward.x,.2f,item.forward.z).normalized;
            }
            if (left == null || right == null) { UnityEngine.Object.Destroy(root); throw new InvalidOperationException("Reachy elbow hierarchy missing."); }
            leftRest = left.localRotation; rightRest = right.localRotation;
            if (root.GetComponentsInChildren<Renderer>().Length == 0) throw new InvalidOperationException("Reachy has no renderers.");
        }
        public override Bounds Bounds
        {
            get
            {
                var renderers = root.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                return bounds;
            }
        }
        public override void Refresh()
        {
            left.localRotation = leftRest * Quaternion.AngleAxis(adapter.ElbowDegrees, Vector3.right);
            right.localRotation = rightRest * Quaternion.AngleAxis(adapter.ElbowDegrees, Vector3.right);
        }
        public override void Dispose() { if (root != null) UnityEngine.Object.Destroy(root); }
    }
}
