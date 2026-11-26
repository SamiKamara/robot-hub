# Reachy controller clock failure — 2026-11-24

## Diagnosis

Desktop artifact `b853eefd9aa17e9add82e57507d0bc20e7f14fdec9efaf0c43c2227211170c83`
selected the physical Ethernet route from `169.254.240.95` to
`169.254.42.1:50055` at 09:47:20 EET. Reachy 2023 `full_kit` returned
21 joint identities and positions. Trainer preparation acknowledged the write
but timed out after 20 s on unconfirmed stiffness. Automatic STOP could not
verify a stiff hold on any of the six trainer joints. Hub retained the session
and issued no trainer exercise. Local trainer trace
`40ac9923a4034d51b4b31f37334e828f.jsonl`.

The robot's journal records initial NTP synchronization at boot +42.322554 s.
At +42.396825 s, `ros2_control_node` panicked with
`SystemTimeError(8.522924139s)` inside `cache_cache` 0.1.0 while reading an
antenna temperature. The node exited with code -6. Seven of the last eleven
recorded boots contained the same panic. The gRPC process remained active and
returned unchanged positions, goals and compliant flags. In the correct ROS
domain, `/joint_states` had zero publishers. The combination explains why
SDK discovery succeeded but neither preparation nor measured STOP could work.
The startup time synchronization and controller panic are distinct from
the earlier Hub SDK timestamp alignment change.

