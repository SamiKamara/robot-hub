# Reachy Ethernet cold-boot software verification — 2026-11-13

Reference: [Reachy 1 change `35bab27`](https://github.com/SamiKamara/reachy1-unityproject/commit/35bab2783c40ab704f93d99aac09914401ee7516).
The Hub uses its existing Python/gRPC bridge to check identity and complete,
finite joint positions during discovery and again before reporting a connected
state. Explicit diagnostic Connect and prepared trainer Start can wait up to two
minutes while a physical link is up. Fresh adapter inventory allows a PC IPv4
address obtained after startup to be used. STOP cancels the wait. The saved
endpoint remains the fallback if there is no link or the boot window ends with
no match. Ambiguity and incomplete searches fail closed. A selected connection
is checked against the wired route during the session.

The reference describes robot-side NetworkManager configuration and a dispatcher
for the SDK. Hub can use the resulting SDK service over the same link. The
reference application's SSH `/joint_states` and `systemctl` recovery are outside
Hub's read-only startup. The verification below covers gRPC joint values and
the Hub's existing freshness checks. It cannot determine the age of an underlying
ROS sample if the SDK stamps cached data when it replies.

## Results

Windows build `6a16f02df5bd711aca4a3a9e3df112c8df473326b06c0d921f7a2c6f1a588f6e`,
167 files. Commands ran from `robot-hub/` on the C:/Users/samin machine using
Unity 2022.3.62f3. `$reachy` and `$spot` below are the Python executables under
`%LOCALAPPDATA%/RobotHub/Runtimes/<robot>/Scripts/python.exe`.

| Command | Result |
| --- | --- |
| `python tools/task.py build windows` and `python tools/task.py test fast` | Windows build and Unity contracts passed. |
| `& $reachy -B bridges/reachy_tests.py --sdk -q` | 35 passed, including pinned SDK/protobuf loopback. |
| `& $reachy -B -m unittest discover -s bridges -p test_reachy_trainer_sdk.py -q` | 3 passed. |
| `& $spot -B -m unittest discover -s bridges -p test_wired_discovery.py -q` | 25 passed, including late IPv4 inventory, bounded wait, cancellation, missing/nonfinite joint positions and identity change at connection. |
| `& $spot -B -m unittest discover -s bridges -p test_trainers.py -q` and `& $spot -B -m unittest discover -s bridges -p 'test_spot*.py' -q` | 60 trainer and 79 Spot bridge/SDK tests passed. |
| `python tools/task.py test ethernet --bridge-python $spot` | 12 passed. Reachy cold boot received IPv4 after startup through the managed JSON pipe. STOP while waiting completed read-only release. Both robots passed wired selection, no cable, no match, ambiguity and route-loss cases. |
| `python tools/task.py test trainer --bridge-python $spot` | 10 packaged trainer cases passed for Reachy and Spot, including both cleanup paths. |
| `python tools/task.py test hardware --bridge-python $spot` | 22 packaged hardware transport-double cases passed. The runner uses the host Python for this suite. |
| `python tools/task.py test integration` and `python tools/task.py smoke` | Packaged session switching, process/quit-veto checks and normal shell rendering passed. |

All 167 manifest files matched in both build directories. The previous tested
`1fcb5849…` build was retained under `builds/latest/windows-before-reachy-ethernet-20261113-185010/`.
The desktop shortcut target and working directory resolve to `builds/latest/windows/`,
with empty arguments. Opening it started a responsive Robot Hub window.
Machine-local test records are under `test-results/`, including
`reachy-ethernet-promotion.json`.

The workstation had no active Ethernet link. Physical cold boot, direct-cable
readback, route loss and Reachy H1-R/H2-R remain pending. Spot's prior physical
walking and push-up evidence stays tied to the artifacts used on 12 November.
