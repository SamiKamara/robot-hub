using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RobotHub.Editor
{
    public static class HubTasks
    {
        const string ScenePath = "Assets/RobotHub/Scenes/Hub.unity";
        public static void AuditAllArmAxes()
        {
            var root=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("ReachyVisual/Prefabs/Reachy"));
            foreach(string side in new[]{"Left","Right"}) foreach(string joint in new[]{"Shoulder Pitch","Shoulder Roll","Elbow Pitch"})
            {
                Transform pivot=null,elbow=null,wrist=null;
                foreach(var t in root.GetComponentsInChildren<Transform>())
                { if(t.name==side+" "+joint) pivot=t; if(t.name==side+" Elbow Pitch") elbow=t; if(t.name==side+" Wrist Pitch") wrist=t; }
                var rest=pivot.localRotation; var e=elbow.position; var w=wrist.position;
                foreach(var axis in new[]{Vector3.right,Vector3.up,Vector3.forward})
                {
                    pivot.localRotation=rest*Quaternion.AngleAxis(30,axis);
                    Debug.Log("ARM_AXIS "+side+" "+joint+" local="+axis+" world="+pivot.TransformDirection(axis).ToString("F4")+" elbow="+(elbow.position-e).ToString("F4")+" wrist="+(wrist.position-w).ToString("F4"));
                    pivot.localRotation=rest;
                }
            }
            UnityEngine.Object.DestroyImmediate(root);
        }
        public static void AuditShoulderAxes()
        {
            var root=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("ReachyVisual/Prefabs/Reachy"));
            foreach(string side in new[]{"Left","Right"})
            {
                Transform roll=null,elbow=null;
                foreach(var t in root.GetComponentsInChildren<Transform>())
                { if(t.name==side+" Shoulder Roll") roll=t; if(t.name==side+" Elbow Pitch") elbow=t; }
                var rest=roll.localRotation; var origin=elbow.position;
                foreach(var axis in new[]{Vector3.right,Vector3.up,Vector3.forward})
                {
                    roll.localRotation=rest*Quaternion.AngleAxis(30,axis);
                    Debug.Log("SHOULDER_AXIS "+side+" local="+axis+" world="+(roll.TransformDirection(axis)).ToString("F4")+" elbow_delta="+(elbow.position-origin).ToString("F4"));
                    roll.localRotation=rest;
                }
            }
            UnityEngine.Object.DestroyImmediate(root);
        }
        public static void AuditReachyVisual()
        {
            var prefab = Resources.Load<GameObject>("ReachyVisual/Prefabs/Reachy");
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                Debug.Log("MESH_REF " + filter.name + " -> " + (filter.sharedMesh == null ? "MISSING" : filter.sharedMesh.name));
            foreach(var asset in AssetDatabase.LoadAllAssetsAtPath("Assets/RobotHub/ThirdParty/ReachySimulator/Resources/ReachyVisual/Meshes/reachy_articulations_ready.fbx"))
                if(asset is Mesh && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset,out string guid,out long id))
                    Debug.Log("MESH_ASSET " + asset.name + " -> " + id);
        }
        [Serializable] sealed class SpotPreviewReference
        {
            public StationValues stations;
            public BodyValues body;
            [Serializable] public sealed class StationValues
            {
                public string default_pace;
                public float preferred_leg, slow_speed, max_speed;
            }
            [Serializable] public sealed class BodyValues { public float lower_height, height_rate; }
        }

        static void CheckSpotPreviewDefaults()
        {
            var profile = JsonUtility.FromJson<SpotPreviewReference>(File.ReadAllText("../bridges/trainer-spot.example.json"));
            var room = new Robots.Spot.SpotRoom();
            if (profile.stations.default_pace != "normal" || room.Left != -profile.stations.preferred_leg ||
                room.Right != profile.stations.preferred_leg || Robots.Spot.SpotSimulation.NormalPace != profile.stations.max_speed ||
                Robots.Spot.SpotSimulation.SlowPace != profile.stations.slow_speed ||
                Applications.Spot.SpotBodyCatalog.PushupDepth != profile.body.lower_height ||
                Applications.Spot.SpotBodyCatalog.PushupHeightRate != profile.body.height_rate)
                throw new InvalidOperationException("Spot simulation defaults differ from the prepared hardware trainer profile.");
            Debug.Log("HUB_SPOT_DEFAULTS_PASS: station distances, walking paces and push-up depth/rate match the hardware template.");
        }

        public static void Test()
        {
            CheckSpotPreviewDefaults();
            CheckAllArmGeometry();
            ContractChecks.Run();
            Simulation.SimulationChecks.Run("reachy");
            Simulation.SimulationChecks.Run("spot");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--intentional-failure") >= 0)
                throw new InvalidOperationException("HUB_INTENTIONAL_FAILURE: runner exit-code check.");
        }
        public static void Build()
        {
            CheckSpotPreviewDefaults();
            CheckAllArmGeometry();
            ContractChecks.Run();
            Simulation.SimulationChecks.Run("reachy");
            Simulation.SimulationChecks.Run("spot");
            var visual = Resources.Load<GameObject>("ReachyVisual/Prefabs/Reachy");
            if(visual == null || visual.GetComponentsInChildren<MonoBehaviour>(true).Length != 0)
                throw new Exception("Reachy visual is missing or contains source scripts.");
            foreach(var filter in visual.GetComponentsInChildren<MeshFilter>(true))
                if(filter.sharedMesh == null) throw new Exception("Unresolved Reachy mesh: " + filter.name);
            if (Application.unityVersion != "2022.3.62f3") throw new Exception("Wrong Unity version.");
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camera = new GameObject("Camera").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.045f, .065f, .09f);
                new GameObject("Robot Hub").AddComponent<HubShell>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.companyName = "Robot Hub Research";
            PlayerSettings.productName = "Robot Hub";
            PlayerSettings.defaultScreenWidth = 1100;
            PlayerSettings.defaultScreenHeight = 760;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            string output = Path.GetFullPath("../builds/windows/RobotHub.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath }, locationPathName = output,
                // Test commands work in normal players too. Development players open a
                // profiler listener and trigger firewall prompts for relocated test copies.
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Windows build failed: " + report.summary.result);
            string boot = File.ReadAllText(Path.Combine(Path.GetDirectoryName(output), "RobotHub_Data/boot.config"));
            if (boot.IndexOf("player-connection-mode=Listen", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new Exception("Normal player must not open the Unity development connection listener.");
            var notices = Path.Combine(Path.GetDirectoryName(output), "ThirdPartyNotices");
            Directory.CreateDirectory(notices);
            var services = Path.Combine(Path.GetDirectoryName(output), "TestServices");
            Directory.CreateDirectory(services);
            File.Copy("../services/bridge_fixture.py", Path.Combine(services,"bridge_fixture.py"),true);
            File.Copy("../services/hardware_fixture.py", Path.Combine(services,"hardware_fixture.py"),true);
            File.Copy("../services/trainer_fixture.py",Path.Combine(services,"trainer_fixture.py"),true);
            File.Copy("../services/ethernet_fixture.py",Path.Combine(services,"ethernet_fixture.py"),true);
            File.Copy("../services/manual_fixture.py",Path.Combine(services,"manual_fixture.py"),true);
            var hardware=Path.Combine(Path.GetDirectoryName(output),"HardwareBridges");
            Directory.CreateDirectory(hardware);
            foreach(var file in Directory.GetFiles("../bridges"))
                if(Path.GetExtension(file)==".py" || Path.GetExtension(file)==".txt" || Path.GetExtension(file)==".md" || Path.GetExtension(file)==".json" || Path.GetFileName(file)=="default_dance.csq")
                {
                    string destination=Path.Combine(hardware,Path.GetFileName(file));
                    if(Path.GetExtension(file)==".md" || Path.GetExtension(file)==".json") File.WriteAllText(destination,
                        File.ReadAllText(file).Replace("../docs/testing/", ""));
                    else File.Copy(file,destination,true);
                }
            foreach(string procedure in new[]{"H1_PREPARATION.md","H1_REACHY_OPERATOR.md","H1_SPOT_OPERATOR.md","H2_TRAINER_OPERATOR.md"})
                File.WriteAllText(Path.Combine(hardware,procedure),
                    File.ReadAllText("../docs/testing/"+procedure).Replace("../../bridges/", ""));
            File.Copy("Assets/RobotHub/ThirdParty/ReachySimulator/LICENSE.txt", Path.Combine(notices, "Reachy-LICENSE.txt"), true);
            File.Copy("Assets/RobotHub/ThirdParty/ReachySimulator/NOTICE.txt", Path.Combine(notices, "Reachy-NOTICE.txt"), true);
            File.Copy("Assets/RobotHub/ThirdParty/SpotMenagerie/LICENSE.txt", Path.Combine(notices, "Spot-Meshes-LICENSE.txt"), true);
            File.Copy("Assets/RobotHub/ThirdParty/SpotMenagerie/NOTICE.txt", Path.Combine(notices, "Spot-Meshes-NOTICE.txt"), true);
            File.Copy("Assets/RobotHub/ThirdParty/NAudio/LICENSE.txt", Path.Combine(notices,"NAudio-LICENSE.txt"),true);
            File.Copy("Assets/RobotHub/ThirdParty/NAudio/provenance.json", Path.Combine(notices,"NAudio-provenance.json"),true);
            Debug.Log("HUB_BUILD_PASS: " + output);
        }
        static Transform Joint(GameObject root,string name)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>()) if(t.name==name) return t;
            throw new Exception("Missing geometry joint: "+name);
        }
        static void Geometry(bool condition,string message)
        { if(!condition) throw new Exception("Arm geometry: "+message); }
        static void CheckAllArmGeometry()
        {
            foreach(var exercise in Applications.Reachy.ReachyExerciseCatalog.All)
            {
                var context=new SessionContext("reachy","personal-trainer","all-arm-geometry",Backend.Simulated);
                var parent=new GameObject("arm geometry check");
                using(var model=new Robots.Reachy.ReachySimulation(context))
                using(var visual=new Robots.Reachy.ReachyVisual(parent.transform,model))
                {
                    var le=Joint(parent,"Left Elbow Pitch"); var re=Joint(parent,"Right Elbow Pitch");
                    var lw=Joint(parent,"Left Wrist Pitch"); var rw=Joint(parent,"Right Wrist Pitch");
                    var e0=le.position; var e1=re.position; var w0=lw.position; var w1=rw.position;
                    Geometry(lw.position.y<Joint(parent,"Left Shoulder Roll").position.y-.45f && rw.position.y<Joint(parent,"Right Shoulder Roll").position.y-.45f,"arms-down startup");
                    Geometry(Mathf.Abs(w0.y-w1.y)<.005f && Mathf.Abs(w0.x-w1.x)<.005f,"symmetric relaxed pose");
                    model.Execute(context,exercise.Id);
                    // Wait for admission, then sample exactly two seconds of motion.
                    for(int i=0;i<30 && model.Phase!=Simulation.ActionPhase.Running;i++) model.Tick(.02);
                    for(int i=0;i<100;i++) model.Tick(.02);
                    visual.Refresh();
                    var de0=le.position-e0; var de1=re.position-e1; var dw0=lw.position-w0; var dw1=rw.position-w1;
                    switch(exercise.Id)
                    {
                        case "elbow-preset":
                            Geometry(de0.magnitude<.001f && de1.magnitude<.001f && dw0.x<-.15f && dw1.x<-.15f,"elbow bend must move forearms only"); break;
                        case "shoulder_mobility":
                            Geometry(de0.y>.06f && de1.y>.06f && Mathf.Abs(de0.y-de1.y)<.005f,"symmetric shoulder lift from relaxed pose"); break;
                        case "side_reach":
                            Geometry(de0.y>.08f && dw0.y>.15f && de1.magnitude<.001f && dw1.magnitude<.001f,"left-only side reach"); break;
                        case "alternating_elbows":
                            Geometry(de0.magnitude<.001f && de1.magnitude<.001f && dw0.x<-.12f && dw1.magnitude<.001f,"left-first alternating bend");
                            for(int i=0;i<100;i++) model.Tick(.02); visual.Refresh();
                            Geometry(Vector3.Distance(lw.position,w0)<.001f && rw.position.x-w1.x<-.12f,"right-second alternating bend"); break;
                        case "front_reach":
                            // Model front is world -X (camera faces +X), established from imported camera.
                            Geometry(de0.x<-.08f && de1.x<-.08f && dw0.x<-.12f && dw1.x<-.12f &&
                                Mathf.Abs(de0.x-de1.x)<.005f && Mathf.Abs(de0.y-de1.y)<.005f,"both upper arms must sweep forward, not twist"); break;
                        case "celebrate":
                            Geometry(de0.y>.1f && de1.y>.1f && dw0.y>.2f && dw1.y>.2f,"bilateral gesture"); break;
                        default: throw new Exception("New catalog motion needs a geometry expectation: "+exercise.Id);
                    }
                    Debug.Log("HUB_ARM_GEOMETRY: "+exercise.Id+" left_elbow="+de0.ToString("F4")+" right_elbow="+de1.ToString("F4")+" left_wrist="+dw0.ToString("F4")+" right_wrist="+dw1.ToString("F4"));
                    model.Pause(); var heldLeft=lw.position; var heldRight=rw.position;
                    for(int i=0;i<50;i++) model.Tick(.02); visual.Refresh();
                    Geometry(Vector3.Distance(lw.position,heldLeft)<.001f && Vector3.Distance(rw.position,heldRight)<.001f,"pause "+exercise.Id);
                    model.Resume(); for(int i=0;i<400;i++) model.Tick(.02); visual.Refresh();
                    Geometry(Vector3.Distance(le.position,e0)<.001f && Vector3.Distance(re.position,e1)<.001f &&
                        Vector3.Distance(lw.position,w0)<.001f && Vector3.Distance(rw.position,w1)<.001f,"reference return "+exercise.Id);
                }
                UnityEngine.Object.DestroyImmediate(parent);
            }
            Debug.Log("HUB_ALL_ARM_GEOMETRY_PASS: all six catalog motions, actual elbow/wrist direction, laterality, pause and reference return.");
        }
    }
}
