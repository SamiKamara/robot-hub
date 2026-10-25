# Robot Hub

Current Reachy preview (2026-09-29) starts with arms down and slight elbow flexion.
All six motions are authored relative to that relaxed pose, with return on normal
completion; STOP holds. Catalog revision: `reachy-relaxed-motions-v3`.
Historical T-pose geometry notes are superseded; see the current pose evidence
in `docs/testing/RELAXED_POSE.md` (from the Robot Hub root).

**P05 credential milestone implemented and tested:** save the API key in Settings / AI provider, reload it on future starts, and replace/remove it there. One Windows-protected key serves both robots; provider/model preferences are scoped. See [local credentials](docs/architecture/LOCAL_CREDENTIALS.md) and [live setup](docs/testing/LIVE_OPENAI_SETUP.md). Saved-key OpenAI text-to-action checks now pass on both simulations; see [live evidence](docs/testing/P05_LIVE.md). P05 preview integration now includes bounded session memory and two passing 70-check live runs with synthetic wording review. See [context evidence](docs/testing/P05_CONTEXT.md). The accepted P06/P08 build uses an English manual-turn speech preview; [historical speech evidence](docs/testing/P06_SPEECH.md). **P08-Z automatic hands-free voice is bundled in the tested Spot preparation build, with controlled and native endpoint regressions. P08-Z is accepted for simulation: the owner confirms both real-microphone interfaces work, recorded 2026-10-25.** See [automatic voice](docs/architecture/AUTOMATIC_VOICE.md) and [pending acceptance](docs/testing/P08_AUTOMATIC_VOICE.md).


One Unity application, managed from the Gradu repository. Startup: **robot → application → session configuration**, with simulation as default.

- Reachy → Personal Trainer Software
- Spot → Exercise Trainer Software
- Spot → Manual Control — auxiliary operator utility, outside thesis research,
  trainer MVP and participant evaluation. Xbox, keyboard and touchscreen controls;
  no AI/voice. See [operation and scope](modules/robots/spot/apps/manual-control/PLAN.md).

Start with [AGENTS.md](AGENTS.md), [PROJECT_PLAN.md](PROJECT_PLAN.md), [CURRENT.md](docs/status/CURRENT.md) and [ROADMAP.md](docs/status/ROADMAP.md). Module specifications are under `modules/robots/`. Further robots and applications can be registered later.

Choose a robot and its application, keep Simulation selected, then Start local simulation. Reachy offers five named exercises, a three-movement desk break, completed-exercise repeat and celebration. Spot offers configured station travel, one to three walking rounds, one to three robot push-up-like demonstrations, pace and celebration. P08 adds application-authored step narration, pause/resume, skip and explicit recovery in both simulated trainer sessions; see [session behavior and evidence](docs/testing/P08_SESSIONS.md). STOP holds the current pose and ends the session; New simulation starts fresh. Failure injection controls are below the motion controls. The Hardware view provides operator connection/readback and reviewed H1 controls; trainer hardware actions remain disabled. P09 implements the full hardware trainer path, while H1/H2 physical qualification remains pending. P08-Z changes English voice to automatic half-duplex turns in ready live simulations; the Desktop build includes those changes and the tested Spot startup repair. See [pre-lab acceptance](docs/testing/SPOT_READBACK_PREPARATION_2026-10-13.md); P08-Z's basic simulation microphone acceptance is now complete; see the 2026-10-25 acceptance record.

On either development PC, open **Robot Hub - Latest Build** on its Windows Desktop.
Each machine maintains its own shortcut to the latest locally tested complete
build in that checkout's `builds/latest/windows/`, updated after passing Windows
build checks. This includes the `C:/Users/Sami/` machine added on 2026-10-24 and
the earlier `C:/Users/samin/` machine. The shortcut starts normally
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

From this checkout's `robot-hub/` directory (for example,
`C:/Users/Sami/Desktop/gradu/robot-hub` on the machine added on 2026-10-24):

