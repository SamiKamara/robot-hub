using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell : MonoBehaviour
    {
        CatalogNavigation navigation;
        string startupError;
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
        ProviderSettings providerSettings;
        bool showSettings, regressionMode, isolatedSettings;
        string keyInput="", modelInput="gpt-4o-mini", connectionStatus="Connection not tested.";
        bool liveInput;
        Task<TrainerReply> connectionTest;
        CancellationTokenSource connectionCancellation;
        OpenAiTrainerProvider connectionProvider;
        bool Testing => connectionTest != null;
        SessionContext SelectedContext => navigation?.Application == null ? null : new SessionContext(
            navigation.Robot.Id,navigation.Application.Id,"settings",navigation.Backend);

        void OpenSettings()
        {
            if(coordinator.Active!=null || Testing) return;
            keyInput="";
            var context=SelectedContext;
            if(context!=null) { var preference=providerSettings.For(context); liveInput=preference.live; modelInput=preference.model; }
            connectionStatus="Connection not tested.";
            showSettings=true;
        }
        void FinishConnectionTest()
        {
            if(connectionTest==null || !connectionTest.IsCompleted) return;
            // Never expose provider exception payloads or test response content in settings/logs.
            if(connectionTest.IsCanceled) connectionStatus="Connection test cancelled.";
            else if(connectionTest.IsFaulted) { connectionStatus="Connection test failed ("+OpenAiTrainerProvider.FailureCode(connectionTest.Exception)+"). Check key, model access and network."; }
            else connectionStatus="Connection verified for the selected model. No robot action was dispatched.";
            connectionProvider.Dispose(); connectionProvider=null;
            connectionCancellation.Dispose(); connectionCancellation=null; connectionTest=null;
        }
        void TestConnection()
        {
            if(Testing || coordinator.Active!=null || !providerSettings.HasKey || SelectedContext==null || isolatedSettings) return;
            var preference=providerSettings.For(SelectedContext);
            try
            {
                connectionProvider=new OpenAiTrainerProvider(providerSettings.Credential,preference.model);
                connectionCancellation=new CancellationTokenSource(TimeSpan.FromSeconds(30));
                connectionStatus="Testing saved model with OpenAI…";
                connectionTest=connectionProvider.Respond(SelectedContext,"hello",connectionCancellation.Token);
            }
            catch { connectionProvider?.Dispose(); connectionProvider=null; connectionCancellation?.Dispose(); connectionCancellation=null; connectionStatus="Connection test could not start."; }
        }

        void Update()
        {
            FinishConnectionTest();
            // Hardware stop/release callbacks must still drain while Closing.
            hardwareSession?.Poll();
            UpdateManualControl();
            hardwareTrainer?.Update();
            var trainer=hardwareTrainer;
            if(trainer!=null && (coordinator.Closing || trainer.Adapter.EndRequested)) {
                if(EndSimulation() && trainer.Adapter.ReconnectAfterFault && trainer.Adapter.VerifiedStopAndRelease)
                    StartHardwareTrainer(confirmSpotRestart:true);
            }
            if(hardwareSession!=null && coordinator.Closing) EndSimulation();
            coordinator.PollServices();
            if(coordinator.Error != null) sessionError=coordinator.Error;
            if (!scriptedSmoke && !coordinator.Closing) session?.Update(Time.unscaledDeltaTime);
            var voiceSession=(ITrainerRuntime)hardwareTrainer ?? session;
            if(voiceSession?.Voice?.Closed==true && !providerSettings.VoiceEnabled)
            {
                try { voiceSession.DisableVoice(); sessionError=null; }
                catch { sessionError="Audio cleanup unresolved. Use STOP / retry shutdown before another session."; }
            }
            AutomaticVoiceStartup.Start((ITrainerRuntime)hardwareTrainer ?? session,providerSettings,liveProvider,!coordinator.Closing && !regressionMode && !isolatedSettings && !liveAcceptance);
        }
        void OnDestroy() { connectionCancellation?.Cancel(); connectionProvider?.Dispose(); EndSimulation(); }
        bool WantsToQuit()
        {
            connectionCancellation?.Cancel();
            hardwareTrainer?.Adapter.CancelAutomaticReconnect();
            bool result = EndSimulation();
            if (!result) quitVetoes++;
            return result;
        }
        void OnDisable() { Application.wantsToQuit -= WantsToQuit; }
        bool EndSimulation()
        {
            RetainHardwareFailure(hardwareSession);
            var trainer=hardwareTrainer;
            bool ended = coordinator.End();
            if(trainer?.Adapter.Failure!=null) {
                lastHardwareFailure="Trainer ended. " + trainer.Adapter.Failure +
                    (ended && trainer.Adapter.VerifiedStopAndRelease ? " Stop and control release verified." : "");
                lastHardwareFailureRobot=trainer.Context.RobotId;
            }
            sessionError = coordinator.Error; return ended;
        }
        void StartSimulation()
        {
            if(Testing) return;
            if (!EndSimulation()) return;
            sessionError = null;
            fixtureInput = "demo";
            headphonesConfirmed=false;
            try
            {
                if (navigation.Backend != Backend.Simulated) throw new InvalidOperationException("Hardware is unavailable.");
                if(navigation.Application.Id=="manual-control") { StartManualSimulation();return; }
                var provider = navigation.Robot.Factory() as Simulation.ISimulationProvider
                    ?? throw new InvalidOperationException("Simulation provider is unavailable.");
                var preference=providerSettings.For(SelectedContext);
                liveProvider=!regressionMode && (preference.live || liveAcceptance);
                if(liveProvider && (!providerSettings.HasKey || isolatedSettings))
                    throw new InvalidOperationException("OpenAI needs a saved key. Open Settings or select Local fixture.");
                coordinator.Start(() => new Simulation.SimulationSession(provider,
                    new SessionContext(navigation.Robot.Id,navigation.Application.Id,"local-preview",Backend.Simulated),
                    liveProvider ? new OpenAiTrainerProvider(providerSettings.Credential,preference.model) : null));
                sessionError = coordinator.Error;
                if (!coordinator.Closing && session?.Adapter is Simulation.IPaceControl pace)
                    pace.SetPace(settings.Pace(session.Context));
                if(!coordinator.Closing)
                    AutomaticVoiceStartup.Start((ITrainerRuntime)hardwareTrainer ?? session,providerSettings,liveProvider,!regressionMode && !isolatedSettings && !liveAcceptance);
            }
            catch(Exception e) { sessionError = e.Message; Debug.LogException(e); }
        }

        void Awake()
        {
            Application.runInBackground = true;
            Application.wantsToQuit += WantsToQuit;
            Application.targetFrameRate = 60;
            var args=Environment.GetCommandLineArgs();
            regressionMode=Array.Exists(args,arg=>arg.EndsWith("-smoke",StringComparison.Ordinal));
            speechAcceptance=Array.IndexOf(args,"--speech-acceptance")>=0;
            audioDiagnostics=Array.IndexOf(args,"--audio-diagnostics")>=0;
            liveAcceptance=Array.IndexOf(args,"--live-acceptance")>=0 || speechAcceptance || audioDiagnostics;
            if(liveAcceptance && (regressionMode || Array.IndexOf(args,"--test-settings-root")>=0))
            { Application.Quit(1); throw new ArgumentException("Live acceptance cannot be combined with isolated/offline tests."); }
            // Explicit test storage only accepts an isolated directory under the system temp directory.
            // Tests never load the owner's key or make network calls.
            string settingsRoot=ProviderSettings.DefaultRoot;
            int testRoot=Array.IndexOf(args,"--test-settings-root");
            if(testRoot>=0)
            {
                if(testRoot+1>=args.Length) throw new ArgumentException("Missing test settings root.");
                string candidate=Path.GetFullPath(args[testRoot+1]);
                if(!candidate.StartsWith(Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
                    || !Path.GetFileName(candidate).StartsWith("robot-hub-credentials-",StringComparison.Ordinal))
                    throw new ArgumentException("Test settings must use a robot-hub-credentials-* directory under system temp.");
                settingsRoot=candidate; isolatedSettings=true;
            }
            else if(regressionMode) settingsRoot=Path.Combine(Path.GetTempPath(),"robot-hub-credentials-"+Guid.NewGuid().ToString("N"));
            providerSettings=new ProviderSettings(settingsRoot,()=>coordinator.Active==null && !Testing);
            hardwareSettings=new Hardware.HardwareSettings(settingsRoot,()=>coordinator.Active==null && !Testing);
            try { navigation = new CatalogNavigation(ProductionCatalog.Create()); }
            catch (Exception e) { startupError = e.Message; Debug.LogException(e); }
        }
        IEnumerator Start()
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--manual-smoke")>=0) {
                var routine=ManualSmoke();
                while(true) { bool next;try { next=routine.MoveNext(); }
                    catch(Exception e) { Debug.LogException(e);coordinator=new SessionCoordinator();Application.Quit(1);yield break; }
                    if(!next)break;yield return routine.Current;
                }
                Application.Quit(0);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--input-smoke")>=0)
            {
                var routine=InputSmoke();
                while(true)
                {
                    bool next;
                    try { next=routine.MoveNext(); }
                    catch(Exception e) { Debug.LogError("HUB_INPUT_FAIL: "+e.GetType().Name+" HRESULT="+e.HResult.ToString("X8")+" "+e.StackTrace); Application.Quit(1); yield break; }
                    if(!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0); yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--hardware-smoke")>=0)
            {
                var routine=HardwareSmoke();
                while(true)
                {
                    bool next;
                    try { next=routine.MoveNext(); }
                    catch(Exception e) { Debug.LogException(e); coordinator=new SessionCoordinator(); Application.Quit(1); yield break; }
                    if(!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0); yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--output-smoke")>=0)
            {
                var routine=OutputSmoke();
                while(true)
                {
                    bool next;
                    try { next=routine.MoveNext(); }
                    catch(Exception e) { Debug.LogError("HUB_OUTPUT_FAIL: "+e.GetType().Name+" HRESULT="+e.HResult.ToString("X8")+" "+e.StackTrace); Application.Quit(1); yield break; }
                    if(!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0); yield break;
            }
            if(liveAcceptance)
            {
                var routine=audioDiagnostics ? AudioDiagnostics() : speechAcceptance ? SpeechAcceptance() : LiveAcceptance();
                while(true)
                {
                    bool next;
                    try { next=routine.MoveNext(); }
                    catch { Debug.LogError(speechAcceptance ? "HUB_AUDIO_FAIL: synthetic speech acceptance incomplete." : "HUB_LIVE_FAIL: acceptance incomplete; inspect sanitized case records."); EndSimulation(); Application.Quit(1); yield break; }
                    if(!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0); yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--credentials-smoke")>=0)
            {
                yield return null;
                int exit=0;
                try { CredentialsSmoke(); }
                catch(Exception e) { Debug.LogException(e); exit=1; }
                Application.Quit(exit); yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--ethernet-smoke")>=0)
            {
                var routine=EthernetSmoke();
                while(true) {
                    bool next;
                    try { next=routine.MoveNext(); }
                    catch(Exception e) { Debug.LogException(e); EndSimulation(); Application.Quit(1); yield break; }
                    if(!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--trainer-smoke")>=0)
            {
                var routine=TrainerSmoke();
                while(true) {
                    bool next;
                    try { next=routine.MoveNext(); }
                    catch(Exception e) { Debug.LogException(e); EndSimulation(); Application.Quit(1); yield break; }
                    if(!next) break;
                    yield return routine.Current;
                }
                Application.Quit(0);yield break;
            }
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
                        string prefix = app.Id == "manual-control" ? "spot-manual" : robot.Id;
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(directory, prefix + "-session.png"));
                        yield return null;
                        navigation.SelectBackend(Backend.Hardware);
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(directory, prefix + "-hardware.png"));
                        yield return null;
                    }
                    navigation.ChangeRobot();
                }
                navigation.SelectRobot("reachy");
                navigation.SelectApplication("personal-trainer");
                OpenSettings();
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, "settings-short.png"));
                yield return null;
                connectionStatus = string.Join("\n", Enumerable.Range(1, 20).Select(index =>
                    $"Connection diagnostic line {index}. This deliberately long offline message exercises the status scrollbar."));
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, "settings-long.png"));
            }
            yield return null;
            yield return null;
            Application.Quit(result);
        }

        void CredentialsSmoke()
        {
            if(!isolatedSettings) throw new Exception("Credential smoke requires explicit isolated storage.");
            var args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,"--credentials-stage");
            if(index<0 || index+1>=args.Length) throw new Exception("Missing credential stage.");
            string stage=args[index+1];
            navigation.SelectRobot("reachy"); navigation.SelectApplication("personal-trainer");
            var context=SelectedContext;
            if(stage=="save")
            {
                if(providerSettings.HasKey || !providerSettings.SaveKey("robot-hub-offline-dummy-credential") ||
                    !providerSettings.SavePreference(context,true,"test-model") || !providerSettings.SaveVoiceEnabled(false)) throw new Exception("Packaged save failed.");
            }
            else if(stage=="reload")
            {
                if(providerSettings.Credential!="robot-hub-offline-dummy-credential" || !providerSettings.For(context).live ||
                    providerSettings.For(context).model!="test-model") throw new Exception("Packaged restart reload failed.");
                navigation.ChangeRobot(); navigation.SelectRobot("spot"); navigation.SelectApplication("exercise-trainer");
                if(!providerSettings.For(SelectedContext).live || !providerSettings.HasKey || providerSettings.VoiceEnabled) throw new Exception("Shared key/default provider/voice Off reload failed.");
                if(!providerSettings.SavePreference(SelectedContext,false,"test-model")) throw new Exception("Explicit offline choice failed.");
                StartSimulation();
                if(session==null || providerSettings.RemoveKey() || providerSettings.SaveKey("blocked-dummy-key") ||
                    providerSettings.SavePreference(SelectedContext,true,"test-model")) throw new Exception("Active simulation mutation guard failed.");
                if(!EndSimulation() || !providerSettings.SaveKey("robot-hub-offline-replacement")) throw new Exception("Post-session replacement failed.");
            }
            else if(stage=="remove")
            {
                if(providerSettings.Credential!="robot-hub-offline-replacement" || !providerSettings.RemoveKey() || !providerSettings.SaveVoiceEnabled(true)) throw new Exception("Packaged replacement/removal failed.");
            }
            else if(stage=="absent")
            {
                if(providerSettings.HasKey || !providerSettings.VoiceEnabled) throw new Exception("Removed credential/voice On reload failed.");
                ProviderSettingsChecks.Run();
            }
            else throw new Exception("Unknown credential stage.");
            if(OpenAiTrainerProvider.RequestsStarted!=0) throw new Exception("Credential workflow unexpectedly sent a request.");
            Debug.Log("HUB_CREDENTIAL_STAGE_PASS: "+stage+"; no provider requests.");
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
                if(session.Dialogue.Conversation.Count!=0) throw new Exception("New session inherited dialogue memory");
                session.Dialogue.Submit("hello"); session.Step(.5);
                var memory=session.Dialogue.Conversation;
                if(memory.Count!=1) throw new Exception("Packaged dialogue memory missing");
                string command = Simulation.SimulationChecks.MotionCommand(robot);
                if (previous != null && (adapter.Execute(previous.Context,command) || previous.Accepting))
                    throw new Exception("Old session remained actionable");
                if (!adapter.Execute(adapter.Context,command)) throw new Exception("Motion rejected");
                session.Step(.2);
                if (iteration % 3 == 1) adapter.Pause();
                if (iteration % 3 == 2) adapter.Disconnect();
                float position = adapter.MotionValue;
                if (!EndSimulation()) throw new Exception("Integration shutdown failed");
                if(!memory.Closed || memory.Count!=0) throw new Exception("Session shutdown retained dialogue history");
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
            var stoppedSpot = session.Visual as Robots.Spot.SpotVisual;
            var frozenFeet = stoppedSpot == null ? null : Enumerable.Range(0, 4).Select(stoppedSpot.FootPosition).ToArray();
            for(int i=0;i<100;i++) session.Step(.02);
            Simulation.SimulationChecks.Require(first.MotionValue==frozen,"visible session stopped");
            Simulation.SimulationChecks.Require(session.Visual.DisplayedMotionValue==visualFrozen,"stopped rendered transform remains frozen");
            if (stoppedSpot != null)
                Simulation.SimulationChecks.Require(frozenFeet.SequenceEqual(Enumerable.Range(0, 4).Select(stoppedSpot.FootPosition)),
                    "stopped Spot foot poses remain frozen");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-stopped.png"));
            yield return null;
            StartSimulation();
            Simulation.SimulationChecks.Require(!session.Adapter.Execute(first.Context,command),"old session command rejected after replacement");
            session.Adapter.Execute(session.Adapter.Context,command);
            var walkingSpot = session.Visual as Robots.Spot.SpotVisual;
            float highestToe = 0;
            for(int i=0;i<600;i++)
            {
                session.Step(.02);
                if (walkingSpot != null)
                    highestToe = Mathf.Max(highestToe, walkingSpot.FootPosition(0).y);
            }
            Simulation.SimulationChecks.Require(session.Adapter.Phase==Simulation.ActionPhase.Completed,"rendered session completed");
            if (walkingSpot != null)
            {
                Simulation.SimulationChecks.Require(highestToe > .07f, "Spot lifts its feet during lateral travel");
                for (int i = 0; i < 4; i++)
                    Simulation.SimulationChecks.Require(Mathf.Abs(walkingSpot.FootPosition(i).y - .035f) < .001f,
                        "Spot lands all feet at its destination");
            }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-completed.png"));
            yield return null;
            if(robot=="spot")
            {
                StartSimulation();
                var spotVisual = (Robots.Spot.SpotVisual)session.Visual;
                var standingFeet = Enumerable.Range(0, 4).Select(spotVisual.FootPosition).ToArray();
                session.Adapter.Execute(session.Adapter.Context,"body-demo");
                for(int i=0;i<135;i++) session.Step(.02);
                Simulation.SimulationChecks.Require(session.Visual.DisplayedMotionValue<-.049f,"visible body preview lowered five centimetres");
                for (int i = 0; i < standingFeet.Length; i++)
                    Simulation.SimulationChecks.Require(Vector3.Distance(standingFeet[i], spotVisual.FootPosition(i)) < .001f,
                        "Spot push-up keeps each foot planted");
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
            if(robot=="reachy") foreach(var exercise in Applications.Reachy.ReachyExerciseCatalog.All)
            {
                StartSimulation();
                session.Dialogue.Submit(exercise.RepeatEligible ? "show "+exercise.Id : "show a celebration");
                for(int step=0;step<155;step++) session.Step(.02);
                Simulation.SimulationChecks.Require(session.Dialogue.Stage==FixtureStage.Acting && session.Adapter.MotionValue>.1,"catalog visible action "+exercise.Id);
                Simulation.SimulationChecks.Require(Math.Abs(session.Visual.DisplayedMotionValue-session.Adapter.MotionValue)<.03,"catalog visual/telemetry "+exercise.Id);
                scroll=Vector2.zero; session.Render(); yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"reachy-catalog-"+exercise.Id+".png")); yield return null;
                for(int step=0;step<500;step++) session.Step(.02);
                Simulation.SimulationChecks.Require(session.Dialogue.Stage==FixtureStage.Completed && session.Adapter.MotionValue==0,"catalog completion "+exercise.Id);
                EndSimulation();
            }
            if(robot=="spot")
            {
                StartSimulation(); session.Dialogue.Submit("walk two rounds");
                for(int step=0;step<155;step++) session.Step(.02);
                var spot=(Robots.Spot.SpotSimulation)session.Adapter;
                Simulation.SimulationChecks.Require(session.Dialogue.Stage==FixtureStage.Acting && spot.Position<-.1f,"visible walking round");
                Simulation.SimulationChecks.Require(Math.Abs(session.Visual.DisplayedMotionValue-spot.Position)<.02,"walking visual telemetry");
                scroll=Vector2.zero; session.Render(); yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"spot-round-moving.png")); yield return null;
                spot.Pause(); float x=spot.Position; for(int step=0;step<100;step++) session.Step(.02);
                Simulation.SimulationChecks.Require(spot.Position==x,"walking pause");
                session.Render(); yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"spot-round-paused.png")); yield return null;
                spot.Resume(); for(int step=0;step<2500;step++) session.Step(.02);
                Simulation.SimulationChecks.Require(spot.CompletedRounds==2 && spot.Station=="CENTER" && session.Dialogue.Stage==FixtureStage.Completed,"visible round completion");
                session.Render(); yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"spot-round-completed.png")); yield return null;
                EndSimulation();
            }
            StartSimulation();
            session.Dialogue.Submit(robot=="reachy" ? "micro-break" : "pushups 3");
            for(int step=0;step<155;step++) session.Step(.02);
            Simulation.SimulationChecks.Require(session.Dialogue.Stage==FixtureStage.Acting && Math.Abs(session.Adapter.MotionValue)>.01,"visible complete-routine motion");
            scroll=Vector2.zero; session.Render(); yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-routine-moving.png")); yield return null;
            session.Dialogue.Control("pause"); float routineHeld=session.Adapter.MotionValue;
            for(int step=0;step<100;step++) session.Step(.02);
            Simulation.SimulationChecks.Require(session.Adapter.MotionValue==routineHeld && session.Gateway.RoutinePaused,"visible routine pause");
            session.Dialogue.Control("resume");
            for(int step=0;step<2000;step++) session.Step(.02);
            Simulation.SimulationChecks.Require(session.Dialogue.Stage==FixtureStage.Completed && Math.Abs(session.Adapter.MotionValue)<.001,"visible routine completion after explicit resume");
            session.Render(); yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,robot+"-routine-completed.png")); yield return null;
            EndSimulation();
            Debug.Log("HUB_SIMULATION_PASS: " + robot + "/" + app + " simulated/fixture/text-test; visual motion, dialogue JSON pipeline, stop, fresh session and completion");
        }
        void OnGUI()
        {
            if (title == null) InitializeLayout();
            ResetPageScroll();
            if (manualSession != null) { DrawManualControl(); return; }

            float scale = Mathf.Min(1, Screen.width / 760f, Screen.height / 480f);
            if (scale <= 0) return;
            uiWidth = Screen.width / scale;
            uiHeight = Screen.height / scale;
            var matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(scale, scale, 1));
            try
            {
                Fill(new Rect(0, 0, uiWidth, uiHeight), PageColor);
                if (hardwareTrainer != null) DrawHardwareTrainer();
                else if (hardwareSession != null) DrawHardwareSession();
                else if (session != null) DrawSimulation();
                else DrawLibrary();
            }
            finally { GUI.matrix = matrix; }
        }

        void DrawLibrary()
        {
            bool hasRobot = navigation?.Robot != null;
            bool hasApp = navigation?.Application != null;
            BeginPanel(PageRect(1000));
            GUILayout.BeginHorizontal();
            GUILayout.Label("Robot Hub", title);
            GUILayout.FlexibleSpace();
            bool wasSettings = showSettings;
            if (!wasSettings && ActionButton("Settings / AI provider")) OpenSettings();
            GUILayout.EndHorizontal();
            GUILayout.Space(14);
            BeginPageScroll();
            if (wasSettings)
            {
                DrawSettings();
                EndPageScroll();
                StatusPanel(ref noticeScroll, connectionStatus, 62);
                GUILayout.Space(8);
                GUI.enabled = !Testing;
                if (ActionButton("Back to robot library")) { keyInput = ""; showSettings = false; }
                GUI.enabled = true;
                GUILayout.EndArea();
                return;
            }

            if (startupError != null)
                StatusPanel(ref statusScroll, "Catalog unavailable: " + startupError, 110);
            else if (navigation.Robot == null)
            {
                PageHeading("Choose a robot");
                foreach (var robot in navigation.Catalog.Robots)
                    if (ActionButton(robot.Name + "  ›", 160, height: 50)) navigation.SelectRobot(robot.Id);
            }
            else if (navigation.Application == null)
            {
                GUILayout.Label("Robots / " + navigation.Robot.Name, caption);
                PageHeading(navigation.Robot.Name + " application library");
                foreach (var app in navigation.Catalog.ForRobot(navigation.Robot.Id))
                    if (ActionButton(app.Name + "  ›", height: 50)) navigation.SelectApplication(app.Id);
            }
            else
            {
                GUILayout.Label("Robots / " + navigation.Robot.Name, caption);
                PageHeading(navigation.Application.Name);
                int selected = ChoiceGrid((int)navigation.Backend, new[] { "Simulation", "Hardware" }, 2, 276);
                if (selected != (int)navigation.Backend) navigation.SelectBackend((Backend)selected);
                GUILayout.Space(16);
                if (navigation.Application.Id == "manual-control") DrawManualSetup();
                else if (navigation.Backend == Backend.Hardware) DrawHardwareSettings();
                else
                {
                    var preference = providerSettings.For(SelectedContext);
                    string readiness = navigation.Readiness;
                    GUI.enabled = string.IsNullOrEmpty(readiness);
                    if (ActionButton("Start local simulation", style: primaryButton)) StartSimulation();
                    GUI.enabled = true;
                    GUILayout.Space(8);
                    StatusPanel(ref statusScroll, Lines(readiness,
                        preference.live ? "Dialogue: OpenAI / " + preference.model : "Dialogue: local fixture (offline)",
                        providerSettings.VoiceEnabled ? "Ready OpenAI simulations use the default Windows microphone and output. English turns are sent after a quiet gap. Replies use an AI-generated voice. Recordings are not saved." : "Voice is off. You can turn it on in Settings or during a session."), 100);
                }
            }
            EndPageScroll();
            if (hasApp)
                StatusPanel(ref noticeScroll, sessionError ?? "Session inactive", 46);
            if (hasRobot)
            {
                GUILayout.Space(8);
                GUILayout.BeginHorizontal();
                if (ActionButton("Back")) navigation.Back();
                if (ActionButton("Change robot")) navigation.ChangeRobot();
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
        }

        void DrawSettings()
        {
            PageHeading("Settings / AI provider");
            if(isolatedSettings) GUILayout.Label("ISOLATED TEST STORAGE · Network disabled",body);
            bool voiceOn=CheckBox(providerSettings.VoiceEnabled,"Automatic voice on (both trainers)");
            if(voiceOn!=providerSettings.VoiceEnabled) providerSettings.SaveVoiceEnabled(voiceOn);
            StatusPanel(ref statusScroll, Lines(providerSettings.VoiceStatus, providerSettings.Status), 68);
            GUILayout.Space(14);
            PageHeading("OpenAI key");
            GUILayout.Label("One OpenAI key is shared by Reachy and Spot on this Windows account.",body);
            GUI.enabled=!Testing;
            GUILayout.Label("API key (hidden; leave blank to keep the saved key)",body);
            keyInput=PasswordField(keyInput);
            GUILayout.BeginHorizontal();
            if(ActionButton("Save on this device", style: primaryButton))
            {
                if(providerSettings.SaveKey(keyInput)) { keyInput=""; connectionStatus="Connection not tested."; }
            }
            if(ActionButton("Remove saved key"))
            {
                if(providerSettings.RemoveKey()) { keyInput=""; connectionStatus="Connection not tested."; }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(14);
            PageHeading("Provider and model");
            var context=SelectedContext;
            if(context==null) GUILayout.Label("Select a robot and application to configure its provider/model and test connection.",body);
            else
            {
                GUILayout.Label(navigation.Robot.Name+" / "+navigation.Application.Name+" / "+navigation.Backend,body);
                liveInput=ChoiceGrid(liveInput ? 1 : 0,new[]{"Local fixture","OpenAI live"},2,276)==1;
                GUILayout.Label("Model ID",body);
                modelInput=TextField(modelInput,120);
                if(ActionButton("Save provider and model", style: primaryButton) && providerSettings.SavePreference(context,liveInput,modelInput))
                    connectionStatus="Connection not tested.";
                var saved=providerSettings.For(context);
                StatusPanel(ref detailScroll, Lines(providerSettings.PreferenceStatus,
                    "Saved selection: "+(saved.live ? "OpenAI / "+saved.model : "Local fixture")+". Test connection uses saved model: "+saved.model), 72);
                GUILayout.Label("Test connection sends a fixed greeting to OpenAI. Saving alone sends nothing.",body);
                GUILayout.Label("Live text sends recent session turns with each request. Memory stays local until sent and clears on STOP or session end.",body);
                GUI.enabled=!Testing && providerSettings.HasKey && !isolatedSettings;
                GUILayout.BeginHorizontal();
                if(ActionButton("Test connection")) TestConnection();
                GUI.enabled=Testing;
                if(ActionButton("Cancel connection test")) { connectionCancellation.Cancel(); connectionStatus="Cancelling connection test…"; }
                GUILayout.EndHorizontal();
            }
            GUI.enabled=true;
        }

        void DrawSimulation()
        {
            var active = session;
            var adapter = active.Adapter;
            float panelWidth = Mathf.Clamp(uiWidth * .4f, 420, 500);
            BeginPanel(new Rect(20, 18, panelWidth, uiHeight - 36));
            GUILayout.Label(navigation.Robot.Name + " simulation", title);
            GUILayout.Label(navigation.Application.Name, caption);
            GUILayout.Label(liveProvider ? "OpenAI live · " + (active.Voice == null ? "Text" : "Voice enabled") : "Local fixture · Text-test", caption);
            GUILayout.Space(5);
            if(ActionButton(coordinator.Closing ? "STOP / Retry shutdown" : "STOP", 222, stopButton, 44))
            {
                active.Gateway.Stop();
                if (coordinator.Closing) EndSimulation();
            }
            if(session==null) { GUILayout.EndArea(); return; }
            GUI.enabled=!coordinator.Closing && adapter.Accepting;
            DrawTrainerControls(active);
            GUI.enabled=true;
            GUILayout.Space(8);
            BeginPageScroll();
            PageHeading("Trainer dialogue");
            StatusPanel(ref dialogueScroll, Lines(sessionError, "State: " + adapter.State + " / " + adapter.Phase + " · " + active.Dialogue.Stage,
                active.Dialogue.Message, active.Gateway.RoutineMessage == active.Dialogue.Message ? null : active.Gateway.RoutineMessage,
                "Session memory: " + active.Dialogue.Conversation.Count + " / " + TrainerConversation.MaxTurns + " turns" +
                (active.Dialogue.Conversation.Truncated ? " (older turns discarded)" : "")), 134);
            GUILayout.BeginHorizontal();
            fixtureInput=TextField(fixtureInput,128,contentWidth - 138);
            GUI.enabled=active.Voice?.InputBusy!=true && active.Dialogue.CanSubmit && adapter.Accepting;
            if(ActionButton("Send test text", 124, primaryButton)) { active.Dialogue.Submit(fixtureInput); fixtureInput=""; }
            GUI.enabled=true;
            GUILayout.EndHorizontal();
            if(liveProvider) DrawVoice(active);
            GUILayout.Space(14);
            PageHeading("Direct simulation controls");
            GUILayout.Label("Routes and routines announce each segment.", caption);
            GUI.enabled = !coordinator.Closing && active.Voice?.InputBusy!=true && !active.Dialogue.Busy && adapter.Accepting && adapter.State == Simulation.ActivityState.Idle;
            float commandWidth = (contentWidth - 12) / 2;
            for (int i = 0; i < adapter.Commands.Count; i++)
            {
                if (i % 2 == 0) GUILayout.BeginHorizontal();
                var command = adapter.Commands[i];
                if (ActionButton(command.Label, commandWidth, height: 46)) active.Gateway.Submit(active.Gateway.Proposal(command.Id));
                if (i % 2 != 0 || i == adapter.Commands.Count - 1) GUILayout.EndHorizontal();
            }
            if(adapter is Simulation.IExerciseSession && ActionButton("Start three-movement break"))
                active.Dialogue.Submit("micro-break");
            GUI.enabled = !coordinator.Closing && adapter.Accepting;
            if(adapter is Simulation.IPaceControl)
            {
                GUILayout.BeginHorizontal();
                if(ActionButton("Slow") && active.Dialogue.Control("pace-slow")) settings.SetPace(active.Context,"slow");
                if(ActionButton("Normal") && active.Dialogue.Control("pace-normal")) settings.SetPace(active.Context,"normal");
                GUILayout.EndHorizontal();
            }
            GUI.enabled = true;
            GUILayout.Space(14);
            PageHeading("Simulation details");
            StatusPanel(ref statusScroll, Lines(adapter.Feedback, adapter.Telemetry), 144);
            if(!liveProvider) DrawVoice(active);
            GUILayout.Space(14);
            PageHeading("Test controls");
            GUILayout.Label("Next command fault", caption);
            GUI.enabled = adapter.Accepting && adapter.State == Simulation.ActivityState.Idle;
            adapter.NextFault = (Simulation.FaultMode)ChoiceGrid((int)adapter.NextFault, Enum.GetNames(typeof(Simulation.FaultMode)), 3, 328);
            GUI.enabled = true;
            StatusPanel(ref detailScroll, "Ignored stale replies: " + adapter.IgnoredStaleReplies, 35);
            if(ActionButton("New simulation")) StartSimulation();
            GUILayout.BeginHorizontal();
            if(ActionButton("End and return to library") && EndSimulation()) navigation.Back();
            if(ActionButton("Change robot") && EndSimulation()) navigation.ChangeRobot();
            GUILayout.EndHorizontal();
            EndPageScroll(); GUILayout.EndArea();
            if(session == null) return;
            var preview = new Rect(panelWidth + 34, 18, uiWidth - panelWidth - 54, uiHeight - 36);
            Fill(preview, InsetColor);
            Fill(new Rect(preview.x, preview.y, preview.width, 1), RuleColor);
            GUI.Label(new Rect(preview.x + 12, preview.y + 8, preview.width - 24, 26), "Local preview", subtitle);
            GUI.DrawTexture(new Rect(preview.x + 8, preview.y + 40, preview.width - 16, preview.height - 116), session.Texture, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(preview.x + 12, preview.yMax - 68, preview.width - 24, 62),
                "SIMULATION ONLY\nSchematic motion; no balance, collision or physical safety validation.", caption);
        }

        void DrawTrainerControls(ITrainerRuntime active)
        {
            GUILayout.BeginHorizontal();
            if (ActionButton("Pause", 72)) active.Dialogue.Control("pause");
            if (ActionButton("Resume", 86)) active.Dialogue.Control("resume");
            if (ActionButton("Skip", 72)) active.Dialogue.Control("skip");
            if (ActionButton("Just talk", 90)) active.Dialogue.Submit("just talk");
            GUILayout.EndHorizontal();
        }
    }
}
