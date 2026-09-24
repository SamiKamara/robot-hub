# Reachy → Personal Trainer Software

Updated 2026-09-24. A module of the single Unity application, not an independent project/build. Read [hub plan](../../../../../PROJECT_PLAN.md) and [roadmap](../../../../../docs/status/ROADMAP.md). Stable proposed catalog key: `reachy/personal-trainer`.

The robot provider is shared by all future applications for this robot; trainer persona/session behavior belongs to this application module. Module-specific P02/P07/P08 and H1/H2 gates are tracked only in the unified roadmap. P01 registration and P02 local kinematic preview are implemented and tested. Complete trainer behavior and hardware integration remain pending. See the shared simulation architecture/evidence for fidelity limits and source reuse.

## Scenario and capabilities


Build a trainer application module in the single Robot Hub Unity project from suitable parts of the prior Reachy application. Preserve useful robot connection, simulator, speech bridge, pose/animation execution and stop components; remove unrelated personas, Oz Mode, general-purpose participant joint controls, Animation Creator UI and VR placeholders from the evaluation build. Development-only tools may remain isolated.

MVP: trainer conversation and speech; 5–8 validated exercise/gesture movements; repeat and stop; one micro-break with 2–4 movements; module included in the shared Windows standalone build, with simulation. The six public actions are `talk_only(reply)`, `demonstrate_exercise(id)`, `run_micro_break(id)`, `repeat_last()`, `celebrate()` and `stop()`. All IDs come from a validated catalog. The adapter owns motion limits and preconditions. `stop` invalidates the session and queued motion; return to neutral only when separately verified safe. Requests for easier/another resolve to available catalog choices or clarification.

Out of scope: automatic technique/pose assessment, clinical advice, persistent profiles, full feature parity with the source app, additional routines/intensity customization unless later requested.

### Inspected reference baseline

On 2026-09-23 the GitHub tree and selected source files were inspected at revision `40767e74639ccbd934e29bb0639c992bd068d310`. This is not an executed or validated trainer baseline. `ProjectSettings/ProjectVersion.txt` pins 2021.3.24f1; this is the historical source version, not the Robot Hub target. The owner selected Unity 2022.3.62f3 to match current Revola. Audit and migrate reused components, then verify simulator, plugins and packaged operation before claiming compatibility. The actual target robot remains unconfirmed.

Relevant paths: `Packages/ReachySimulator`, `Assets/ReachyControlApp/Scripts/ReachyGrpcClient.cs`, `VoiceAgentBridge.cs`, `VoiceCommandRouter.cs`, `ReachyControlBootstrap.cs`, and `Assets/Scenes`. The inspected router accepts `move_joint` and `set_custom_pose`; do not expose that general-purpose interface to the trainer LLM. Audit component behavior, .meta/GUID dependencies and licenses before reuse. Original contributor attribution must be retained.

Reference: [repository at inspected revision](https://github.com/SamiKamara/reachy1-unityproject/tree/40767e74639ccbd934e29bb0639c992bd068d310). The source's README describes simulation and robot modes; this does not establish their suitability or successful execution in the new application.
