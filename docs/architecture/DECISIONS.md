# Decisions

## 2026-11-27 — Spot trainer offline resilience

Keep the in-session feedback path for refusals that happen before a new
motion is sent. A new walk from outside CENTER offers explicit recovery to
the original CENTER. Wait for fresh feedback for the original startup stand
and permit optional voice to fall back to text. A verified stationary state
can wait up to twelve additional seconds for telemetry. The existing motion
gate and verified stop remain in use for active or uncertain motion. The lab
cutoff is independent of Hub. [Evidence](../status/WORK_LOG.md#2026-11-27--spot-trainer-offline-resilience).

## 2026-11-27 — Spot independent stand feedback

After an acknowledged interruption stand, query SDK command feedback when
the full telemetry snapshot is delayed. Fresh SDK standing grants one
additional three-second wait. Measured stationary feedback remains mandatory
for explicit Resume. Record the delayed SDK read when identifiable.
[Evidence](../status/WORK_LOG.md#2026-11-27--spot-independent-stand-feedback).

## 2026-11-27 — Spot walking stand on telemetry delay

On a retryable snapshot error during fixed-station walking, use the SDK's
standard stand to stop the old trajectory without a pose target from stale
readback. The original motion watchdog governs admission of the stand
acknowledgment. Verify SDK stand and new settled samples in a three-second
window, then require an explicit Resume. Use verified motor-off and lease
release when the stand cannot be confirmed.
[SDK standard stand](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/robot_command.html#bosdyn.client.robot_command.RobotCommandBuilder.synchro_stand_command).
[Evidence](../status/WORK_LOG.md#2026-11-27--spot-walking-stand-on-telemetry-delay).

## 2026-11-27 — Spot walking telemetry

Use SDK futures to issue live state, identity and E-stop reads together.
A verified stationary trainer can wait briefly during idle or an unreleased
segment. Reannounce a deferred cue after a fresh snapshot. Keep the current
active-motion freshness deadline and the verified STOP and lease-release path.
An expired read-only reconnect snapshot disables confirmation while polling
continues. [SDK asynchronous reads](https://dev.bostondynamics.com/python/examples/get_robot_state_async/readme).
[Evidence](../status/WORK_LOG.md#2026-11-27--spot-walking-telemetry).

## 2026-11-27 — Spot push-up height reference

The SDK stand target is relative to nominal stand. For the reviewed stationary
push-up, use the current settled neutral height at CENTER as the measurement
reference for the whole set. Verify lowering and return using the existing
height tolerance and fresh SDK feedback. A real deadline uses verified STOP
and release followed by read-only reconnect and deliberate new preparation.
[SDK stand command](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/robot_command.html#bosdyn.client.robot_command.RobotCommandBuilder.synchro_stand_command).
[Evidence](../status/WORK_LOG.md#2026-11-27--spot-push-up-height-reference).

## 2026-11-27 — Spot held telemetry and reconnect

During a verified user pause or skip hold, allow up to three additional
seconds for fresh telemetry. Block dispatch during the wait, discard pending
input and resume narration, and preserve the current conversation. A healthy
fresh hold enables explicit control again. A telemetry shutdown that verifies
motor-off and lease return opens a new read-only connection. Confirm on screen
before acquiring control and starting the next trainer session. A new session
captures its own CENTER and clears prior work.
[Diagnosis and verification](../status/WORK_LOG.md#2026-11-27--spot-held-telemetry-and-reconnect).

## 2026-11-27 — Spot one-click hardware start

Share reviewed software E-stop preparation between manual and trainer sessions.
An explicit trainer start may recover the approved link while the motors are
off and the profile records the independent physical cutoff. Continue with
non-takeover lease acquisition and verified standard stand before CENTER
capture. Spot supervises the endpoint against its watchdog and Hub checks
motion telemetry freshness separately. The read-only diagnostic retains its
reviewed admission policy. [Vendor watchdog documentation](https://dev.bostondynamics.com/docs/concepts/estop_service).
[Implementation and evidence](../status/WORK_LOG.md#2026-11-27--spot-one-click-hardware-start).

## 2026-11-27 — Reachy startup invitation

Share the startup invitation timing and reply matching across the two
trainers. Keep the greeting and exercise choice in each application. Reachy
offers a desk break once after automatic voice is ready and accepts a current
affirmative reply through the existing routine action. A decline uses the
existing Reachy conversation opt-out.
[Verification](../status/WORK_LOG.md#2026-11-27--reachy-startup-invitation).

## 2026-11-27 — Spot partner wording

Use “Let’s” in Spot’s exercise invitations and movement cues. Keep
completion feedback grounded in Spot’s confirmed movement. Apply the same
language to the local cues and the language model prompts.
[Verification](../status/WORK_LOG.md#2026-11-27--spot-partner-wording).

## 2026-11-27 — Spot coach-led warm-up

Offer the warm-up once at ready automatic-voice startup. A current affirmative
reply or a direct request to lead selects the authored pair of actions. The
dialogue submits one walking round through the command gateway. Only a verified
round completion opens the three-second listening pause before a single
push-up demonstration. Speech onset, pause, skip, STOP or loss of readiness
ends the pending continuation. Store the second action as trainer-initiated in
session memory. Use first-person movement cues and keep execution details in
the on-screen status and logs.
[Verification](../status/WORK_LOG.md#2026-11-27--spot-coach-led-warm-up).

## 2026-11-27 — Stable interface layout

Give changing dialogue, feedback, telemetry and connection messages a fixed
viewport with vertical scrolling. Use content-sized buttons for ordinary
actions and fixed slots for toggling labels, related controls and STOP.
Keep STOP outside the session scroll area. Reset scroll offsets on screen or
session changes. Use the shared palette and sizing in the existing Unity shell.
[Verification](../status/WORK_LOG.md#2026-11-27--stable-interface-layout).

## 2026-11-26 — Reachy coaching invitations

Keep the invitation schedule in the Reachy session. The live provider
supplies a topic classification and a separate optional short
invitation. The application joins an invitation to a Talk reply only on
a due off-topic turn. Training, neutral transitions and opt-out are
handled in the session. The classified turn and invitation use the
same request as the regular reply. [Release record](../status/WORK_LOG.md#2026-11-26--reachy-conversation-invitations).

## 2026-11-26 — Default Spot walking pace

The prepared fixed-40cm profile starts at normal pace with a 0.15 m/s cap.
It can switch to 0.08 m/s for subsequent goals. Profiles that omit
the startup pace still begin slowly. The requested 15 cm push-up lowering
lacks evidence for this Spot and stationary routine. The ready operator
profile uses the existing 5 cm target.
[Release record](../status/WORK_LOG.md#2026-11-26--spot-trainer-default-walking-pace).

## 2026-11-26 — Spot walking pace and push-up depth

Use distinct 0.08 and 0.12 m/s prepared paces and a 5 cm lowering target at
up to 2 cm/s for the fixed-40cm trainer. Cap native-fixed walking at
0.12 m/s. Scope the stationary unknown-cell allowance to the fixed-40cm
operator profile, still requiring a usable fresh obstacle grid, measured
four-foot support and CENTER. Per-action participant acceptance applies
to the exact tested profile. [Release record](../status/WORK_LOG.md#2026-11-26--spot-trainer-motion-update).

## 2026-11-26 — Reachy startup at a configured wired endpoint

The Reachy Ethernet override specifies the route required for the whole
startup attempt, including the initial adapter wait. A failed attempt closes
before preparation. Automatic discovery with a blank override retains the
saved-endpoint fallback. The built-in profile comparison normalizes CRLF
after verifying the review digest over the original text.
[Network behavior](ETHERNET_FIRST.md).

## 2026-11-24 — Reachy controller cache expiry

Keep the Reachy 2023 arm and head hardware-interface clock correction in a
robot-side ROS overlay. Pin Pollen Robotics' monotonic `cache_cache` 0.1.1
for the two controllers and load the overlay through one reversible user
service override. The stock workspace remains available for rollback. Hub
continues to verify fresh stiffness and measured STOP through its existing
SDK contract. [Deployment and physical verification](../testing/REACHY_CONTROLLER_CLOCK_2026-11-24.md).

## 2026-11-19 — Reachy operator speech gesture tracking

Verify outward speech poses in the built-in operator profile with a 0.05 rad
position tolerance and the existing 0.025 rad goal readback tolerance. At
the outward deadline, an in-range, stiff and advancing sample with a matching
goal and position error of at most 0.075 rad can trigger an early return
to rest. The bridge verifies that return at 0.025 rad. A failed return,
wrong goal or unreliable feedback uses the existing STOP path. Custom
profiles, exercises and STOP keep their configured criteria.
[Physical observation and regression](../status/WORK_LOG.md#2026-11-19--reachy-speech-gesture-tracking).

## 2026-11-19 — Clearer arm gestures during Reachy speech

Use Reachy 1's raised arms and alternating emphasis as a reference for the
built-in Reachy 2023 operator mode. Hub uses authored fractions of its own
calibrated elbow and shoulder spans and the profile rates. The existing
playback lease, measured return to rest and priority STOP govern the gesture.
Existing custom calibrations carry their original speech motion so their
review refers to the same poses and rates.
[Implementation and comparison](../status/WORK_LOG.md#2026-11-19--clearer-reachy-speech-gestures).

## 2026-11-19 — Let Windows apply output mute and volume

The owner requested normal playback timing while the active speaker is muted.
The selected endpoint's active state determines availability, and Windows
applies mute and volume to the stream. Use actual playback completion to gate
motion. Real output loss still ends the session and the coordinator waits for
verified stop and release.
[Evidence](../status/WORK_LOG.md#2026-11-19--muted-output-and-automatic-hardware-cleanup).

## 2026-11-19 — Reachy speaks as a conversational trainer

Keep the live model focused on what the user said, use brief movement-specific
coaching from the application catalog, and reserve capability explanations
for relevant questions. The Reachy simulation and hardware workflows share
the exercise and desk-break cues. Action admission, pre-motion narration
gates and observed completion continue to determine which claims are valid.
[Implementation and review](../status/WORK_LOG.md#2026-11-19--reachy-coaching-language).

## 2026-11-19 — Align Reachy 2023 SDK response timestamps per connection

The wired lab Reachy reported a clock lead of roughly 1.8 s and the Hub's
100 ms future limit blocked preparation. Estimate a fixed offset only from a
complete Reachy 2023 response received within 100 ms RTT with a positive lead
between 100 ms and 5 s. Keep motion admission and measured verification tied
to recent responses and advancing timestamps. Reachy 2023 stamps the RPC
after consulting its state cache. Its timestamp describes the API reply.
[Evidence](../testing/REACHY_REAL_ROBOT_2026-11-19.md).

## 2026-11-16 — Separate Fun Dance V3 option

The owner supplied `spot_dance_sdk.py.zip` for a second Manual Control button.
Use the script's active motion sequence with the Hub's prepared lease, approved
drive speeds and verified standing finish. Keep both dances available under
the same Manual Control session.

## 2026-11-16 — Spot Manual Control direct driving and powered recovery

The owner requested direct drive without a separate held modifier. Explicit
unlock enables the directional input. Releasing directions, changing device
mid-motion and losing focus stop manual velocity. A deliberate dance runs to
verified stand with power and lock state retained. Temporary velocity and state
delays pause drive while the lease remains valid. Explicit STOP/Exit performs
verified power-off and lease release.

## 2026-11-16 — Play dance in Spot Manual Control

The owner requested one-button playback of the SDK example and then an original
treatment using Spot motion commands when the example is unavailable. Use the
existing prepared Manual Control session and stop/release lifecycle. A saved
standard-stand profile can use the utility's bounded default speed policy
directly. The Choreography service, when available and licensed, receives the
unmodified vendor sequence. The built-in routine uses expiring native-avoidance
velocity commands and small standing leans, then verifies a neutral stand.

## 2026-11-12 — Admit unknown obstacle cells for stationary operator push-ups

The owner opted in to `body.allow_unknown_pushups` on this device's reviewed
fixed-40cm operator profile. The stationary routine checks measured four-foot
contact, CENTER and a fresh obstacle-distance grid. Detected obstacles, missing
or invalid data and loss of support still prevent or stop the action. The
profile limits lowering to 30 mm at 10 mm/s. Walking uses the separately selected
native avoidance policy. Celebration and profiles without the opt-in retain the
three-layer body clearance check. One physical repetition is recorded in the
[visit checkpoint](../testing/SPOT_FIXED_40CM_2026-11-12.md#lab-visit-checkpoint).

## 2026-11-12 — Select fixed 40 cm Spot trainer stations with native avoidance

Owner explicitly replaces the adaptive walking default for the requested
version with `native_fixed_40cm`. Capture measured CENTER/heading after startup
stand, set LEFT/RIGHT +/-0.40 m on the original lateral axis and keep these axes
fixed. No Hub walking grid gate, A* or station shifting; native avoidance remains
on and degraded perception remains disallowed. Current prepared operator policy
requests 0.05 m/s for both paces. Native refusal/deadline/localization/envelope
failure cannot report arrival or replay a goal. Keep independent stop, measured
settled arrival and verified release; body routines retain grid clearance.
Legacy observed profiles are retained by an explicit/default-legacy mode and
never silently migrated. Only this device's selected operator profile is updated
under the owner's instruction; changed content clears per-action acceptance.
This decision supersedes earlier adaptive-default/one-off-only wording for the
selected version; no new participant or H2 acceptance is inferred.

## 2026-11-12 — Use pinned SDK no-step semantics and preserve unknown-space refusal

Correct the erroneous zero-is-safe no_step predicate using the actual v5.2.0
vendor visualizer: scaled/offset decoded values >0 are steppable; values <=0
are not. Apply the pinned unpacker's unscaled-data behavior and retain explicit
unknown, terrain, obstacle, frame and freshness checks. This is a bug fix, not
a new physical limit or firmware compatibility claim. Do not infer free cells
under the current robot footprint to obtain a walking pass; initial support/
obstacle observation coverage remains a separate unresolved integration question.

Priority STOP can suppress an outstanding poll without a state reply, including
a replacement poll queued before the worker acknowledges STOP. Resume cleanup
polling at STOP/ACK/read-error boundaries without accepting an ACK as safing or
releasing ownership without verified native evidence. Keep actual physical
cleanup results separate from controlled regression evidence. See
[repair and live attempts](../testing/SPOT_GRID_FIX_2026-11-12.md).

## 2026-10-25 — Spot defaults to CENTER placement and automatic side-station discovery

The owner clarifies that Spot is physically placed at CENTER initially. Default
startup captures that fresh pose and initial heading, then finds LEFT/RIGHT in
available space on its initial left/right sides without manually entered points,
distances, taught map or markers. Keep CENTER/session axes fixed when the robot
turns; permit asymmetric side distances within default/qualified limits. A new
intentional setup creates a fresh layout, not a repeated full-profile approval.
If either side is infeasible, hold/refuse walking rather than invent a point.
This further specifies the P09 default contract; it is not implemented by this
documentation-only amendment.

## 2026-10-25 — Streamlined P09 operation, Reachy progression and adaptive Spot stations

The owner reports a controlled safe lab and an independent physical emergency
shutdown throughout tests, and requests less repetitive operator preparation.
The complete trainer will offer one explicit prepared start with automated
connection/readiness/control/permitted preparation, voice and verified end/cleanup.
Saved unchanged profiles are automatically checked, not repeatedly entered or
approved per command. H1's manual tools remain optional diagnostic controls.

The working Reachy reference supports proceeding directly with complete P09
software and catalog/routine integration while actual new-Hub H1-R remains
separate physical evidence. It is not a prerequisite to implementing that work.

Spot retains its native obstacle avoidance and uses fresh sensed/navigation data
to resolve/adapt logical LEFT/CENTER/RIGHT inside the qualified room/envelope.
This explicitly supersedes immutable physical station wording. Permitted local
adjustments/rerouting are automatic and announced; no feasible/known-clear layout
holds/refuses instead of forcing a goal. H2 qualifies the adaptation policy, not
every subsequent in-envelope occupancy update. LLM coordinates and unrestricted
room exploration remain excluded. The detailed contract and official/pinned-SDK
feasibility evidence are in P09_HARDWARE_TRAINER.md. No implementation or new
physical acceptance is claimed by these planning changes.

## 2026-10-25 — Accept simulated microphone voice and defer guarded Spot physical regression

The owner confirms both simulated voice interfaces work with a real microphone
and asks to mark P08-Z complete. Accept that functional owner report together
with the controlled regressions; do not invent detailed per-case observations,
devices, timings or research results. P09 is the next implementation package.

For HW-S-PITCH-006 the owner requests a conservative robot-free mitigation and
explicitly asks that missing robot verification no longer delay later development.
Use one pitch delivery attempt per H1 hardware session, independently latched in
Unity and the bridge before delivery, and refuse a target already within the
reviewed tolerance. No completion, timer, neutral stand or new request ID rearms
the session. STOP/verified release and a fresh connection are required for a new
trial. Do not enlarge motion bounds or weaken stop/ownership/readiness guards.

After offline acceptance, close the H1-S development handoff using the already
recorded original physical subtests and move the changed-control regression to
the next suitable robot/H2 preparation. HW-S-PITCH-006 becomes mitigated with
deferred physical verification, nonblocking for P09 and independent later software
or preparation work. Its original exact cause is still unproven. Physical H2
qualification/participant use must still qualify the affected action; neither
new hardware success nor a failure-free real robot is inferred from the deferral.

## 2026-10-24 — Maintain the latest-build Desktop shortcut on both development machines

The owner requests the existing latest-tested-build Desktop workflow on the
current `C:/Users/Sami/` machine, in addition to the earlier `C:/Users/samin/`
machine. Maintain `Robot Hub - Latest Build.lnk` independently on each development
machine whenever preparing Windows builds. Resolve Windows Desktop and the
current checkout rather than copying another machine's absolute paths. Target
the complete passing artifact at `builds/latest/windows/RobotHub.exe`, use its
containing directory as working directory and leave arguments empty. Verify
manifest integrity and a responsive normal launch through the shortcut before
handoff; preserve the previous tested build if replacement checks fail. Generated
builds and shortcuts remain outside Git and are not supplied by a fresh clone.

## 2026-10-22 — Reported Spot stand result and remaining H1 trial controls

Owner-reported physical success covers Hub acquire/motors/stand/STOP/shutdown/
release on serial spot-BD-21510010, robot 5.2.1 / SDK 5.2.0, artifact 9ddaefb8….
[Result](../testing/SPOT_STAND_RESULT_2026-10-22.md). Full H1-S remains partial.
Stand-only scope never sends custom pitch. The requested next trials add an
explicit draft (+2° at 0.4°/s, ±5° trial envelope), clearing overall review until
the operator reviews the concrete settings. These are test inputs/guards, not
invented calibrated robot limits. Custom pitch needs confirmed standard stand.

Intentional lease interruption is admitted only in a fresh owned, settled,
motor-off session without prior actuator delivery. It stops future SDK renewals
and latches a fault; it does not exercise powered comms-loss behavior. Network
interruption is manual. If no actuation was ever possible and motors were off,
passive cleanup requires real distinct fresh matching motor-off/settled samples,
final recheck and acknowledged return. Any power/motion attempt, including an
ambiguous one, retains the stricter SDK safing/pending-power proof path.
Whitelisted local H1 traces support later evidence without raw messages/secrets.

## 2026-10-22 — Explicit Spot motor startup and independent radio cutoff

The owner requests a Hub action to start Spot's motors and run the prepared
operator movement test. The owner reports sufficient clear area, an independent
custom physical switch that cuts robot power by radio, and that Spot is currently
on its back. These reports do not establish a physical test pass. Require a normal
supported starting pose before motor/stand admission; no self-righting action is
introduced. Motion bounds, rate, timing and safing criteria remain operator-reviewed
values, not copied simulation defaults or automatically approved limits.

Read-only Connect, explicit non-force Acquire, Start motors, Stand and pitch are
separate actions. Use the pinned SDK's nonblocking PowerClient command and feedback,
3 s RPC bounds, 30 s bridge / 35 s app startup deadline, and distinct fresh motor-on
state. No automatic power/stand/retry/lease takeover or fault clear. STOP invalidates
pending actions and retains power delivery until terminal feedback and later fresh
motor-off safing samples can establish cleanup. Late replies cannot restore motion.

Default emergency mode still requires an independently operating SDK endpoint.
Explicit external-cutoff mode supports the owner's independent radio power switch
with an unchanged observed empty SDK endpoint configuration/list. Boston Dynamics
documents empty configurations since release 3.3 in the
[E-Stop service](https://dev.bostondynamics.com/docs/concepts/estop_service.html).
Hub does not configure, remove or disable endpoints. A changed configuration or
appearing endpoint invalidates this external mode. Actual radio shutdown operation
and physical power/motion/stop qualification remain operator evidence to collect.

SDK packages remain exactly 5.2.0; literal robot releases 5.2.0 and 5.2.1 are the
project H1 qualification allowlist with exact reviewed identity/release. This is
not a vendor compatibility matrix or physical acceptance. The reproduced Windows
NumPy/stdin-reader startup hang is fixed and authenticated Hub readback succeeds.
Software/build and remaining physical boundaries are recorded in the
[motor operator report](../testing/SPOT_MOTOR_OPERATOR_2026-10-22.md).

Dated decision history: later decisions supersede earlier designs. For current
implementation status and next action, use ../status/CURRENT.md and ROADMAP.md.


## U001 — Unified application, owner decision 2026-09-24

One Unity project and standalone executable. Start with robot selection, then the selected robot's application library. Initial catalog: Reachy/Personal Trainer Software and Spot/Exercise Trainer Software. Replaces two independent applications and duplicate global roadmaps. Original scenario requirements and separate hardware gates remain.

## U002 — Extensible robot and application modules

Robot providers supply simulation/hardware connectivity and bounded capabilities; applications supply scenario/UI/persona/session behavior. Stable data-driven registrations create the menu hierarchy. Common shell and optional verbal services are reusable for future apps. Additional production robots/apps, downloadable plugins and multi-robot orchestration are outside current thesis scope.

## U003 — One repository and source location

Gradu remains the only repository and management root. The Unity project is robot-hub/unity; common code lives inside it. Prior shared/VerbalInteraction producer/consumer packaging is superseded. Runtime code and module specifications have distinct documented locations. There are no independent module builds.

## U004 — Session ownership and switching

One active robot/app/backend session. Stop/cancel/verify cleanup/release before changing it. Reject old generation/context messages. An unresolved hardware stop retains operator controls and blocks new activation. Mode changes never silently connect to hardware.

## U005 — Source preservation and honest status

Previous two-application Markdown plans moved into a dated historical archive with AGENTS.md renamed to avoid active instruction discovery. Original thesis source DOCX/PDFs remain unchanged. Newer owner scope controls implementation; no implementation, study or hardware success is claimed.

## U006 — Match current Revola Unity version, 2026-09-24

Owner requested the same Unity version as Revola Post Hyper and explicit recognition of old Reachy reuse complications. Inspected C:/Users/samin/Desktop/Revola/ProjectSettings/ProjectVersion.txt: 2022.3.62f3 (96770f904ca7), checkout HEAD e5f141e6103da7189d55a66929276a61da3237c6. Robot Hub uses this exact version. The Reachy reference's 2021.3.24f1 is a migration source only. Version selection is no longer open; compatibility and installed tooling remain unverified. P00 gains component inventory and import/build checks; P02/H1/H2 retain runtime/physical verification. Preserve the reference checkout. No actual Unity migration or installation was performed by this documentation change.

## U007 — P00/P01 shell and bounded source reuse, 2026-09-24

Use an SDK-independent IMGUI shell with inert, validated provider/application factories and explicit session identity. No connection or service startup during catalog construction/navigation. Production registration contains only the two planned branches; extension fixtures stay in an isolated check catalog. Initial providers advertise no executable capabilities and Start is disabled.

Use the pinned editor with a minimal built-in package manifest/lock and one Python standard-library runner calling Unity. Keep full logs and generated artifacts local; retain summary evidence and artifact hashes. Import only the unchanged Reachy JointController compatibility sample with source/license/notice; all remaining source migrations retain P02 gates. The sample's construction/public API checks do not establish physical or simulator-motion correctness. New scene/build flow replaces old bootstrap and voice postprocessing.

## U008 — P02 selective Reachy visual reuse and deterministic local simulation

Reuse the source Reachy prefab/mesh/material/transform hierarchy under its original license, with source scripts, cameras, colliders and ArticulationBodies removed. Replace physics/RPC with a new in-process kinematic joint service for the initial bounded preview. This avoids importing global server state, insecure network binding and unverified native dependencies merely to visualize a joint. Preserve source/LFS hashes and original GUIDs; guard the prefab against source scripts before instantiation. The P02 requirement for a simulated joint service is met locally; no transport or physical compatibility is inferred.

Use the same IRobotSession context/result/stop boundary and deterministic clock for Reachy and the new authored Spot room. All numeric preview ranges are simulation-only. Pause requires explicit resume; stop/fault/disconnect require a fresh session. Full hardware adapter/stop proof and full shell service lifecycle remain separate packages.

## U009 — Hardware guard preparation does not close live-adapter acceptance (2026-09-24)

Implement the SDK-independent guard and doubles in the existing Unity project before binding robot-specific transports. Keep production hardware unavailable until actual identity/version, reviewed presets and verified stop semantics are implemented. Do not treat a stop RPC acknowledgement as stopped-state evidence. Both adapter packages remain open; continue independent P03 lifecycle work while those prerequisites are unresolved. See HARDWARE_PREPARATION.md and adapter preparation evidence.

## U010 — Retain unresolved sessions during shutdown (2026-09-24)

The shell uses a common coordinator to cancel pending work, verify stop, then clean resources. Failed stages retain the session and prevent replacement; cancellation exceptions do not suppress the stop attempt. Normal quit uses the same path. Physical bridges remain disabled; simulator success does not validate SDK service shutdown or forced-termination handling.

## U011 — Scoped ephemeral preview settings and owned service startup (2026-09-24)

Store only validated preview pace, scoped to robot/app/backend, in memory. Do not persist secrets or execution state. Register optional service factories by the same scope, construct inert objects, and retain ownership before startup so partial-start failures cannot leak untracked resources. Concrete SDK/process adapters remain separate work.

## U012 — Keep shutdown failure controls outside scrolling content (2026-09-24)

Show unresolved shutdown feedback immediately beneath the fixed STOP control, and expose explicit retry through that control. Verification invokes actual Unity Application.Quit with a test-only cleanup failure; it must observe veto before recovery. Ordinary launches never register the failure fixture.

## U013 — Exercise optional service lifecycle with a real robot-free process (2026-09-24)

Package a standard-library Python lifecycle fixture and launch it only from explicit integration mode. Correlate generation over stdio; monitor faults and retain pending cleanup without blocking Unity. No shell, network, SDK or physical commands. This closes P03 process infrastructure evidence, not physical adapter or future live-provider acceptance. Next P04.

## U014 — Validate typed proposals before external-provider integration (2026-09-24)

Use a versioned exact-field in-memory boundary first, with contextual request IDs and bounded result retention. Reject conflicting reuse and arbitrary motion parameters; priority stop bypasses request capacity and invalidates provider tokens. Keep external parsing and final trainer actions explicitly pending.

## U015 — Bounded JSON subset and owner-thread dispatch (2026-09-24)

Accept only JSON types required by the current command schema, with decoded duplicate-key and size/depth checks. Background producers enqueue bounded raw responses; the Unity owner thread parses/dispatches one at a time. Priority stop bypasses the inbox and clears it through the gateway cancellation token. Preview application allowlists intersect actual adapter capabilities.

## U016 — Prove the command pipeline with a visible fixed dialogue fixture (2026-09-24)

Expose demo/stop as local text-only test inputs. Use timed processing/announcement but require adapter feedback for motion completion. Shared token cancels every fixture stage and inbox; reset input on new sessions. Close P04 infrastructure with explicit fixture scope, retaining live-provider/audio and physical qualification in later packages.

## U017 — Separate app trainer prompts and cancellable provider requests (2026-09-24)

Package per-app prompt specifications, but label the local exact-phrase provider explicitly as a fixture. Replaceable providers return data only, with one token per request and a deadline; stop/timeout cancel and discard late results. All actions still pass app/context/schema/adapter validation. Live-provider acceptance remains open.

## U018 — Explicit live text launch and local credential input (2026-09-24)

Use the OpenAI Responses API with strict structured output and independently validated actions. Ordinary launch/regression stays local. Only explicit --live-provider enables submitted-text network requests. A local hidden prompt passes credentials in the child process environment, not command arguments/files. No network attempt without user-provided credentials. Offline HTTP doubles do not close live acceptance. Official schema/source links and setup are in LIVE_OPENAI_SETUP.md.

## U019 — In-app persistent local API key replaces launcher-only setup (2026-09-24)

Owner explicitly requested reference-Reachy-style entry inside the application and
reuse on the same device across future launches. This supersedes U018's temporary
process-only launcher as the product workflow; previous test evidence is unchanged.
Add hub Settings for masked entry, save/replace/remove, status and explicit test.
One Windows-protected provider credential is shared deliberately by both robots;
model/provider preferences remain scoped. Use DPAPI CurrentUser outside repo/build,
verify Unity compatibility, and never silently fall back to plaintext. The reference
UI's save/reload pattern was inspected at 40767e74639ccbd934e29bb0639c992bd068d310;
its plain JSON storage is not the target storage format. No reference secret file
was read or copied. See LOCAL_CREDENTIALS.md for design and acceptance.

Planning only: implementation is the next P05 task before another user-key live run.

## U020 — Local Desktop shortcut to latest tested build (2026-09-24)

Owner requests the DinosMathventure practice on this development device. Maintain
`Robot Hub - Latest Build.lnk` outside Git, targeting the complete passing build
in `builds/latest/windows/`. Refresh and launch-check at each testable milestone;
never promote failed/untested output. Reference: dinosmathventure-source/AGENTS.md
Before stopping item 10 and Local machine instructions, inspected read-only.
No commit cadence or other reference-repository instructions are imported.

## U021 — Credential implementation and regression isolation (2026-09-24)

U019 is now implemented and offline-tested. Unity's current API profile lacks
managed ProtectedData, so use native Windows DPAPI CurrentUser via P/Invoke;
there is no plaintext fallback. Separate protected shared key and versioned scoped
nonsecret settings. Atomic replacement preserves old credentials on failure.
Do not import process/reference-project credentials. The legacy helper now opens
the ordinary latest tested build. Explicit connection testing sends a fixed
hello and cannot dispatch an action. Session/test activity blocks mutations.

Regression launches use fresh isolated stores; explicit test roots are restricted
to robot-hub-credentials-* under system temp and disable live calls. Four-process
standalone persistence/relocation and real masked UI checks passed with dummy
values. Actual API/model acceptance and corpus/context tasks remain open; see
../testing/P05_CREDENTIALS.md. Earlier U018/U019 planning wording is historical.

## U022 — Explicit live acceptance and preserved negative evidence (2026-09-25)

The owner's saved in-app key is now verified through normal provider/store code.
`live-acceptance` is an explicit network command, separate from smoke/regressions;
combined live/offline-isolated modes abort before credential loading. Do not mutate
saved key/model/provider preferences in tests. Synthetic cases execute through the
same shell session, provider, validation and simulation path; there is no direct
robot/model shortcut. Reports contain fixed categories, kinds/actions/states and
elapsed seconds, not raw prose/credentials. Only synthetic failure screens may be
captured by this opt-in runner; no normal-conversation capture is added.

Preserve failed attempts and refine prompts without relaxing expected actions.
Provider errors expose only fixed codes/status numbers. The final 34/34 structural
checks establish the bounded live preview, not semantic safety or reliability.
P05 context/language work and every audio/physical gate remain open.

## U023 — Bounded conversation and application-authored motion announcements (2026-09-25)

Each dialogue owns six exchanges / 4,096 UTF-16 code units of RAM-only history,
bound to its full SessionContext. Immutable provider snapshots are checked before
HTTP; stop/end/switch/disconnect clears retained history and blocks late writes.
Replay dialogue as user/assistant data; only validated action IDs and actual local
outcomes enter instructions. No provider conversation ID or transcript persistence.
Settings disclose recent-turn transmission; UI shows count/truncation.

Semantic review exposed an extra navigation promise in an otherwise valid Spot
body-demo reply. Discard model action prose and use fixed action announcements.
A later live run dispatched Reachy elbow-preset for bare "again" despite prompt
instructions. Locally force clarification for bare again/repeat/another/easier;
this narrow rule is not a general intent detector. Keep arbitrary wording quality
and broader paraphrase monitoring as ongoing limitations, not a safety guarantee.

Explicit developer --review captures only fixed synthetic test wording in ignored
local output. Portable evidence records metadata, review findings and file hashes.
Preserve failed attempts, including a timeout run excluded from artifact acceptance
because its execution overlapped a rebuild. See ../testing/P05_CONTEXT.md.

## U024 — English, explicit per-session cloud speech preview (2026-09-25)

Owner selected English for software testing. Implement STT and TTS directly in the
existing Unity session using built-in audio and HTTPS, reusing the protected local
key. No imported legacy voice sidecar/runtime or secret copy. Voice starts disabled
per session; explicit microphone capture/upload, RAM-only clips/transcripts and
AI-voice disclosure. Fifteen-second capture limit discards rather than auto-sends.
Missing selected device fails instead of silently selecting another microphone.

Start with half duplex to prevent own playback from being recognized as input.
Fixed action announcements must finish playback before queueing motion; failure
blocks dispatch. Stop/switch/end cancel all audio and invalidate late results.
Synthetic cloud/audio/player tests are distinct from human microphone/listening
acceptance. Windows default output and no spoken interruption while busy are
explicit P06 limitations, not completion of those gates. See SESSION_SPEECH.md.

## U025 — Optional local STOP and separate user/automated evidence (2026-09-25)

Owner reports a positive real microphone trial on Reachy; do not extend this to
Spot or the new listener. Add a session-owned Windows KeywordRecognizer for stop,
explicitly enabled with headphone confirmation, separate from cloud STT. Native
recognition uses Windows speech input/language, not the Unity selected device.
Callback only latches an event; main-thread dispatch stops the gateway before
simulation advances. Stop/end/switch dispose recognition; late callbacks are ignored.
Loss of an enabled listener stops the session. No automated test opens this listener.

Headphones are a mitigation, not measured echo cancellation. Native acoustic and
busy-stage speech acceptance remain open. Display last STT/model/TTS/playback timing;
stop on Unity audio configuration/device change. Independent output selection still
pending. Keep the missed synthetic cloud-stop attempt in evidence; do not conflate
cloud and native recognition. See ../testing/P06_STOP_LISTENER.md.

## U026 — Selected host speech output (2026-09-25)

Use a concrete per-session Windows render endpoint with shared-mode WASAPI for
trainer speech, replacing Unity-default AudioSource playback. Resolve the initial
default once; allow explicit idle selection and a local test tone; never silently
reroute after device loss. Changing output invalidates the local STOP headphone
confirmation. Device loss/master mute stops the session. Human audibility and actual
robot speaker transport remain separate gates.

Pin NAudio Core 2.2.1 and a narrowly modified Wasapi 2.2.1-robothub.1 for Unity Mono.
Explicit native format-pointer marshalling resolves the observed Initialize failure;
retain the patch/rebuild tool, source/DLL hashes and MIT/WDL notices. Native silent
PCM tests qualify playback/cancellation only, not heard audio. See P06_OUTPUT_ROUTING.

## U027 — P06 functional owner acceptance (2026-09-25)

The owner reports all outstanding user-facing checks tested and working at this
point. Accept P06 for the current local simulation preview using that confirmation
plus retained automated evidence. Coverage follows the preceding operator handoff;
no case counts, device inventory or new numeric acoustic metrics were supplied.
Continue P07-R/S simulation work without re-requesting the same confirmation.
Physical H1/H2, robot speakers, study and general reliability remain separate gates.
See docs/testing/P06_USER_ACCEPTANCE.md.

## 2026-09-26 — P07-R authored simulation catalog and bounded provider selection

The Reachy app owns six stable-ID visualization trajectories (five exercises plus
explicit celebration), descriptions and repeat eligibility. The robot simulator owns
execution state; shared gateway/dialogue use descriptors and validated ID parameters.
No model-generated joint values or hardware trajectories. LastCompletedExerciseId is
set only after confirmed completion, retained across celebration/rejection and cleared
with the session. Repeat is unavailable before an eligible completed exercise.

For structured provider replies, use one finite catalog action ID on the wire and map
it locally to demonstrate_exercise with a validated ID. Preserve the legacy elbow
alias. Non-action replies have no action, and every reply must have 1–500 characters
of explanation. Parser checks remain independent of provider schema constraints.
Catalog speech is app-authored and must finish before dispatch; direct developer
controls explicitly bypass spoken narration. A reported human completion triggers no
motion or performance verification.

A static English trainer vocabulary is supplied to STT after synthetic short-phrase
mismatches. It contains neither conversation history nor dynamic commands; transcripts
are not rewritten into an action. Recognition can still fail. P06 owner acceptance
remains separate from new catalog automated evidence and all physical gates.
See ../testing/P07_REACHY_CATALOG.md for preserved failures and final artifact.


## 2026-09-28 — P07-S finite simulated walking routes

The Spot trainer owns the authored round CENTER → LEFT → CENTER → RIGHT → CENTER,
with explicit integer count 1–3. SpotRoom owns immutable schematic station geometry,
coordinate-frame/revision identity and directed route validation. The Spot simulator
owns execution, pose-based arrival, per-leg timeout, localization readiness and
predefined paces. The shared gateway validates typed station/count parameters; finite
provider aliases use the same adapter. No model coordinates or free paths are accepted.

Pause freezes an unfinished leg and its active-time budget; explicit resume checks
readiness. Localization loss, timeout, disconnect and STOP hold pose and cannot advance
the remaining sequence. Full spoken session sequencing and in-motion conversational
changes remain P08-S. The complete route is announced before this atomic walking action.

The physical SDK/firmware and room are unavailable. Use local interpolation only for
this simulation milestone; leave physical strategy selection and qualification open
under P02-S-ADAPTER/H1-S/H2-S. GraphNav is a documented candidate, not an installed or
validated dependency. See ../testing/P07_SPOT_ROUTES.md for contract, official sources,
software evidence and remaining scope. P06 owner acceptance is unchanged.

## 2026-09-28 — Ordinary players without development network listener

Use BuildOptions.None for the shared Windows build/test pipeline. Tests remain
available through explicit command-line entry points. Keep relocated tests and
Windows firewall protections; do not add permissions per random test directory.
Validate packaged boot configuration and record runtime listener checks.

## 2026-09-28 — Audio deadlines and diagnostics

Keep a 30-second total audio request deadline across headers and streamed body, linked
to caller/session cancellation. Cancel abandoned synthesis. Preserve sanitized failure
codes; explicit synthetic diagnostics measure phase/timing/status/bytes without payloads.
No blind retries, longer deadline, firewall change, connection workaround or model change
was justified. The original intermittent timeout cause remains unproven.

## 2026-09-28 — Imported Reachy roll geometry

Bind shoulder roll to local X in the imported transform hierarchy, not local Z along
the upper arm. Invert right catalog roll sign. Validate end-effector/joint positions,
not just quaternion angle magnitudes. Shoulder-motion peak is 30 degrees in simulation.

Reachy imported shoulder pitch uses local -Y for negative-forward catalog angles. Elbow X hinges are correct; roll X with right sign inversion remains. Per-motion geometry assertions supersede rotation-magnitude-only acceptance.

2026-09-28 owner decision: disable Unity splash screen and Unity logo in PlayerSettings. Verified build/startup; see SPLASH_DISABLED_EVIDENCE.json.


## 2026-09-29 — Separate imported bind pose from application rest

Use an app-authored arms-down relaxed baseline for Reachy simulation. Original source motor targets/offsets are not preserved by the visual-only import, and imported T-pose is not an SDK neutral-pose guarantee. Reauthor all six offsets and validate actual geometry. This does not specify physical robot targets.

## 2026-09-29 — Current handoff ownership

Root PROJECT_STATUS selects scope; CURRENT is the concise operational handoff;
ROADMAP owns acceptance checkboxes; PROJECT_PLAN owns scope and dependencies.
WORK_LOG and dated evidence preserve history. Replace obsolete current-state prose
instead of adding another conflicting latest-build paragraph. Maintenance changes
remain part of their existing P02/P03/P06/P07 responsibilities; next P08-R then P08-S.

## 2026-09-30 — First hardware visit preparation

Owner confirms the visit's Reachy is the same physical robot used with last year's
reference project. Actual model/service version remains unverified. No familiar
operator will be present, and the owner has not used Spot before. Prepare vendor
network/dashboard and optional SDK readback instructions; defer Spot motion to an
instructed visit. Do not enable production Hardware, guess physical presets or
treat old-app/vendor success as Hub H1 evidence. No architecture, research scope
or existing simulation acceptance changes; adapter/H1/H2 packages remain open.

## 2026-10-03 — Reported lab use and explicit hardware completion path

Owner reports the same Reachy tested through the old locally changed app at
192.168.1.118 on Reachy's Wi-Fi; Spot own-Wi-Fi management at 192.168.80.3 and tablet
control practiced with an experienced Spot user's guidance. Owner is now ready
for own-software motion tests. These reported observations supersede the earlier
missing-guidance assumption, not the Hub's still-open adapter/H1/H2 acceptance.
Exact visit date, software versions and detailed motion/stop results were not supplied.
Canonical facts: [LAB_VISIT_REPORTED_2026-10-03.md](../testing/LAB_VISIT_REPORTED_2026-10-03.md).

Prioritize P02-R-ADAPTER then P02-S-ADAPTER, with each H1 at suitable access;
P08 remains independent software work during waits. Operator means the on-site
person following the procedure and lab rules; the owner may fill that role. Do not
require a second instructor solely because of outdated preparation assumptions.
Observed IPs become editable instance-profile inputs, not universal hardcoded defaults.

The code audit finds concrete simulation coupling in the shell/session/gateway/
dialogue/profiles, not merely a missing SDK. P02 includes a real managed hardware
session, explicit read-only connect and operator test controls, packaged transport
and Closing-time stop feedback. P09 now explicitly includes the full backend-neutral
trainer path, physical catalogs and Spot navigation/body implementation before H2.
This closes a planning gap without introducing another Unity project or expanding
MVP/research scope. Prepared operator calibration can precede H2 acceptance;
participant actions require their physical pass. Unsupported required features
remain blockers pending a scope decision. No software was implemented in this update.

## 2026-10-03 — Narrow operator hardware sessions and isolated SDK runtimes

Implement both bridges behind the existing coordinator/HardwareGate; poll stop
feedback during Closing and retain unresolved ownership. Read-only connect and
reviewed operator trials are separate from P09/H2 participant/trainer actions.
Reachy uses only pinned unary joint/config API (no old recovery/compliance/high-level
SDK); Spot uses pinned authenticated SDK, non-force lease/keepalive, existing
independent E-stop and reviewed safe-power-off STOP. Actual compatibility is pending.
One build packages source/locks/setup; runtimes stay separate and only the selected
bridge starts. Passwords use local DPAPI separately from the provider key. No robot
was contacted, and no physical default or H1/H2 pass was introduced.

## 2026-10-04 — Bounded narrated simulation sessions and explicit recovery

P08 extends the existing single Unity app and shared gateway with application-authored
bounded routines. Reachy's `desk_break` has exactly three existing simulated
exercises: elbow bend, shoulder mobility and alternating elbows. The parent completes
only after all children complete; repeat eligibility records a completed exercise
child, never an unfinished child or the whole break. Easier/another select existing
catalog actions after an eligible completion, otherwise clarify. No personalization
or measured human performance is added.

Spot body previews contain one to three lower/raise robot repetitions, three seconds
each with a 0.15 m downward visualization bound, plus a separate small upward
celebration. All require simulated CENTER, neutral body and valid room/localization.
Only full robot repetitions/rounds count. Each walking leg/repetition and each Reachy
routine child waits for its fixed narration before motion. No vendor choreography
was reused, and this does not prove physical SDK/body feasibility or licensing.
P09 must inspect/implement that physical path; H2-S qualifies it in the actual room.

Active pause preserves unfinished progress. Explicit Resume checks readiness and
reannounces; failed narration cannot restart the held action. Early pause during
provider processing/initial announcement/pending dispatch discards the pending
request and needs a new explicit request. Skip/refusal/replacement discards the
whole old request and future steps while holding pose. Exact local talk-only opt-outs
(just talk/no thanks/done/finished/I'm done) cancel old work before replying, without
a model-selected motion. Exact local in-motion pace changes preserve Spot's route
and progress; changing a paused pace does not resume it. Recording a turn during
executing movement pauses it, with explicit Resume required to continue. Recording
is unavailable during processing, narration or playback. This remains half-duplex
turn-taking rather than continuous speech recognition; U024's initial restriction
on recording during movement is historical.

No hidden recovery follows Skip. A new Reachy action blends the held pose to authored
rest within simulation rate bounds before playback. An explicit Spot station request
neutralizes a held body smoothly, or continues a held directed leg to its saved
original endpoint and then uses configured routes. Missing edges refuse travel;
body routines/rounds refuse an off-center or nonneutral start. STOP ends the session;
a fresh session resets state. No simulator offset/rate is a physical default.

P08's software/synthetic evidence and new human routine acceptance remain distinct.
Historical P07 atomic-route and P06 owner acceptance records retain their dated scope.
At this P08 handoff the next implementation package was P09, alongside independently pending actual
profiles and H1-R/H1-S; H2-R/H2-S and participant/study gates remain open.
See [routine contracts](TRAINER_ROUTINES.md) and
[P08 evidence](../testing/P08_SESSIONS.md) for current result records.

## 2026-10-04 — Automatic hands-free voice in ready simulations (P08-Z)

The owner explicitly requested automatic startup with Windows default input/output,
hands-free listening and automatic ended-turn submission. This supersedes earlier
per-session voice opt-in/mandatory turn buttons for eligible ready live simulations.
It does not supply credentials, alter the trainer scenarios or authorize physical
connection/motion. A fresh simulation provider scope defaults live with a usable
saved key; saved Local fixture (`live=false`) stays offline, and hardware provider
scopes default offline. Shared Voice defaults On and persists explicit Off in
nonsecret `voice-v1.json`; provider secrets retain their protected separate store.

Use session-owned actual Windows default capture/render endpoints and retain
manual overrides. Locally bounded turns use 0.02 s RMS windows, 0.010 onset,
0.003 continuation, 0.25 s minimum voiced audio, 0.8 s quiet end and 0.2 s preroll.
A 15 s cap discards audio without STT submission and suspends listening until
explicit retry. Capture suspends during STT/provider/TTS/narration/playback and
rearms only when ready after the 0.35 s output-settle guard. No acoustic echo
cancellation or recognition-reliability claim follows from these preview settings.

Speech onset during motion pauses and preserves partial progress. Ending a turn
or rearming cannot Resume; explicit Resume/readiness/narration or replacement is
required. Off cancels captured/pending voice work and late results. Native input
release has a bounded owner wait and retains unresolved capture without reopening.
Ordinary regression uses controlled inputs, not a real microphone.

This behavior is implemented in source; final build/tests/promotion and an actual
human acoustic trial remain pending. Keep accepted P08 artifact/evidence separate.
P08-Z software acceptance precedes P09; physical automatic voice is future P09 work
after explicit actual connection reaches trainer readiness. All H1/H2 and study
gates remain open. See [specification](AUTOMATIC_VOICE.md) and
[pending acceptance](../testing/P08_AUTOMATIC_VOICE.md).

## 2026-10-13 — Bounded Spot startup and preserved failure diagnostics

The owner requested completion of the offline pre-lab preparation after leaving
the robot. HW-S-READBACK-001 uses generation-matched fixed startup stage/error
codes and retains the first failure through cleanup and in the shell. Progress
does not establish valid telemetry/control or renew the deadline. Explicit SDK
directory discovery and each RPC share a 20 s bridge startup budget, with at most
3 s per RPC; the Spot app watchdog is 25 s including process startup. Reachy's
15 s deadline is unchanged. Matching STOP received before generation binding
interrupts startup. SDK time-sync background errors remain within SDK handling.

Any fresh-sequence current-generation report of ownership during Closing prevents
read-only cleanup from discarding control responsibility, even when its telemetry
cannot otherwise qualify for motion. Failed cleanup retains responsibility;
process exit alone does not prove release. Existing physical validity rules remain.

Software/build acceptance is complete, with 44 pinned Spot tests, 34 Reachy
regressions, 17 packaged hardware doubles and the affected common/native endpoint
checks. Full artifact `99c4773faed1c9b661c03dbc60717dc44feae5785cbf14247e91172064dc1050`
is promoted and its Desktop shortcut launch verified. Live failure cause/readback,
actual profile/E-stop, H1/H2 and full P08-Z live/human acceptance remain open.
See [preparation evidence](../testing/SPOT_READBACK_PREPARATION_2026-10-13.md).

## 2026-10-25 - P09 runtime implementation

Use ITrainerAdapter/ITrainerRuntime for common gateway/dialogue/routines/voice,
with no hardware simulator fallback. Keep one explicit prepared trainer startup
and automated verified cleanup, separate from read-only H1 diagnostics. Bind
saved configuration and hardware identity/stop policy by SHA-256 review; bind
per-action participant acceptance separately. Operator trial is not an H2 pass.

Reachy uses an independent calibrated multi-joint physical catalog, measured
completion/hold and separate STOP tolerance. Spot uses local odom SE2 commands,
observed local grids, fixed initial CENTER/heading and automatic lateral endpoint
search, bounded A* corridors and native avoidance. No mandatory taught GraphNav
map, station-coordinate form or choreography service is introduced. Body routines
use bounded supported stand trajectories. Actual service semantics/room/body
feasibility remain H2. See P09_IMPLEMENTATION.md for values and source/license audit.

Saved Local fixture and Voice Off persist. With an existing saved key, a new
trainer provider scope can default live; hardware capture still requires the
explicit trainer startup to reach measured readiness. Diagnostic Connect remains
read-only/offline. No physical robot, study result or new human acoustic pass is
inferred from software/SDK/transport tests.

## 2026-10-25 - Ethernet-first connection policy

Owner requested the newer direct Ethernet option from the Reachy reference for
both robots, with Ethernet checked before the saved endpoint. Implemented as a
startup-only read-only selection for explicit Connect/Start hardware trainer.
Never scan from browsing/simulation; never auto-switch network or replay motion
inside a session. Saved fallback host and per-robot priority/override persist.
Compatible IPv4 preparation is independent; no OS/robot network reconfiguration
is implicit. See ETHERNET_FIRST.md and ../testing/ETHERNET_FIRST_2026-10-25.md.

## 2026-10-25 — Spot Manual Control is an auxiliary operator tool

Owner explicitly requested a third catalog entry, Spot → Manual Control, in
the same Unity executable. Target keyboard, Windows Xbox/XInput and touchscreen
control, inspired by public Spot tablet/SDK controls and the owner's Revola
multi-input patterns. Keep the auxiliary tool **outside the thesis research,
trainer MVP and participant evaluation**. It does not change research questions,
the two trainer scenarios, participant study conditions or physical approvals.

Use an independent non-AI session/module and explicit manual bridge context;
reuse the existing Spot identity/Ethernet/lease/safing lifecycle. Connect remains
read-only, preparation and unlock are deliberate. Native obstacle avoidance
stays enabled. Held drive permission, neutral input handover, focus/unplug lock,
bounded velocities/delivery and robot-side expiry govern continuous control.
No proprietary tablet source, SDK example code or Revola third-party packages
are copied. New physical controller/touch/robot acceptance remains separate.
See SPOT_MANUAL_CONTROL.md and ../testing/SPOT_MANUAL_CONTROL_2026-10-25.md.

## 2026-11-10 — Persistent local runtimes for the next operator visit

Following the owner's cancellation of today's lab visit and request to finish
preparation, bind this C:/Users/samin device to separate local SDK environments
under LocalAppData/RobotHub/Runtimes. Its Spot Python 3.12.14 core is copied to
a persistent local base, retaining the Python license and file-hash provenance;
the venv must not depend on a versioned Codex application installation. Keep the
existing package pins and SDK validation. Save the managed runtime paths and
prefill the existing trainer templates without granting review or H2 acceptance.
Preserve the pre-existing Spot hardware identity/stop policy and protected
credentials. Actual Reachy calibration and operating-room review still require
the robot. The user is unsure whether another device has prepared trainer
profiles, so no imported calibration is assumed. This is device preparation,
not a new robot architecture, study condition or physical result.

## 2026-11-12 — One-off short motion without the trainer grid gate

Owner explicitly requested allowing unknown cells in a slow test of at most one
metre, with cleared space and independent cutoff ready. Scope this exception to
one separate local SDK diagnostic: 0.40 m left goal, nominal 0.05 m/s per-axis
limit, 10 s robot-side expiry, measured envelope monitoring, no return/replanning/
navigation retry. Retain native avoidance, no degraded perception, matching
identity, fresh state, non-takeover lease and verified safe-power-off/release.
Do not turn this into a normal trainer/participant admission change.

One actual goal completed; measured lateral 0.366 m and sampled path 0.449 m,
operator confirmed normal movement/lowering, cleanup verified. Unknown cells
persisted in a fresh standing capture. Two earlier preparations sent no navigation;
a tiny negative feedback age was isolated. A local wrapper waits for the same
reply to age by actual elapsed time without changing freshness. Production clock
handling and grid coverage remain open. No product code/build/profile changed;
no station/H2-S or Unity managed-poll acceptance follows. See
[exact evidence](../testing/SPOT_SHORT_MOTION_RESULT_2026-11-12.md).

## 2026-11-13 — Reachy Ethernet cold boot

Use the reference's boot grace period and complete joint-position readback on
explicit Hub Connect/Start. While physical Ethernet is up, refresh the local
IPv4 inventory and retry read-only discovery for up to two minutes. A verified
wired endpoint gets priority over the saved address. STOP cancels startup.
Reachy uses the public SDK; the robot-side service configuration described by
the reference is independent of the Hub client. See
[workflow and provenance](ETHERNET_FIRST.md).

## 2026-11-13 — Reachy conversational speech gestures

The owner requested Reachy 1-style arm gestures in simulation and on the
physical trainer. Drive the gestures from actual conversational playback.
Keep exercise announcements sequential and bind physical gesture motion to the
calibrated trainer profile, verified rest and the existing STOP/hold contract.
Record physical gesture acceptance separately for participant mode.
[Implementation](P09_IMPLEMENTATION.md#speech-gestures)

## 2026-11-13 — Default Reachy hardware setup

The owner requested normal hardware startup with arms and speech gestures from
one Hub launch, based on the working Reachy 1 project. Include a packaged SDK,
the reference neutral/directions and a bounded Reachy 2023 profile. Bind the
joint map automatically from actual readback at startup. A custom saved profile
can still override the default. Keep H2 evidence for participant use distinct
from ordinary operation. [Implementation and tests](../testing/REACHY_ONE_CLICK_2026-11-13.md).

## 2026-11-18 — Xbox dance shortcuts in Spot Manual Control

Owner requests A for Fun Dance V3 and B for the existing Play dance routine.
Move B's previous stand action to Y, preserving X sit, Start lock and Back STOP.
Controller playback uses the screen-button admission and existing session/lease;
require a fresh focused press and never queue unavailable or repeated playback.
Baseline buttons on connection/reconnection, and prioritize Back over dances.
This auxiliary utility remains outside trainer/research scope. Software tests
do not award actual controller/robot acceptance.

## 2026-11-18 — Bound optional video and failed Manual Control cleanup retries

The owner's repeated stuck-session report exposed a 90.416-second state gap,
continued camera requests and failed release attempts after verified STOP.
Permit one correlated camera request at a time and up to three same-ID release
retries after a correlated negative reply, separated by at least two seconds.
Keep bridge-side fresh safing checks and unresolved-ownership retention. Do not
retry ambiguous delivery automatically or restart physical activity. This
recovery is scoped to the auxiliary Manual Control application.
[Evidence](../testing/SPOT_LINK_RECOVERY_2026-11-18.md).

## 2026-11-26 — Articulated Spot trainer preview

Use the adapted Menagerie body and leg meshes as visual geometry in the
existing Unity project. Drive the stance and diagonal steps from the simulator
position and lower the trunk over planted feet during a push-up. Keep source
licensing and provenance with the assets and in packaged notices. The motion is
kinematic and physical trainer acceptance remains under H2-S.
[Spot preview](SIMULATION.md#spot-preview).
