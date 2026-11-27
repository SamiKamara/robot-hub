using System;
using System.IO;
using RobotHub.Hardware;
using RobotHub.Robots.Spot;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        ManualSession manualSession => coordinator.Active as ManualSession;
        readonly ManualInputGate manualInput=new ManualInputGate();
        int xboxSlot=-1,leftFinger=-1,rightFinger=-1;
        ushort oldXboxButtons;
        bool xboxConnected,touchPinned,manualHelp=true;
        Vector2 touchMove,touchTurn;
        double nextCamera;
        int cameraIndex;
        Texture2D manualCamera;
        Texture2D manualStickCircle;
        Vector2 manualLastMouse;
        string shownCamera,lastManualFailure;
        readonly string[] cameraSources={"frontleft_fisheye_image","frontright_fisheye_image","back_fisheye_image","left_fisheye_image","right_fisheye_image"};
        readonly string[] cameraNames={"Front left","Front right","Rear","Left","Right"};
        float ManualScale => Mathf.Min(Screen.width/1280f,Screen.height/720f);
        Vector2 ManualOffset => new Vector2((Screen.width-1280*ManualScale)/2,(Screen.height-720*ManualScale)/2);
        Vector2 ManualPoint(Vector2 screen) => (new Vector2(screen.x,Screen.height-screen.y)-ManualOffset)/ManualScale;
        Rect LeftPad => new Rect(28,444,220,220);
        Rect RightPad => new Rect(1032,444,220,220);
        void StartManualSimulation() {
            manualInput.Reset();leftFinger=rightFinger=-1;touchMove=touchTurn=default;
            liveProvider=false;shownCamera=null;oldXboxButtons=0;xboxSlot=-1;xboxConnected=false;
            coordinator.Start(()=>new ManualSession(new SessionContext("spot","manual-control","local-preview",Backend.Simulated)));
        }
        void DrawManualSetup() {
            GUILayout.Label("Operator utility · outside thesis research and evaluation",caption);
            GUILayout.Label("Xbox controller, keyboard or touchscreen. No AI, microphone or cloud service. Keep direct sight of Spot; camera views are optional aids.",body);
            if(navigation.Backend==Backend.Simulated) {
                if(ActionButton("Start Manual Control simulation", style: primaryButton)) StartSimulation();
                return;
            }
            LoadHardwareSettings();
            hardwareConnection.instance=HardwareField("Actual Spot serial / instance",hardwareConnection.instance);
            hardwareConnection.host=HardwareField("Saved robot endpoint",hardwareConnection.host);
            hardwareConnection.prefer_ethernet=CheckBox(hardwareConnection.prefer_ethernet,"Check Ethernet first");
            hardwareConnection.ethernet_host=HardwareField("Optional Ethernet endpoint",hardwareConnection.ethernet_host);
            hardwareConnection.python=HardwareField("Spot bridge Python executable",hardwareConnection.python);
            hardwareConnection.username=HardwareField("Robot username",hardwareConnection.username);
            GUILayout.Label("Robot password (blank keeps saved password)",body);
            robotPassword=PasswordField(robotPassword);
            GUILayout.Label("Reuses the saved identity, motor-start and independent emergency-shutdown review. Prepare/repair these under Exercise Trainer → Hardware → Review operator motion profile if needed.",body);
            var p=hardwareConnection.profile;
            bool prepared=p.IsReviewed(out var reason) && p.stand_only;
            StatusPanel(ref statusScroll, prepared ? "Saved standard-stand safety profile ready for automatic checks." : "Profile preparation required: "+reason+" Use standard-stand-only scope.", 76);
            GUILayout.Label("Default manual speeds: forward 0.35 m/s, strafe 0.25 m/s, turn 0.50 rad/s. Slow mode halves these values. Native obstacle avoidance stays on during driving.",body);
            GUI.enabled=!regressionMode && !isolatedSettings && !Testing;
            if(ActionButton("Save Manual Control settings")) { if(hardwareSettings.Save("spot",hardwareConnection,robotPassword)) robotPassword=""; }
            GUI.enabled=GUI.enabled && prepared;
            if(ActionButton("Connect Manual Control (read-only)", style: primaryButton)) StartManualHardware();
            GUI.enabled=true;
            StatusPanel(ref detailScroll, Lines(hardwareSettings.Status, lastManualFailure), 86);
            GUILayout.Label("Connect checks identity/state only. Prepare motors + stand is a separate conscious action inside Manual Control. Driving starts locked.",body);
        }
        void StartManualHardware() {
            if(Testing || isolatedSettings || regressionMode || !EndSimulation()) return;
            LoadHardwareSettings();
            if(!hardwareConnection.profile.IsReviewed(out var reason) || !hardwareConnection.profile.stand_only) { sessionError=reason ?? "Use the saved standard-stand profile.";return; }
            try {
                var config=JsonUtility.FromJson<HardwareConnection>(JsonUtility.ToJson(hardwareConnection));
                if(config.manual?.Matches(config.profile)!=true)
                    config.manual=new ManualControlProfile { reviewed=true,identity=config.profile.expected_serial+"/"+config.profile.expected_version };
                config.networkPlan=WiredNetwork.Capture(config);
                var context=new SessionContext("spot","manual-control",config.instance,Backend.Hardware);
                string script=Path.Combine(Path.GetDirectoryName(Application.dataPath),"HardwareBridges","spot_manual_bridge.py");
                string evidence=Path.Combine(ProviderSettings.DefaultRoot,"ManualControl",context.Generation.ToString("N")+".jsonl");
                if(!coordinator.Start(()=>new ManualSession(context,new HardwareSession(context,config,new HardwareProcessTransport(script),()=>Time.realtimeSinceStartupAsDouble,evidence,H1ArtifactHash()),config.manual))) return;
                manualInput.Reset();nextCamera=Time.realtimeSinceStartupAsDouble+1;shownCamera=null;liveProvider=false;
                oldXboxButtons=0;xboxSlot=-1;xboxConnected=false;
                string secret=string.IsNullOrEmpty(robotPassword) ? hardwareSettings.Password("spot") : robotPassword;
                try { manualSession.Hardware.Start(config.username,secret); }
                finally { robotPassword="";secret=null; }
                sessionError=null;
                lastManualFailure=null;
            } catch { sessionError="Manual connection could not start. Review runtime/profile and complete cleanup."; }
        }
        bool slowManual=true;
        void OnApplicationFocus(bool focus) {
            if(focus || manualSession==null) return;
            manualInput.Reset();leftFinger=rightFinger=-1;touchMove=touchTurn=default;
        }
        bool HandleManualXboxButtons(bool connected,ushort buttons,bool focused) {
            var active=manualSession;if(active==null)return false;
            // Baseline a newly connected pad: a held button is not a new action.
            ushort pressed=xboxConnected && connected ? (ushort)(buttons&~oldXboxButtons) : (ushort)0;
            oldXboxButtons=buttons;
            if(xboxConnected && !connected) manualInput.Reset();
            xboxConnected=connected;
            if((pressed&XboxInput.Back)!=0) { active.CancelPending();EndSimulation();return true; }
            if(!focused)return false;
            if((pressed&XboxInput.Start)!=0) { active.Armed=!active.Armed && active.Ready;manualInput.Reset(); }
            if((pressed&XboxInput.A)!=0) {
                if(active.PlayDance(fun:true)) manualInput.Reset();
            } else if((pressed&XboxInput.B)!=0) {
                if(active.PlayDance()) manualInput.Reset();
            } else {
                if((pressed&XboxInput.X)!=0 && active.Ready) active.Sit();
                if((pressed&XboxInput.Y)!=0 && !active.Armed && active.Hardware?.DanceActive!=true) active.Stand();
            }
            return false;
        }
        void UpdateManualControl() {
            var active=manualSession;if(active==null)return;
            if(coordinator.Closing) { active.Update(0,Time.realtimeSinceStartupAsDouble,default);EndSimulation();return; }
            if(scriptedSmoke) { active.Update(0,Time.realtimeSinceStartupAsDouble,default);return; }
            bool connected=XboxInput.Read(ref xboxSlot,out var pad,out var buttons);
            bool stop=Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space);
            if(stop) { active.CancelPending();EndSimulation();return; }
            if(HandleManualXboxButtons(connected,buttons,Application.isFocused))return;
            if(Input.GetKeyDown(KeyCode.L)) { active.Armed=!active.Armed && active.Ready;manualInput.Reset(); }
            if(Input.GetKeyDown(KeyCode.V) && active.Ready) active.Sit();
            if(Input.GetKeyDown(KeyCode.F) && !active.Armed) active.Stand();
            DriveVector keys=DriveVector.From((Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0),
                (Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),(Input.GetKey(KeyCode.E)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.Q)||Input.GetKey(KeyCode.LeftArrow)?1:0));
            var source=manualInput.Source;DriveVector axes=default;
            bool touching=Input.touchCount>0;
            Vector2 mouse=Input.mousePosition;
            bool mouseUsed=(mouse-manualLastMouse).sqrMagnitude>9 || Input.GetMouseButtonDown(0);
            manualLastMouse=mouse;
            if(touching) source=ManualSource.Touch;
            else if(keys.Moving) source=ManualSource.Keyboard;
            else if(connected && (pad.Moving || buttons!=0)) source=ManualSource.Xbox;
            else if(mouseUsed) source=ManualSource.Mouse;
            foreach(var touch in Input.touches) {
                var point=ManualPoint(touch.position);
                if(touch.phase==TouchPhase.Began) { if(LeftPad.Contains(point) && leftFinger<0) leftFinger=touch.fingerId;
                    else if(RightPad.Contains(point) && rightFinger<0) rightFinger=touch.fingerId; }
                bool ended=touch.phase==TouchPhase.Ended || touch.phase==TouchPhase.Canceled;
                if(touch.fingerId==leftFinger) { touchMove=ended ? Vector2.zero : Vector2.ClampMagnitude((point-LeftPad.center)/85,1);if(ended)leftFinger=-1; }
                if(touch.fingerId==rightFinger) { touchTurn=ended ? Vector2.zero : Vector2.ClampMagnitude((point-RightPad.center)/85,1);if(ended)rightFinger=-1; }
            }
            if(!touching) { leftFinger=rightFinger=-1;touchMove=touchTurn=default; }
            if(source==ManualSource.Touch) axes=DriveVector.From(-touchMove.y,touchMove.x,touchTurn.x);
            if(source==ManualSource.Keyboard) axes=keys;
            if(source==ManualSource.Xbox) axes=pad;
            if(slowManual) { axes.Forward*=.5f;axes.Left*=.5f;axes.Turn*=.5f; }
            var output=manualInput.Sample(source,axes,active.Armed && active.Ready,Application.isFocused);
            active.Update(Time.unscaledDeltaTime,Time.realtimeSinceStartupAsDouble,output);
            if(!string.IsNullOrEmpty(active.Hardware?.FailureDetail)) {
                string failure=active.Hardware.FailureDetail;
                lastManualFailure=failure;EndSimulation();return;
            }
            if(active.Hardware!=null && Time.realtimeSinceStartupAsDouble>=nextCamera) {
                nextCamera=Time.realtimeSinceStartupAsDouble+1;active.Hardware.ManualCamera(cameraSources[cameraIndex]);
            }
            string encoded=active.Hardware?.CameraImage;
            if(!string.IsNullOrEmpty(encoded) && encoded!=shownCamera && active.Hardware.CameraSource==cameraSources[cameraIndex]) {
                shownCamera=encoded;
                try { if(manualCamera==null)manualCamera=new Texture2D(2,2);manualCamera.LoadImage(Convert.FromBase64String(encoded)); }
                catch { if(manualCamera!=null) Destroy(manualCamera);manualCamera=null; }
            }
        }
        void ManualBox(Rect rect,Color color,string text,GUIStyle style) { var previous=GUI.color;GUI.color=color;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=previous;GUI.Label(rect,text,style); }
        void DrawManualControl() {
            var active=manualSession;
            Fill(new Rect(0,0,Screen.width,Screen.height),PageColor);
            var matrix=GUI.matrix;GUI.matrix=matrix * Matrix4x4.TRS(ManualOffset,Quaternion.identity,new Vector3(ManualScale,ManualScale,1));
            Fill(new Rect(0,0,1280,720),PanelColor);
            GUI.Label(new Rect(24,12,690,38),"Spot / Manual Control",title);
            GUI.Label(new Rect(25,51,985,30),(active.Hardware==null ? "SIMULATION" : "HARDWARE")+" · Operator utility outside thesis evaluation",caption);
            if(GUI.Button(new Rect(1040,16,215,58),coordinator.Closing ? "Retry STOP" : "STOP / Exit",stopButton)) { active.Hardware?.RetryStop();active.Hardware?.RetryRelease();EndSimulation(); }
            if(manualSession==null) { GUI.matrix=matrix;return; }
            string preparation=active.Hardware?.ManualPreparationReason;
            StatusPanel(new Rect(24,83,1230,57),ref statusScroll,Lines(active.Feedback,
                !active.Ready ? preparation : null, active.Hardware != null ? "Robot instance: " + active.Context.InstanceId : null));
            bool ready=active.Ready && !coordinator.Closing;
            GUI.enabled=ready;
            if(GUI.Button(new Rect(24,151,172,50),active.Armed ? "Lock controls" : "Unlock controls",button)) { active.Armed=!active.Armed;manualInput.Reset(); }
            GUI.enabled=!coordinator.Closing;
            if(active.Hardware!=null) {
                GUI.enabled=GUI.enabled && !active.Preparing && !active.Ready && !active.Hardware.DanceActive &&
                    (active.Hardware.CanAcquire||active.Hardware.CanPowerOn||active.Hardware.CanMove);
                if(GUI.Button(new Rect(207,151,212,50),"Prepare motors + stand",primaryButton)) { active.Prepare();manualInput.Reset(); }
            } else if(GUI.Button(new Rect(207,151,106,50),"Stand / Y",button)) { active.Stand();manualInput.Reset(); }
            float sitX=active.Hardware==null ? 324 : 430;
            GUI.enabled=ready;
            if(GUI.Button(new Rect(sitX,151,96,50),"Sit / X",button)) { active.Sit();manualInput.Reset(); }
            GUI.enabled=true;
            if(GUI.Button(new Rect(sitX+107,151,106,50),slowManual ? "Slow: On" : "Slow: Off",button)) slowManual=!slowManual;
            if(GUI.Button(new Rect(sitX+224,151,172,50),touchPinned ? "Touch: always" : "Touch: automatic",button))touchPinned=!touchPinned;
            var view=new Rect(265,220,750,350);
            Fill(view,InsetColor);
            if(active.Hardware==null) DrawManualMap(view,active);
            else {
                if(manualCamera!=null && active.Hardware.CameraSource==cameraSources[cameraIndex] && Time.realtimeSinceStartupAsDouble-active.Hardware.CameraTime<3)
                    DrawManualCamera(view);
                else GUI.Label(new Rect(290,300,700,90),"Waiting for a camera frame. Keep direct sight of Spot.",subtitle);
                StatusPanel(new Rect(279,516,722,46),ref contextScroll,"Native avoidance ON for driving · Robot frame · "+active.Hardware.NetworkStatus);
            }
            GUI.Label(new Rect(30,225,220,100),(active.Armed ? "UNLOCKED" : "LOCKED")+"\n"+(manualInput.NeutralRequired ? "Release controls to neutral" : "Move with keys or sticks"),subtitle);
            GUI.Label(new Rect(1035,225,220,110),"Input: "+manualInput.Source+"\nXbox: "+(xboxConnected?"connected":"not detected"),body);
            if(active.Hardware!=null) {
                if(GUI.Button(new Rect(285,580,220,45),"Camera: "+cameraNames[cameraIndex],button)) { cameraIndex=(cameraIndex+1)%cameraSources.Length;shownCamera=null;nextCamera=0; }
                GUI.enabled=!coordinator.Closing && active.CanPlayDance;
                if(GUI.Button(new Rect(515,580,145,45),"Play dance",button) && active.PlayDance())
                    manualInput.Reset();
                if(GUI.Button(new Rect(670,580,165,45),"Fun Dance V3",button) && active.PlayDance(fun:true))
                    manualInput.Reset();
                GUI.enabled=true;
                StatusPanel(new Rect(1035,301,215,108),ref detailScroll,active.Hardware.DanceFeedback ?? active.Hardware.DanceAvailability);
            }
            bool overlay=touchPinned||manualInput.Overlay;
            if(overlay) {
                DrawManualStick(LeftPad,touchMove,"Move");DrawManualStick(RightPad,touchTurn,"Turn");
            }
            if(GUI.Button(new Rect(845,580,145,45),manualHelp?"Hide controls":"Controls",button))manualHelp=!manualHelp;
            if(manualHelp) GUI.Label(new Rect(270,637,735,75),"WASD move · Q/E turn · L lock · F stand · V sit\nXbox: sticks move/turn · Start lock · X sit · Y stand\nA Fun Dance V3 · B Play dance · Space / Esc / Back = STOP",body);
            GUI.matrix=matrix;
        }
        void DrawManualCamera(Rect view) {
            var matrix=GUI.matrix;
            float rotation=cameraIndex<2 ? 90 : cameraIndex==4 ? 180 : 0;
            Vector2 center=view.center;
            GUI.matrix=matrix * Matrix4x4.Translate(center) *
                Matrix4x4.Rotate(Quaternion.Euler(0,0,rotation)) * Matrix4x4.Translate(-center);
            if(rotation==90)
                view=new Rect(center.x-view.height/2,center.y-view.width/2,view.height,view.width);
            GUI.DrawTexture(view,manualCamera,ScaleMode.ScaleToFit);
            GUI.matrix=matrix;
        }
        void DrawManualStick(Rect rect,Vector2 value,string label) {
            if(manualStickCircle==null) {
                manualStickCircle=new Texture2D(128,128,TextureFormat.RGBA32,false);
                for(int y=0;y<128;y++)for(int x=0;x<128;x++) {
                    float distance=Vector2.Distance(new Vector2(x,y),new Vector2(63.5f,63.5f));
                    manualStickCircle.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(64-distance)));
                }
                manualStickCircle.Apply();
            }
            var color=GUI.color;GUI.color=new Color(.17f,.35f,.46f,.7f);GUI.DrawTexture(rect,manualStickCircle);
            GUI.color=new Color(.6f,.8f,.88f,.8f);GUI.DrawTexture(new Rect(rect.center.x+value.x*70-27,rect.center.y+value.y*70-27,54,54),manualStickCircle);
            GUI.color=color;GUI.Label(new Rect(rect.x,rect.y-28,rect.width,28),label,subtitle);
        }
        void DrawManualMap(Rect view,ManualSession active) {
            ManualBox(view,new Color(.055f,.095f,.12f),"  Local kinematic preview · 1 m grid",body);
            var center=view.center;
            for(int i=-5;i<=5;i++) {
                if(center.x+i*60>=view.x && center.x+i*60<view.xMax) ManualBox(new Rect(center.x+i*60,view.y+35,1,view.height-35),new Color(.13f,.23f,.28f),"",body);
                if(center.y+i*60>=view.y+35 && center.y+i*60<view.yMax) ManualBox(new Rect(view.x,center.y+i*60,view.width,1),new Color(.13f,.23f,.28f),"",body);
            }
            Vector2 position=center+new Vector2(active.X,-active.Y)*60;
            position.x=Mathf.Clamp(position.x,view.x+30,view.xMax-30);position.y=Mathf.Clamp(position.y,view.y+50,view.yMax-30);
            var current=GUI.matrix;GUIUtility.RotateAroundPivot(-active.Heading,position);
            ManualBox(new Rect(position.x-26,position.y-17,52,34),new Color(.95f,.74f,.12f),active.Standing ? "   >" : "SIT",subtitle);GUI.matrix=current;
            GUI.Label(new Rect(view.x+15,view.yMax-35,700,30),$"x {active.X:F2} m   y {active.Y:F2} m   heading {active.Heading:F0}°",body);
        }
    }
}
