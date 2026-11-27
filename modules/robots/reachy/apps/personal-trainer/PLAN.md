# Reachy → Personal Trainer Software

2026-11-27 startup invitation. Reachy greets the user once when automatic
voice is ready and offers the three-movement desk break. Accept the invitation
or ask Reachy to lead to start the existing routine. Declining returns to
conversation. The same opening applies in both backends.
[Verification](../../../../../docs/status/WORK_LOG.md#2026-11-27--reachy-startup-invitation).

2026-11-26: Reachy can occasionally offer a brief movement or short break
when live conversation drifts. The trainer answers the current topic
first, then can append a single speech-only offer after a random interval
of 3–5 off-topic exchanges. Skipping an unsuitable opportunity draws a
new interval. Explicitly choosing to chat pauses offers until the user
reopens training. [Implementation evidence](../../../../../docs/status/WORK_LOG.md#2026-11-26--reachy-conversation-invitations).

2026-11-19 owner update: Hardware setup offers **Use Reachy's microphone
and speaker**. Each new Hub launch defaults to the computer's audio.
Choosing Reachy audio for a session uses the SSH account on the same robot
and its onboard ReSpeaker. Motion, dialogue and STOP use the existing trainer
session. [Setup and verification](../../../../../bridges/reachy_README.md#optional-reachy-microphone-and-speaker).

2026-11-13 owner update: the normal Hardware trainer starts with one click,
using the included Reachy 2023 profile and SDK, and automatically prepares the
arms and enables conversational gestures. Custom/participant profiles remain
available. See [one-click startup](../../../../../docs/testing/REACHY_ONE_CLICK_2026-11-13.md).

P09 clarification 2026-10-25: the owner's working reference is a technical
foundation for continuing the complete physical adapter/catalog/routine and
streamlined startup/cleanup implementation now. Missing current-Hub H1-R does
not block offline P09 software. At suitable access, compact basic verification
and prepared full operator qualification can use the same integrated build/visit.
Keep reference use and new Hub physical evidence distinct. Use
[the shared P09 contract](../../../../../docs/architecture/P09_HARDWARE_TRAINER.md).

Updated 2026-10-04. A module of the single Unity application, not an independent project/build. Read [hub plan](../../../../../PROJECT_PLAN.md) and [roadmap](../../../../../docs/status/ROADMAP.md). Stable catalog key: `reachy/personal-trainer`.

The robot provider is shared by all future applications for this robot; trainer persona/session behavior belongs to this application module. Module-specific P02/P07/P08 and H1/H2 gates are tracked only in the unified roadmap. P01 registration and P02 local kinematic preview are implemented and tested. P08 session implementation is now under software/simulation acceptance; full hardware integration remains pending. See the shared simulation architecture/evidence for fidelity limits and source reuse.

The [visit reported 2026-10-03](../../../../../docs/testing/LAB_VISIT_REPORTED_2026-10-03.md)
confirms the same physical Reachy and old-app testing after a local default-IP
change to 192.168.1.118 on Reachy's own Wi-Fi. Exact generation/service version,
modified app revision and motion/stop details were not supplied. P02-R-ADAPTER
operator software is now prepared: explicit configurable read-only connection,
identity/joint telemetry, then an operator-only reviewed small preset/STOP/disconnect
in the single build. Offline implementation can proceed while physical profile
fields remain pending. H1-R follows at first suitable access and needs no trainer/AI.

P08 completes session sequencing; P09 implements the actual physical exercise
profiles, joint/unit mapping and backend-neutral trainer integration before H2-R.
Simulation catalog offsets/rest are not physical targets. H2-R verifies each enabled
motion and the micro-break; participant availability depends on those physical passes.

## Operator software preparation (2026-10-03)

The shared hardware operator session and narrow SDK bridge are now implemented
with offline/SDK-double acceptance. Do not recreate that software; use
the current shared handoff for the next task. Actual robot compatibility/profile
and H1 remain pending. Use CURRENT and P02_ADAPTER_SOFTWARE for exact scope.
Without device access, continue P09 hardware trainer integration. Trainer hardware still needs P09/H2.

## P08 simulated session accepted (2026-10-04)

The immutable `desk_break` plan contains elbow-preset, shoulder_mobility and
alternating_elbows with fixed per-motion instructions. Parent completion requires
all children to complete. Repeat uses the last eligible completed exercise child,
not the entire break; easier/another select existing catalog choices only when a
completed eligible exercise exists, otherwise clarify. Skip discards the entire
request and holds pose; a newly requested exercise returns smoothly to authored
rest before playback. Executing pause/resume preserves unfinished work; early
provider/initial-announcement pause discards pending dispatch and requires a new
request. STOP requires a new session.

Accepted for documented software/simulation only. Use
[P08_SESSIONS.md](../../../../../docs/testing/P08_SESSIONS.md) for final results and
[TRAINER_ROUTINES.md](../../../../../docs/architecture/TRAINER_ROUTINES.md) for the
software contract. H1-R, full P09 physical trainer implementation and H2-R remain
pending. The simulation catalog/rest offsets are not physical calibration.

## Scenario and capabilities


Build a trainer application module in the single Robot Hub Unity project from suitable parts of the prior Reachy application. Preserve useful robot connection, simulator, speech bridge, pose/animation execution and stop components; remove unrelated personas, Oz Mode, general-purpose participant joint controls, Animation Creator UI and VR placeholders from the evaluation build. Development-only tools may remain isolated.

MVP: trainer conversation and speech; 5–8 validated exercise/gesture movements; repeat and stop; one micro-break with 2–4 movements; module included in the shared Windows standalone build, with simulation. The six public actions are `talk_only(reply)`, `demonstrate_exercise(id)`, `run_micro_break(id)`, `repeat_last()`, `celebrate()` and `stop()`. All IDs come from a validated catalog. The adapter owns motion limits and preconditions. `stop` invalidates the session and queued motion; return to neutral only when separately verified safe. Requests for easier/another resolve to available catalog choices or clarification.

Out of scope: automatic technique/pose assessment, clinical advice, persistent profiles, full feature parity with the source app, additional routines/intensity customization unless later requested.

### Inspected reference baseline

On 2026-09-23 the GitHub tree and selected source files were inspected at revision `40767e74639ccbd934e29bb0639c992bd068d310`. This is not an executed or validated trainer baseline. `ProjectSettings/ProjectVersion.txt` pins 2021.3.24f1; this is the historical source version, not the Robot Hub target. The owner selected Unity 2022.3.62f3 to match current Revola. Audit and migrate reused components, then verify simulator, plugins and packaged operation before claiming compatibility. The owner now confirms the same physical robot; exact hardware/service/SDK version remains unconfirmed. The locally changed app used at the visit is not identified by this historical inspected commit.

Relevant paths: `Packages/ReachySimulator`, `Assets/ReachyControlApp/Scripts/ReachyGrpcClient.cs`, `VoiceAgentBridge.cs`, `VoiceCommandRouter.cs`, `ReachyControlBootstrap.cs`, and `Assets/Scenes`. The inspected router accepts `move_joint` and `set_custom_pose`; do not expose that general-purpose interface to the trainer LLM. Audit component behavior, .meta/GUID dependencies and licenses before reuse. Original contributor attribution must be retained.

Reference: [repository at inspected revision](https://github.com/SamiKamara/reachy1-unityproject/tree/40767e74639ccbd934e29bb0639c992bd068d310). The source's README describes simulation and robot modes; this does not establish their suitability or successful execution in the new application.

## P09 software implementation - 2026-10-25

The full hardware trainer software is now implemented in the single Unity
project through the common adapter-neutral trainer runtime and robot-specific
physical provider. One explicit prepared startup and automated cleanup replace
H1's manual sequence for normal trainer operation. See
[implementation](../../../../../docs/architecture/P09_IMPLEMENTATION.md) and
[software evidence](../../../../../docs/testing/P09_SOFTWARE.md). Actual robot
calibration, acoustics and each participant action remain separate H1/H2 evidence.
The earlier implementation-pending text above is historical.

## Ethernet-first connection - 2026-10-25

Explicit Connect/Start checks the selected robot on physical Ethernet before the
saved host, including a direct cable with prepared compatible IPv4 endpoints.
No robot is contacted by browsing/simulation and active sessions never switch
to Wi-Fi or restart automatically. See the shared
[network policy](../../../../../docs/architecture/ETHERNET_FIRST.md). Actual
cable/identity/stop operation remains separate per-robot H1/H2 evidence.
