using System;
using System.Collections.Generic;
using RobotHub.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RobotHub.Robots.Spot
{
    public sealed class SpotVisual : SimulationVisual
    {
        const float StandingHeight = .53f;
        const float ToeRadius = .035f;
        const float RouteDepth = -.73f;
        static readonly string[] stations = { "LEFT", "CENTER", "RIGHT" };

        readonly SpotSimulation adapter;
        readonly GameObject root;
        readonly Transform body;
        readonly List<Material> materials = new List<Material>();
        readonly MeshRenderer[] markers = new MeshRenderer[3];
        readonly Leg[] legs;
        readonly Material stationActive, stationIdle;

        public SpotVisual(Transform parent, SpotSimulation adapter)
        {
            this.adapter = adapter;
            root = new GameObject("Spot room simulation");
            root.transform.SetParent(parent, false);
            try
            {
                var floor = Paint(new Color(.21f, .27f, .32f), .12f);
                var route = Paint(new Color(.22f, .49f, .55f), .2f);
                stationIdle = Paint(new Color(.19f, .54f, .61f), .23f);
                stationActive = Paint(new Color(.32f, .86f, .88f), .25f);
                var shell = Paint(new Color(.96f, .66f, .14f), .4f);
                var polymer = Paint(new Color(.15f, .165f, .175f), .29f);

                float routeWidth = adapter.Room.Right - adapter.Room.Left;
                float midpoint = (adapter.Room.Left + adapter.Room.Right) / 2;
                Primitive("Floor", PrimitiveType.Cube, new Vector3(midpoint, -.035f, -.13f),
                    new Vector3(routeWidth + 1.65f, .07f, 2.1f), floor);
                Primitive("Route", PrimitiveType.Cube, new Vector3(midpoint, .006f, RouteDepth),
                    new Vector3(routeWidth, .009f, .017f), route);
                for (int i = 0; i < stations.Length; i++)
                {
                    string station = stations[i];
                    float x = adapter.Room.Position(station);
                    markers[i] = Primitive(station, PrimitiveType.Cylinder, new Vector3(x, .012f, RouteDepth),
                        new Vector3(.085f, .007f, .085f), stationIdle);
                    float labelDepth = station == "CENTER" ? -.97f : -.90f;
                    var label = Child(root.transform, station + " label", new Vector3(x, .035f, labelDepth));
                    label.localRotation = Quaternion.Euler(62, 0, 0);
                    var text = label.gameObject.AddComponent<TextMesh>();
                    text.text = station;
                    text.characterSize = .021f;
                    text.fontSize = 48;
                    text.anchor = TextAnchor.MiddleCenter;
                    text.color = new Color(.88f, .93f, .96f);
                }

                body = Child(root.transform, "Spot", Vector3.up * StandingHeight);
                body.localRotation = Quaternion.Euler(0, 180, 0);
                SetMesh(body, "body_0", polymer);
                SetMesh(body, "body_1", shell);
                legs = new[] {
                    new Leg(body, "front_left",  -1,  1, true,  shell, polymer),
                    new Leg(body, "front_right",  1,  1, false, shell, polymer),
                    new Leg(body, "rear_left",   -1, -1, false, shell, polymer),
                    new Leg(body, "rear_right",   1, -1, true,  shell, polymer)
                };
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        static Transform Child(Transform parent, string name, Vector3 localPosition)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = localPosition;
            return child;
        }

        Material Paint(Color color, float smoothness)
        {
            var material = new Material(Shader.Find("Standard")) { color = color };
            material.SetFloat("_Glossiness", smoothness);
            materials.Add(material);
            return material;
        }

        MeshRenderer Primitive(string name, PrimitiveType shape, Vector3 position, Vector3 scale, Material material)
        {
            var piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            piece.transform.SetParent(root.transform, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            var collider = piece.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            var renderer = piece.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        static void SetMesh(Transform parent, string name, Material material)
        {
            var meshes = Resources.LoadAll<Mesh>("SpotVisual/Meshes/" + name);
            if (meshes.Length != 1 || meshes[0].vertexCount == 0)
                throw new InvalidOperationException("Missing Spot visual mesh: " + name);
            var part = Child(parent, name, Vector3.zero).gameObject;
            part.AddComponent<MeshFilter>().sharedMesh = meshes[0];
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        public override Bounds Bounds => new Bounds(
            new Vector3((adapter.Room.Left + adapter.Room.Right) / 2, .26f, -.17f),
            new Vector3(adapter.Room.Right - adapter.Room.Left + 1f, .67f, 1.66f));
        public override Vector3 ViewDirection => new Vector3(.83f, .66f, -1.3f);
        public override bool GroundShadows => true;
        public override int RenderSamples => 4;
        public override float DisplayedMotionValue => body.localPosition.x + (body.localPosition.y - StandingHeight);
        internal Vector3 FootPosition(int index) => root.transform.InverseTransformPoint(legs[index].FootPosition);

        public override void Refresh()
        {
            body.localPosition = new Vector3(adapter.Position, StandingHeight + adapter.BodyOffset, 0);
            foreach (var leg in legs)
            {
                Vector2 track = FootTrack(leg.FirstPair);
                // The robot faces the viewer. Its local X points opposite the room's X.
                var target = new Vector3(leg.Stance.x + adapter.Position - track.x,
                    ToeRadius + track.y - body.localPosition.y, leg.Stance.y);
                leg.PlaceFoot(target);
            }
            string currentStation = adapter.Station;
            for (int i = 0; i < markers.Length; i++)
                markers[i].sharedMaterial = stations[i] == currentStation ? stationActive : stationIdle;
        }

        Vector2 FootTrack(bool firstPair)
        {
            var room = adapter.Room;
            float left = adapter.Position < room.Center ? room.Left : room.Center;
            float right = adapter.Position < room.Center ? room.Center : room.Right;
            float span = right - left;
            // Drive gait from the travelled distance. Every station has a full stance,
            // and pausing or stopping holds the current legs as well as the body's pose.
            int cycles = Mathf.Max(1, Mathf.RoundToInt(span / .19f));
            float progress = Mathf.InverseLerp(left + room.ArrivalTolerance, right - room.ArrivalTolerance,
                adapter.Position) * cycles;
            float cycle = Mathf.Floor(progress);
            float swing = Mathf.InverseLerp(firstPair ? .03f : .53f, firstPair ? .47f : .97f, progress - cycle);
            float lift = Mathf.Sin(Mathf.PI * swing);
            float footX = left + span / cycles * (cycle + Mathf.SmoothStep(0, 1, swing));
            return new Vector2(footX, .046f * lift * lift);
        }

        public override void Dispose()
        {
            Object.Destroy(root);
            foreach (var material in materials)
                Object.Destroy(material);
        }

        sealed class Leg
        {
            const float HipOffset = .1108f;
            const float ShinLength = .3365f;
            static readonly Vector3 kneeOffset = new Vector3(0, -.32f, .025f);
            static readonly float thighLength = kneeOffset.magnitude;
            static readonly float thighAngle = Mathf.Atan2(-kneeOffset.z, -kneeOffset.y);

            readonly int side;
            readonly Transform hip, thigh, shin;
            public Vector2 Stance { get; }
            public bool FirstPair { get; }
            public Vector3 FootPosition => shin.TransformPoint(Vector3.down * ShinLength);

            public Leg(Transform body, string name, int side, int end, bool firstPair, Material shell, Material polymer)
            {
                this.side = side;
                FirstPair = firstPair;
                Stance = new Vector2(side * .204f, end * .29785f + .015f);
                hip = Child(body, name + " hip joint", new Vector3(side * .055f, 0, end * .29785f));
                thigh = Child(hip, name + " thigh joint", new Vector3(side * HipOffset, 0, 0));
                shin = Child(thigh, name + " knee joint", kneeOffset);
                SetMesh(hip, name + "_hip", polymer);
                SetMesh(thigh, name + "_upper_leg_0", shell);
                SetMesh(thigh, name + "_upper_leg_1", polymer);
                SetMesh(shin, name + "_lower_leg", polymer);
            }

            public void PlaceFoot(Vector3 target)
            {
                Vector3 offset = target - hip.localPosition;
                float down = Mathf.Sqrt(Mathf.Max(0, offset.x * offset.x + offset.y * offset.y - HipOffset * HipOffset));
                float roll = Mathf.Atan2(offset.y, offset.x) - Mathf.Atan2(-down, side * HipOffset);
                float reachSquared = down * down + offset.z * offset.z;
                float kneeCosine = (reachSquared - thighLength * thighLength - ShinLength * ShinLength)
                    / (2 * thighLength * ShinLength);
                float bend = -Mathf.Acos(Mathf.Clamp(kneeCosine, -1, 1));
                float pitch = Mathf.Atan2(-offset.z, down)
                    - Mathf.Atan2(ShinLength * Mathf.Sin(bend), thighLength + ShinLength * Mathf.Cos(bend));
                hip.localRotation = Quaternion.AngleAxis(roll * Mathf.Rad2Deg, Vector3.forward);
                thigh.localRotation = Quaternion.AngleAxis((pitch - thighAngle) * Mathf.Rad2Deg, Vector3.right);
                shin.localRotation = Quaternion.AngleAxis((bend + thighAngle) * Mathf.Rad2Deg, Vector3.right);
            }
        }
    }
}
