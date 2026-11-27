# Spot Manual Control software evidence and device checklist

2026-11-18 extension: Xbox A selects Fun Dance V3, B selects Play dance and Y
replaces B stand. Desktop artifact `075c49ff…` passed seven updated packaged
manual cases, Unity contracts and shell smoke. Controller edges/focus/reconnect,
read-only admission, exclusive playback and Back STOP use the production handler
with synthetic inputs. Actual Xbox/robot checks remain pending.
[Exact artifact, commands and Desktop verification](../status/WORK_LOG.md#2026-11-18--spot-xbox-dance-shortcuts).

2026-10-25, `C:/Users/Sami/Desktop/gradu/robot-hub`, Unity 2022.3.62f3.
Source revision `c34924f1d4157bb83443b4f87bf9b93ac3affe37` plus preserved uncommitted
P09/Ethernet work and this utility extension. Robot/app: `spot/manual-control`;
backends: local kinematic simulation and real bridge with synthetic SDK readback.

**Auxiliary operator tool for moving/repositioning Spot, outside the master's
thesis research scope, trainer MVP and participant evaluation.** These results
do not change RQ1–RQ3 or close any Reachy/Spot trainer H1/H2/participant gate.

Accepted/promoted artifact:
`ad9b86cf15d7a30c447e10a2f0d75a3400c7bd7870e083a7d1cccf828c4587c4`,
168 manifest files, Windows standalone x64. Full local command records live in
ignored `test-results/manual-sdk-regression.json`, `manual-full-regression.json`,
`manual.json` and the ordinary per-suite JSON/logs. Shortcut/promotion evidence
is `test-results/manual-promotion-20261025.json`.

All ten final commands passed for this exact artifact. Candidate and promoted
directories match all 168 manifest files. Previous tested 0aeca832… is retained
at `builds/latest/windows-before-manual-control-20261025/`. Desktop special-folder
shortcut target, empty arguments and working directory were checked; a normal
visible shortcut launch and responsive UI were verified at 03:14–03:15 +03:00.
Observed the two-app Spot library, simulated default/scope text, keyboard L lock,
V sit/F stand, Slow On, pinned touch overlay and Space STOP. Short synthesized
Shift+W pulses identified Keyboard but did not establish a measurable held-drive
acceptance; sustained real keyboard/device use remains on the checklist below.
The app was left at the Spot library without an active session; no hardware was
connected or commanded by the UI checks.

## Software checks

The pinned SDK runtimes pass 175 Python checks: 68 Spot H1, 9 new Manual Control,
39 trainer, 21 Ethernet, 35 Reachy and 3 actual Reachy trainer SDK checks. The
manual suite uses actual SDK 5.2.0 protobuf builders/client request objects with
mocked calls; all robot data are synthetic. It checks velocity signs, configured
limits/combined translation, malformed/non-finite values, old generations/sequences,
expired delivery, missing/changed review, lease/fault/stale/STOP/stand admission,
sit/new-stand sequencing, camera allowlist and actual JPEG request construction.
The real velocity protobuf retains native avoidance and a 350 ms end time.

Commands (run from Robot Hub root, each SDK suite in its matching prepared venv):

```powershell
python tools/task.py test fast
python tools/task.py build windows
python tools/task.py test manual
python tools/task.py test ethernet
python tools/task.py test trainer
python tools/task.py test hardware
python tools/task.py test integration
python tools/task.py test simulation --robot reachy --app personal-trainer
python tools/task.py test simulation --robot spot --app exercise-trainer
python tools/task.py test credentials
python tools/task.py smoke
```

The Manual Control player test runs the relocated complete build, with sockets
denied in its SDK fixture. Three recorded cases cover catalog registration;
normalized robot-frame inputs, neutral handover, held drive permission, lock,
focus-loss policy, deadzone and overlay state; visible simulated move/turn/sit;
late-input refusal after STOP; explicit read-only connect, lease/stand and bounded
drive over the real managed bridge transport; verified STOP/release/process exit;
switching to Exercise Trainer; and zero OpenAI requests. Screenshots
`manual-touch.png` and `manual-keyboard.png` were inspected for layout.

Full regression includes the existing ten Ethernet cases, ten trainer cases,
22 operator-hardware cases, common session/quit handling, both trainer simulations,
isolated credentials and shell capture. Scope is software only. A mismatched
SDK test runtime and an unavailable timezone database in the temporary aggregate
runner were corrected by using the matching runtimes and UTC record timestamps;
they were not robot failures. An empty failure-string startup bug found by the
new packaged test was fixed before the accepted build.

## Pending device checks — operator only

- [ ] Xbox device: detect/reconnect the actual Windows XInput controller; verify
  left-stick translation, right-stick yaw, LB release, deadzone, Start lock,
  X sit/Y stand, A Fun Dance V3/B Play dance and Back STOP. Verify new presses,
  no held-button repeat/reconnect action, focus and preparation admission,
  exclusive playback and Back priority over simultaneous A/B. Unplug during a prepared low-speed movement and
  verify cessation/locking; require neutral/released input on reconnection.
- [ ] Touchscreen: actual Windows multitouch, two simultaneous independent
  finger IDs, moving either finger beyond its pad, cancellation/release, GUI
  buttons, automatic show/hide and Always mode. These are input-device tests,
  not established by screenshots or injected source samples.
- [ ] Keyboard: actual held Shift/motion, key release, L/F/V and Space/Esc;
  input-source change with a held axis; application focus loss/return.
- [ ] Prepared robot: confirm actual identity/SDK and independent physical
  shutdown; read-only Connect sends no control/motor/motion command. Verify
  explicit preparation, completed stand, locked startup, deliberate unlock,
  low-speed robot-relative translation/yaw, sit and new stand. Keep direct sight.
- [ ] Verify native avoidance in the approved clear area without disabling it;
  check intended camera source/orientation and stale/absent-image display.
  Camera requests refresh while stationary, not continuous driving video.
- [ ] Under the prepared lab procedure, verify deadman release, native command
  expiry, network/controller/focus loss, STOP/independent shutdown and retained
  unresolved cleanup. Confirm motor-off/stop evidence before release, then
  normal non-takeover handover to the tablet. Never infer safety from an RPC ACK.

None of these physical device/control checks was performed by this software
task. Existing reported Spot H1 subtests remain scoped as previously recorded;
this utility neither resets them nor awards new movement acceptance.
