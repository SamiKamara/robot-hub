using System;
using System.Collections.Generic;
using System.Linq;
using RobotHub.Applications.Reachy;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub.Robots.Reachy
{
    // In-process simulated joint service. Values are visualization offsets, never hardware limits.
    public sealed class ReachySimulation : SimulatedAdapter, IExerciseSession
    {
        static readonly SimulationCommand[] commands = ReachyExerciseCatalog.All.Select(x=>new SimulationCommand(x.Id,x.Label))
            .Concat(new[]{new SimulationCommand("repeat_last","Repeat last completed exercise")}).ToArray();
        public override IReadOnlyList<SimulationCommand> Commands => commands;
        public ReachyPose Pose { get; private set; }
        public string LastCompletedExerciseId { get; private set; }
        ReachyExercise current;
        public float ElbowDegrees => Pose.LeftElbow;
        public override float MotionValue => Pose.Magnitude;
        public override string Telemetry => $"Simulated exercise: {current?.Label ?? "none"}\nOffset from relaxed pose: {MotionValue:F1}° · arms down at rest\nLast repeatable exercise: {LastCompletedExerciseId ?? "none"}\nVisualization only; physical motions unqualified";
        public ReachySimulation(SessionContext context) : base(context, "reachy") { }
        protected override bool CanStart(string command, out string reason)
        {
            reason="Unknown exercise or no completed exercise to repeat.";
            var id=command=="repeat_last" ? LastCompletedExerciseId : command;
            return ReachyExerciseCatalog.Find(id)!=null;
        }
        protected override void Begin(string command)
        { current=ReachyExerciseCatalog.Find(command=="repeat_last" ? LastCompletedExerciseId : command); }
        protected override bool Advance(double seconds)
        {
            Pose=current.At(elapsed);
            bool completed=elapsed>=current.Duration;
            if(completed && current.RepeatEligible) LastCompletedExerciseId=current.Id;
            return completed;
        }
    }

    public sealed class ReachyVisual : SimulationVisual
    {
        readonly GameObject root;
        readonly ReachySimulation adapter;
        readonly Transform[] joints=new Transform[6];
        readonly Quaternion[] rests=new Quaternion[6];
        static readonly string[] jointNames={"Left Elbow Pitch","Right Elbow Pitch","Left Shoulder Pitch","Right Shoulder Pitch","Left Shoulder Roll","Right Shoulder Roll"};
        Vector3 viewDirection = new Vector3(-1,.2f,0);
        public override Vector3 ViewDirection => viewDirection;
        public override float DisplayedMotionValue => (float)Math.Sqrt(joints.Select((joint,i)=>Math.Pow(Quaternion.Angle(rests[i],joint.localRotation),2)).Sum()/2);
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
                int joint=Array.IndexOf(jointNames,item.name); if(joint>=0) joints[joint]=item;
                if (item.name == "Right Camera") viewDirection = new Vector3(item.forward.x,.2f,item.forward.z).normalized;
            }
            if (joints.Any(j=>j==null)) { UnityEngine.Object.Destroy(root); throw new InvalidOperationException("Reachy elbow hierarchy missing."); }
            // App-authored relaxed baseline, separate from the imported bind T-pose.
            // Longitudinal forearm orientation makes elbow flexion point forward.
            joints[4].localRotation*=Quaternion.AngleAxis(75,Vector3.right);
            joints[5].localRotation*=Quaternion.AngleAxis(75,Vector3.right);
            joints[0].localRotation*=Quaternion.AngleAxis(-90,Vector3.up);
            joints[1].localRotation*=Quaternion.AngleAxis(90,Vector3.forward);
            joints[0].localRotation*=Quaternion.AngleAxis(10,Vector3.right);
            joints[1].localRotation*=Quaternion.AngleAxis(10,Vector3.right);
            for(int i=0;i<joints.Length;i++) rests[i]=joints[i].localRotation;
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
            var values=adapter.Pose.Values;
            // Offsets are relative to the relaxed baseline, not the imported T-pose.
            // With arms down, shoulder pitch local X rotates forward about the
            // body's lateral axis. Signs mirror across the two imported frames.
            for(int i=0;i<joints.Length;i++)
                joints[i].localRotation=rests[i]*Quaternion.AngleAxis(i==5 || i==2 ? -values[i] : values[i],Vector3.right);
        }
        public override void Dispose() { if (root != null) UnityEngine.Object.Destroy(root); }
    }
}
