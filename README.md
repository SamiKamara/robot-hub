# Robot Hub

Current Reachy preview (2026-09-29) starts with arms down and slight elbow flexion.
All six motions are authored relative to that relaxed pose, with return on normal
completion; STOP holds. Catalog revision: `reachy-relaxed-motions-v3`.
Historical T-pose geometry notes are superseded; see the current pose evidence
in `docs/testing/RELAXED_POSE.md` (from the Robot Hub root).

**P05 credential milestone implemented and tested:** save the API key in Settings / AI provider, reload it on future starts, and replace/remove it there. One Windows-protected key serves both robots; provider/model preferences are scoped. See [local credentials](docs/architecture/LOCAL_CREDENTIALS.md) and [live setup](docs/testing/LIVE_OPENAI_SETUP.md). Saved-key OpenAI text-to-action checks now pass on both simulations; see [live evidence](docs/testing/P05_LIVE.md). P05 preview integration now includes bounded session memory and two passing 70-check live runs with synthetic wording review. See [context evidence](docs/testing/P05_CONTEXT.md). P06 now has an English push-to-record speech preview; [speech setup and remaining checks](docs/testing/P06_SPEECH.md).


One Unity application, managed from the Gradu repository. Startup: **robot → application → session configuration**, with simulation as default.

- Reachy → Personal Trainer Software
- Spot → Exercise Trainer Software

Start with [AGENTS.md](AGENTS.md), [PROJECT_PLAN.md](PROJECT_PLAN.md), [CURRENT.md](docs/status/CURRENT.md) and [ROADMAP.md](docs/status/ROADMAP.md). Module specifications are under `modules/robots/`. Additional robots and applications can be registered later; no extra implementation is included now.

P00/P01 and P02 provide the catalog and both local kinematic simulations in one Windows build. Choose a robot and its application, keep Simulation selected, then Start local simulation. Reachy offers five named simulated exercises, an explicit celebration gesture and repeat of the last completed exercise; Spot offers station travel, pace and a CENTER-only body preview. STOP holds the current pose; New simulation starts fresh. Failure injection controls are available below the motion controls. The Hardware view provides operator connection/readback and reviewed H1 controls; trainer hardware actions remain disabled. Reachy micro-break sequencing, Spot full sessions and physical qualification remain pending; walking rounds are accepted and available in the latest tested build. English voice is available as an explicitly enabled half-duplex preview in live sessions.

On the development PC, open **Robot Hub - Latest Build** on the Desktop. It points
to the latest tested complete build in `builds/latest/windows/`, starts normally
and does not require a terminal. Select a robot and application, then open
Settings / AI provider to save the key and provider/model selection. Save sends
no request; Test connection explicitly sends a fixed greeting to OpenAI.

## Run locally

The [lab visit reported 2026-10-03](docs/testing/LAB_VISIT_REPORTED_2026-10-03.md)
records the old Reachy app test at `192.168.1.118` on Reachy's own Wi-Fi, Spot's
own Wi-Fi management address `192.168.80.3`, and guided tablet-control practice.
The owner is ready for own-software motion tests. The Hub now includes both operator adapters with offline software evidence.
See [bridge setup](bridges/SETUP.md) and [adapter tests](docs/testing/P02_ADAPTER_SOFTWARE.md).
Actual compatibility/profiles and individual H1 tests are still pending; full hardware trainer integration in P09 and H2 qualification follow.
The earlier [Finnish connection guide](../Robottien_yhteys_ja_perustestit_2026-10-01.md)
is preparation history and now points to the reported facts.

Requirements: Windows, Python 3.10+ and Unity **2022.3.62f3** with Windows standalone support and a working editor license. No pip packages, robot SDK or cloud keys are needed for the shell or these local simulations. The editor defaults to Unity Hub's standard Windows installation path; set `UNITY_EDITOR` if installed elsewhere. Close the project's editor before batch commands.

From `C:/Users/samin/Desktop/Gradu/robot-hub`:

```powershell
python tools/task.py doctor
python tools/task.py test fast
python tools/task.py build windows
python tools/task.py test credentials
python tools/task.py test integration
python tools/task.py test hardware
python tools/task.py smoke
python tools/task.py test simulation --robot reachy --app personal-trainer
python tools/task.py test simulation --robot spot --app exercise-trainer
python tools/task.py launch
```

Alternatively open `unity/` in the pinned editor and open `Assets/RobotHub/Scenes/Hub.unity`, then Play. The Windows executable is `builds/windows/RobotHub.exe`; retain its entire containing build directory when copying it. `artifact.json` identifies all build files with hashes. Outputs and full local editor/player logs are ignored by Git.

`python tools/task.py test fast --intentional-failure` must exit **1**; it checks failure propagation and is not a passing suite. Normal fast tests and build exit 0 only after their Unity success marker and exit code agree. `test integration` runs packaged lifecycle, process and fault checks outside the checkout. Simulation tests require explicit matching robot/app IDs and exercise the real built player, including visible movement and stopping; build first. No CLI command activates hardware. `test credentials` uses isolated dummy values and four separate player processes, including a relocated build. It never reads the normal credential store or makes network requests.

