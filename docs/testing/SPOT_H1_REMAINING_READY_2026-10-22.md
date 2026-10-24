# Remaining Spot H1 trials prepared — 2026-10-22

Subsequent setup follow-up: after owner preview/save, disk and active session
still had `reviewed:false`. Other actual identity/shutdown settings and proposed
pitch values matched preparation. Completed the last visible review mark, saved,
verified native parsing and reconnected read-only. Acquire was observed enabled
with `h1-pitch-2deg`, target 2° at 0.4°/s, motors off, time sync ready, E-stop clear,
no faults, pitch -0.01677 rad and age 0.067 s. The agent did not acquire, power,
move or inject faults. Physical pitch acceptance is still pending; no code/build change.

The owner requested preparation of pitch and failure trials after confirming
physical motor/stand/STOP/shutdown/release success. [Basic physical result](SPOT_STAND_RESULT_2026-10-22.md).
The next trials are software-prepared and available in the promoted Hub; **their
physical outcomes remain pending**. No motor, pitch, fault injection or radio
cutoff was activated by the agent for this preparation.

## Operator entry point

Use **Robot Hub - Latest Build** on the Desktop, then Spot → Exercise Trainer
Software → Hardware. Existing saved host, runtime, credentials and confirmed
stand-only profile are retained. The new settings button **Prepare H1 pitch
trial: 2° at 0.4°/s (review before use)** makes an editable concrete draft and
clears its overall reviewed flag. Review the actual robot/area and proposed
values, check the review box, save and explicitly connect. The agent does not
claim the proposed pitch envelope was physically calibrated or already accepted.

The complete procedure **A–E** is in [H1_SPOT_OPERATOR.md](H1_SPOT_OPERATOR.md)
and is packaged beside the bridge. It covers:

- Pitch +2°, about 5 s from neutral, then separate standard stand/neutral return.
- A separate fresh-session STOP while the slow pitch movement is underway.
- Manual network interruption/recovery, first read-only and then owned with motors
  off and no actuator delivery. Connectivity recovery cannot resume movement.
- **H1 fault test: interrupt lease check-ins (motors OFF only)** after a new
  explicit acquisition and before any motor/movement attempt.
- The owner's manual independent radio-switch test and separate observation.

Every UI-created hardware session writes whitelisted profile/build/event records
to `%LOCALAPPDATA%/RobotHub/H1/<generation>.jsonl` and shows its path. Raw SDK
messages, summaries, credentials and usernames are excluded. Record physical
observations and test type with the trace. Do not mark an intended test as passed
merely because its button was pressed.

## Implementation and safety properties checked

The pitch draft deliberately chooses test inputs: +2° target, 0.4°/s rate,
±5° admission/readback envelope, 5° maximum step and 0.5° completion tolerance.
They are not mechanical specifications. Identity/shutdown/monitoring settings
remain from the existing actual profile; overall review is reset. The draft
does not mutate an active immutable profile. Native bridge and managed session
both require native completed stand confirmation before custom pitch admission.

The lease-failure button immediately blocks local power/motion/replay. Native
admission independently checks actual fresh identity, existing healthy owned
lease, settled confirmed motor-off state and no prior actuator attempt. A public
SDK callback stops future lease renewals; an in-flight retain RPC can finish.
The session remains faulted through restoration and cleanup. No E-stop settings,
keepalive policy, network setting or other controller's lease is changed.

An already-off acquired robot with **no actuator delivery ever attempted** can
be safed passively with distinct fresh measured motor-off/settled samples, a
final identity/time-sync/motor-state recheck and acknowledged SDK lease return.
This path sends no positioning/power command and claims no SDK safe-power-off
feedback. Duplicate/stale samples, motor-on state and failed return retain the
session. If any power/movement RPC was attempted, even ambiguously, the stricter
existing safe-power-off and pending-power completion proof remains mandatory.

## Software acceptance and artifact

Working directory `C:/Users/samin/Desktop/Gradu/robot-hub`; task/Spot interpreter
`test-results/spot-sdk-setup/venv/Scripts/python.exe -B`. Reachy SDK helper uses
the separately pinned Reachy runtime. No ordinary test contacts a physical robot.

| Check | Result |
| --- | --- |
| Native `bridges/test_spot_bridge.py -q` | 64/64 pass, no skips |
| Relocated `../tmp/verify_robot_hub_adapter_sdks.py` | Packaged Spot 64/64 and Reachy 34/34 pass |
| `tools/task.py build windows` | Pass, including final managed contracts, H1 trace whitelist/draft/lease/pitch guards and both controlled simulation checks |
| `tools/task.py test hardware` | 22/22 packaged cases pass, including new pitch-gate and motors-off lease-loss paths |
| `tools/task.py smoke` | Pass |
| `tools/task.py test integration` | Pass, relocated lifecycle/process/quit-veto |
| `tools/task.py test simulation --robot reachy --app personal-trainer` | Pass |
| `tools/task.py test simulation --robot spot --app exercise-trainer` | Pass |
| Whole promotion and Desktop shortcut | 145 manifest files verified, previous tested build preserved, correct shortcut target/empty args/working directory, actual responsive launch at 13:11 Europe/Helsinki |

Whole artifact:
`fca501a175fc34a6b3a236f2528d00d5f85128d6f97552c7d47e7cda76bb25f6`.
Source capture (289 files, captured after final build with no subsequent runtime
edits): `384d94625c1a733392ee38c661ccc681d611ce25782539686ec89c2bfb7e5d2b`.
Snapshot method and full hashes are in frozen ignored evidence under
`test-results/spot-h1-remaining-20261022/`. HEAD remains `19dc828` plus local work.
The physically tested basic-path artifact `9ddaefb8…` is preserved under
`builds/previous/before-spot-h1-remaining-20261022-131121/`.

The earlier fast run passed; the final build reran its managed contracts after
the final logging change. The intermediate `a99591d3…` was not promoted. Physical
H1-S is partial, H2-S/full P09 trainer and Reachy physical acceptance remain open.
The repeated read-only telemetry-expiry fault remains a reliability finding;
cleanup/reconnect restores admission without disabling freshness guards.

After promotion, the normal UI was observed connected read-only to the same
serial/release/SDK, motors off, time sync ready, E-stop clear, no faults, pitch
-0.01727 rad and sample age 0.078 s. Acquire was enabled; the new motors-off
lease-interruption button was correctly disabled before acquisition. The trace
path was visible. Its real JSONL file parsed, matched the promoted artifact hash
and excluded credential/raw-message/summary properties. This is readback/logging
evidence, not a physical pitch or injected-fault pass. The existing saved stand-only
profile remains available; the user can prepare/review the separate pitch draft.
