# P07-S — Simulated stations and walking rounds

Current release: accepted and promoted. Earlier candidate/pending sections below
are retained history; final evidence is AUDIO_REQUEST_INVESTIGATION_EVIDENCE.json.

Implemented 2026-09-28. Local/package regression passed; final cloud speech
acceptance and stable promotion remain pending. Exact candidate/attempt hashes and
results are recorded in P07_SPOT_ROUTES_EVIDENCE.json. This is software simulation
evidence, not physical Spot navigation or user acceptance.

2026-10-03 planning update: guided Spot tablet use is reported in
[the lab visit record](LAB_VISIT_REPORTED_2026-10-03.md). It adds no physical route
acceptance to this simulation evidence. The shared plan now explicitly assigns
actual-SDK navigation/station/body implementation to P09 and room calibration /
physical qualification to H2-S, after the minimal adapter/H1. Earlier pending
strategy references below describe their original milestone scope.

## Route contract

The trainer-owned `SpotWalkingCatalog` defines one round as
**CENTER → LEFT → CENTER → RIGHT → CENTER**. An explicit request selects 1–3 rounds.
The action starts at a confirmed CENTER and ends there. An endpoint start is rejected;
there is no hidden preparatory trip. Completed rounds count robot simulation cycles,
never a person's repetitions. “One more round” starts one new finite action when idle.

`SpotRoom` owns an immutable, developer-configured schematic room. The frame is
`simulation-room-x-right-y-up-z-forward`, revision `spot-room-v1`. The station poses
are LEFT (−2, 0, 0), CENTER (0, 0, 0), RIGHT (2, 0, 0), with fixed zero yaw. Travel is
translation along X; this does not simulate gait, turns, balance or obstacle avoidance.
Only directed LEFT↔CENTER and CENTER↔RIGHT legs are allowed. An endpoint-to-endpoint
station request passes through CENTER. Unknown/missing edges are rejected.

Default arrival tolerance is 0.02 m, measured from simulated pose. Completion occurs
inside tolerance without snapping the representation to the target. Each leg has a
15-second active-motion timeout; pause freezes that budget and the pose. Pace profiles
are slow (0.35 m/s) and normal (0.70 m/s). All numbers are visualization settings,
not physical safety limits. Constructor validation bounds station X positions,
tolerance, timeout and route IDs and rejects NaN/infinity or unsupported geometry.

`go_to_station({id})` accepts only uppercase LEFT/CENTER/RIGHT.
`run_walk_round({count})` accepts only integer 1–3; fractions, strings, booleans,
missing/extra fields and out-of-range values are rejected. The finite provider IDs
left/center/right and walk-1/walk-2/walk-3 reach the same execution implementation.
Pace has the typed `set_pace({level})` contract and pace-slow/pace-normal provider IDs.
Request IDs remain idempotent and count/destination changes conflict with reused IDs.

Pause preserves the unfinished leg and the count. Explicit resume checks room and
localization readiness. Loss of localization while moving or paused faults the session
and holds pose. STOP, timeout and disconnect cannot continue queued legs. Start a new
simulation to recover. The displayed next station is cleared after terminal states;
completed-round progress remains visible without claiming completion of the action.

## Interaction and remaining sequencing work

In the unpromoted candidate (`builds/windows/`), try Spot → Exercise Trainer Software → simulation. The desktop Latest Build still contains P07-R. Local fixture phrases include
`walk one round`, `walk two rounds`, `walk three rounds`, `one more round`, `slower`
and `normal pace`. OpenAI live uses the same finite action choices. Direct buttons
are explicitly labelled as bypassing speech. Dialogue speaks an application-authored
description of the complete route before movement; failed output prevents dispatch.

During travel use the operator Pause, Resume, Slow/Normal and STOP controls. Ordinary
model/speech turns are still blocked while an action is busy. In-motion conversational
changes, per-leg speech sequencing, skip and the complete push-up-like session belong
to P08-S. Existing recognized STOP remains independent of model completion. A body
preview is still a single schematic animation, not the finished push-up routine.

