# Spot → Exercise Trainer Software

Updated 2026-09-24. A module of the single Unity application, not an independent project/build. Read [hub plan](../../../../../PROJECT_PLAN.md) and [roadmap](../../../../../docs/status/ROADMAP.md). Stable proposed catalog key: `spot/exercise-trainer`.

The robot provider is shared by all future applications for this robot; trainer persona/session behavior belongs to this application module. Module-specific P02/P07/P08 and H1/H2 gates are tracked only in the unified roadmap. P01 registration and P02 local kinematic preview are implemented and tested. Complete trainer behavior and hardware integration remain pending. See the shared simulation architecture/evidence for fidelity limits and source reuse.

## Scenario and capabilities


Build a trainer application module in the single Robot Hub Unity project, with a new local simulator and Spot adapter. Reuse the shared interaction components, not Reachy's joint model. A narrow Python SDK bridge is the initial integration proposal; confirm deployment, transport and version compatibility during P00/P02 and record the decision. Never expose arbitrary SDK calls or command execution through the bridge.

MVP: configured LEFT/CENTER/RIGHT stations and routes; trainer speech; walking rounds; a validated push-up-like demonstration; predefined pace, pause and stop; a session state machine. Public actions: `talk_only(reply)`, `go_to_station(id)`, `run_walk_round(count)`, `demonstrate_pushups(n)`, `set_pace(level)`, `pause()`, `stop()` and `celebrate()`. Counts must be positive bounded integers; pace is an approved enum. Exact limits require hardware validation, not guessed defaults. Push-ups run only after confirmed CENTER readiness. Skip and explicit resume are coordinator intents, not free motion instructions.

Station setup records room/frame, calibration revision, allowed routes, arrival tolerance and invalidation conditions. A moved reference frame or changed room requires revalidation. Never report arrival from elapsed simulation time on hardware. Pause cancels/halts active travel safely and awaits an explicit resume with fresh readiness checks; stop ends activity and invalidates queued work. A completed count means robot-demonstrated repetitions, not observed human repetitions.

Out of scope: free person following, face/person identity, exercise-technique assessment, LLM-selected coordinates/SLAM planning. Fiducials and person-presence sensing are optional. Hardware speaker capability is unconfirmed: document whether speech uses the host or a supported robot speaker.

### Simulator and hardware bridge requirements

Create a visible local room simulation with kinematic station travel and authored body-motion playback. It must support complete sessions, repeatable scenarios and failure injection through the same contract as hardware. It is not proof of physical balance, collision clearance or body-motion feasibility. Keep simulated robot state and measured hardware state visibly distinct.

The hardware preparation must cover authenticated identity/state, compatible SDK/firmware, time synchronization, control ownership and command feedback. Verify the robot's independent emergency-stop arrangement before movement. Use the actual SDK's documented lifecycle rather than inventing endpoints. The first physical proof is standing plus a small supported body-pose change, observed with telemetry and stopping; route navigation and the push-up-like routine come later. If the available hardware cannot perform the proposed routine safely, leave its acceptance open and request an explicit scope decision.

Technical references checked 2026-09-23: [Boston Dynamics QuickStart](https://dev.bostondynamics.com/docs/python/quickstart) for setup/first control and [E-Stop service](https://dev.bostondynamics.com/docs/concepts/estop_service) for independent stop arrangements. These references are not a pin to the lab robot's SDK version; inspect actual compatibility first.
