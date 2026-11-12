# Spot trainer: fixed 40 cm stations with native avoidance

## Lab visit checkpoint

The 12 November visit ended with Windows build
`1fcb5849744747ed8d40d94d871fff6105d2add93de6841856f351963b181df8` on the
desktop shortcut. This is the preserved walking and push-up baseline for
Spot → Exercise Trainer Software in the Hardware backend. Both physical
actions used the reviewed `native_fixed_40cm` operator profile and Local fixture
text input, with Spot software 5.2.1 and SDK 5.2.0.

| Physical action | Tested artifact | Observed result |
| --- | --- | --- |
| [One walking round](#physical-retest-on-the-final-build) | `804897abcf5589301d41f0eee809ee63b56f73bf20b8abbafe48b932a0a883df` | CENTER → LEFT → CENTER → RIGHT → CENTER. All four legs had SDK-confirmed measured arrivals. Final CENTER error 42 mm. |
| [One stationary push-up](#stationary-push-up-with-unknown-obstacle-cells) | `1fcb5849744747ed8d40d94d871fff6105d2add93de6841856f351963b181df8` | 25 mm measured lowering and return to starting height. The first segment admitted 1,269 unknown obstacle cells with four-foot contact. |

Both sessions verified motor-off and acknowledged ownership release. The
current build retains the walking build's fixed goals, native avoidance,
deadlines and measured arrival logic. Its packaged walking case passed.
The physical walking evidence remains from `804897ab…`. On another machine,
the push-up behavior requires a reviewed operator profile with
`body.allow_unknown_pushups` enabled. The test did not exercise multiple
rounds or repetitions, persistent native blockage or celebration. H2-S
qualification remains open.

## Owner decision and behavior

On 12 November the owner requested a ready trainer version that captures its
starting CENTER and fixes LEFT/RIGHT 0.40 m on the initial lateral axis, relying
on Spot's native avoidance as in the preceding short SDK diagnostic. This
supersedes the adaptive default for this selected version, not the thesis scope
or physical acceptance of other actions.

The new explicit `stations.mode = native_fixed_40cm` policy:

- Captures measured odometry CENTER/heading after completed standard stand.
  LEFT=(0,+0.40), RIGHT=(0,-0.40) m in that frozen frame. Turning or returning
  does not re-anchor or shift stations.
- Does not request local grids for walking startup, routes, travel or resume.
  The Hub does not infer that unknown cells are free; it delegates feasibility
  of these fixed goals to Spot's native avoidance. No Hub A* or station adaptation.
- Retains native body/foot/terrain avoidance, stairs prohibition and
  `allow_degraded_perception=False`. Existing fresh-state, supported identity,
  time-sync, ownership, localization/envelope and independent-stop requirements
  remain in force.
- Current operator draft requests 0.05 m/s for both paces, arrival tolerance
  0.06 m, heading tolerance 0.15 rad. Native-fixed policy validation rejects
  larger side distances, speed above 0.05 or arrival tolerance above 0.06.
  These are software policy values, not measured mechanical guarantees.
- Native feedback plus distinct measured settled arrivals establish completion.
  Early AT_GOAL alone never completes a leg. The checkpoint uses a distance-based
  robot-side expiry of 18–25 s per fixed goal with the reviewed profile.
  Expired/refused navigation fails without automatic new goal or extension.
- Pause/resume/skip/STOP retain the existing lifecycle. Body trajectories still
  require separate fresh observed clearance; this station decision does not
  remove body calibration/clearance or per-action H2 requirements.

Old profiles without a mode retain `observed` behavior. The existing local Spot
operator profile was backed up and explicitly changed under this request; review
was rebound to the new configuration, per-action acceptance cleared, hardware
identity/stop policy and body calibration preserved. No global silent migration.

## Feedback timing correction

`SpotSDK.feedback_age` now handles the tiny negative age observed in the preceding
diagnostic by waiting for the same received reply when its calculated age is
between -10 ms and zero, then adding actual monotonic elapsed time. The request
is at most 11 ms; actual scheduler delay is fully counted. No zero-clipping or
freshness increase; larger future offsets, stale/nonfinite values and priority
STOP remain failures. Standard stand, safe-power-off and navigation feedback use
the shared method. State-sample freshness is unchanged. See the original
[measured clock/perception findings](SPOT_SHORT_MOTION_RESULT_2026-11-12.md).

## Build and checks

Published artifact `a07ee53e6fe6c38c4fc89401d96c303d0e90673e0eb4e16f2734395cfc436416`.
Workdir `C:/Users/samin/Desktop/Gradu/robot-hub`; Unity 2022.3.62f3.

```text
<spot-python> -B bridges/test_trainers.py -q                  # 52 passed
<spot-python> -B -m unittest discover -s bridges -p test_spot*.py -q  # 79 passed
python -B tools/task.py build windows
<spot-python> -B tools/task.py test trainer --bridge-python <spot-python>
python -B tools/task.py smoke
```

Seven new native-fixed bridge tests cover no-grid preparation, exact frozen
stations/rotated axes, complete walking round, false native arrival/deadline,
native failure/verified cleanup, retained body clearance and invalid policies.
Existing observed-space tests remain active. Two new SDK tests cover actual
elapsed-time aging, invalid ages and priority STOP. Unity profile checks bind
the mode to review and reject changed content; existing session/poll checks run
in the build. The packaged Spot fixture uses the native-fixed profile; no test
opens real robot sockets or reads saved credentials.

## Local launch and physical scope

The first published build (`3fe8ae37…`) completed standard stand and fixed
station setup, then intermittently failed during the first idle polls. Its
trainer automatically verified motor-off and released control. One separate
SDK diagnostic stayed prepared for 10 seconds and then verified its own
shutdown. An intervening Hub connection timed out during authentication and
closed read-only. The diagnostic build `dc764b91…` captured `TooManyRequestsError`
after successful preparation. The SDK documents this as proxy rate limiting.
[SDK error reference](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/exceptions.html)

The follow-up removes the duplicate state read inside preparation and spaces
Spot's normal polls by at least 400 ms, including after the preparation request.
Each complete Spot snapshot uses identity, robot state and two E-stop reads.
The existing freshness deadline, priority STOP and cleanup polling remain in
force. The Unity contract tests the transition into ready state, where the
previous implementation could queue another snapshot beside preparation.

The requested launch uses the normal Desktop shortcut and the selected fixed
40 cm operator profile. Existing encrypted OpenAI credentials/preferences were
restored from the earlier package-redirected store to normal LocalAppData for
the complete trainer's saved-key/automatic-voice workflow. No credential was
printed, put in an argument, committed or copied into a build. Backup under
`LocalAppData/RobotHub/Backups/fixed40-20261112-131301/` preserves the old profile.

Both copies matched the complete 173-file manifest at publication, and the
maintained Desktop shortcut opened the new build. The manifest included six
generated Python bytecode files from an earlier candidate launch. The live
Python process regenerated the stale `spot_trainer` bytecode after launch.
Source and application files still match. Keep bytecode out of future manifests.

The 13:39 first live attempt on this artifact failed the standard-stand feedback
check, then verified STOP and release. The second completed stand and prepared
fixed stations at 13:39:37. The Hub showed `Trainer ready`, motors on, control
held, native avoidance and automatic microphone input. Startup monitoring
observed 195 successive ready-state samples over 78 seconds, zero failed events
and zero trainer actions. The session was left ready for the
operator. Physical walking rounds, body actions and H2 remain to qualify.

Trace IDs under local `RobotHub/Trainer`: `d2c8c18bf3824a4eb177a4918f258501`
(rate-limit diagnosis), `dff5a3f1534f4ac5883225aa2667dca4` (stand feedback failure
and cleanup), `a2df80db0d0f4279b50be26f6f53d710` (ready). Publication check
record under `test-results/spot-fixed40-20261112/promotion-pacing.json`.

## Operator commands at 13:43 and 13:45

The operator reported that walking stopped partway and push-ups appeared to stop
as they began. Both Hub sessions ended with `StopVerified` and acknowledged lease
release. The Hub process remained responsive.

- Walking, trace `a2df80db0d0f4279b50be26f6f53d710`. The bridge confirmed the
  first leg and queued the second. The second leg reported Running at 13:43:33.934
  and failed at 13:43:44.034, about 10.1 s later. Polls were normally 0.4 s apart
  and state ages stayed below 0.3 s during that leg. The timing fits the roughly
  10 s native goal deadline. The trace omitted the error detail and measured
  arrival fields, so it cannot establish the exact failure or rule out an SDK
  error. The 2.33 s sample arrived during cleanup, after the failure. Stop and
  release verified at 13:43:49.946.
- Push-ups, trace `da38e1628c224adeb14c7de2e1e31e63`. The first segment was
  announced and rejected on release at 13:45:26.562, before any body command.
  The retained Hub message was `Body routine requires fresh verified fixed CENTER
  and clearance.` The condition combines pose at CENTER with observed body
  clearance and does not identify which check failed. This was a deliberate
  admission refusal. Stop and release verified at 13:45:32.252.

For the next reproduction, persist the bridge's safe error detail and measured
goal error alongside the per-segment timing. This distinguishes the goal deadline,
SDK refusal and missing measured arrival, and separates CENTER from grid clearance.

## Diagnostic and motion follow-up

The trainer trace now records action IDs, error codes, and bounded adapter
messages. Walking progress includes the station, deadline, measured position
and heading error, velocity component and the SDK statuses. The four SDK status
values are mobility command, trajectory, body movement and final goal status in
that order. A stationary or blocked trajectory alone cannot confirm arrival.
The adapter uses the newer final-goal and body status when available, and still
requires three distinct settled measurements within the configured position and
heading tolerances. The fixed policy now allows 18 s for a typical 40 cm leg,
with a 25 s cap for longer legs. The speed remains 0.05 m/s.
[Spot SDK trajectory feedback](https://dev.bostondynamics.com/protos/bosdyn/api/proto_reference.html#se2trajectorycommand-feedback-status)

Body motion distinguishes off-CENTER, unsettled pose, grid read failure and
clearance refusal. If its first body segment is refused before actuation, only
that action ends. A clearance failure after body movement begins still uses
verified STOP. The published test run at 13:56 used Local fixture text input on
actual Spot with the owner present and the independent stop at hand. `pushups-1`
passed the measured CENTER and settled checks. It then returned `body_clearance`
because `obstacle_distance` contained unknown cells in the required footprint.
There was no body command, and the trainer accepted a new walking command in
the same session.

The first walking retest then recorded `1/1/1/3` (processing, stopped, body
moving, final goal blocked) with 0.305 m remaining to LEFT. The initial change
stopped on that single feedback sample and verified STOP/release. Spot can
continue its existing trajectory after such a report, so the follow-up logs
the condition, preserves the same expiring command and reports `nav_blocked`
if it persists at the deadline. Native refusal or stale control still stops
the session. The 13:56 trace is `2751f34f27f2488e89c26486a218984e`.

### Physical retest on the final build

Published `804897abcf5589301d41f0eee809ee63b56f73bf20b8abbafe48b932a0a883df`
with 167 files. Python passed 56 trainer and 79 Spot bridge/manual checks. Unity
build contracts, 10 packaged trainer cases and shell smoke passed. Commands ran
from `robot-hub/` with the pinned Spot runtime for the bridge tests. Both build
manifests were verified after live use. The bridge launches with `-B` to keep
generated bytecode out of the Windows build. The shortcut launched normally.

The first launch (trace `3be6cd617a52496e995a66fc37a593fa`) failed during stand
feedback. STOP verified, and release needed the UI cleanup retry because fresh
safing evidence did not hold at the first release check. Acknowledged release
at 14:00:13. The next launch succeeded.

The completed round used exactly four announced station commands. Durations
below are from the logged Running acknowledgement to the settled result.

| Leg | Duration | Final position error |
| --- | ---: | ---: |
| CENTER → LEFT | 9.20 s | 0.042 m |
| LEFT → CENTER | 10.64 s | 0.023 m |
| CENTER → RIGHT | 12.63 s | 0.045 m |
| RIGHT → CENTER | 8.67 s | 0.042 m |

Every leg finished with native status `1/1/2/2` and measured settled arrival.
The round finished at 14:01:37.868. Two legs exceeded the old 10 s budget in
this run. The older log lacked the fault detail needed to confirm its exact
cause. Transient blocked feedback appeared during this run and later cleared
without a new command. No rate-limit fault occurred during the round.

After returning, one push-up was requested again. At 14:02:08.791 the trainer
returned `body_clearance` with the same unknown `obstacle_distance` footprint
reason. CENTER and settled checks passed. No body trajectory was dispatched.
The trainer remained ready. Explicit STOP then verified motor-off at
14:02:27.765 and acknowledged release at 14:02:27.898. The saved OpenAI provider
preference was restored after the local text trials, and Hub reopened without
an active robot session. Final trace `ccb0dc8223514edfbbe607847beee1d4` is in
the local `RobotHub/Trainer` folder. One complete physical round is recorded.
Body motion and the rest of H2-S still need qualification.

### Stationary push-up with unknown obstacle cells

The owner requested that push-ups proceed despite unknown cells. The reviewed
fixed-station operator profile on this machine enables
`body.allow_unknown_pushups`. The option is off in new draft profiles. It
applies to `pushups-1/2/3` and the equivalent single-repetition `body-demo`.
It requires measured four-foot contact, fixed CENTER, settled pose before
dispatch and continuous monitoring. The body lowers at most 3 cm at a
commanded rate of at most 1 cm/s. Each segment has a 12 s deadline.

The stationary push-up checks the fresh `obstacle_distance` grid. It can
proceed across explicit unknown cells, while detected obstacles, invalid or
missing observations and out-of-grid footprints still refuse. Fresh measured
foot contact supplies the support check for the current stance. The terrain
validity and no-step layers describe terrain for foot placement. Celebration
and legacy profiles retain the three-layer body clearance check.

Sources for the grid layers and measured contact fields are the
[Spot Local Grid service](https://dev.bostondynamics.com/docs/concepts/robot_services.html#local-grid)
and [RobotState protocol](https://dev.bostondynamics.com/protos/bosdyn/api/proto_reference.html#robotstate).

At 14:14 the operator supervised one `pushups-1` on Spot 5.2.1 using the
installed SDK 5.2.0 and Local fixture text input. No station movement was
requested. The first segment admitted 1,269 unknown cells at dispatch. The
second admitted 1,241. The trace reported verified four-foot contact in both.

| Segment | Settled at (EET) | Measured height relative to start | Target |
| --- | --- | ---: | ---: |
| Lower | 14:14:31.545 | −25 mm | −30 mm |
| Raise | 14:14:34.872 | 0 mm to log precision | 0 mm |

Both segments completed with fresh SDK feedback and three distinct settled
samples. The full action completed at 14:14:34.873. Explicit STOP verified
motor-off at 14:14:46.228 and ownership release at 14:14:46.428. The local
trace is `RobotHub/Trainer/92e4108df5bd46cda6d86d8a0891a2c6.jsonl` under
LocalAppData. This records one stationary physical repetition. Multiple
repetitions, celebration and full H2-S qualification remain open.

Artifact `1fcb5849744747ed8d40d94d871fff6105d2add93de6841856f351963b181df8`
passed 60 trainer and 79 Spot bridge/SDK tests, Unity build/contracts, all 10
packaged trainer cases and shell smoke. All 167 files matched both manifests
after the trial. The previous build was retained. The saved OpenAI preference
was restored byte for byte and the current Hub opened from the desktop shortcut
without an active robot session.
