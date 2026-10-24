# Spot → Exercise Trainer Software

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


Build a trainer application module in the single Robot Hub Unity project, with a new local simulator and Spot adapter. Reuse the shared interaction components, not Reachy's joint model. A narrow Python SDK bridge is the initial integration proposal; confirm deployment, transport and version compatibility during P00/P02 and record the decision. Never expose arbitrary SDK calls or command execution through the bridge.

MVP: configured LEFT/CENTER/RIGHT stations and routes; trainer speech; walking rounds; a validated push-up-like demonstration; predefined pace, pause and stop; a session state machine. Public actions: `talk_only(reply)`, `go_to_station(id)`, `run_walk_round(count)`, `demonstrate_pushups(n)`, `set_pace(level)`, `pause()`, `stop()` and `celebrate()`. Counts must be positive bounded integers; pace is an approved enum. Exact limits require hardware validation, not guessed defaults. Push-ups run only after confirmed CENTER readiness. Skip and explicit resume are coordinator intents, not free motion instructions.

Station setup records room/frame, calibration revision, allowed routes, arrival tolerance and invalidation conditions. A moved reference frame or changed room requires revalidation. Never report arrival from elapsed simulation time on hardware. Pause cancels/halts active travel safely and awaits an explicit resume with fresh readiness checks; stop ends activity and invalidates queued work. A completed count means robot-demonstrated repetitions, not observed human repetitions.

Out of scope: free person following, face/person identity, exercise-technique assessment, LLM-selected coordinates/SLAM planning. Fiducials and person-presence sensing are optional. Hardware speaker capability is unconfirmed: document whether speech uses the host or a supported robot speaker.

### Simulator and hardware bridge requirements

Create a visible local room simulation with kinematic station travel and authored body-motion playback. It must support complete sessions, repeatable scenarios and failure injection through the same contract as hardware. It is not proof of physical balance, collision clearance or body-motion feasibility. Keep simulated robot state and measured hardware state visibly distinct.

The hardware preparation must cover authenticated identity/state, compatible SDK/firmware, time synchronization, control ownership and command feedback. Verify the robot's independent emergency-stop arrangement before movement. Use the actual SDK's documented lifecycle rather than inventing endpoints. The first physical proof is standing plus a small supported body-pose change, observed with telemetry and stopping; route navigation and the push-up-like routine come later. If the available hardware cannot perform the proposed routine safely, leave its acceptance open and request an explicit scope decision.

Technical references checked 2026-09-23: [Boston Dynamics QuickStart](https://dev.bostondynamics.com/docs/python/quickstart) for setup/first control and [E-Stop service](https://dev.bostondynamics.com/docs/concepts/estop_service) for independent stop arrangements. These references are not a pin to the lab robot's SDK version; inspect actual compatibility first.
