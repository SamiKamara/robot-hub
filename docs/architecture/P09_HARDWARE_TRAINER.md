# P09 hardware trainer workflow and adaptive Spot stations

Owner update 2026-11-12: the selected Spot version now uses explicit
`native_fixed_40cm`. Capture initial measured CENTER/heading; LEFT/RIGHT are
fixed +/-0.40 m on the original lateral axis. Walking delegates feasibility to
Spot's native avoidance without Hub grid admission, A* or shifted stations.
Retain fresh localization, native avoidance/degraded-perception policy, measured
arrival and verified stop/release. Current operator draft uses nominal 0.05 m/s;
body trajectories retain observed clearance. Missing progress expires the command
and fails without blind retry. Legacy observed profiles keep the adaptive
behavior described below. No new participant/H2 acceptance follows from this
design decision or the earlier separate short SDK diagnostic.

Planning update 2026-10-25, incorporating the owner's three clarifications.
Implementation/acceptance remain in the single PROJECT_PLAN/ROADMAP. This is a
P09 requirement and design contract, not a claim of completed hardware behavior.

## Prepared room and streamlined operation

The owner reports a controlled, safe test room and an independent physical
emergency shutdown available throughout tests. Use that operating context when
designing the lab workflow: routine operation should require little manual setup.
The earlier H1 view's separate Acquire/Power/Stand buttons are diagnostic tools,
not the required interaction pattern for the complete trainer.

Prepare/save robot identity, connection, permitted actions and limits, room/frame,
independent shutdown arrangement and startup policy once per actual configuration.
For Spot's default mode save the discovery policy/default limits rather than
requiring saved station coordinates; capture CENTER freshly at each session start.
Reload the robot profile on subsequent starts; automatically check actual identity,
fresh state, compatibility, ownership, perception/localization and other required
readiness. Ask the operator to repair/review only a relevant change or failed
check, with a concrete reason. Do not require retyping or rechecking unchanged
values on every connection, movement or repetition.

Provide one explicit **Start hardware trainer** action after robot/app/backend
selection. A coordinator performs the prepared sequence: connect/authenticate,
obtain state/time sync, verify the saved profile, acquire control without takeover,
perform permitted power/stiffness and supported initial-posture preparation,
initialize required localization/room data, then enter trainer readiness and start
automatic voice. Display progress and keep STOP available during every stage.
Preparation motion is within that explicit startup authorization and saved policy;
exercise motion follows the normal requested/announced validated action flow.
Voice startup itself does not acquire/power/move. Browsing or read-only diagnostic
Connect does not start the trainer. Session end automates verified stop, required
power/compliance handling and release; no separate routine cleanup clicks.

Use the same orchestrated flow for prepared operator trials, with clear operator
mode/action availability rather than a mandatory new build for every subtest.
Retain manual diagnostics for faults/calibration. An independent physical cutoff
does not turn unknown robot state into success: startup failure, STOP or uncertain
delivery cancels later stages and cannot restart/replay motion automatically.
Unchanged configuration should not generate repeated approval dialogs. Changed
identity/room/limits invalidates only affected profile parts/actions.

The one-pitch-attempt restriction is an H1 diagnostic safeguard. The P09 trainer's
planned repetitions use their own validated catalog/action contract, not that H1
button as a repetition engine. Verify the changed control path in the relevant
physical qualification; it does not hold up offline implementation.

## Reachy progression from the working reference

Treat the owner's working reference application as positive evidence that the
legacy robot connection/control foundation is usable. Continue the complete
Reachy P09 adapter, joint mapping, physical catalog, speech/routines, completion,
interruptions and startup/cleanup integration now. Outstanding current-Hub H1-R
or missing device-only profile observations do not block that software work.

Reuse the audited reference selectively and keep its attribution. The inspected
reference commit is `40767e74639ccbd934e29bb0639c992bd068d310`; the old source uses
Unity 2021.3.24f1 and Robot Hub remains on 2022.3.62f3. Its Connect/readback/pose
execution can inform implementation. Its service-restart recovery is not a
default startup action: any necessary service restart remains explicit diagnosis.
Correct the existing Hub completion/STOP tolerance mismatch in the Reachy control
package with regression tests.

