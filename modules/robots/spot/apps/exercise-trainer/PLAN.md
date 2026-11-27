# Spot → Exercise Trainer Software

2026-11-27 offline resilience. A round refused outside CENTER leaves the
trainer and conversation available. **Return to CENTER** uses the same
announced and measured station path. Voice failures can leave text controls
available. Clear pre-release delays retry only after fresh safe-stop evidence.
[Verification](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-trainer-offline-resilience).

2026-11-27 stand feedback. After the interruption stand is acknowledged,
query the command's standing feedback separately if snapshots are delayed.
Confirmed SDK standing can extend the measured-verification wait once.
**Resume** still requires measured hold.
[Evidence](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-independent-stand-feedback).

2026-11-27 active walking interruption. A missed telemetry snapshot during
native fixed-station walking can request standard stand. A fresh verified
hold enables **Resume** or **Skip**. An unverified stand uses normal STOP and
the read-only restart workflow.
[Evidence](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-walking-stand-on-telemetry-delay).

2026-11-27 walking telemetry. If a snapshot is late while Spot is verified
stationary and the next segment is pending, wait and replay the movement cue
when fresh telemetry returns. Active walking still uses its original
freshness deadline. [Evidence](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-walking-telemetry).

2026-11-27 push-up measurement. At the first lowering, record the reviewed
stationary set's current, settled neutral height at CENTER. Use that height
for each lowering and return. Retain the 5 cm request, the 10 mm measured
tolerance and clearance checks. A body deadline opens the normal confirmed
restart path after verified shutdown.
[Evidence](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-push-up-height-reference).

2026-11-27 telemetry recovery. A short delay during a verified pause or skip
hold preserves the conversation. If a delay ends the session, verified STOP
and lease return allow Hub to reconnect read-only. Select **Restart hardware
trainer** to prepare the new session from its intended CENTER.
[Diagnosis and verification](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-held-telemetry-and-reconnect).

2026-11-27 hardware startup. Place Spot at the intended CENTER facing forward
and select **Hardware → Start hardware trainer**. The trainer reuses the saved
profile and Manual Control's reviewed software E-stop preparation, verifies
standard stand, and captures CENTER automatically.
[Diagnosis and verification](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-one-click-hardware-start).

2026-11-27 partner wording. Spot uses “Let’s take a lap” and “Let’s do one
push-up” to invite activity. Prompts and authored cues use this style in both
backends. Completion feedback describes Spot’s own movement.
[Verification](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-partner-wording).