```powershell
python tools/task.py doctor
python tools/task.py test fast
python tools/task.py build windows
python tools/task.py test credentials
python tools/task.py test integration
python tools/task.py test hardware
python tools/task.py test manual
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

The latest tested Desktop build includes P08-Z automatic voice. An eligible
ready OpenAI simulation starts with actual Windows
default input/output and hands-free English turns. Fresh simulation provider
scopes default live when a usable saved key exists; saved Local fixture choices
remain offline and hardware defaults stay offline. Global Voice On/Off is stored
in nonsecret `voice-v1.json`; explicit Off persists across both trainers/relaunch.
Speak and let a quiet gap end the turn. Capture pauses during STT/provider/TTS/
narration/playback and rearms after output settles. Speech onset pauses executing
motion; continuing needs explicit Resume. Audio options retain manual devices,
manual recording and retry. A 15-second turn is discarded without submission and
listening suspends until explicit retry. The build and affected regressions are
recorded in [Spot preparation acceptance](docs/testing/SPOT_READBACK_PREPARATION_2026-10-13.md).
Full automatic live speech and actual human acoustic observations remain pending.

For a manual turn, open Audio options in a ready OpenAI simulation and use **Enable voice for this session**.
Choose your microphone, press **Record a turn**, then **Finish & send audio** before
15 seconds. Try "Show the elbow preview" (Reachy) or "Go right" (Spot). Replies use
an AI-generated voice on the selected Windows output. Choose a device and use
**Test selected output** to check it. The initial default is pinned for the session;
there is no automatic fallback. The app does not save recordings.
Use **STOP** to interrupt. **Record a turn** is available during executing movement
and pauses that movement; continuing requires explicit Resume. Recording is
unavailable during provider processing, narration or playback. The preview remains
half duplex; optional local STOP listening is described below. A recorded
bare "Stop" ends the session after transcription. Reachy has a positive owner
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

P06 is accepted for the local simulation preview; see
[owner confirmation](docs/testing/P06_USER_ACCEPTANCE.md). P08 adds simulated
session sequencing; its software/synthetic tests are separate from human
acceptance of the new routines and real-room acoustics. Physical robot and
participant-study gates remain open.

## Reachy exercise catalog

The simulation catalog contains elbow bend, shoulder movement, side reach,
alternating elbows, forward arm movement and a celebration gesture. Try “Show
shoulder mobility”, then “Repeat that” after completion, or explicitly “Celebrate”.
Repeat uses the last fully completed exercise in this session; celebration does not
replace it. “Start a desk break” requests elbow bend, shoulder mobility and
alternating elbows, each announced separately before its movement. The whole break
completes only after all three children complete. “Easier” selects the existing
elbow animation and “another” another existing catalog exercise when a completed
exercise is available; otherwise the app clarifies. No difficulty or person’s
performance is measured. Voice requests wait for the complete spoken announcement before movement. Direct
simulation buttons bypass model selection; routes/routines retain their segment
announcements. All motion values
are visualization offsets; hardware qualification remains open.
See [P07-R catalog and evidence](docs/testing/P07_REACHY_CATALOG.md).

Pause during an active movement holds its unfinished progress. Explicit Resume
checks readiness and reannounces before continuation. Pause while a request is
still being processed, initially announced or awaiting dispatch discards that
pending request; choose a new action to continue. Skip discards the old request
and its remaining steps while holding the current pose. A new Reachy action
smoothly returns that held pose to authored rest before its own playback.
Local “just talk”, “no thanks”, “done”, “finished” and “I'm done” cancel old work
and give a talk-only response without asking the provider to select a movement.
They do not count human exercise or end the session; use STOP to end it.
These controls do not require cloud interpretation. See
[routine contracts](docs/architecture/TRAINER_ROUTINES.md).

## Spot exercise session — simulation

Available in the tested Desktop Latest Build. See docs/status/CURRENT.md and
docs/testing/AUDIO_REQUEST_INVESTIGATION.md for final acceptance and retained limitations.

From CENTER, try “walk one round”, “walk two rounds” or “walk three rounds”. A round
is CENTER → LEFT → CENTER → RIGHT → CENTER. “One more round” requests one new round
when idle. “Slower” or “normal pace” selects a predefined simulation profile; during
motion these exact local text controls, “slow pace” and operator pace buttons change
speed while preserving the current route and round progress. A paused route remains
paused until explicit Resume. Operator pause/resume/skip also remain available.
STOP ends the session. Use “go center”
first when starting at an endpoint; the app never inserts a hidden preparatory trip.

The next destination and confirmed simulated rounds are shown. Spoken requests wait
for a fixed announcement before every leg. From CENTER with neutral body, request
one, two or three push-up-like robot demonstrations. Each authored repetition
lowers/raises the body over three seconds with at most 0.15 m downward preview
offset; only full repetitions count. Celebration is a separate small upward body
gesture. These are schematic authored animations with no vendor choreography reuse.
Physical body-motion feasibility/licensing and navigation remain P09/H2-S work.

Skip holds the unfinished body/route pose and discards future movement. A new
explicit station request returns a held body smoothly to neutral before travel.
From between stations it first continues the previously validated directed leg
to its original endpoint, then follows configured routes to the requested station;
it never invents a reverse edge or teleports. Body routines and rounds are refused
until CENTER/neutral readiness is restored. Direct simulation buttons bypass model
selection; routes/body routines retain their segment announcements.
See [P07 route evidence](docs/testing/P07_SPOT_ROUTES.md) for the earlier atomic
route milestone and [P08 session evidence](docs/testing/P08_SESSIONS.md) for the
current per-step behavior. Recording a turn during movement pauses it; recording
is unavailable during processing, narration or playback. Explicit Resume is
required to continue held movement. This half-duplex interaction and local
text/operator controls do not establish continuous speech recognition. P08-Z adds
automatic local speech onset/end-of-turn within the same half-duplex boundary;
actual acoustic reliability remains unmeasured.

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