Record owner-reported reference operation separately from new Hub results. At
first suitable access, verify actual endpoints/units/profile and a compact H1-R
subset on the integrated build, then continue prepared full operator qualification
in that visit when readiness allows. No separate visit or finished basic-test
paperwork is a prerequisite to developing the full trainer. H2-R still records
the actual Hub motions and participant-facing action qualification.

## Spot sensing, obstacle avoidance and station adaptation

### Default: place Spot at CENTER, discover the side stations automatically

The operator places Spot at the intended CENTER with the desired initial forward
direction and starts the hardware trainer using the default settings. Once the
prepared robot is ready and settled, record its fresh measured ground-plane pose
as CENTER and freeze the initial heading as the exercise frame's forward axis.
The provider automatically searches observed usable space on the robot's initial
left and right sides for LEFT and RIGHT, choosing distances independently inside
the built-in/qualified search and clearance limits. Prefer lateral endpoints;
bounded nearby alternatives must remain on their respective sides. Asymmetric
distances are allowed when room space differs. The user need not enter station
coordinates/distances, teach waypoints, place markers or prepare a navigation map.

CENTER and the initial left/right axes remain fixed for this session. Turning or
moving Spot does not rotate/recenter the stations around its current body pose.
Only LEFT/RIGHT adapt within that fixed frame; a blocked CENTER holds the body
routine and requires appropriate recovery rather than silently moving CENTER.
An explicit new setup/recenter creates a new frame/layout revision and invalidates
old queued coordinates. Localization/frame discontinuity is not automatic recentering.

Select the default navigation strategy to support this center-first local flow.
A recorded GraphNav map, manually drawn room polygon, fiducial or station editor
must not become a hidden prerequisite for the default experience. Map-based/manual
overrides may be optional alternatives. Establish the bounded default exercise
envelope automatically around CENTER and intersect it with freshly observed usable
space; choose and record concrete default search/clearance values during P09 and
qualify them in H2. Do not invent device limits in this plan.

If either side lacks a feasible endpoint/corridor, hold/refuse the walking routine
and explain the available-space limitation. Do not reuse CENTER as a fake endpoint,
swap left/right or drive into unknown space to complete initialization. Announce
the automatically resolved layout; routine discovery needs no coordinate form.

### Perception and navigation contract

Preserve Spot's supported onboard vision/body/foot/terrain obstacle-avoidance
behavior for every navigation command. Do not disable it, force strict straight
travel, or widen permission until a blocked target succeeds. Resolve the actual
SDK/service capabilities and any navigation entitlement during integration.

LEFT/CENTER/RIGHT are stable **logical station names**, not immutable simulator
coordinates. CENTER comes from initial placement; at setup and relevant occupancy
changes the provider resolves LEFT/RIGHT to feasible poses within the automatically
established or optionally configured exercise envelope. The model selects station IDs only;
it never supplies coordinates, paths or obstacle-avoidance overrides. This owner
clarification extends the earlier fixed-pose wording, while retaining room-scale
exercise and excluding free person following or LLM-directed SLAM.

Use fresh onboard perception/navigation feedback and available local grids,
transformed to the reviewed room/map frame. A local grid is a current local view,
not proof that an unobserved whole-room route is clear. The automatically established
bounded local frame/envelope plus fresh checks must cover each endpoint/corridor;
an optional reviewed map can extend that knowledge but is not a default setup step. Unknown,
invalid or stale cells are not evidence of free space. Include robot footprint,
configured clearance and the CENTER body-routine area in feasibility checks.

Within the approved envelope, automatically shorten walking legs or shift an
endpoint to a nearby feasible location; retain LEFT/RIGHT ordering, a usable
CENTER and meaningful separation. Use supported navigation planning for detours
inside the permitted room/corridor. Announce a meaningful layout change before
the changed movement, without requiring a new form or approval for each valid
adjustment. If no valid arrangement exists, hold and report insufficient space;
never drive toward a known blocked goal or claim arrival from elapsed time.