The robot's application workspace is at revision `19f6fc1`. Pollen Robotics'
[`cache_cache` 0.1.1](https://docs.rs/crate/cache_cache/0.1.1) uses Rust's
[monotonic `Instant`](https://doc.rust-lang.org/std/time/struct.Instant.html)
for cache expiry. The release source diff changes expiry timing and adds
`Debug` derives. The original controller workspace and Hub executable were
left in place.

## Robot-side repair preparation

The separate Linux overlay is under
`~/.local/share/robot-hub/cache-clock-20261124/`. The crate archive matched
published SHA-256 `e90530859e89dff4314dd66afa53d00138d1558d4e1adcdc4f407c83a44b9fce`.
`cargo test --offline --manifest-path cache_cache-0.1.1/Cargo.toml` passed
all 14 upstream doctests using the robot's Rust 1.68.2 toolchain. Both copied
controller manifests pin the verified local 0.1.1 archive. The first build's
Cargo configuration override was ignored by the colcon Rust subprocess.
Dependency files caught the mismatch and that output was rebuilt with the
dependency pinned directly in the copied manifests.

The corrected offline colcon build linked both patched Rust libraries to the
ROS 2 Humble hardware interface plugins. `ldd -r` reported no missing
dependencies or symbols. Both final plugins contain the 0.1.1 source path,
and `ros2 pkg prefix` selected the staged arm/head packages after sourcing the
overlay. The neck and main launch packages resolve to the original workspace.

| Patched plugin | SHA-256 |
| --- | --- |
| `libarm_system_hwi.so` | `659d88c388d1f1f684eadc21a06f6c9a1e1edfb4d3ddf330fddff7083960d3a1` |
| `libhead_system_hwi.so` | `6277451535c957c6b519b20dd4a23b64b6d4a577584dce27041862a8282df2db` |

## Deployment and physical retest

The on-site operator cleared the area and authorized deployment and testing.
At 10:04:40 EET the Reachy user service restarted with
`~/.config/systemd/user/reachy_sdk_server.service.d/90-robot-hub-clock-cache.conf`.
The controller loaded both verified plugins from the overlay. The source
workspace and original launcher remain available. To roll back in a supervised
maintenance window, rename only that drop-in to a filename ending in
`.disabled`, run `systemctl --user daemon-reload`, then restart
`reachy_sdk_server.service` and verify joint publication.

The joint-state publisher count rose from zero to one. Both arm position
controllers, the joint-state broadcaster and torque controller were active,
and direct ROS sampling measured roughly 56–75 Hz in short windows. The
controller stayed active throughout the trial. The startup journal contains
the arm controller's default log-throttle notices.

The old Hub session could still read live positions after the restart. Its
explicit STOP retry correctly refused an unverified stiff hold. A separate
SDK channel observed advancing samples with all six trainer joints compliant
and position spans at most 0.00154 rad over ten reads. After the ROS restart
and failed normal exit, the two disarmed local processes for the old session
were closed. Its software STOP remains unverified. No trainer exercise was
issued by that session.

The desktop shortcut launched the original Windows artifact from its expected
working directory with empty arguments. All 1,254 manifest file hashes
matched. The new trainer session used the normal Hardware start and selected
Ethernet at 10:07:51 EET. Trace `3aa4ab92b5754e0c8dfb34f091dce350.jsonl`
records the following results on the real Reachy.

| Check | Result |
| --- | --- |
| Wired endpoint selection | 0.737 s |
| Six-joint preparation from compliant state | Fresh stiff hold verified in 1.224 s |
| Typed shoulder-mobility request through the live trainer | All measured pose targets completed in 3.405 s |
| Normal STOP then release | Hold verified in 0.631 s and channel released in 0.654 s |
| Trainer faults | 0 |
| Handoff | Hub at Reachy Hardware setup with no trainer bridge running |

Automatic voice was disabled during the typed test and restored afterward.
The STOP policy retains the verified joint hold after release. This check
exercised service restart, Ethernet, preparation, one physical trajectory
and normal STOP. A new power-on cycle and a spoken session on this overlay
remain untested. Full H1-R/H2-R qualification stays open.

## Reconnection after the operator reinserted Ethernet

At 10:29 EET the separate H1 read-only diagnostic session
`7c77679a1bc24a96bf6298bcab47dc7d.jsonl` faulted on the cable interruption and
recorded `ReadOnlyClosed`. After the operator reinserted the cable, explicit
**Disconnect / Complete cleanup** released the diagnostic bridge at 10:51:10.
A new **Start hardware trainer** selected the wired endpoint at 10:51:26 and
verified preparation at 10:51:27. The new session
`032427af5bb847b8a8973e23861b2a28.jsonl` showed **Trainer ready**, computer
audio and automatic voice. Hub displayed recognized speech and generated
a reply with a verified gesture return. The trainer was left running at the
operator's request. The cable was interrupted during read-only diagnostics,
so this observation covers that recovery path.

## Follow-up after the power-cycle test

The 24 November 12:03 EET diagnostic trace still recorded wired readback and
a clean read-only release. The later 13:31 EET trainer attempt waited for
Ethernet for 111 seconds, reached the old build's saved-endpoint fallback
and failed with a generic SDK error. The next attempt was cancelled by STOP
about ten seconds into discovery. Both closed and released before any trainer
preparation. The traces establish the startup stage and cleanup outcome.
The boot-time cause for the missing Ethernet endpoint remains undetermined.
On 26 November Windows showed no connected robot Ethernet interface and
no Hub or bridge process remained.

For the next lab trial, use the observed direct endpoint
`169.254.42.1:50055` as the editable Ethernet override with Ethernet priority
enabled. Follow the [manufacturer's power-on order](https://pollen-robotics.github.io/reachy-2023-docs/docs/getting-started/turn-on/)
and open **Reachy → Personal Trainer Software → Hardware → Start hardware trainer**.
Hub waits for the specified endpoint and joint readback even when the Windows
adapter appears late. Use STOP to cancel, then start a fresh session when the
connection is available. An exhausted wait identifies the wired endpoint
failure before joint preparation. The diagnostic Connect action can be used
for read-only checks. If Reachy's SDK responds but preparation fails,
check the robot service's boot journal and the live ROS `/joint_states`
publisher before another trainer attempt.

For a physical cold-boot pass, confirm **Ethernet robot verified** and
**Trainer ready**, then finish with **STOP / End trainer** and verify hold
and release. Record the cold boot and any active-motion cable interruption
as separate trials.

### Software verification and workstation handoff

A fresh Windows checkout initially failed the packaged trainer test because
Unity passed CRLF text for the built-in profile and Python compared it to its
newline-normalized file read. The fix compares normalized line endings after
validating the digest over the original reviewed text. The same fresh checkout
then passed the packaged Reachy and Spot trainer cases.

The repaired build
`05665a4782866bf1ba6391d711ca34aee31c25a6f79076cb864b3d436d5de5c3`
passed the Unity contract and Windows player build, 37 Reachy bridge/loopback
tests, 3 Reachy trainer SDK tests, 30 wired-discovery tests, 74 trainer tests,
14 packaged Ethernet cases, 11 packaged trainer cases and shell smoke.
Packaged tests used SDK doubles with network sockets disabled.

All 1,254 manifest files matched before the complete build was promoted. The
previous artifact is retained locally in
`builds/latest/windows-before-reachy-wired-20261126/`. The desktop shortcut
opened the promoted build with its expected working directory and empty
arguments. The Reachy lab Ethernet override was saved through the Hardware
screen and verified on disk with the bundled Python path. Robot Hub was left
open on the Hardware screen with no active hardware bridge.