2026-11-27 coach-led warm-up. In a ready voice session Spot greets the person
and offers a lap followed by one push-up demonstration. The person can accept
or ask Spot to lead. Spot starts the demonstration after a confirmed lap and
a short listening pause. Speaking during that pause cancels the continuation.
Spot uses the same conversational cues in both backends, and the screen shows
the selected mode and technical diagnostics.
[Verification](../../../../../docs/status/WORK_LOG.md#2026-11-27--spot-coach-led-warm-up).

2026-11-26 owner-requested motion update. The prepared hardware trainer
starts at the normal 0.15 m/s pace and can select 0.08 m/s slow for
subsequent legs. A profile with no startup pace retains the slow default.
The push-up target is 5 cm at a commanded rate of up to 2 cm/s. The existing
stationary operator exception for unknown obstacle cells requires a usable
fresh obstacle grid, no detected obstruction, settled CENTER, and measured
four-foot contact. This configuration runs through normal trainer start.
[Release record](../../../../../docs/status/WORK_LOG.md#2026-11-26--spot-trainer-default-walking-pace).

The local simulator uses the same default walking paces, 0.40 m flank
station distances and 5 cm push-up target at 2 cm/s. The articulated
Spot model shows lateral steps and keeps its feet planted through the
kinematic push-up preview.
[Simulation details](../../../../../docs/architecture/SIMULATION.md#spot-preview).

2026-11-12 physical baseline: `native_fixed_40cm` captures the starting
CENTER and heading, with fixed LEFT/RIGHT 0.40 m on the initial sides. Walking
uses native avoidance without Hub grid admission/adaptation; localization and
measured completion remain required. The operator draft then requested
0.05 m/s for both paces. Stationary push-ups in the reviewed operator profile
can admit unknown obstacle cells with measured four-foot support at CENTER.
The obstacle grid remains required and detected obstacles block the action.
Celebration and legacy profiles retain three-layer clearance. This supersedes
the adaptive default for this version; older observed profiles remain supported.
Physical qualification is separate from the successful earlier one-goal SDK test.

Owner extension 2026-10-25: the Spot application library also includes
`spot/manual-control`, an auxiliary operator tool for moving/repositioning the
robot. It is outside this trainer MVP, thesis research and participant evaluation.
It does not alter this scenario, study conditions, RQ1–RQ3 or physical acceptance.
See [utility plan](../manual-control/PLAN.md).

Current handoff, 2026-10-25: P08-Z is accepted for simulation by the owner's
real-microphone report for both branches. H1-S's development handoff is closed
on original physical evidence plus the offline-tested one-pitch-session guard;
new physical regression is explicitly deferred/nonblocking for independent P09
software work. The next package is P09 full hardware trainer implementation;
H2-S still qualifies actual actions. See the unified CURRENT/ROADMAP and
[guard report](../../../../../docs/testing/SPOT_PITCH_GUARD_2026-10-25.md).
Older dated module notes below retain their original evidence scope.

Updated 2026-10-04. A module of the single Unity application, not an independent project/build. Read [hub plan](../../../../../PROJECT_PLAN.md) and [roadmap](../../../../../docs/status/ROADMAP.md). Stable catalog key: `spot/exercise-trainer`.

The robot provider is shared by all future applications for this robot; trainer persona/session behavior belongs to this application module. Module-specific P02/P07/P08 and H1/H2 gates are tracked only in the unified roadmap. P01 registration and P02 local kinematic preview are implemented and tested. P08 session implementation is now under software/simulation acceptance; full hardware integration remains pending. See the shared simulation architecture/evidence for fidelity limits and source reuse.

The [visit reported 2026-10-03](../../../../../docs/testing/LAB_VISIT_REPORTED_2026-10-03.md)
records connection to Spot's own Wi-Fi at management IP 192.168.80.3 and tablet
control practice under an experienced user's guidance. The owner is ready to be
the on-site operator for prepared own-software tests under the lab's rules. Do not
retain the pre-visit lack-of-experience blocker or infer SDK/Hub acceptance from it.
P02-S-ADAPTER operator software is now prepared: actual compatible
SDK identity/state, configured credentials/endpoint, managed bridge and explicit
operator-only stand/small-body/stop controls. H1-S is independent of P08 and cloud.

P07/P08 simulation completion alone leaves the physical scenario unimplemented.
P09 must implement actual-SDK navigation/station/frame/localization and arrival
feedback, walking/pace/pause/resume, body-routine/celebration feasibility and physical
profiles. H2-S calibrates and qualifies them in the room before participant use.
If SDK/body features cannot satisfy the required MVP, record it and obtain a scope
decision instead of silently presenting a reduced scenario as complete.

## Operator software preparation (2026-10-03)

The shared hardware operator session and narrow SDK bridge are now implemented
with offline/SDK-double acceptance. Do not recreate that software; use
the current shared handoff for the next task. Actual robot compatibility/profile
and H1 remain pending. Use CURRENT and P02_ADAPTER_SOFTWARE for exact scope.
Without device access, continue P09 hardware trainer integration. Trainer hardware still needs P09/H2.

## P08 simulated session accepted (2026-10-04)

The authored body preview supports one to three robot push-up-like repetitions
and a brief celebration at CENTER/neutral readiness. Each walking leg and body
repetition has a separate instruction before execution. Counts describe robot
demonstrations, not a person's repetitions. Pause preserves the remaining partial
work and explicit resume rechecks/reannounces it. Skip discards the entire request,
unfinished partial work and future legs/repetitions while holding pose. Only an
explicit station request initiates held-route/body-neutral recovery. Early
provider/initial-announcement pause discards pending dispatch and needs a new
request; STOP requires a new session.

Accepted for documented software/simulation only. Use
[P08_SESSIONS.md](../../../../../docs/testing/P08_SESSIONS.md) for final results and
[TRAINER_ROUTINES.md](../../../../../docs/architecture/TRAINER_ROUTINES.md) for the
software contract. No vendor choreography is reused; actual SDK/body feasibility
and any required choreography license remain unconfirmed. H1-S, full P09 physical
trainer implementation and H2-S remain pending. Schematic body offsets are not
physical motion limits or balance/contact proof.

## Scenario and capabilities

Owner default-workflow clarification 2026-10-25: place Spot at the intended
CENTER facing the desired initial forward direction, then start the trainer.
The provider captures CENTER/initial heading and automatically resolves LEFT
and RIGHT from usable space on those initial sides; distances may be asymmetric.
CENTER/axes stay fixed for the session, even when Spot turns. No manual point
coordinates, distances, teaching/map or markers are required by default. Hold the
walking routine if either side has no feasible endpoint. Manual mapping, if
provided, is an optional override rather than the normal setup.

Owner clarification 2026-10-25: native obstacle avoidance is required. Logical
LEFT/CENTER/RIGHT are resolved from available room space and can automatically
shift/shorten within a qualified envelope, using fresh perception/navigation
feedback and announced layout revisions. They are not immutable physical poses
to force through obstacles. Unknown/blocked space or no feasible layout holds/
refuses; the LLM still selects IDs only. This supersedes fixed-pose wording while
retaining the room-scale MVP. See
[the P09 contract](../../../../../docs/architecture/P09_HARDWARE_TRAINER.md).


Build a trainer application module in the single Robot Hub Unity project, with a new local simulator and Spot adapter. Reuse the shared interaction components, not Reachy's joint model. A narrow Python SDK bridge is the initial integration proposal; confirm deployment, transport and version compatibility during P00/P02 and record the decision. Never expose arbitrary SDK calls or command execution through the bridge.

MVP: initial-placement CENTER with automatically discovered lateral LEFT/RIGHT stations and routes; trainer speech; walking rounds; a validated push-up-like demonstration; predefined pace, pause and stop; a session state machine. Public actions: `talk_only(reply)`, `go_to_station(id)`, `run_walk_round(count)`, `demonstrate_pushups(n)`, `set_pace(level)`, `pause()`, `stop()` and `celebrate()`. Counts must be positive bounded integers; pace is an approved enum. Exact limits require hardware validation, not guessed defaults. Push-ups run only after confirmed CENTER readiness. Skip and explicit resume are coordinator intents, not free motion instructions.

Station setup records room/frame, calibration revision, allowed routes, arrival tolerance, bounded station-adaptation policy/envelope and invalidation conditions. Ordinary qualified in-envelope occupancy changes create a layout revision without a new manual profile approval. Expected CENTER anchoring at a new session start uses the qualified discovery policy without a new manual approval gate. An unexpected frame change invalidates the active layout; changed operating room constraints or envelope require affected revalidation. Never report arrival from elapsed simulation time on hardware. Pause cancels/halts active travel safely and awaits an explicit resume with fresh readiness checks; stop ends activity and invalidates queued work. A completed count means robot-demonstrated repetitions, not observed human repetitions.

Out of scope: free person following, face/person identity, exercise-technique assessment, LLM-selected coordinates/SLAM planning. Fiducials and person-presence sensing are optional. Hardware speaker capability is unconfirmed: document whether speech uses the host or a supported robot speaker.

### Simulator and hardware bridge requirements

Create a visible local room simulation with kinematic station travel and authored body-motion playback. It must support complete sessions, repeatable scenarios and failure injection through the same contract as hardware. It is not proof of physical balance, collision clearance or body-motion feasibility. Keep simulated robot state and measured hardware state visibly distinct.

The hardware preparation must cover authenticated identity/state, compatible SDK/firmware, time synchronization, control ownership and command feedback. Verify the robot's independent emergency-stop arrangement before movement. Use the actual SDK's documented lifecycle rather than inventing endpoints. The first physical proof is standing plus a small supported body-pose change, observed with telemetry and stopping; route navigation and the push-up-like routine come later. If the available hardware cannot perform the proposed routine safely, leave its acceptance open and request an explicit scope decision.

Technical references checked 2026-09-23: [Boston Dynamics QuickStart](https://dev.bostondynamics.com/docs/python/quickstart) for setup/first control and [E-Stop service](https://dev.bostondynamics.com/docs/concepts/estop_service) for independent stop arrangements. These references are not a pin to the lab robot's SDK version; inspect actual compatibility first.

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
