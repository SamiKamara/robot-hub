# Reachy 2023 one-click hardware startup — 2026-11-13

Open **Reachy → Personal Trainer Software → Hardware → Start hardware trainer**.
The built-in profile and SDK are available on a fresh Windows build. Hub tries
Ethernet first and uses the editable lab endpoint `192.168.1.118:50055` as the
saved fallback. Startup reads the actual generation and six arm joints, holds
their measured starting positions while enabling stiffness, and prepares
Neutral Arms before marking the trainer ready. **Just talk** with voice on uses
alternating arm gestures. A saved OpenAI key and available Windows audio are
needed for automatic spoken conversation. Typed local exercises can run without
an API key. The profile and runtime fields are optional in the default workflow.

The built-in profile supports Reachy 2023 with both arms and arm positions within
its operating range. A valid saved custom profile takes precedence. Participant
acceptance is recorded separately on a device-specific profile. STOP continues
to cancel pending motion and verify the measured hold before releasing the session.

## Reference and defaults

- Reachy 1 revision `35bab27` defines zero for the six controlled joints in
  **Neutral Arms**. Its T-Pose, Tray Holding and Speech A establish outward
  shoulder roll as left positive/right negative, forward shoulder pitch as
  negative, and elbow flexion as negative on both sides. Hub uses these rest
  values and directions with smaller trainer spans and a narrower software
  envelope than the reference manual controls. [Neutral Arms and pose presets](https://github.com/SamiKamara/reachy1-unityproject/blob/35bab2783c40ab704f93d99aac09914401ee7516/Assets/ReachyControlApp/Scripts/ReachyGrpcClient.cs#L2254), [reference joint ranges](https://github.com/SamiKamara/reachy1-unityproject/blob/35bab2783c40ab704f93d99aac09914401ee7516/Assets/ReachyControlApp/Scripts/ReachyRuntimeControlUI.cs#L3856).
- The Reachy 2023 ROS 2 SDK sends `speed_limit` to the arm controller, which
  converts the value from radians per second. The Hub defaults request
  0.30 rad/s for preparation, exercise moves and the updated built-in
  [speech gesture](REACHY_SPEECH_GESTURES_2026-11-13.md). Saved custom
  gesture profiles retain the 0.15 rad/s ceiling. These are configured command
  values. [SDK bridge](https://github.com/pollen-robotics/reachy_2023/blob/7b3f0d376962d5bf145a33845b8f494c4e3eb451/reachy_sdk_server/reachy_sdk_server/body_control_ros_node.py), [arm controller](https://github.com/pollen-robotics/reachy_2023/blob/7b3f0d376962d5bf145a33845b8f494c4e3eb451/reachy_controllers/reachy_2023_controllers_rs/arm_controller/src/lib.rs).
- The Windows build includes the x64 Python 3.14.3 embeddable distribution and
  the existing hash-pinned Reachy wheels. The build command downloads and checks
  the runtime and wheels once, then stages a relocatable copy. Running the
  player requires no SDK installation or download. [Python distribution and checksum](https://www.python.org/downloads/release/python-3143/).

## Verification

Windows artifact `3c9d1ad251458d42b5708d17f1c9e602cdf59dd2724a560a4a6b7803189db9bc`
contains 918 manifest files. Commands ran in `robot-hub/` with Unity 2022.3.62f3.
`$reachy` is `builds/windows/HardwareBridges/ReachyPython/python.exe` and `$spot`
is the existing isolated Spot Python executable.

| Command | Result |
| --- | --- |
| `python tools/task.py build windows` and `python tools/task.py test fast` | Windows build, runtime imports and Unity contracts pass. |
| `& $reachy -B builds/windows/HardwareBridges/reachy_tests.py --sdk -q` and `& $reachy -B -m unittest discover -s builds/windows/HardwareBridges -p test_reachy_trainer_sdk.py -q` | Bundled interpreter ran 35 Reachy bridge/loopback and 3 trainer SDK tests. |
| `& $spot -B -m unittest discover -s bridges -p test_trainers.py -q` | 68 passed, including preparation from a non-neutral pose, gesture admission, incompatible generation/mapping refusal, and changed joint mapping during the session. |
| `& $spot -B -m unittest discover -s bridges -p test_wired_discovery.py -q` and `& $spot -B -m unittest discover -s bridges -p 'test_spot*.py' -q` | 25 Ethernet and 79 Spot bridge/SDK tests passed. |
| `python tools/task.py test trainer --bridge-python $spot` | 11 packaged cases passed. The Reachy case starts from missing saved endpoint/runtime/profile fields, verifies default selection, then exercises the real trainer bridge with SDK/audio doubles from a non-neutral arm pose. Gesture, routine, repeat and cleanup follow. |
| `python tools/task.py test ethernet --bridge-python $spot` | 12 packaged Ethernet cases passed. |
| `python tools/task.py test simulation --robot reachy --app personal-trainer` and `python tools/task.py smoke` | Packaged Reachy simulation and rendered shell passed. |

An additional local gRPC loopback ran the packaged `reachy_bridge.py` as a child
of the bundled interpreter with six synthetic joints. It verified read-only
connect, stiffness at the initial positions, Neutral Arms, a nonzero gesture,
measured STOP and release. Both build directories matched all 918 manifest
files. The SDK imports worked from the relocated build. The normal shortcut
opened a responsive window with the expected working directory and empty
arguments. The previous `6787fe64…` was retained. The local publication record
is `test-results/reachy-one-click-promotion.json`.

Physical Reachy motion, the lab network path and H1-R/H2-R have yet to be
observed on this artifact. The reference app's prior use informed the defaults.
