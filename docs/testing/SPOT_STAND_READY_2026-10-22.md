# Spot motor and standard stand trial prepared — 2026-10-22

**Subsequent physical result:** the owner confirms control acquisition, motor
startup, standing, STOP, motor shutdown and control release all succeeded.
See [the separate result record](SPOT_STAND_RESULT_2026-10-22.md). The preparation
observations below retain their original pre-test scope.

**The requested button workflow is prepared and live read-only admission is
verified. Acquire control is enabled in the current Hub window.** The agent has
not clicked Acquire, Start motors or Stand. Actual power, standing, STOP and
lease-return acceptance remain physical operator trials to record separately.

## Outcome and next operator buttons

The owner asked the agent to define/check the setup and leave the Hub ready for
motor startup and a standing test by button presses. A new `stand_only` scope
separates the standard SDK stand primitive from the unrelated custom-pitch
calibration fields that previously blocked control. The local profile is filled,
the whole tested build promoted, and the normal UI is connected read-only.

Press **Acquire control (explicit handover)**, then **Start motors (no stand
command)** after ownership is confirmed, then **Operator test: stand** after
motor startup is confirmed. Each step requires its own click; the next button is
enabled only by fresh state/feedback. **STOP** invokes the reviewed safe-position/
motor-power-off procedure; after verified safing, **Disconnect / Complete cleanup**
returns the lease. An existing controller's lease is never forcibly replaced.
Use the independent radio cutoff and lab recovery procedure if stop cannot be
verified. A later trial needs a fresh session after STOP/cleanup.

The current branch is Spot / Exercise Trainer Software / Hardware, no AI or
voice. Custom pitch and trainer walking/routes/push-up actions remain disabled.
No physical action has been accepted merely because its button is enabled.

## Prepared local profile and evidence basis

Profile store: `C:/Users/samin/AppData/Local/RobotHub/Hardware/spot-v1.json`.
Existing endpoint, Python runtime and username were preserved; the password's
separate protected store was not accessed or changed by the setup script.
The old non-secret settings were backed up under ignored local test evidence.

| Item | Prepared value / basis |
| --- | --- |
| Endpoint | Today's observed `10.156.242.6`, editable visit address |
| Robot / software / SDK | Authenticated serial `spot-BD-21510010`, robot `5.2.1`, exact SDK `5.2.0` |
| Scope | `stand_only: true`, `preset: stand`; no custom pitch targets, ranges, rates or trajectories sent |
| Starting pose / area | Owner reports normal belly-down standing-start pose and sufficient clear space; supported orientation confirmed in live state |
| Emergency arrangement | Owner reports an independent custom physical radio switch capable of cutting Spot power at any time |
| SDK E-stop | External-cutoff mode with exact observed empty config ID and empty endpoint list; no endpoint created, removed or reconfigured |
| Stand/stop application deadline | 30 s; project test-monitoring criterion, not a robot motion limit |
| State/feedback freshness | At most 1 s; current observed samples about 0.05 s |
| Settled completion / safing samples | Three distinct advancing timestamps with every linear/angular velocity component at most 0.02 m/s or rad/s, respectively |
| Stand completion | Fresh SDK IS_STANDING plus fresh supported and settled measurements; no fabricated zero-pitch target |
| Stop completion | Fresh SDK POWERED_OFF plus later distinct measured motor-off/settled samples and resolved pending power delivery |
| Power startup | Separate bounded 30 s bridge / 35 s app operation; SDK success plus fresh motor-on state |

The monitoring thresholds are explicitly chosen project test acceptance criteria,
not calibrated joint limits, manufacturer safety certification or a physical test
pass. The preparation/review flags record the owner's authorization/reports, actual
identity/readback, reviewed SDK primitives and this narrow procedure. They do not
claim the agent physically tested the radio switch or observed a stand/STOP trial.
Unused custom-pitch numeric fields remain zero; neither bridge nor UI uses them
as physical limits in stand-only scope. Calibrated pitch remains a separate review.

