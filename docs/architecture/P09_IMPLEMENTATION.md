# P09 implementation and qualification boundary

Implemented 2026-10-25 against the owner's
[prepared-lab contract](P09_HARDWARE_TRAINER.md). Software acceptance and the
published artifact are recorded in ../testing/P09_SOFTWARE.md. H1/H2 physical
results remain separate for Reachy and Spot.

## Shared execution

`ITrainerAdapter` carries contextual execute/result/stop, activity, pause/resume,
skip and monotonic time. `ITrainerRuntime` carries dialogue, gateway and voice.
The existing simulator implements the same boundary, while retaining its tick,
fault injection and rendered visuals privately. Hardware never constructs a
SimulatedAdapter or infers motion from a timer/visual offset.

The shared CommandGateway, FixtureDialogue, ProposalInbox, conversation, routine
coordinator, speech and automatic listening use the actual session backend.
Hardware prompts are separate application resources. The model supplies catalog
IDs/counts only. Physical joint calibration and Spot coordinates/perception remain
inside their providers. Existing extension registrations stay in one project.

`HardwareTrainerSession` owns its process before startup, follows connection to
prepared readiness, then attaches the shared dialogue/voice. The shell polls it
while Closing. A new session cannot replace unresolved stop/release. STOP cancels
subsequent startup stages, speech and actions; reconnect never replays work.
Read-only H1 Connect remains separate. Reachy retains its channel/hold semantics;
Spot uses non-takeover acquire, reviewed power, supported stand, measured setup,
safe power off and verified release. Normal End trainer invokes this cleanup.

## Prepared profiles and audio

Hardware settings contain a trainer configuration plus SHA-256 review binding of
the exact configuration and hardware identity/stop profile. Startup validates it
again in both Unity and the bridge. Expected new-session CENTER capture is not a
profile edit. Changes to policy, identity/software, calibration or context
invalidate affected review/acceptance; a mere endpoint change is checked against
actual identity rather than demanding a new coordinate form.

Operator trial permits the prepared catalog without circular prior H2 acceptance.
Participant mode requires matching accepted digest and per-action acceptance.
Saving a review does not create physical acceptance records. Example profiles
are trial policies. Reachy's zero calibration draft cannot move a robot.

A saved explicit Local fixture remains offline. Unsaved provider scopes with an
existing shared OpenAI key now default live for the explicitly started trainer;
catalog/diagnostic connection still cannot open voice. Voice starts only at actual
trainer readiness; persisted Off, device/output checks, half-duplex turn handling
and speech-onset pause retain the existing shared behavior. Audio uses the host's
Windows default endpoints, not an unverified robot speaker. H2 must exercise that
whole physical acoustic/control loop; controlled audio doubles are not an acoustic
pass. Raw audio/transcripts are not exported by default.

## Reachy

The audited 40767e74639ccbd934e29bb0639c992bd068d310 reference informed the existing
ConfigService/JointService foundation. No new reference source was copied, no
service restart or unrestricted joint editor was imported, and existing Pollen
visual/license notices remain in the build. Unity remains 2022.3.62f3.

The new provider-owned catalog defines six authored pose sequences independently
of the simulator. A complete calibration maps six named arm joints through
measured radian rest, signed span, position bounds, rate and displacement. Every
pose and its current sample is revalidated before a single batch RPC. The explicit
startup can stiffen at measured current positions only when the policy allows it.
Completed poses require distinct fresh joint/goal readbacks and stable samples;
repeat history is updated only after an eligible full exercise. The common
three-child micro-break requires all children. Pause/skip/STOP hold all controlled
joints; resume needs explicit intent and verified hold. No automatic neutral return
or compliance drop follows STOP. Reviewed cleanup retains a measured stiff hold.

Both the H1 base and trainer now use their separate STOP tolerance rather than
the exercise completion tolerance. Differing-tolerance regressions cover each.
The actual robot's endpoint, joint mapping, signed ranges and hold suitability
remain H1-R/H2-R measurements. Generation plus joint-map fingerprint is an API
compatibility check, not a globally unique robot identity; the operator must
identify the intended Reachy at the reviewed endpoint.

### Default Reachy 2023 startup

One explicit **Start hardware trainer** uses the bundled SDK and the built-in
reference profile if no valid operator profile is saved. It checks Reachy 2023
and all six required joint names, binds the observed joint map to the session,
and stiffens at the measured positions. Once the hold is verified it takes the
arms to the reference neutral position with measured completion. Readiness
then allows the six trainer motions, the micro-break, and conversational gestures
with voice. The built-in profile is for ordinary operator use. Per-action
participant acceptance remains on a separate saved device-specific profile.
The reference values are software settings for the expected model.

### Speech gestures

