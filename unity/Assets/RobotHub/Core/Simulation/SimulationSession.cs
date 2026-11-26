using System;
using UnityEngine;

namespace RobotHub.Simulation
{
    public sealed class SimulationSession : IDisposable, IManagedSession, ITrainerRuntime
    {
        public SessionContext Context => Adapter.Context;
        public ITrainerAdapter TrainerAdapter => Adapter;
        public CommandGateway Gateway { get; private set; }
        public ProposalInbox Inbox { get; private set; }
        public FixtureDialogue Dialogue { get; private set; }
        public SessionVoice Voice { get; private set; }
        public void EnableVoice(IAudioProvider audio,bool automatic=false,ISpeechOutput outputDevice=null,IAudioInput inputDevice=null)
        {
            if(disposed || Voice!=null || Dialogue.Busy || !Adapter.Accepting) { audio.Dispose(); return; }
            Voice=new SessionVoice(Dialogue,Gateway,audio,root.transform,outputDevice,inputDevice,Adapter as ISpeechGestureMotion);
            Voice.SetAutomaticListening(automatic);
        }
        public void DisableVoice()
        {
            if(Voice==null) return;
            if(!Voice.Closed) { Dialogue.Control("skip"); Dialogue.AttachSpeech(null); }
            Voice.Dispose(); Voice=null;
        }
        public void CancelPending() { Gateway?.Stop(); Adapter?.Stop(); }
        public bool TryStop() => Adapter == null || Adapter.Stop();
        public bool TryCleanup() { Dispose(); return disposed; }
        public SimulatedAdapter Adapter { get; private set; }
        public SimulationVisual Visual { get; private set; }
        public RenderTexture Texture { get; private set; }
        GameObject root;
        Camera camera;
        double accumulator;
        bool disposed;
        IDisposable ownedProvider;
        public SimulationSession(ISimulationProvider provider, SessionContext context, ITrainerProvider trainerProvider=null)
        {
            ownedProvider=trainerProvider as IDisposable;
            try
            {
                Adapter = provider.CreateSimulation(context);
                Gateway = new CommandGateway(Adapter);
                Inbox = new ProposalInbox(Gateway);
                Dialogue = new FixtureDialogue(Adapter,Gateway,Inbox,trainerProvider);
                root = new GameObject("Simulation session " + context.Generation);
                Visual = provider.CreateVisual(root.transform, Adapter);
                foreach(var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 31;
                Texture = new RenderTexture(960, 800, 24);
                var target = Texture.descriptor;
                target.msaaSamples = Visual.RenderSamples;
                Texture.antiAliasing = SystemInfo.GetRenderTextureSupportedMSAASampleCount(target);
                Texture.Create();
                camera = new GameObject("Simulation view").AddComponent<Camera>(); camera.transform.SetParent(root.transform);
                camera.targetTexture = Texture; camera.cullingMask = 1 << 31;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.075f,.11f,.14f);
                camera.orthographic = true;
                var bounds = Visual.Bounds;
                camera.nearClipPlane = .01f; camera.farClipPlane = 100;
                camera.transform.position = bounds.center + Visual.ViewDirection * bounds.size.magnitude;
                camera.transform.LookAt(bounds.center);
                var extents = bounds.extents;
                var right = camera.transform.right; var up = camera.transform.up;
                float halfWidth = Mathf.Abs(right.x)*extents.x + Mathf.Abs(right.y)*extents.y + Mathf.Abs(right.z)*extents.z;
                float halfHeight = Mathf.Abs(up.x)*extents.x + Mathf.Abs(up.y)*extents.y + Mathf.Abs(up.z)*extents.z;
                camera.orthographicSize = Mathf.Max(halfHeight,halfWidth/(960f/800))*1.15f;
                var light = new GameObject("Simulation key light").AddComponent<Light>(); light.transform.SetParent(root.transform);
                light.type = LightType.Directional; light.intensity = 1.25f; light.cullingMask = 1 << 31;
                light.transform.rotation = camera.transform.rotation * Quaternion.Euler(15,-20,0);
                if (Visual.GroundShadows)
                {
                    light.shadows = LightShadows.Soft;
                    light.shadowStrength = .66f;
                    light.shadowBias = .09f;
                }
                var fill = new GameObject("Simulation fill light").AddComponent<Light>(); fill.transform.SetParent(root.transform);
                fill.type = LightType.Directional; fill.intensity = .45f; fill.cullingMask = 1 << 31;
                fill.transform.rotation = camera.transform.rotation * Quaternion.Euler(-20,40,0);
                foreach (var other in Camera.allCameras) if (other != camera) other.cullingMask &= ~(1 << 31);
                Visual.Refresh();
            }
            catch { Dispose(); throw; }
        }
        public void Update(float seconds)
        {
            if (disposed) return;
            Voice?.Tick();
            accumulator += seconds;
            // Deterministic model clock; suspend rather than fast-forward after a very long frame.
            accumulator = Math.Min(accumulator, .2);
            while(accumulator >= .02) { Advance(.02); accumulator -= .02; }
            Visual.Refresh();
            Gateway.Poll();
        }
        void Advance(double seconds) { Adapter.Tick(seconds); Gateway.Poll(); Dialogue.Tick(seconds); Inbox.DrainOne(); }
        public void Step(double seconds) { Advance(seconds); Visual.Refresh(); }
        public void Render() { Visual.Refresh(); camera.Render(); }
        public void Dispose()
        {
            if (disposed) return;
            if (root != null) root.SetActive(false);
            Gateway?.Stop(); Adapter?.Stop(); Visual?.Dispose();
            Voice?.Dispose(); Voice=null;
            ownedProvider?.Dispose(); ownedProvider=null;
            if (camera != null) camera.targetTexture = null;
            if (Texture != null) { Texture.Release(); UnityEngine.Object.Destroy(Texture); }
            if (root != null) UnityEngine.Object.Destroy(root);
            disposed = true;
        }
    }
}