At approximately **12:33 Europe/Helsinki**, the promoted UI displayed:
serial `spot-BD-21510010`, robot 5.2.1 / SDK 5.2.0, pitch -0.01942 rad, motors
**off**, time sync ready, E-stop clear, faults none, sample age **0.053 s**, and
maximum measured velocity component 0.002122. The summary explicitly identified
standard-stand-only scope. **Acquire control** was enabled and the UI displayed
“Ready: Acquire control → Start motors → Operator test: stand.” Power and Stand
were correctly disabled until their preceding operations. The agent left this
read-only connected view open for the owner, with no acquisition/power/motion sent.

## Software changes and checks

Native and managed scope admission both reject custom pitch in stand-only mode.
Only standard SDK stand is sent. Stand completion uses actual SDK feedback and
distinct fresh supported/settled measurements rather than a synthetic pitch
target or elapsed-time success. Existing timeout, identity, freshness, fault,
external shutdown, non-force lease, power/STOP late-delivery and cleanup guards
remain. The new `acquire_allowed` wire flag makes the enabled control button
reflect the bridge's full preflight; missing legacy flags default to blocked.
The UI now explains preparation/readiness blockers and hides the custom preset
button in stand-only scope. Cold subprocess tests suppress bytecode creation;
the stale generated bridge cache was excluded from the new artifact.

Working directory: `C:/Users/samin/Desktop/Gradu/robot-hub`. Runtime for task and
Spot checks: `test-results/spot-sdk-setup/venv/Scripts/python.exe -B`; the relocated
SDK helper selects the retained separately pinned Reachy runtime for its checks.

| Command / check | Outcome |
| --- | --- |
| `bridges/test_spot_bridge.py -q` | 60/60 pass, no skips, actual SDK/protobuf doubles without robots |
| `../tmp/verify_robot_hub_adapter_sdks.py` | Relocated packaged Spot 60/60 and Reachy 34/34 pass |
| `tools/task.py test fast` | Pass, including stand-only managed scope and readiness/blocker checks |
| `tools/task.py build windows` | Pass, final contracts and both controlled simulation checks rerun |
| `tools/task.py test hardware` | 20/20 pass, including actual packaged stand-only admission/power/stand/cleanup path with a process double |
| `tools/task.py smoke` | Pass, rendered shell/contracts |
| `tools/task.py test integration` | Pass, relocated lifecycle, bridge process and shutdown veto |
| `tools/task.py test simulation --robot reachy --app personal-trainer` | Pass, rendered fixture/text simulation |
| `tools/task.py test simulation --robot spot --app exercise-trainer` | Pass, rendered fixture/text simulation |
| Exact prepared local JSON through native profile parser | Pass; actual identity/external-cutoff/stand-only settings accepted |
| Whole promotion / Desktop shortcut | 145 manifest files verified, previous full build preserved, correct target/empty args/working directory and responsive actual shortcut launch |
| Normal promoted app with saved local profile | Authenticated readback and enabled Acquire observed; no physical command sent |

Whole artifact:
`9ddaefb8663e85d14c7073d28c2683990ef31ba50c464748f6a2165b6f9c702e`.
Build-time source snapshot, 289 files:
`4d3f796cc46e53ba375a8b32e29397d7e909254cf25a9d55a25afbabc62822c1`.
HEAD `19dc828` plus uncommitted changes; runtime/source snapshot matched after
tests. Later handoff documentation is outside that runtime acceptance.

Current whole build is `builds/latest/windows/`, launched through
`C:/Users/samin/Desktop/Robot Hub - Latest Build.lnk`. Previous artifact
`5f0c2d29…` is retained at `builds/previous/before-spot-stand-20261022-123158/`.
Frozen ignored evidence, preparation settings and prior non-secret settings:
`test-results/spot-stand-20261022/`. Local settings and all credentials remain
outside the build and Git. No firmware/network setting, manuscript, research
scope, Git commit or push changed. No cloud/audio/participant trial was run.
Physical H1-S/H2-S and all Reachy physical gates remain open.
