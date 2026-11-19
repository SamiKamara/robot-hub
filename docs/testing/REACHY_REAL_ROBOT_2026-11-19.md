# Reachy Real Robot continuation — 2026-11-19

## Recovered 17 November trainer traces

The [earlier cable diagnosis](REACHY_CONNECTION_2026-11-17.md) ended before SDK
readback. Three later local traces record a more complete sequence. Times are
EET. The traces identify Reachy / Personal Trainer Software; the exact artifact
hash for these three sessions is absent from the trace format.

| Time | Trace under `%LOCALAPPDATA%/RobotHub/Trainer/` | Result |
| --- | --- | --- |
| 13:05 | `8ef753ac785245f2bd4e085b8102eeb2.jsonl` | Ethernet selected. The calibrated-state check rejected preparation before a write. Read-only STOP and release completed. The trace does not identify which input failed. |
| 13:09–13:13 | `9239a072685644d69e2572f84e5103f1.jsonl` | Startup verified stiffness and hold. Two speech gestures started. `shoulder_mobility` completed in 3.19 s according to pose readback. End-of-session STOP verified a hold in 0.64 s and release followed. |
| 13:15–13:31 | `e8371a2134c54e73936ddc40e1249183.jsonl` | Startup verified preparation and five gesture requests started. At 13:18:42 SDK readback failed and the automatic STOP could not verify a hold. The explicit retry also failed, leaving cleanup unresolved in the trace. The underlying interruption is undetermined. |

The second session gives Hub motion and normal-cleanup telemetry for the old
build. Mid-motion STOP, cable-loss recovery and the remaining H1-R/H2-R cases
are open.

## 19 November fix and verification

The owner reported working motor control in the legacy Reachy 1 application
with Reachy connected directly over Ethernet. The bundled Hub SDK found the
Reachy 2023 `full_kit` at `169.254.42.1:50055` from `169.254.240.95/16`,
with 21 joints and matching name:UID fingerprint
`e99b615539ae214981f9e33887c67af854ed62b26fe2909607ee54662bed5f63`.
All six trainer joints reported stiff, close to neutral, and returned measured
temperatures. The raw SDK timestamps led the PC by about 1.78 s. Hub previously
allowed a lead of at most 100 ms, so the current starting state would be rejected.

The Reachy 2023 client now records a fixed offset per SDK connection from the
first complete positive timestamp received within 100 ms RTT, when its lead is
over 100 ms and at most 5 s. Normal freshness windows, position and compliance
admission, stable independent sample spacing and measured goal/hold checks
remain in force. A fixed or reversed timestamp after alignment is invalid.
There is no adjustment for past timestamps or mid-session refitting. The
vendor implementation timestamps the API response after reading its state
cache, so receipt timing measures API response freshness. A matching measured
pose and goal are still required. [Vendor SDK server](https://github.com/pollen-robotics/reachy_2023/blob/7b3f0d376962d5bf145a33845b8f494c4e3eb451/reachy_sdk_server/reachy_sdk_server/reachy_sdk_server.py#L60-L77).

The corrected packaged bridge selected Ethernet over the saved Wi-Fi endpoint
and accepted four consecutive calibrated reads. The six trainer joints
reported stiff and at neutral within tolerance. Read-only STOP and channel
release completed. No command was written by this preflight. The actual robot
software version remains unconfirmed.

From `robot-hub/`, these checks passed:

| Command or check | Result |
| --- | --- |
| `python tools/task.py build windows` and `python tools/task.py test fast` | Unity 2022.3.62f3 build and contracts |
| `python tools/task.py test trainer` and `python tools/task.py test ethernet` | 11 trainer and 12 Ethernet cases using SDK doubles |
| `python tools/task.py smoke` | Packaged Windows shell |
| Bundled Reachy Python `-B builds/windows/HardwareBridges/reachy_tests.py --sdk -q` | 37 tests with loopback, including bounded clock lead, frozen timestamps and excessive lead |
| Bundled Reachy Python `-B -m unittest discover -s builds/windows/HardwareBridges -p test_reachy_trainer_sdk.py -q` | 3 protobuf trainer cases |
| Local Spot Python unittest discovery for `test_trainers.py` and `test_wired_discovery.py` | 70 trainer and 28 wired bridge cases |

Artifact `cdb2a7c9e5aa2c3aebf18a73e27af5913ebdf999c2cbe77d0d77a82247a2c3cb`
was promoted as a complete verified 921-file build. Previous artifact
`61dbabd4…` is retained in `builds/latest/windows-before-reachy-clock-20261119-143831/`.
The Windows Desktop shortcut targeted the promoted `RobotHub.exe`, used its
containing directory as its working directory with empty arguments, and opened
a responsive Robot Hub window. Normal navigation reached Reachy →
Personal Trainer Software → Hardware.

## Live trainer trial on the promoted build

Trace `%LOCALAPPDATA%/RobotHub/Trainer/0cc030a0a3a84dd6a141c12784aca225.jsonl`.
The owner operated the normal one-click start with the built-in Reachy 2023
profile. Hub used direct Ethernet and reached `Prepared` at 14:40:18.579 EET,
0.62 s after the preparation request. All six joints started within the neutral
pose tolerance and reported stiff in the preflight.

The on-screen automatic voice transcript showed “Demonstrate shoulder
mobility.” Hub dispatched `shoulder_mobility` at 14:40:49.689 and verified all
targets at 14:40:53.068, 3.38 s later. The owner confirmed visible movement.
After the exercise, Codex clicked **STOP / End trainer** in the still-open
session. The app verified the measured hold in 0.65 s and closed the SDK
channel at 14:42:17.237. The bridge exited and Hub returned to Hardware setup.
Cleanup retains the reached stiff hold under the existing policy.

This demonstrates the normal wired operator flow through startup, a spoken
exercise and verified end-of-session cleanup. Mid-motion STOP, interruption by
cable loss, cold preparation from compliant joints, the remaining exercise and
gesture cases, and full H1-R/H2-R acceptance are still pending.
