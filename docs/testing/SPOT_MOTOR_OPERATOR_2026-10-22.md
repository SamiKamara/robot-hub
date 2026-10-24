# Spot motor startup and operator movement path — 2026-10-22

**Software implemented, tested and promoted. Physical motor/motion/STOP trial
not run.** The same Unity executable now provides explicit motor startup between
lease acquisition and the existing stand/body-pitch operator tests. Full trainer
walking/routes/body routines remain P09/H2-S work.

## Owner request and observed robot

The owner requested motor startup and a movement test through the Hub, reported
sufficient clear space and an independent custom physical switch that cuts Spot's
power by radio, and confirmed that Spot is currently on its back. These are owner
reports; the agent has not tested the physical cutoff or certified the area.

The promoted build's normal UI successfully authenticated and read state again at
12:00:18 Europe/Helsinki (09:00:18 UTC): host `10.156.242.6`, serial
`spot-BD-21510010`, robot 5.2.1, SDK 5.2.0, time sync ready, sample age 0.051 s,
pitch 3.13873 rad, motors off/unknown, faults none, empty E-stop config/endpoint
identifiers. Earlier readback had shown faults present; do not assume they remain.
The new inverted/sideways-pose message was visible. Acquire, Start motors, Stand
and preset buttons were disabled, and the physical profile remained unreviewed.
No acquisition, motor-power or movement operation was sent to Spot for this work.

## Operator sequence

1. Put Spot in the lab-approved normal supported starting pose. This operator
   test does not provide a self-righting action from its current upside-down pose.
2. Select Spot → Exercise Trainer Software → Hardware → Connect / Read state.
   Check the current identity, release, state, faults, time sync and sample age.
3. Disconnect. Open **Review operator motion profile** and fill/review the
   actual identity, bounds/rate/displacement, timing/completion/stop criteria and
   starting pose using [SPOT.md](../../bridges/SPOT.md). Synthetic test numbers
   are not physical limits. No numeric limits were supplied or silently approved.
4. Review the independent emergency arrangement. Default endpoint mode keeps the
   existing fresh endpoint checks. For the owner's physical radio cutoff, select
   **Independent external power cutoff**, describe the mechanism/operator, record
   the observed E-stop configuration ID (possibly empty), and confirm emergency
   availability under SDK ownership. This mode requires an unchanged **empty**
   SDK endpoint list; Hub does not register, remove or disable endpoints.
5. Review **Motor startup reviewed: normal supported pose, clear area, external
   shutdown ready**, along with the identity, stop and physical-profile reviews.
   Save settings and reconnect with a fresh immutable profile.
6. Release any previous controller using the lab handover procedure. Click
   **Acquire control (explicit handover)**, then **Start motors (no stand
   command)**. Wait for SDK success **and** fresh measured motor-on state.
7. Click **Operator test: stand** separately. Require observed posture and fresh
   SDK/state completion. Then run the reviewed small-pitch preset. Test STOP in
   a separate controlled repetition and record actual physical behavior/timing.
8. **STOP** requests the reviewed safe-position/motor-power-off operation. Wait
   for verified feedback, distinct fresh motor-off/low-velocity samples, then
   complete cleanup and confirmed lease return. Use the independent cutoff and
   lab recovery procedure if the software cannot verify the state.

An RPC acceptance alone never passes startup, movement, stop or cleanup. No
automatic stand, retry, power restart, fault clear or forced lease takeover exists.
Changing posture, identity, E-stop arrangement or readiness can block the trial.
The physical H1-S/H2-S records stay open until actual operator trials are recorded.

## Implementation and control checks

The bridge uses the pinned SDK's nonblocking PowerClient REQUEST_ON_MOTORS and
power_command_feedback. Each RPC is bounded to 3 s; the power operation has a 30 s
deadline and the app a 35 s watchdog. Power-on is distinct from both read-only
Connect and non-force Acquire. Startup requires a matching reviewed identity,
fresh supported body orientation, confirmed motor-off state, no faults, healthy
owned lease and independently reviewed shutdown readiness.

STOP invalidates queued work. A pending or ambiguously delivered power request
remains tracked through STOP. Release cannot be established by motor-off samples
until power delivery is terminal and later distinct fresh safe-state samples
arrive. Late/stale power results cannot restore C# motion readiness. Ambiguous
delivery is never automatically retried, and process exit does not prove safety.

Boston Dynamics documents [nonblocking motor power and lease requirements](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/power.html)
and [support for empty E-stop endpoint configurations since 3.3](https://dev.bostondynamics.com/docs/concepts/estop_service.html).
External-cutoff mode retains the observed configuration and does not bypass any
configured endpoint. The project robot-version allowlist remains separately
documented in SPOT.md and does not establish physical compatibility.

## Software evidence and artifact

Working directory: `C:/Users/samin/Desktop/Gradu/robot-hub`.
Commands use `test-results/spot-sdk-setup/venv/Scripts/python.exe -B` unless the
relocated SDK script selects the separately pinned Reachy interpreter.

| Check | Result |
| --- | --- |
| `bridges/test_spot_bridge.py -q` | 56/56 pass; real SDK/protobuf doubles, no robot |
| `../tmp/verify_robot_hub_adapter_sdks.py` | Relocated packaged Spot 56/56 and Reachy 34/34 pass, no skips |
| `tools/task.py test fast` | Pass; final build also reran all controlled contracts, including new startup/late-response/settings cases |
| `tools/task.py build windows` | Pass, Unity 2022.3.62f3 |
| `tools/task.py test hardware` | 19/19 pass, including explicit power-on and STOP with late power completion; offline subprocess doubles |
| `tools/task.py smoke` | Pass, rendered shell/contracts |
| `tools/task.py test integration` | Pass, relocated lifecycle, bridge process and shutdown veto |
| `tools/task.py test simulation --robot reachy --app personal-trainer` | Pass, fixture dialogue/text |
| `tools/task.py test simulation --robot spot --app exercise-trainer` | Pass, fixture dialogue/text |
| Full build promotion/shortcut | 146 manifest files verified, previous version retained, correct target/empty arguments/working directory, responsive launch through actual shortcut |
| Promoted live UI readback | Pass, authenticated state and explicit inverted-pose block observed; no control or power sent |

Build-time source snapshot (289 files):
`65f2ec6114d3a88a82d7bd1267b4356ad8bf88d267910a965927a275572af9c1`.
It matched source after tests; later handoff documentation is outside that runtime
acceptance. HEAD `19dc828` plus uncommitted changes. Whole promoted artifact:
`5f0c2d29ec222dcf81bb5ce5f99b027b92fd2c0d2cd570e177f40913090e6aae`.

Desktop shortcut: `C:/Users/samin/Desktop/Robot Hub - Latest Build.lnk` →
`robot-hub/builds/latest/windows/RobotHub.exe`, no arguments, executable directory
as working directory. Previous recovery artifact `03db4ec5…` is retained under
`builds/previous/before-spot-motors-20261022-115549/`.
Ignored test/source/promotion records are frozen in `test-results/spot-motor-20261022/`.
Earlier recovery evidence is in `test-results/spot-recovery-20261022/`.
No cloud/audio, participant, physical movement or Reachy hardware acceptance is
inferred. Manuscript, research questions, firmware, Git commits and remote remain
unchanged.
