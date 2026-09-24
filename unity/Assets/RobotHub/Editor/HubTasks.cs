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
        public static void AuditReachyVisual()
        {
            var prefab = Resources.Load<GameObject>("ReachyVisual/Prefabs/Reachy");
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                Debug.Log("MESH_REF " + filter.name + " -> " + (filter.sharedMesh == null ? "MISSING" : filter.sharedMesh.name));
            foreach(var asset in AssetDatabase.LoadAllAssetsAtPath("Assets/RobotHub/ThirdParty/ReachySimulator/Resources/ReachyVisual/Meshes/reachy_articulations_ready.fbx"))
                if(asset is Mesh && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset,out string guid,out long id))
                    Debug.Log("MESH_ASSET " + asset.name + " -> " + id);
        }
        public static void Test()
        {
            ContractChecks.Run();
            Simulation.SimulationChecks.Run("reachy");
            Simulation.SimulationChecks.Run("spot");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--intentional-failure") >= 0)
                throw new InvalidOperationException("HUB_INTENTIONAL_FAILURE: runner exit-code check.");
        }
        public static void Build()
        {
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
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Windows build failed: " + report.summary.result);
            var notices = Path.Combine(Path.GetDirectoryName(output), "ThirdPartyNotices");
            Directory.CreateDirectory(notices);
            var services = Path.Combine(Path.GetDirectoryName(output), "TestServices");
            Directory.CreateDirectory(services);
            File.Copy("../services/bridge_fixture.py", Path.Combine(services,"bridge_fixture.py"),true);
            File.Copy("Assets/RobotHub/ThirdParty/ReachySimulator/LICENSE.txt", Path.Combine(notices, "Reachy-LICENSE.txt"), true);
            File.Copy("Assets/RobotHub/ThirdParty/ReachySimulator/NOTICE.txt", Path.Combine(notices, "Reachy-NOTICE.txt"), true);
            Debug.Log("HUB_BUILD_PASS: " + output);
        }
    }
}
