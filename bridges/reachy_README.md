# Reachy 1 narrow operator bridge

## Current P09 extension (2026-10-25)

This entry point now also hosts the separately reviewed prepared trainer through
Start hardware trainer. H1's read-only Connect and diagnostic controls remain
separate. See SETUP.md and H2_TRAINER_OPERATOR.md for the one-action workflow,
calibration, automated cleanup and individual physical action qualification.
The H1-only descriptions below describe that retained diagnostic scope.

The H1 and trainer bridges now both apply stop_tolerance to STOP stability and
retained hold checks, independently from exercise completion tolerance. The
trainer adds calibrated multi-joint batch commands and explicitly permitted
stiffness at current measured positions; no automatic compliance drop/restart.



Implemented 2026-10-03 for P02-R-ADAPTER. This is new Robot Hub source. The previous
Reachy application's recovery, compliance preparation and percentage-labelled
speed handling were inspected, not copied. No physical Reachy was contacted.
H1-R, actual service compatibility and all trainer motions remain unqualified.

## Setup and scope

Use **CPython 3.14.3 Windows x64**, with a separate local virtual environment
outside tracked source/builds. The executable path is entered in Robot Hub's
hardware settings. The normal simulator has no Python/SDK dependency. Run from
`robot-hub/` (substitute the absolute runtime paths on another workstation):

```powershell
python -m venv ../tmp/robot-hub-reachy-env
../tmp/robot-hub-reachy-env/Scripts/python.exe -m pip install --require-hashes --only-binary=:all: -r bridges/requirements-reachy.txt
python bridges/reachy_tests.py
../tmp/robot-hub-reachy-env/Scripts/python.exe bridges/reachy_tests.py --sdk
```

The requirements pin the official `reachy-sdk-api` 0.7.3 wheel, grpcio and
grpcio-tools 1.76.0, protobuf 6.33.5, setuptools 80.9.0 and typing-extensions
4.15.0, with the tested Windows x64/pure-wheel SHA-256 values. grpcio-tools is an
upstream API package installation dependency; the bridge does not compile code
at runtime. A different Python/OS needs a separately tested lock, not an
unrestricted resolver substitution. Installation requires Internet once; bridge
tests and lab operation do not require any cloud/model/speech provider.

The SDK API protocol covers Reachy 2021/2023, not Reachy 2 or Mini. Hardware
generation and robot service version must be inspected at the lab. Selecting a
dependency version is not evidence that it matches the actual robot server.

## Optional Reachy microphone and speaker

Choose **Reachy → Personal Trainer Software → Hardware** and tick **Use
Reachy's microphone and speaker** before starting the trainer. Every new Hub
launch defaults to the computer audio. To change devices, end the trainer and
start it again with the desired option. Voice still uses the configured live
OpenAI provider.

