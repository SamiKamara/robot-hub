using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace RobotHub
{
    public sealed class HubShell : MonoBehaviour
    {
        CatalogNavigation navigation;
        string startupError;
        GUIStyle title, subtitle, button, body;
        Vector2 scroll;
        SessionCoordinator coordinator = new SessionCoordinator();
        int quitVetoes;
        sealed class CleanupFaultService : ISessionService
        {
            public bool Resolved;
            public void Start(SessionContext context) { }
            public void CancelPending() { }
            public bool TryCleanup() => Resolved;
        }
        CleanupFaultService cleanupFixture;
        readonly SessionSettings settings = new SessionSettings();
        Simulation.SimulationSession session => coordinator.Active as Simulation.SimulationSession;
        string sessionError;
        bool scriptedSmoke;
        string fixtureInput="demo";
        bool liveProvider;

        void Update()
        {
            coordinator.PollServices();
            if(coordinator.Error != null) sessionError=coordinator.Error;
            if (!scriptedSmoke && !coordinator.Closing) session?.Update(Time.unscaledDeltaTime);
        }
        void OnDestroy() { EndSimulation(); }
        bool WantsToQuit()
        {
            bool result = EndSimulation();
            if (!result) quitVetoes++;
            return result;
        }
        void OnDisable() { Application.wantsToQuit -= WantsToQuit; }
        bool EndSimulation()
        {
            bool ended = coordinator.End(); sessionError = coordinator.Error; return ended;
        }
        void StartSimulation()
        {
            if (!EndSimulation()) return;
            sessionError = null;
            fixtureInput = "demo";
            try
            {
                if (navigation.Backend != Backend.Simulated) throw new InvalidOperationException("Hardware is unavailable.");
                var provider = navigation.Robot.Factory() as Simulation.ISimulationProvider
                    ?? throw new InvalidOperationException("Simulation provider is unavailable.");
                coordinator.Start(() => new Simulation.SimulationSession(provider,
                    new SessionContext(navigation.Robot.Id,navigation.Application.Id,"local-preview",Backend.Simulated),
                    liveProvider ? new OpenAiTrainerProvider(Environment.GetEnvironmentVariable("OPENAI_API_KEY"),Environment.GetEnvironmentVariable("ROBOT_HUB_MODEL")) : null));
                sessionError = coordinator.Error;
                if (!coordinator.Closing && session?.Adapter is Simulation.IPaceControl pace)
                    pace.SetPace(settings.Pace(session.Context));
            }
            catch(Exception e) { sessionError = e.Message; Debug.LogException(e); }
        }

        void Awake()
        {
            Application.runInBackground = true;
            Application.wantsToQuit += WantsToQuit;
            Application.targetFrameRate = 60;
            liveProvider=Array.IndexOf(Environment.GetCommandLineArgs(),"--live-provider")>=0;
            // Regression commands must never activate a paid/network provider.
            if(Array.Exists(Environment.GetCommandLineArgs(),arg=>arg.EndsWith("-smoke",StringComparison.Ordinal))) liveProvider=false;
            try { navigation = new CatalogNavigation(ProductionCatalog.Create()); }
            catch (Exception e) { startupError = e.Message; Debug.LogException(e); }
        }
        IEnumerator Start()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--bridge-smoke") >= 0)
            {
                var routine = BridgeSmoke();
                while(true)
                {
                    bool next;
                    try { next=routine.MoveNext(); }
                    catch(Exception e) { Debug.LogException(e); EndSimulation(); Application.Quit(1); yield break; }
                    if(!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0); yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--shutdown-smoke") >= 0)
            {
                var routine = ShutdownSmoke();
                while (true)
                {
                    bool next;
                    try { next = routine.MoveNext(); }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        if (cleanupFixture != null) cleanupFixture.Resolved = true;
                        EndSimulation(); Application.Quit(1); yield break;
                    }
                    if (!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0); yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--integration-smoke") >= 0)
            {
                yield return null;
                int exit = 0;
                try { IntegrationSmoke(); }
                catch (Exception e) { Debug.LogException(e); exit = 1; }
                yield return null;
                Application.Quit(exit); yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--simulation-smoke") >= 0)
            {
                scriptedSmoke = true;
                var routine = SimulationSmoke();
                while(true)
                {
                    bool next;
                    try { next = routine.MoveNext(); }
                    catch(Exception e) { Debug.LogException(e); EndSimulation(); Application.Quit(1); yield break; }
                    if(!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0); yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--hub-smoke") < 0) yield break;
            yield return null;
            int result = 0;
            try
            {
                ContractChecks.Run();
                Debug.Log("HUB_SMOKE_PASS: catalog, navigation, context and imported component loaded; no session started.");
            }
            catch (Exception e) { Debug.LogException(e); result = 1; }
            // Render the real shell for review; this is not hardware or simulator acceptance.
            yield return new WaitForEndOfFrame();
            var args = Environment.GetCommandLineArgs();
            int capture = Array.IndexOf(args, "--hub-screenshot");
            if (capture >= 0 && capture + 1 < args.Length)
            {
                ScreenCapture.CaptureScreenshot(args[capture + 1]);
                yield return null;
                string directory = Path.GetDirectoryName(args[capture + 1]);
                foreach (var robot in navigation.Catalog.Robots)
                {
                    navigation.SelectRobot(robot.Id);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(directory, robot.Id + "-library.png"));
                    yield return null;
                    foreach (var app in navigation.Catalog.ForRobot(robot.Id))
                    {
                        navigation.SelectApplication(app.Id);
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(directory, robot.Id + "-session.png"));
                        yield return null;
                        navigation.SelectBackend(Backend.Hardware);
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(directory, robot.Id + "-hardware.png"));
                        yield return null;
                    }
                    navigation.ChangeRobot();
                }
            }
            yield return null;
            yield return null;
            Application.Quit(result);
        }

        IEnumerator BridgeSmoke()
        {
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"--bridge-python");
            if(index<0) throw new Exception("Explicit test Python is required");
            string script=Path.Combine(Path.GetDirectoryName(Application.dataPath),"TestServices/bridge_fixture.py");
            foreach(string mode in new[]{"normal","stale","crash"})
            {
                var services=new SessionServices();
                var bridge=new LocalBridgeFixture(args[index+1],script,mode);
                services.Register("spot","exercise-trainer",Backend.Simulated,()=>bridge);
                coordinator=new SessionCoordinator(services);
                navigation.SelectRobot("spot"); navigation.SelectApplication("exercise-trainer"); StartSimulation();
                if(session==null) throw new Exception("Bridge session missing");
                var original=session;
                float deadline=Time.realtimeSinceStartup+8;
                while(!bridge.Ready && coordinator.Accepts(original.Context) && Time.realtimeSinceStartup<deadline) yield return null;
                if(mode=="normal")
                {
                    if(!bridge.Ready) throw new Exception("Bridge did not report matching readiness");
                    original.Adapter.Execute(original.Context,"right");
                    yield return new WaitForSecondsRealtime(.1f);
                }
                else if(coordinator.Accepts(original.Context)) throw new Exception("Bad bridge stayed active");
                EndSimulation();
                while(coordinator.Active!=null && Time.realtimeSinceStartup<deadline)
                { yield return null; EndSimulation(); }
                if(coordinator.Active!=null || !bridge.Exited || original.Adapter.Accepting)
                    throw new Exception("Bridge cleanup/old command invalidation failed: "+mode);
                if(mode=="normal" && !bridge.StopAcknowledged) throw new Exception("Missing correlated stop acknowledgement");
                navigation.ChangeRobot(); navigation.SelectRobot("reachy"); navigation.SelectApplication("personal-trainer"); StartSimulation();
                if(session==null || !session.Adapter.Accepting) throw new Exception("Bridge fault disabled unrelated simulator");
                EndSimulation();
                Debug.Log("HUB_BRIDGE_CASE_PASS: "+mode);
            }
            Debug.Log("HUB_BRIDGE_PASS: real local processes; no network, SDK or physical commands.");
        }

        IEnumerator ShutdownSmoke()
        {
            cleanupFixture = new CleanupFaultService();
            var services = new SessionServices();
            services.Register("spot", "exercise-trainer", Backend.Simulated, () => cleanupFixture);
            coordinator = new SessionCoordinator(services);
            navigation.SelectRobot("spot"); navigation.SelectApplication("exercise-trainer");
            StartSimulation();
            if (session == null) throw new Exception("Shutdown fixture startup failed");
            var original = session;
            original.Adapter.Execute(original.Context,"right");
            yield return new WaitForSecondsRealtime(.3f);
            if (EndSimulation() || !coordinator.Closing || session != original || original.Adapter.Accepting)
                throw new Exception("Failed cleanup did not retain stopped session");
            StartSimulation();
            if (session != original) throw new Exception("Restart bypassed cleanup failure");
            if (EndSimulation()) navigation.ChangeRobot(); // Same guard as navigation UI.
            if (navigation.Robot.Id != "spot") throw new Exception("Navigation bypassed cleanup failure");
            int before = quitVetoes;
            Application.Quit(0); // Exercise Unity's actual wantsToQuit event, not just its handler.
            yield return new WaitForSecondsRealtime(.3f);
            if (quitVetoes <= before || session != original) throw new Exception("Quit was not vetoed");
            var args = Environment.GetCommandLineArgs();
            int capture = Array.IndexOf(args,"--capture-dir");
            if (capture < 0) throw new Exception("Missing shutdown capture directory");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(args[capture+1],"shutdown-blocked.png"));
            yield return null;
            cleanupFixture.Resolved = true;
            if (!EndSimulation() || session != null) throw new Exception("Cleanup recovery failed");
            navigation.ChangeRobot(); navigation.SelectRobot("reachy"); navigation.SelectApplication("personal-trainer");
            StartSimulation();
            if (session == null || !session.Adapter.Accepting) throw new Exception("Other robot unavailable after recovery");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(args[capture+1],"shutdown-recovered.png"));
            yield return null;
            if (!EndSimulation()) throw new Exception("Final shutdown failed");
            Debug.Log("HUB_SHUTDOWN_PASS: actual quit veto, retained simulation, blocked restart/navigation and recovery.");
        }

        void IntegrationSmoke()
        {
            ContractChecks.Run();
            Simulation.SimulatedAdapter previous = null;
            for (int iteration = 0; iteration < 6; iteration++)
            {
                string robot = iteration % 2 == 0 ? "reachy" : "spot";
                if (!EndSimulation()) throw new Exception("Could not end preceding session");
                navigation.SelectRobot(robot);
                navigation.SelectApplication(Simulation.SimulationChecks.ApplicationFor(robot));
                StartSimulation();
                if (session == null) throw new Exception("Integration startup failed: " + sessionError);
                var adapter = session.Adapter;
                string command = Simulation.SimulationChecks.MotionCommand(robot);
                if (previous != null && (adapter.Execute(previous.Context,command) || previous.Accepting))
                    throw new Exception("Old session remained actionable");
                if (!adapter.Execute(adapter.Context,command)) throw new Exception("Motion rejected");
                session.Step(.2);
                if (iteration % 3 == 1) adapter.Pause();
                if (iteration % 3 == 2) adapter.Disconnect();
                float position = adapter.MotionValue;
                if (!EndSimulation()) throw new Exception("Integration shutdown failed");
                adapter.Tick(1);
                if (adapter.MotionValue != position || adapter.Accepting) throw new Exception("Old motion survived shutdown");
                previous = adapter;
            }
            Debug.Log("HUB_INTEGRATION_PASS: six real simulated session replacements, motion/pause/disconnect, stale rejection.");
        }

        IEnumerator SimulationSmoke()
        {
            var args=Environment.GetCommandLineArgs();
            string robot=args[Array.IndexOf(args,"--robot")+1];
            string app=args[Array.IndexOf(args,"--app")+1];
            string folder=args[Array.IndexOf(args,"--capture-dir")+1];
            Simulation.SimulationChecks.Require(app==Simulation.SimulationChecks.ApplicationFor(robot),"robot/application mismatch");
            Simulation.SimulationChecks.Run(robot);
            navigation.SelectRobot(robot); navigation.SelectApplication(app); StartSimulation();
            Simulation.SimulationChecks.Require(session!=null,"session construction");
            var first=session.Adapter;
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-initial.png"));
            yield return null;
            string command=Simulation.SimulationChecks.MotionCommand(robot);
            first.Execute(first.Context,command);
            scriptedSmoke = false;
            yield return new WaitForSecondsRealtime(1.2f);
            scriptedSmoke = true;
            Simulation.SimulationChecks.Require(Math.Abs(first.MotionValue)>.01,"rendered session moved");
            Simulation.SimulationChecks.Require(Math.Abs(session.Visual.DisplayedMotionValue-first.MotionValue)<.02,"rendered transform matches telemetry");
            session.Render();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-moving.png"));
            yield return null;
            first.Stop(); float frozen=first.MotionValue; float visualFrozen=session.Visual.DisplayedMotionValue;
            for(int i=0;i<100;i++) session.Step(.02);
            Simulation.SimulationChecks.Require(first.MotionValue==frozen,"visible session stopped");
            Simulation.SimulationChecks.Require(session.Visual.DisplayedMotionValue==visualFrozen,"stopped rendered transform remains frozen");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-stopped.png"));
            yield return null;
            StartSimulation();
            Simulation.SimulationChecks.Require(!session.Adapter.Execute(first.Context,command),"old session command rejected after replacement");
            session.Adapter.Execute(session.Adapter.Context,command);
            for(int i=0;i<600;i++) session.Step(.02);
            Simulation.SimulationChecks.Require(session.Adapter.Phase==Simulation.ActionPhase.Completed,"rendered session completed");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-completed.png"));
            yield return null;
            if(robot=="spot")
            {
                StartSimulation(); session.Adapter.Execute(session.Adapter.Context,"body-demo");
                for(int i=0;i<85;i++) session.Step(.02);
                Simulation.SimulationChecks.Require(session.Visual.DisplayedMotionValue<-.1f,"visible body preview lowered");
                session.Adapter.Pause();
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"spot-body.png"));
                yield return null;
            }
            EndSimulation();
            StartSimulation();
            if(!session.Dialogue.Submit("demo")) throw new Exception("Visible dialogue request failed");
            scriptedSmoke=false;
            yield return new WaitForSecondsRealtime(1.6f);
            scriptedSmoke=true;
            if(session.Dialogue.Stage!=FixtureStage.Acting || Math.Abs(session.Adapter.MotionValue)<.01)
                throw new Exception("Visible dialogue did not reach motion through JSON pipeline");
            scroll=Vector2.zero;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-dialogue.png"));
            yield return null;
            session.Dialogue.Submit("stop");
            float held=session.Adapter.MotionValue;
            for(int i=0;i<200;i++) session.Step(.02);
            if(session.Dialogue.Stage!=FixtureStage.Cancelled || session.Adapter.MotionValue!=held)
                throw new Exception("Visible dialogue stop failed");
            EndSimulation();
            Debug.Log("HUB_SIMULATION_PASS: " + robot + "/" + app + " simulated/fixture/text-test; visual motion, dialogue JSON pipeline, stop, fresh session and completion");
        }
        void OnGUI()
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
                subtitle = new GUIStyle(GUI.skin.label) { fontSize = 21, wordWrap = true };
                body = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
                button = new GUIStyle(GUI.skin.button) { fontSize = 19, padding = new RectOffset(20,20,14,14) };
            }
            GUI.backgroundColor = new Color(.20f, .33f, .43f);
            if (session != null) { DrawSimulation(); return; }
            GUILayout.BeginArea(new Rect(36, 24, Screen.width - 72, Screen.height - 48));
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Robot Hub", title);
            GUILayout.Label("Physical activity applications", subtitle);
            GUILayout.Space(22);
            if (startupError != null) GUILayout.Label("Catalog unavailable: " + startupError, body);
            else
            {
                GUILayout.Label("Robots" + (navigation.Robot == null ? "" : "  /  " + navigation.Robot.Name) +
                    (navigation.Application == null ? "" : "  /  " + navigation.Application.Name), body);
                GUILayout.Space(24);
                if (navigation.Robot == null)
                {
                    GUILayout.Label("Choose a robot", subtitle);
                    foreach (var robot in navigation.Catalog.Robots)
                        if (GUILayout.Button(robot.Name + "  >", button, GUILayout.Height(66))) navigation.SelectRobot(robot.Id);
                }
                else if (navigation.Application == null)
                {
                    GUILayout.Label(navigation.Robot.Name + " application library", subtitle);
                    foreach (var app in navigation.Catalog.ForRobot(navigation.Robot.Id))
                        if (GUILayout.Button(app.Name + "  >", button, GUILayout.Height(66))) navigation.SelectApplication(app.Id);
                }
                else
                {
                    GUILayout.Label(navigation.Application.Name, subtitle);
                    GUILayout.Space(16);
                    GUILayout.Label("Selected backend: " + (navigation.Backend == Backend.Simulated ? "Simulation" : "Hardware"), body);
                    int selected = GUILayout.SelectionGrid((int)navigation.Backend,
                        new[] { "Simulation", "Hardware" }, 2, button);
                    if (selected != (int)navigation.Backend) navigation.SelectBackend((Backend)selected);
                    GUILayout.Space(18);
                    GUILayout.Label(navigation.Readiness, body);
                    GUILayout.Label(liveProvider ? "Dialogue: OpenAI live (sends submitted text) | Audio: text only" : "Dialogue: local fixture | Audio: text only", body);
                    GUILayout.Label("Robot instance: not configured   |   Session: inactive", body);
                    GUI.enabled = navigation.Backend == Backend.Simulated && string.IsNullOrEmpty(navigation.Readiness);
                    if (GUILayout.Button(GUI.enabled ? "Start local simulation" : "Hardware unavailable", button)) StartSimulation();
                    GUI.enabled = true;
                    if (sessionError != null) GUILayout.Label(sessionError, body);
                }
                GUILayout.Space(26);
                if (navigation.Robot != null)
                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Back", button)) navigation.Back();
                    if (GUILayout.Button("Change robot", button)) navigation.ChangeRobot();
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.Space(30);
            GUILayout.Label("Development preview · No robot connected", body);
            GUILayout.Label("Local motion previews available. Trainer dialogue and hardware remain in development.", body);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawSimulation()
        {
            var adapter = session.Adapter;
            float panelWidth = Mathf.Min(410, Screen.width * .43f);
            GUILayout.BeginArea(new Rect(22,18,panelWidth-24,Screen.height-36));
            GUILayout.Label(navigation.Robot.Name + " simulation", subtitle);
            GUILayout.Label(navigation.Application.Name, body);
            GUILayout.Label(liveProvider ? "Simulated · OpenAI live · Text only" : "Simulated · Fixture controls · Text-test", body);
            GUI.backgroundColor = new Color(.8f,.2f,.18f);
            if(GUILayout.Button(coordinator.Closing ? "STOP / Retry shutdown" : "STOP",button))
            {
                session.Gateway.Stop();
                if (coordinator.Closing) EndSimulation();
            }
            GUI.backgroundColor = new Color(.20f,.33f,.43f);
            if(session==null) { GUILayout.EndArea(); return; }
            if (sessionError != null) GUILayout.Label(sessionError, body);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Space(10);
            GUILayout.Label("State: " + adapter.State + " / " + adapter.Phase, body);
            GUILayout.Label(adapter.Telemetry, body);
            GUILayout.Label((liveProvider ? "OpenAI live · " : "Local text fixture · ") + session.Dialogue.Stage,body);
            GUILayout.Label(session.Dialogue.Message,body);
            fixtureInput=GUILayout.TextField(fixtureInput,128);
            if(GUILayout.Button("Send test text",button)) { session.Dialogue.Submit(fixtureInput); fixtureInput=""; }
            GUILayout.Space(10);
            GUI.enabled = !coordinator.Closing && !session.Dialogue.Busy && adapter.Accepting && adapter.State == Simulation.ActivityState.Idle;
            foreach(var command in adapter.Commands)
                if(GUILayout.Button(command.Label, button)) session.Gateway.Submit(session.Gateway.Proposal(command.Id));
            GUI.enabled = !coordinator.Closing && adapter.Accepting;
            if(adapter is Simulation.IPaceControl pace)
            {
                GUILayout.BeginHorizontal();
                if(GUILayout.Button("Slow",button) && session.Gateway.Submit(session.Gateway.Proposal("set_pace",pace:"slow")).Phase==Simulation.ActionPhase.Completed) settings.SetPace(session.Context,"slow");
                if(GUILayout.Button("Normal",button) && session.Gateway.Submit(session.Gateway.Proposal("set_pace",pace:"normal")).Phase==Simulation.ActionPhase.Completed) settings.SetPace(session.Context,"normal");
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Pause",button)) session.Gateway.Submit(session.Gateway.Proposal("pause"));
            if(GUILayout.Button("Resume",button)) session.Gateway.Submit(session.Gateway.Proposal("resume"));
            GUILayout.EndHorizontal();
            GUI.enabled = true;
            GUILayout.Label(adapter.Feedback, body);
            GUILayout.Space(10);
            GUILayout.Label("Next command fault (test controls)",body);
            GUI.enabled = adapter.Accepting && adapter.State == Simulation.ActivityState.Idle;
            adapter.NextFault = (Simulation.FaultMode)GUILayout.SelectionGrid((int)adapter.NextFault,
                Enum.GetNames(typeof(Simulation.FaultMode)),3);
            GUI.enabled = true;
            GUILayout.Label("Ignored stale replies: " + adapter.IgnoredStaleReplies,body);
            if(GUILayout.Button("New simulation",button)) StartSimulation();
            if(GUILayout.Button("End and return to library",button) && EndSimulation()) navigation.Back();
            if(GUILayout.Button("Change robot",button) && EndSimulation()) navigation.ChangeRobot();
            GUILayout.EndScrollView(); GUILayout.EndArea();
            if(session == null) return;
            var rect = new Rect(panelWidth+12,18,Screen.width-panelWidth-34,Screen.height-100);
            GUI.DrawTexture(rect, session.Texture, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(panelWidth+12,Screen.height-72,Screen.width-panelWidth-34,60),
                "SIMULATION ONLY\nSchematic motion; no balance, collision or physical safety validation.",body);
        }
    }
}
