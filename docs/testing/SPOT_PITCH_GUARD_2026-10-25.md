# HW-S-PITCH-006 — conservative guard accepted offline; physical follow-up deferred

## Result and progression decision

Recorded 2026-10-25. The owner requests a conservative robot-free solution to
the repeated H1 pitch-click issue and explicitly asks that missing physical
confirmation no longer delay subsequent development. The original 2026-10-22
measured pitch and owner-reported H1 subtests remain accepted. Their exact poll
failure cause is still unproven; this change removes the repeat-request path
without claiming to reproduce or diagnose the original SDK exception.

**State: software-mitigated, offline/package accepted, physical regression deferred.**
The H1-S development handoff is closed on that explicit owner decision. P09 and
independent later software/preparation work can proceed without this trial.
The changed action still needs relevant physical qualification in the next
suitable robot/H2 trial before affected participant use. No new physical pass,
calibrated motion envelope or completed H2 is inferred.

## Guard behavior

- Both Unity HardwareSession and SpotBridge independently latch one custom
  pitch delivery attempt per H1 hardware session, before transport/SDK delivery.
  Ambiguous delivery consumes the attempt as well.
- Rapid clicks, new request IDs, completion, permissive/late native state,
  elapsed time and explicit neutral stand do not rearm pitch. A new trial needs
  STOP, verified safing/release and a fresh connection with completed stand.
- The bridge rejects further pitch requests before extra SDK read/pose RPCs.
  A target already within the reviewed completion tolerance is refused rather
  than converted into a zero/very short trajectory. The actual SDK pose builder
  independently checks the same reviewed tolerance.
- Explicit standard stand/return to neutral and priority STOP remain available
  under their existing readiness rules. Safe shutdown, release, faults, freshness,
  independent emergency arrangements and actual numeric limits are unchanged.
- Operator UI and packaged bridge/procedure notes describe the restriction.

This deliberately restricts the H1 test control. It does not implement or limit
the future P09 trainer's validated repetition/action contract by accident.

## Reproducible software evidence

Working directory: `C:/Users/Sami/Desktop/gradu/robot-hub`. Source base
`bdddc3e66cc9bf57f69a1ab769377f3e05375d70` plus the recorded guard/tests/docs.
Runtime dependencies were installed into ignored
`test-results/spot-sdk-setup/venv` from unchanged `bridges/requirements-spot.txt`.

| Command/check | Result |
| --- | --- |
| Pinned venv Python `-B bridges/test_spot_bridge.py -q` | 68 tests pass; real SDK 5.2.0 protobufs/mocks, no robot |
| Pinned venv Python `-m pip check` | No broken requirements |
| `python -B tools/task.py test fast` | Pass, including managed click/completion/neutral/ambiguous-delivery/STOP/new-session checks |
| `python -B tools/task.py build windows` | Pass; build reruns contract/simulation checks after the final packaged assertion |
| `python -B tools/task.py test hardware` | 22/22 relocated cases pass; pitch-gate also refuses replay after completion/permissive state |
| `python -B tools/task.py smoke` | Pass |
| `python -B tools/task.py test integration` | Relocated lifecycle/quit-veto/bridge checks pass |
| Explicit Reachy/personal-trainer and Spot/exercise-trainer `test simulation` | Both pass; fixture/text/simulated |

New Python regressions cover rapid requests before and after completion,
neutral-stand non-rearm, ambiguous pose delivery, near-target admission refusal
and actual-protobuf SDK zero/near-target refusal before robot_command. The managed
guard is also tested with deliberately permissive native state and a new session.
No ordinary test connects to a robot or uses the owner's microphone/cloud key.

## Published artifact

Artifact `996aa7b72fbf4c67ec8126de8dcd04e7513906571ee498af001eb568fff32e17`,
146 manifest files. All candidate and promoted files were verified. The previous
accepted `52aeb6a2…` whole build is preserved at
`builds/latest/windows-before-pitch-guard-20261025-000754/`.
The actual Windows Desktop shortcut targets `builds/latest/windows/RobotHub.exe`
with that directory as working directory and empty arguments. Normal launch and
a responsive rendered robot-selection window were verified after promotion.
The saved owner credential/preference store was not copied or reset.

Exact local records: `test-results/pitch-guard-20261025.json`,
`pitch-guard-promotion-20261025.json`, standard build/test JSON/logs and
`pitch-guard-source-20261025.json`. P08-Z owner microphone acceptance belongs to
the preceding published baseline and is carried with unchanged voice code plus
fresh software regressions, not a claimed new human trial on this artifact.

## Deferred physical follow-up — nonblocking for independent development

At next suitable robot access use the reviewed identity/profile and prepared H1
operator procedure. Verify a first admitted pitch, repeated clicks during/after
completion without another pose request, explicit neutral non-rearm, and verified
STOP/power-off/release. Check a fresh session admits its separately reviewed trial;
do not increase the target to make motion more visible. Retain actual feedback,
telemetry, faults and unsuccessful cases. The original exact poll exception is
not reconstructed from the earlier generic logs.

Keep this item in H2-S preparation. Runtime uncertainty still blocks physical
actuation/release appropriately; the administrative deferral never clears a
fault, bypasses STOP or grants unqualified participant actions.