## Navigation decision and hardware boundary

This package uses deterministic local interpolation with pose-based arrival. No SDK
or hardware service is invoked, and `HardwareValidated` is always false.

The official SDK describes GraphNav route navigation with localization and command
feedback. It is a candidate for the physical station implementation, conditional on
the actual robot's SDK/firmware, prepared map, control ownership and operator checks.
The device is unavailable; choosing or qualifying a physical navigation strategy
from simulator behavior would be unsupported. That decision remains in P02-S-ADAPTER,
H1-S and H2-S. There is no automatic fallback to open-loop timed travel.

References checked 2026-09-28: [GraphNav service](https://dev.bostondynamics.com/docs/concepts/autonomy/graphnav_service.html),
[localization](https://dev.bostondynamics.com/docs/concepts/autonomy/localization.html),
[navigation feedback](https://dev.bostondynamics.com/docs/concepts/autonomy/graphnav_and_robot_locomotion.html).
These online documents are not a version pin or evidence of installed capabilities.

## Acceptance coverage

`SpotRouteChecks` exercises every supported count at both paces, exact leg order,
pose tolerance, bounded speed, typed fields, duplicate/conflicting requests, station
arrival, invalid rooms/edges, CENTER readiness, pause/resume and stop at multiple
points, localization loss, active-motion timeout, injected faults and the speech gate.
Shared tests also cover malformed/stale/cross-session commands and session switching.
Packaged tests capture a moving, paused and completed two-round session and verify
the visible transform against adapter telemetry.

The first fast run passed the new suite but failed an old exact-coordinate assertion.
The old assertion was replaced with station confirmation using the configured arrival
tolerance, matching the new documented behavior. This failed attempt is retained.
Live provider and synthetic speech outcomes are separate from deterministic checks;
all attempts and limitations are retained in the accompanying evidence.

P06 owner acceptance stays recorded without requesting unchanged tests again. New
route behavior has no claimed human microphone, physical robot or participant result.


## Cloud attempts and pending release

Text corpus: 83/85, then 84/85, then 85/85. Initial failures were two unsupported-count
Clarify/Refuse mismatches and one invalid action selection for normal pace. No motion
was dispatched by those failures. Prompt v9 clarifies the reply kinds without relaxing
the validator. Selected synthetic route/refusal replies were reviewed.

Speech passed 4/4 on an earlier candidate. Two later attempts stopped during Spot
input synthesis after passing both Reachy cases, before Spot dispatch. Diagnostic
logging was expanded to distinguish cancelled tasks and show elapsed time/exception
type, never payloads. The diagnostic build's next attempt timed out on the very first
Reachy synthesis after 30.03 s. Earlier exact causes remain unknown. Neither timeout
bounds nor acceptance criteria were weakened. This does not establish general service
availability or a diagnosed root cause.

The diagnostic build has passing local regressions but no final-artifact cloud pass.
The earlier 85/85 belongs to the pre-diagnostic artifact, explicitly retained. Retry
the final candidate cloud checks when requests complete, then perform complete build
promotion and shortcut launch. Until then P07-S remains open and the stable P07-R
desktop version is unchanged. No new human microphone or physical acceptance is claimed.

## Subsequent network build

See NETWORK_PERMISSIONS.md and its evidence for the newer non-development
candidate. Local regressions pass; speech announcement still times out. Prior
evidence remains historical and P07-S remains open.

## Final acceptance, 2026-09-28

The earlier pending sections above describe retained attempts. Final artifact `4bf8c25078f54564ef87f63724b5a7c79d52a949a6f95723b64d4d5e780a7558`
passed all local gates, speech 4/4 and live text 85/85 and was promoted with verified
shortcut launch. P07-S is closed for simulation only. Exact release evidence is in
AUDIO_REQUEST_INVESTIGATION_EVIDENCE.json; historical route evidence remains unchanged.
