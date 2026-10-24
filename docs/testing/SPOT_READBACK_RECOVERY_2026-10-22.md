# Spot authenticated readback recovery — 2026-10-22

The existing Windows startup hang was reproduced without a robot and corrected.
The candidate full build now authenticates and displays live Spot state in the
normal operator hardware view. This is connection evidence; H1-S/H2-S motion
and stop qualification remain open.

## Cause and correction

The old bridge blocked while importing NumPy with a second thread reading its
redirected stdin pipe. A cold-process regression holding stdin open reproduced
the stall. Importing NumPy before starting that reader removes the reproduced
deadlock, consistent with [NumPy issue 24290](https://github.com/numpy/numpy/issues/24290).
SDK construction and robot contact still require an explicit Connect request.
A failed preload produces sanitized runtime/sdk_failure and permits read-only
cleanup. Startup/RPC deadlines and control/stop/ownership guards remain in place.

SDK packages remain exactly 5.2.0. The bridge now has an explicit project H1
qualification allowlist for literal robot releases 5.2.0 and 5.2.1. Profiles
must match the actual release and serial; unreviewed profiles remain read-only.
This project policy is not vendor compatibility certification or H1 acceptance.
See [version policy and runtime](../../bridges/SPOT.md).

## Live observation

At 11:11:18 Europe/Helsinki (08:11:18 UTC), an explicitly reconnected candidate
displayed serial `spot-BD-21510010`, robot release `5.2.1`, SDK `5.2.0`, time sync
ready and sample age 0.057 s at host `10.156.242.6`. Measured pitch was 3.13714 rad;
this is an observation, not a validated starting pose or physical limit.
The PC remained on the phone-hotspot network at `10.156.242.171`.

The UI reported motors off/unknown, faults present, E-stop clear but empty
configuration/endpoint identifiers, and an unreviewed physical profile.
Acquire/stand/preset were disabled. Read-only disconnect returned to the settings
view and no matching Python bridge remained. No lease, power or motion was sent.
An earlier time_sync/rpc_timeout notice was also visible after a reconnect;
its originating attempt was not directly observed in this chat. Successful
readback does not establish unconditional reconnect or network reliability.

## Software evidence

Working directory: `C:/Users/samin/Desktop/Gradu/robot-hub`.
Runtime: `test-results/spot-sdk-setup/venv/Scripts/python.exe`, CPython 3.12.14.
Source snapshot: `5156a2929b88b302029166629ef191eea66bdb79885d53b2d35ae4d05c7bbf05`
(289 files; `test-results/spot-20261022-source.json`), HEAD `19dc828` plus changes.
Whole candidate artifact:
`03db4ec5b0e6b3f5bd4c3bbfda25124fdd310528e12295e25eab1faba8a2431a`.
All 145 manifest files were verified and promoted, previous build retained,
and the Desktop shortcut's target/empty arguments/working directory and actual
responsive launch verified. Frozen records: `test-results/spot-recovery-20261022/`.
The later [motor operator build](SPOT_MOTOR_OPERATOR_2026-10-22.md) supersedes this
artifact as the current Desktop version; this recovery evidence remains historical.

| Check | Result |
| --- | --- |
| Pinned Python `-B bridges/test_spot_bridge.py -v` | 50/50 pass, no skips; includes cold native import and failed-preload cleanup |
| Pinned Python `-B builds/windows/HardwareBridges/test_spot_bridge.py -q` | 50/50 pass, no skips |
| Pinned Python `-B ../tmp/verify_robot_hub_adapter_sdks.py` | Relocated actual-SDK doubles: Reachy 34/34, Spot 50/50 |
| `tools/task.py build windows` | Pass, Unity 2022.3.62f3; existing candidate resumed from interrupted chat |
| `tools/task.py smoke` | Pass, normal rendered shell and contracts |
| `tools/task.py test hardware` | 17/17 cases pass. First run's outer temporary-directory cleanup raised WinError 5 on UnityCrashHandler64.exe despite player exit 0; repeat completed with exit 0 and all cases passing |
| `tools/task.py test integration` | Pass, relocated lifecycle, process bridge and shutdown veto |

Task commands above use the pinned interpreter. Ignored JSON/log evidence is in
`test-results/`; no credentials or raw SDK responses were exported. Existing
simulation/voice acceptance retains its own dated artifacts. No new speech,
participant, physical movement or Reachy hardware acceptance is claimed.

## Follow-up authorized by the owner

On 2026-10-22 the owner requested explicit Hub motor startup and a movement test,
and reported an external means to shut the robot down at any time and sufficient
clear space. Implement and test that operator flow next. The observed robot
fault, pose, independent emergency configuration and actual movement/stop outcome
still need their own preparation and evidence; this report does not approve them.
