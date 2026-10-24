# H1-S operator procedure

## Current repeat protection (2026-10-25)

Only one custom pitch attempt is admitted per H1 hardware session, independently
enforced by the app and Python bridge before delivery. Completion, repeated clicks,
new request IDs, waiting or a neutral stand cannot rearm it. For another trial,
STOP, verify safing/release, reconnect and complete a new standard stand. If already
inside the reviewed target tolerance, no pitch trajectory is sent. The protection
is offline-tested; its physical regression is deferred to the next appropriate
robot access and remains separate from the original successful H1 evidence.

## Remaining H1-S trials prepared on 2026-10-22

The owner has already confirmed the physical motor/standard-stand/STOP/shutdown/
release path succeeded. This is the original preparation procedure: later measured
pitch and owner-reported remaining test results supersede its old pending labels.
Use
the newest tested artifact in CURRENT.md. The app never runs these tests on connect.
Every hardware session writes a whitelisted local JSONL trace under
`%LOCALAPPDATA%/RobotHub/H1/`; its path is displayed in the operator view. It records
profile, UTC events, request IDs, measured pitch/velocity/motor state and feedback
results, excluding credentials and raw SDK messages. Record the physical outcome
alongside that trace; telemetry alone cannot report what the operator observed.

### A. Pitch and return to neutral

1. Finish cleanup of the preceding session. In Spot Hardware settings press
   **Prepare H1 pitch trial: 2° at 0.4°/s (review before use)**.
2. Inspect the concrete draft and the actual robot/area. It proposes target
   **+2° (0.0349066 rad)**, rate **0.4°/s (0.00698132 rad/s)**, an admission/readback
   envelope **±5°**, maximum single step **5°**, and completion tolerance **0.5°**.
   These are deliberately bounded test settings, **not measured mechanical limits
   or a manufacturer safety rating**. Identity, external shutdown and monitoring
   fields are retained. The draft clears the overall reviewed flag: review/adjust
   it in the visible form, check the operator review box and save before connecting.
   No values from the simulator are used.
3. **Connect / Read state → Acquire control → Start motors → Operator test: stand**.
   Wait for completed standard stand. Native bridge and app both block custom pitch
   until that fresh completed stand is confirmed.
4. Press **Operator test: reviewed preset** once. At neutral, the proposed trajectory
   lasts about five seconds; actual duration is measured angular displacement/rate.
   Observe the small pitch change and wait for completion. The SDK pose preserves
   measured translation, roll and yaw in odom; command acceptance is not completion.
5. Press **Operator test: stand** to request SDK neutral separately. Then **STOP**
   and **Disconnect / Complete cleanup**. Record physical pitch/return, feedback,
   end posture, stop/shutdown and release. A repeated target is never auto-dispatched.
   A neutral stand does not permit a second pitch in this session. For the
   deferred guard regression, verify repeated clicks produce no new pitch request,
   then complete cleanup; run any new physical pitch only in a new session.

### B. STOP during pitch

Use a fresh reviewed powered session, complete stand and start the pitch preset.
Press **STOP while the slow pitch movement is still underway**. Expected: the
pending pitch cannot complete/restart the session; the SDK safe-power-off procedure
may reposition/sit before removing motor power. Observe the result and complete
cleanup. Record when STOP was pressed relative to visible movement; no stop-latency
claim follows unless it is measured. A new trial requires explicit reconnect.

### C. Network loss without actuator delivery

1. Start a **new** session with motors confirmed **off**. For a read-only trial,
   stay before Acquire. For the separate ownership trial, Acquire but **do not
   press Start motors or any movement button**.
2. Manually disconnect this PC's connection to Spot for approximately five seconds,
   then restore it. This is an actual link test; the Hub does not change adapters,
   the robot network or the tablet connection for you.
3. Expected: telemetry/ownership fault, Acquire/power/movement locked, session and
   cleanup responsibility retained. Recovery of connectivity must not restart or
   reacquire anything automatically.
4. Read-only cleanup returns to settings. With acquired control but no actuator
   delivery, the bridge waits for three distinct fresh matching motor-off/settled
   measurements after restoration, rechecks immediately before lease return and
   requires return acknowledgement/process exit. If needed, use the visible STOP
   retry and Disconnect controls. An unavailable robot, changed identity, motor-on
   state or failed lease return must keep cleanup unresolved. Record that as the
   actual result; do not dismiss it or restart the app to claim a pass.