`python tools/task.py live-acceptance` explicitly sends a fixed synthetic corpus to OpenAI using the saved in-app credential. It runs both simulations without changing provider preferences; it is separate from all offline regression commands. It records sanitized results and captures only synthetic failure screens when needed.

`smoke` opens the player briefly, runs contract and imported-component checks, captures robot/library/backend views in `test-results/`, and exits. It is a shell check, not an interactive robot simulation or hardware qualification. `status` prints the current handoff. Configuration example: `config/session.example.json` (documentation only, not yet a runtime loader).

See [source audit](docs/architecture/SOURCE_AUDIT.md), [contracts](docs/architecture/CONTRACTS.md) and [evidence](docs/testing/P00_P01.md). Previous separate-project plans are archived and superseded.

P02 fidelity and reuse: [simulation architecture](docs/architecture/SIMULATION.md). Test evidence: [P02](docs/testing/P02.md). These previews do not validate physical safety, balance or actual robot motion limits.

## Try English voice

Select OpenAI live, start a simulation and scroll to **Enable voice for this session**.
Choose your microphone, press **Record a turn**, then **Finish & send audio** before
15 seconds. Try "Show the elbow preview" (Reachy) or "Go right" (Spot). Replies use
an AI-generated voice on the selected Windows output. Choose a device and use
**Test selected output** to check it. The initial default is pinned for the session;
there is no automatic fallback. The app does not save recordings.
Use **STOP** to interrupt. Ordinary turn recording is disabled while processing,
speaking or moving; optional local STOP listening is described below. A recorded
bare "Stop" ends an idle session after transcription. Reachy has a positive owner
microphone report; owner functional acceptance now covers both branches; measured error rates were not supplied.

Optional **Enable local STOP listening** adds a Windows keyword listener independent
of cloud responses. Confirm headphones first and use Windows English speech input
(which may differ from the recording device). It starts only on explicit enable,
resets on session end and has owner functional acceptance. Operator STOP remains
available. The owner confirms all outstanding user trials functional on both branches. See [listener tests](docs/testing/P06_STOP_LISTENER.md).

Output routing uses session-owned Windows WASAPI. Device loss/master mute stops
the session; audible route/device checks have owner functional acceptance; robot hardware remains unqualified. See
[output tests](docs/testing/P06_OUTPUT_ROUTING.md). Vendored NAudio/WDL attribution,
Mono compatibility patch and rebuild procedure are recorded in
[dependency notes](unity/Assets/RobotHub/ThirdParty/NAudio/README.md).

P06 is accepted for the current local simulation preview; see
[owner confirmation](docs/testing/P06_USER_ACCEPTANCE.md). P08-R/P08-S session work
remains pending after adapter preparation or during hardware waits. This does not
close physical robot or participant-study gates.

## Reachy exercise catalog

The simulation catalog contains elbow bend, shoulder movement, side reach,
alternating elbows, forward arm movement and a celebration gesture. Try “Show
shoulder mobility”, then “Repeat that” after completion, or explicitly “Celebrate”.
Repeat uses the last fully completed exercise in this session; celebration does not
replace it. No prior exercise yields clarification. “Done” alone does not start motion.
Voice requests wait for the complete spoken announcement before movement. Direct
simulation buttons bypass speech and are labelled accordingly. All motion values
are visualization offsets; hardware qualification remains open.
See [P07-R catalog and evidence](docs/testing/P07_REACHY_CATALOG.md).


## Spot walking rounds — simulation

Available in the tested Desktop Latest Build. See docs/status/CURRENT.md and
docs/testing/AUDIO_REQUEST_INVESTIGATION.md for final acceptance and retained limitations.

From CENTER, try “walk one round”, “walk two rounds” or “walk three rounds”. A round
is CENTER → LEFT → CENTER → RIGHT → CENTER. “One more round” requests one new round
when idle. “Slower” or “normal pace” selects a predefined simulation profile; during
motion use the operator pace/pause/resume buttons. STOP ends the session. Use “go center”
first when starting at an endpoint; the app never inserts a hidden preparatory trip.

The next destination and confirmed simulated rounds are shown. Spoken requests wait
for the complete route announcement; direct simulation buttons bypass speech.
See [route contract and evidence](docs/testing/P07_SPOT_ROUTES.md). Physical navigation
and full spoken-session sequencing remain unqualified/pending respectively.

For fixed, opt-in cloud speech timing diagnostics: `python tools/task.py audio-diagnostics`.
This uses four synthetic inputs with the saved credential; no microphone, playback or robot session.

## Operator hardware preparation

Select Hardware after the robot/application, enter its explicit bridge runtime and
review the editable instance/endpoint. Connect reads state only. Follow
[setup](bridges/SETUP.md) and [H1 preparation](docs/testing/H1_PREPARATION.md).
Unreviewed profiles cannot move; Spot control handover is a separate explicit action.
STOP and disconnect retain unresolved ownership and await verified stop/release.
`test hardware` runs relocated process/SDK-boundary doubles and deliberately invalid
endpoints only; it never contacts robots or reads the owner's secrets.
