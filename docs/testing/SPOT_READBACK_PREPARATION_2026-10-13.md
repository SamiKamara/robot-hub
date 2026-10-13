# Spot pre-lab readback repair — HW-S-READBACK-001

Completed 2026-10-13 after the owner left the lab. **Software preparation accepted
and whole Windows build promoted.** This report covers software and build preparation only.
Spot public identity/software from the earlier visit is known; live authenticated
Hub readback, physical profile/E-stop/ownership and H1-S/H2-S remain pending.

## Change and acceptance boundary

The earlier Hub hid GUID-less startup rejection and replaced the failure with a
read-only cleanup message. The Spot SDK could perform implicit directory lookup
with its default thirty-second timeout while the app allowed fifteen seconds
for first state. The actual live failure's cause remains unknown.

The correction adds generation-matched startup progress/failure with fixed stage
and error codes, retains the first failure through cleanup and in the shell's
previous-connection notice, and handles legacy connect rejection without a command
GUID. Startup events grant neither readback acceptance nor control. The Python
bridge explicitly discovers services, bounds RPCs to at most three seconds and
shares a twenty-second startup budget; the Spot app watchdog is twenty-five
seconds including process startup. Progress cannot extend the deadline. Reachy's
fifteen-second watchdog and physical motion/STOP validity rules remain. Current-
generation ownership reported even during Closing invalidates read-only cleanup;
process exit or ReadOnlyClosed cannot discard that contradictory ownership.
STOP queued before generation binding also interrupts the matching startup.
Time-sync background errors stay within SDK error handling without a traceback
that would race the fixed startup diagnostic.

No robot address was probed and no robot credentials were read for this work.
Tests use synthetic transports/SDK doubles and actual pinned protobuf builders.
The whole build also contains the already present P08-Z source changes; common
voice/settings/lifecycle regressions passed before promotion. This does not
close the human acoustic trial or any physical gate.

## Reproducible checks

Working directory: `C:/Users/samin/Desktop/Gradu/robot-hub`.
Unity 2022.3.62f3; Spot runtime
`test-results/spot-sdk-setup/venv/Scripts/python.exe`, Python 3.12.14,
bosdyn-api/client/core 5.2.0. Runtime presence/version and `pip check` pass.

| Check | Result / evidence |
| --- | --- |
| Source snapshot before build and unchanged after tests | PASS; 290 files, `9ad4d7cf73275ae463bdff5e1cad1ded59fe921fad50202d62d598b3989d156d`; Git HEAD `0641dadcd1bd54d9461a224f14641767d56948be` plus uncommitted snapshot |
| C# controlled startup rejection/delay/timeout/STOP/failure retention | PASS in fast/build/player contract checks; includes stale generation, secret labels and late ownership during Closing |
| Spot SDK-double/protobuf/source bridge tests | PASS 44/44, no skips; pinned Python `-B bridges/test_spot_bridge.py -v`, `spot-readback-source-tests.log` |
| Retained Reachy SDK regression for shared session changes | PASS 34/34; `../tmp/robot-hub-reachy-env/Scripts/python.exe -B bridges/reachy_tests.py --sdk` |
| `python tools/task.py doctor` | Unity pin/editor/Windows support/version pass |
| `python tools/task.py test fast` | PASS; final run includes late-ownership protection; `fast.json` / `fast.log` |
| `python tools/task.py build windows` and whole artifact hash | PASS; `99c4773faed1c9b661c03dbc60717dc44feae5785cbf14247e91172064dc1050`; `build.json` |
| `python tools/task.py smoke` | PASS; shell/contract/import checks; `smoke.json` |
| `python tools/task.py test integration` | PASS; relocated lifecycle, process and quit-veto; `integration.json` |
| `python tools/task.py test hardware` including startup wire cases | PASS 17/17 unique expected cases; startup failure, legacy rejection and delayed state added; `hardware.json` |
| `python tools/task.py test credentials` | PASS four isolated dummy-credential processes; `credentials.json`; owner's store untouched |
| `python tools/task.py test simulation --robot reachy --app personal-trainer` | PASS; packaged offline fixture/text; `simulation-reachy.json` |
| `python tools/task.py test simulation --robot spot --app exercise-trainer` | PASS; packaged offline fixture/text; `simulation-spot.json` |
| `python tools/task.py input-smoke` / `output-smoke` | PASS; real default mic capture/reopen/stop with RAM discard; silent PCM completion/cancellation on two render endpoints; no human acoustic acceptance |
| Packaged Spot bridge tests with pinned runtime and `-B` | PASS 44/44, no skips; `-B builds/windows/HardwareBridges/test_spot_bridge.py -v`, `spot-readback-packaged-tests.log` |
| Complete manifest verification/promotion and previous build retention | PASS all 145 files and aggregate hash before/after copying; old build retained at `builds/latest/windows-before-spot-readback-20261013-170340/` |
| Desktop shortcut target/arguments/working directory and responsive launch | PASS actual `.lnk` launch; expected latest executable, empty arguments and matching working directory; native UI observed catalog → Spot library, no active session |

Source/build/test records belong under ignored `test-results/`, without secrets.
Record failed attempts as well as final passing checks; do not infer physical
success from synthetic messages or tested protobuf construction.

Snapshot, full-manifest verification, promotion/shortcut and the consolidated
`acceptance.json` with frozen task results are under
`test-results/spot-readback-preparation-20261013/`. The tested executable
itself is unchanged (`f5f73d86…`); the whole artifact hash above identifies the
changed managed assemblies, bridge and resources. No cloud/physical test was run.
Packaged procedure files retain their build-time contents; later completion-status
wording in the maintained H1 notes and lab handoff does not alter that artifact.
Use this report and the maintained lab handoff for the completed preparation state.

## Next visit

Use [the lab handoff](SPOT_LAB_HANDOFF_2026-10-13.md) and
[Spot's full H1-S procedure](../../bridges/SPOT.md#h1-s-on-site-steps). Recheck the
robot IP and identity; connect unreviewed/read-only first. Record the stage/code
if startup fails. Only visible valid fresh readback, time sync and on-site review
allow explicit handover/Acquire, stand, the small approved pitch, the separate
mid-motion STOP repeat and verified cleanup. Physical profile numbers remain blank.