### D. Lease check-in interruption with motors off

In another new session, **Acquire without Start motors**, then press **H1 fault
test: interrupt lease check-ins (motors OFF only)**. The native guard also requires
fresh matching identity, healthy owned lease, settled motor-off state and **no prior
power or motion attempt in that session**. The button becomes unusable immediately
after a click. The bridge latches a fault and requests the public SDK keep-running
callback to stop subsequent lease renewals; an already in-flight retain RPC may
finish. Movement remains locked. Complete measured motor-off cleanup and release.

This checks the Hub's reaction to intentionally interrupted renewals, not the
robot's full timeout response while powered. The latter is a separate physical
trial; it is not silently introduced by this motors-off button. Neither test
changes E-stop configuration, installs keepalive policies nor forcibly takes leases.

### E. Independent radio cutoff

The reported physical radio switch is operated manually by the on-site owner,
following the lab's robot recovery procedure. The Hub cannot verify the radio
link itself. Record whether and when it was actually activated, the observed
motor/power state and the recovery outcome. Normal STOP success is separate evidence.

SDK reference basis: [stand/pose command builders](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/robot_command.html),
[lease semantics](https://dev.bostondynamics.com/docs/concepts/lease_service) and
[Keepalive service](https://dev.bostondynamics.com/docs/concepts/keepalive_service.html).
The pinned installed 5.2.0 SDK source was inspected for the public
`LeaseKeepAlive.keep_running_cb` behavior. Documentation is API evidence, not a
physical pass for this 5.2.1 robot or the proposed trial angles.

## Recorded basic trial and earlier preparation

Latest 2026-10-22: the owner confirms physical Acquire / motor startup / standard
stand / STOP / motor shutdown / control release succeeded through Hub.
[Result and remaining H1-S criteria](SPOT_STAND_RESULT_2026-10-22.md). The basic
path is successful; full H1-S remains partial for additional pitch, mid-motion
STOP, loss/recovery and independent-cutoff evidence. Earlier notes below describe
the preceding preparation and visits.

Current 2026-10-22 follow-up: the owner requests a prepared motor/standard-stand
test with their independent physical radio cutoff and clear area. Spot has been
turned to its normal belly-down supported starting pose. The explicit stand-only
scope removes the unrelated calibrated pitch-profile requirement, retains current
identity/readiness/shutdown/feedback checks and disables custom body pose. See
[current stand preparation](SPOT_STAND_READY_2026-10-22.md). This prepares the trial;
no motor/stand/physical stop pass is inferred from settings or software tests.

2026-10-22 update: authenticated Hub readback now succeeds for serial
`spot-BD-21510010`, robot 5.2.1 / SDK 5.2.0 at the observed `10.156.242.6`.
The current tested build adds explicit Hub motor startup and a reviewed external
radio-cutoff mode. Follow the [current operator sequence and software evidence](SPOT_MOTOR_OPERATOR_2026-10-22.md)
and the maintained SPOT.md. Owner reports clear space and an independent radio
power cutoff, and confirms Spot is on its back. A supported starting pose and
actual profile review precede motor/stand testing; no physical H1/H2 is complete.
The dated notes below record the earlier visit/preparation.

Originally prepared offline 2026-10-03. On 2026-10-13 public SDK discovery
verified Spot `spot-BD-21510010` / software `5.2.0` with SDK `5.2.0` at the
visit's LAN address `192.168.10.103`. Hub authenticated readback was attempted
but not verified; no lease/power/motion. H1-S/H2-S remain pending.

Owner has left the lab. Read the [lab results and next-visit checklist](SPOT_LAB_HANDOFF_2026-10-13.md)
before returning. [HW-S-READBACK-001 software preparation](SPOT_READBACK_PREPARATION_2026-10-13.md)
is complete in the latest tested build. Verify live readback at the next visit,
then the actual profile/emergency arrangement before movement.

The full executable preparation/trial/stop/cleanup procedure and configuration
blanks are maintained in [bridges/SPOT.md](../../bridges/SPOT.md#h1-s-on-site-steps).
That document is copied alongside the bridge into the single Windows build's
`HardwareBridges/` directory, so the procedure also works outside this checkout.
Use the actual artifact hash and reviewed physical profile in the H1 evidence.
Never use synthetic automated-test numeric values as hardware limits.