Reachy alternates small arm gestures during conversational audio playback.
The simulator blends a visual pose over its resting pose. The hardware bridge
uses a reviewed `speech_gestures` profile flag and starts from verified calibrated
rest. The built-in Reachy 2023 profile enables the flag. The operator can test
the motion under a saved custom operator-trial profile as well.
Participant mode additionally requires `speech-gesture` acceptance for the same
configuration digest. Existing profiles without the flag can still be used.

The bridge bounds each pose by the signed arm calibration, caps displacement
and speed, and advances from fresh joint/goal feedback. A short playback lease
prevents additional gestures when Unity stops renewing it. When audio ends,
Reachy returns to its reviewed rest and verifies it before accepting new work.
STOP takes the existing verified hold path. Exercise announcements and motion
result speech stay outside the conversational gesture path. Speech gestures
do not enter the trainer action catalog or repeat history. See
[implementation and verification](../testing/REACHY_SPEECH_GESTURES_2026-11-13.md).

## Spot

Default navigation uses the supported SDK 5.2.0 RobotCommand SE2 trajectory API
in `odom`, not GraphNav, a taught map, markers or a choreography license. Fresh
obstacle_distance, terrain_valid and no_step grids are decoded (RAW/RLE, scaled
cell values, unknown masks), transformed into odom and checked over the entire
circumscribed footprint. Missing/stale/unknown cells refuse travel. The required
services and actual cell semantics are part of the prepared hardware trial.

After settled standard stand the provider fixes measured CENTER and the initial
heading. LEFT/RIGHT are discovered independently on the initial sides, preferring
lateral endpoints and allowing bounded nearby/asymmetric alternatives. Fixed
CENTER and axes do not follow later turns. Explicit new setup creates a new
session frame; jumps fault rather than recenter silently.

Default trial policy: 2.0 m lateral / 1.5 m forward half-envelope, 0.60 m footprint
and clearance radius, 0.75 m body-routine clearance, 0.8–1.2 m side search, 0.20 m
search step, 0.10 m arrival, 0.15 rad heading tolerance, 0.12/0.20 m/s slow/normal.
These are bounded software proposals to qualify in H2, not measured device limits.
The circumscribed footprint must stay inside the envelope. Conservative A* and
fresh corridor checks permit only observed in-area detours. Native body/foot/
terrain avoidance remains enabled; degraded perception and stairs are not enabled.
Actual SDK arrival plus measured settled position/heading proves each leg.

Every movement waits for a shared spoken/text segment announcement. Layout changes
invalidate queued tokens. A newly blocked in-flight corridor first receives a
balanced zero-velocity hold preserving measured body offset; after measured hold
the original request can resolve/reannounce a permitted route. An infeasible
layout remains held. Explicit pause or fault cannot be undone by clearing an
obstacle. Pace affects subsequent legs without replacing an in-flight goal.

Body actions use supported bounded stand body trajectories at fixed clear CENTER,
not generated leg/choreography commands. The default proposal lowers 0.03 m at
0.01 m/s; celebration pitches 0.035 rad at 0.01 rad/s, then returns to calibrated
neutral. One to three repetitions are bounded. A needed return to CENTER is an
adapter-owned announced leg. Measured height/pitch and fresh SDK feedback must
confirm all stages. Physical feasibility/balance and these policy values remain
H2-S qualification; an unsupported required action remains a visible blocker.

## Dependencies, timing and data

SDKs stay in separate external environments and load only in the explicitly
started selected bridge. Reachy API 0.7.3 / grpc 1.76.0 / protobuf 6.33.5 now has
an additional hash-pinned CPython 3.12 Windows lock for this machine; the prior
3.14 lock is preserved. Spot remains on its existing 5.2.0 lock. Both dependency
sets and actual protobuf builders are tested without robot contact.

The existing [Reachy API/license audit](../../bridges/reachy_README.md) records
Apache-2.0 API/gRPC and dependency notices; the audited reference/visual attribution
remains unchanged. [Spot SDK license](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/LICENSE)
is the Boston Dynamics SDK license 20191101-BDSDK-SL. SDK distributions stay in the
external installed runtime with their metadata/licenses; no vendor library or
generated source was newly copied into Git/build. The implementation uses the
[ordinary RobotCommand API](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/python/bosdyn-client/src/bosdyn/client/robot_command.py)
and [local-grid protocol](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/protos/bosdyn/api/local_grid.proto).
It makes no choreography/animation or GraphNav request. Actual robot service
availability and any contractual permission remain checked in the operator trial;
the API/SDK tests alone do not establish the lab robot's capabilities.

Transport logs whitelist operation/request/result/stage/generation/sequence/age;
they omit credentials, SDK exception payloads and default audio/transcripts.
Monotonic deadlines detect stalled startup, telemetry and commands. The existing
SDK RPC bounds and source sample times remain distinct from physical stop time.
No new measured robot timing, human acoustic reliability or study result is claimed.