Robot audio uses SSH on the host selected for the SDK connection and ALSA's
ReSpeaker device for each direction. Reachy needs working `arecord` and `aplay`
on its onboard computer. The Windows build bundles its SSH client. Enter the
robot's SSH user and password, or use a configured SSH key. The hardware save
button protects passwords under the current Windows account. On initial
successful login Hub remembers the robot host key in the local Hardware
directory. A changed key requires re-verifying the robot before updating its
known host entry. [Reachy 2023 SSH setup](https://pollen-robotics.github.io/reachy-2023-docs/docs/getting-started/connect/).

The trainer suspends the robot microphone during replies and releases audio on
STOP, voice Off, or session end. The audio relay sends mono 24 kHz PCM over SSH
with no audio files saved. The optional local Windows STOP recognizer is
available in computer audio mode. The trainer STOP button works in both modes.
[Reachy 2023 audio hardware](https://forum.pollen-robotics.com/t/access-reachy-2023s-speakers/775).

## Audited API and provenance

Primary sources checked 2026-10-03:

- [Official API repository](https://github.com/pollen-robotics/reachy-sdk-api/tree/9676c6db1113a381d2d9fc7034a33973daecd491): `GetAllJointsId`, `GetJointsState`, `SendJointsCommands` and optional `ConfigService.GetReachyConfig`. The pinned wheel is [0.7.3 on PyPI](https://pypi.org/project/reachy-sdk-api/0.7.3/).
- [Official joint protocol](https://github.com/pollen-robotics/reachy-sdk-api/blob/9676c6db1113a381d2d9fc7034a33973daecd491/protos/joint.proto): wrapped position/compliance/goal, response timestamp and command acknowledgement; a successful acknowledgement does not report movement completion. It provides no cancel-trajectory/physical E-stop RPC.
- [Official config protocol](https://github.com/pollen-robotics/reachy-sdk-api/blob/9676c6db1113a381d2d9fc7034a33973daecd491/protos/config.proto): generation/configuration discovery, without serial number or robot software version. Missing config service is accepted for read-only discovery and blocks this motion path.
- [Official SDK joint conversion](https://github.com/pollen-robotics/reachy-sdk/blob/60f2b17746c9f2f4f28eb81ca75df61ca031914a/reachy_sdk/joint.py): internal position **radians** and speed limit **radians per second**. Public degree conversions are not used here. The official SDK also describes reported present speed/load as unreliable, so STOP feedback uses sampled physical position plus the read-back goal.
- [Pollen arm control guidance](https://pollen-robotics.github.io/reachy-2023-docs/sdk/first-moves/arm/): changing compliance can let a raised arm fall. This bridge never changes compliance on connect, move, STOP, release or failure.

The previous local source remains unchanged at
`C:/Users/samin/Desktop/reachy1-unityproject`, Git HEAD
`40767e74639ccbd934e29bb0639c992bd068d310`. Inspected
`Assets/ReachyControlApp/Scripts/ReachyGrpcClient.cs` SHA-256:
`b41820c37cf262255d69a8f476f8494779d528a8bd6238d02f1c9205d287d10a`.
It includes restart recovery and compliance preparation, and writes raw
`SpeedLimit` values labelled as percent. None of these are reused as Hub behavior
or physical defaults. The existing [source audit](../docs/architecture/SOURCE_AUDIT.md)
retains the earlier Unity migration decisions.

The upstream API is Apache-2.0. It is installed from its pinned distribution;
no generated protocol source or old Unity gRPC/native DLL is copied into the hub.
See [upstream license](https://github.com/pollen-robotics/reachy-sdk-api/blob/9676c6db1113a381d2d9fc7034a33973daecd491/LICENSE).
grpcio/grpcio-tools use Apache-2.0; protobuf uses BSD-3-Clause, setuptools MIT,
typing-extensions PSF-2.0. Retain their installed distribution metadata/licenses
with any future bundled runtime.

## JSONL contract

Launch `python -u reachy_bridge.py` with redirected UTF-8 stdin/stdout and no shell.
The process starts inert. Each message is one JSON object, at most 65536
characters. `protocol` is 1; `generation` is the hub session's 32-character GUID N
string; state `sequence` increases. Requests have an opaque unique `request` ID
(the host uses GUID N). No credentials, transcripts or raw RPC exception text are
printed. Only an explicit `connect` starts the network connection.

`connect` fields: `robot:"reachy"`, `application:"personal-trainer"`, operator
instance label, verified `host:"address:service-port"`, and `profile:{...}`.
`poll` reads physical state. `move` accepts only the profile's predefined `preset`.
`stop` requests the reviewed hold behavior. `release` closes the local channel
only once no bridge-commanded motion remains unresolved. Output kinds are
`state`, `result`, `released` and `error`, with `result`, `message`, `summary`,
`instance`, `version`, `position`, `age_seconds`, boolean `capability` and
`control_ready`. Extra diagnostics are `joint_fingerprint`, `units:"rad"` and
`motion_possible`. The fingerprint covers sorted discovered name:UID pairs; it
is a configuration check, not a unique serial-number identifier.

`version` is `reachy1-generation-<reported generation>` or
`reachy1-generation-unknown`; it is never presented as the robot software version.
Read-only mode has `capability:false`, `control_ready:false`. Its STOP reply is
`ReadOnlyClosed` with “no motion was commanded by this bridge”; this is not
physical STOP evidence. A motion reply progresses `Accepted` → `Completed` only
with verified physical feedback. A STOP progresses `Running` → `StopVerified`.
Request duplicates cannot issue a second motion RPC, and conflicting request IDs
or generations are refused. There is no automatic motion retry or reconnect.

## Reviewed motion profile

An empty/unfinished profile permits read-only connection. Motion requires every
field below; there are **no physical motion defaults**:

| Field | Required operator-reviewed value |
| --- | --- |
| `expected_version` | Exact generation string from discovery, cross-checked with the actual hardware and server information |
| `expected_joint_fingerprint` | SHA-256 from readback, checked against the intended instance/configuration |
| `identity_reviewed` | True only after operator confirms actual instance, hardware/service version and compatibility using lab records |
| `joint`, `preset` | One discovered supported joint and the fixed test preset name |
| `units` | `rad` (speed `rate` is rad/s) |
| `minimum`, `maximum` | Actual mechanical/operational range for that joint |
| `target`, `maximum_delta`, `rate` | Fixed absolute target, bounded displacement from fresh start, and speed limit |
| `timeout`, `freshness` | Feedback deadline and permitted sensor age in seconds |
| `tolerance`, `stop_interval`, `stop_samples` | Target/stable-position tolerance (rad), sample spacing (s), independent sample count |
| `reviewed`, `stop_reviewed` | True after local motion and hold/release procedure review, including independent stop access |

Profile review authorizes the prepared operator trial; it does not claim the
trial or H1 already passed. The software ceilings (timeout 1–60s, sensor age
0.1–5s, sample spacing 0.05–1s, sample count 3–20) are protocol constraints and
must not be adopted as safe robot limits. Timestamp absence, stale/unchanging
sensor timestamps, host/robot clock disagreement, missing compliance/goal state,
or initially compliant joints block the relevant motion/verification.
Read-only connection still exposes positions when sensor timing is unqualified.

The operator must prepare the stiff starting pose through the lab's supported
procedure. One motion command changes only that joint's goal and speed limit.
STOP overrides the goal with a freshly measured current position using the
reviewed rate; it does not switch off torque or return to a simulator rest pose.
STOP needs new, time-separated advancing timestamp samples near the hold goal,
with a matching read-back goal and stiff joint state. Acknowledgement, local
timer or subprocess exit never proves physical stopping. Release retains the
post-STOP stiffness; the operator finishes the supported shutdown/arm-support
procedure separately. This is not a certified emergency-stop implementation.

STOP enters the input priority queue and immediately prevents further motion
admission; an already executing unary RPC has a 1s deadline. Commands are never
sent concurrently. Parent EOF after motion attempts one reviewed hold, reports
an unresolved-channel fault and exits with code 2; the host must retain its
unresolved control screen and direct the operator to independent stop/recovery.

## Offline evidence and remaining H1 requirements

`reachy_tests.py` currently exercises 27 standard-library safety tests and seven
actual pinned-protobuf/gRPC loopback tests. The SDK suite also launches the
production JSONL subprocess, connects to an ephemeral 127.0.0.1 server, reads
identity/state, rejects a stale GUID, closes read-only and verifies zero writes.
It exercises actual wrapped units/field omission and sanitized network failures.
The safety suite covers failed/missing-SDK startup cleanup, control readiness
during motion, changed/expired STOP evidence, replay prevention and invalid GUIDs.
Synthetic limits exist only inside test code and are never physical defaults.

The executable live procedure with all unfilled physical values marked PENDING
is [H1_REACHY_OPERATOR.md](../docs/testing/H1_REACHY_OPERATOR.md).

Before live H1 motion: verify the service endpoint (the reported own-Wi-Fi host
is `192.168.1.118`, port still unconfirmed), actual hardware/server versions,
joint identity/unit mapping, valid sensor timestamps/clock alignment, selected
range/delta/rate/goal, supporting operator posture, independent emergency
arrangement and intended hold/release procedure. Read-only discovery can proceed
before these values are filled. Record actual observed motion, fresh completion,
mid-motion STOP, no restart and supported disconnection separately from these
offline tests. Full trainer motions belong to P09/H2-R.
