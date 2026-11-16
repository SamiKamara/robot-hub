# H1-R operator procedure: read-only discovery, one joint, STOP and release

Prepared 2026-10-03. **2026-11-16: Hub read-only Ethernet and release passed.**
The operator's physical movement and STOP trials remain pending under H1-R.
[Observed session](../status/WORK_LOG.md#2026-11-16--reachy-direct-cable-preflight).
Use the single Robot Hub build, Reachy → Personal Trainer Software → Hardware.
The trainer/LLM, speech recognition and microphones are unnecessary for this test.
No participant is present. The owner can be the on-site operator under the lab's
practices; the guided lab visit does not supply the values below.

## Fill before the motion portion

| Required item | Record |
| --- | --- |
| Operator, lab date/time, room and independent stop/support arrangement | PENDING |
| Tested Hub artifact hash and packaged Reachy bridge hash | PENDING for live trial |
| Reachy instance label, actual model/generation and robot software/service version from lab records | PENDING |
| Confirmed host:service-port endpoint | Direct Ethernet `169.254.42.1:50055`; `192.168.1.118` was the earlier Wi-Fi observation |
| Pinned runtime executable | Bundled `HardwareBridges/ReachyPython/python.exe` |
| Discovered generation string and reviewed name:UID fingerprint | PENDING read-only discovery |
| Actual selected joint, physical/unit mapping and mechanical/operational range | PENDING |
| Preset name, absolute target (rad), max displacement (rad), speed (rad/s) | PENDING |
| Completion/STOP tolerance (rad), sensor-age/deadline (s), independent sample spacing/count | PENDING |
| Starting support/stiffness procedure, reviewed hold-current STOP and post-release shutdown | PENDING |

1. Verify the actual robot, network and lab procedure. Keep independent stop
   accessible and prepare arm support as required by that procedure. Do not adopt
   a simulator rest pose, old application percentage-labelled speed value, example
   test fixture target or a guessed gRPC port as a physical setting.
2. Start **Robot Hub - Latest Build**, select Reachy → Personal Trainer Software
   and Hardware. Enter the verified endpoint and prepared Python executable. Leave
   the motion profile unreviewed. Click the explicit hardware connection control.
3. Confirm readback appears: discovered joints/UID fingerprint, generation (when
   provided), measured positions in radians and sensor timing. Compare actual
   starting pose with telemetry. Connection must not restart/setup the robot,
   change stiffness, take it to a pose, start speech or move it. Failure or unknown
   generation is recorded honestly; a read-only disconnect should still work.
4. Check actual service/model identity using lab records and confirm compatibility
   with the pinned Reachy 1 API. Fill the motion profile only after joint mapping,
   range/rate/delta/target, fresh advancing sensor timestamps with host clock
   alignment, hold STOP and release semantics are reviewed. The discovery string
   is generation information, not a software version or unique robot identity.
5. Prepare the selected joint in the supported stiff starting state separately.
   The bridge never toggles compliance. Reconnect with the reviewed profile if
   needed; make no automatic reconnect/recovery assumptions. Check that the app
   enables the operator preset only when current readback passes readiness.
6. Execute exactly one preset. Observe the physical joint and its readback. A
   command acknowledgement means delivery only. Record actual measured target
   and completion; `Completed` requires fresh stable physical feedback. Do not
   proceed if motion, direction, units, support or timing differ from the profile.
7. In a separately prepared trial from an approved starting state, click STOP
   while the single goal is progressing. The reviewed STOP sends one hold at
   the newly measured current position and waits for independent fresh stable
   samples plus matching goal readback. Observe the joint directly. No queued
   command may restart, and the old session remains disarmed afterward.
8. If STOP is unresolved, missing telemetry or connection loss occurs, use the
   independent lab stop/support procedure. Keep the app's unresolved session
   controls; do not count process termination, acknowledgement or elapsed time
   as a successful physical stop. Repeat network commands only through the
   explicit reviewed recovery procedure; there is no automatic motion retry.
9. After verified STOP and a fresh unchanged hold readback, disconnect/release.
   Confirm no new movement and that the previous session cannot send commands.
   Release closes the network channel and leaves stiffness unchanged. Finish the
   lab's arm-support/shutdown procedure separately. Read-only STOP reports only
   that the bridge commanded no motion; it is not a physical-stop pass.
10. Record the evidence below and the outcome of each trial. H1-R passes only with
    observed physical motion/completion, mid-motion stopping, no restart and
    supported safe release. A failure or device-only unknown stays open. No full
    trainer/participant motion is enabled by this procedure; those need P09/H2-R.

## Evidence record

| Evidence | Actual result |
| --- | --- |
| Initial physical pose and corresponding fresh joint reading/timestamp | PENDING |
| Read-only connection caused zero restart, compliance or motion commands | PENDING physical observation + bridge audit |
| Preset request ID, initial/target/measured positions and actual observed motion | PENDING |
| Acknowledgement and independently verified completion | PENDING |
| Mid-motion STOP request, observed stopping and fresh advancing stable hold samples | PENDING |
| No queued/old command restart; old session disarmed | PENDING |
| Fresh stopped-state verification immediately before release; supported shutdown | PENDING |
| Any delay, failed test, operator intervention or unresolved state | PENDING |
| H1-R conclusion, operator acceptance and follow-up | PENDING |

Bridge behavior, audited primary sources and executable offline tests are in
[reachy_README.md](../../bridges/reachy_README.md). Preserve the live profile and
operator observations with this build's physical evidence; do not place secrets
or identifying participant records in Git.