Bind each dispatched leg to the resolved station/frame revision. Re-resolving a
station invalidates queued old coordinates. Do not silently substitute the goal
of an in-flight command: establish the previous command's terminal/held state
before dispatching a newly announced goal. Actual SDK arrival and measured pose
confirm completion. An obstructed or unverified CENTER cannot admit the body routine.

An expected temporary obstacle may use bounded navigation wait/replan behavior
under the original active request; display that state and remaining progress.
Explicit Pause (including speech-onset pause), STOP, ownership/localization loss,
faults and ambiguous delivery remain separate cancellation states and cannot be
undone by an obstacle clearing. Failed/unknown navigation does not trigger blind
new-ID motion retries. A persistent blockage or missing usable perception holds
the action and explains recovery; it does not push through the obstacle.

H2-S qualifies the bounded adaptation policy/envelope and representative layouts.
Ordinary obstacle updates or permitted station adjustments create a layout
revision rather than a new manual approval gate for the whole robot profile.
Intentional initial placement/recentering creates a fresh session/layout frame
under the already qualified discovery policy, without a new manual approval gate.
Unexpected mid-session frame jumps invalidate the active layout; a changed operating
context, clearance policy or envelope requires affected review/qualification.

## Verification required by P09/H2

Add controlled SDK/transport and simulator cases for one-action startup to voice,
saved profile reuse, changed-profile review, STOP/failure at each startup stage,
and end/cleanup with no automatic restart. Run full Reachy software cases before
device access and trace reused versus new code.

Spot cases cover a clear room, a blocked preferred endpoint, narrowed usable
space, newly blocked route, blocked CENTER, stale/missing grids, frame changes,
out-of-area detours, goal revision during queued/in-flight work, and no feasible
layout. Assert that no command disables obstacle avoidance or targets known
occupied/out-of-area space; native feedback cannot become synthetic arrival.
At suitable hardware access qualify these cases and compare the requested
behavior with the normal tablet baseline on the actual robot/configuration.
Include a fresh/default profile with no station coordinates, taught map or markers:
placing Spot at CENTER must initialize both lateral endpoints automatically. Test
rotated starting headings, asymmetric space, one unavailable side, later robot
turns without frame drift, a blocked fixed CENTER and explicit recenter/reset.

## Technical basis checked 2026-10-25

The installed pinned SDK 5.2.0 was inspected without connecting to a robot.
Its protobufs expose ObstacleParams avoidance-disable flags, TravelParams corridor/
blocking options and NavigationFeedbackResponse blockage/status fields; its client
has navigate_to/navigate_to_anchor and LocalGridClient.get_local_grids. These are
API-feasibility observations, not installed robot-service, license or room proof.

- [Official 5.2.0 obstacle parameters](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/protos/bosdyn/api/spot/robot_command.proto): supported obstacle-control fields. Keep avoidance enabled and validate outgoing parameters.
- [Official GraphNav client](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/graph_nav.html): goal/route requests and navigation feedback; navigation remains a candidate until actual capabilities are resolved.
- [Official robot services/local grids](https://dev.bostondynamics.com/docs/concepts/robot_services.html#local-grid): obstacle-distance, no-step and terrain-valid information; local snapshots require explicit frame/freshness handling.
- [Official obstacle-detection limits](https://support.bostondynamics.com/s/article/how-spot-avoids-obstacles): onboard avoidance is not a universal collision guarantee. The implementation requirement is to retain it and refuse known-invalid/unknown goals, rather than promise perfect perception.
- [Inspected Reachy client](https://github.com/SamiKamara/reachy1-unityproject/blob/40767e74639ccbd934e29bb0639c992bd068d310/Assets/ReachyControlApp/Scripts/ReachyGrpcClient.cs) and [source audit](SOURCE_AUDIT.md): connect/readback/motion reuse evidence and recovery behavior.
