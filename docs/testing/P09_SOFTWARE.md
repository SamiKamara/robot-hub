# P09 software acceptance — 2026-10-25

P09 implements the complete prepared trainer path in the single Unity 2022.3.62f3
application. Packaged checks and artifact lineage are recorded below. This
report never awards H1/H2 physical acceptance or participant/study completion.

[Implementation/architecture audit](../architecture/P09_IMPLEMENTATION.md),
[owner contract](../architecture/P09_HARDWARE_TRAINER.md), and
[prepared H2 operator procedure](H2_TRAINER_OPERATOR.md).

## Delivered behavior

- Adapter-neutral gateway, dialogue, routines, speech and results use the actual
  selected backend; hardware never advances a simulated motion/pose timer.
- One explicit Start hardware trainer automates a saved reviewed profile through
  connection, readiness, permitted preparation and voice. Normal End/STOP waits
  for verified stop/safing/release. Diagnostic Connect remains read-only.
- Reachy has a separate calibrated six-motion physical catalog, batch joint
  commands, measured completion/hold, completed-only repeat and the shared desk
  break. The separate STOP tolerance now works in H1 and the trainer.
- Spot captures initial CENTER/heading and resolves LEFT/RIGHT automatically from
  observed free space. Fixed axes, asymmetric endpoints, bounded detours, native
  avoidance, layout announcements, measured arrival, rounds/pace, hold/resume,
  one-to-three body repetitions and celebration are implemented.
- Profile review/physical acceptance are separate. Operator trials can qualify
  actions; participant mode requires accepted actions bound to the exact profile.
  Faults, lost control/perception and uncertain delivery do not restart motion.

## Verification

All commands use C:/Users/Sami/Desktop/gradu/robot-hub as working directory.
Source base is `c34924f1d4157bb83443b4f87bf9b93ac3affe37` in the pre-existing main checkout with the owner's uncommitted P09
plan amendments preserved. No commit/push or physical robot connection is implied.

| Command | Result / scope |
| --- | --- |
| python tools/task.py doctor | Pinned editor/revision and Windows build support available |
| python tools/task.py test fast | Passed; shared contracts, both simulations, lifecycle/settings/voice and new hardware trainer cases |
| Spot venv -B bridges/test_spot_bridge.py -q | 68 pass; unchanged H1 safeguards/regression |
| Spot venv -B bridges/test_trainers.py -q | 39 pass; behavioral doubles plus actual SDK grid/command protobufs |
| Reachy venv -B bridges/reachy_tests.py --sdk | 35 pass; includes actual gRPC loopback/stdio and differing STOP tolerance |
| Reachy venv -B bridges/test_reachy_trainer_sdk.py -q | 3 pass; actual multi-joint protobuf/rate/stiffness/rejection contracts |
| Each isolated venv -m pip check | Both pass |

Reachy runtime: test-results/reachy-sdk-setup/venv, CPython 3.12, installed from
hash-checked requirements-reachy-py312.txt binary wheels. The original 3.14 lock
is retained. Spot runtime: test-results/spot-sdk-setup/venv, existing 5.2.0 lock.
Tests and synthetic fixture calibration are never installed as physical profiles.

The packaged trainer suite runs a copied executable outside the repository with
real production trainer bridge classes and SDK doubles; sockets are disabled in
that fixture process. It exercises complete Reachy/Spot actions, shared dialogue,
segment announcements and Closing-time verified stop/release. Controlled voice
doubles prove readiness gating/listening/Off; no new human acoustic pass is claimed.

## Attempts retained

- Initial compile of new test code failed on a named-argument typo; corrected.
- Initial actual SDK tests caught enum/message namespace assumptions in navigation
  parameters, then corrected them against pinned 5.2.0 descriptors.
- A stale-sample test initially inspected cached state; corrected it to deliver
  stale readback before asserting readiness.
- Grid fixture initially omitted the transform-tree root; corrected the fixture.
- Visual QA caught text encoding damage from a Windows Python stdin edit;
  repaired source encoding and verified the final rendered UI.
- The first complete packaged trainer candidate b0a5430a... passed all ten cases;
  later identity/readiness/wording hardening received new regression/build checks.
  Intermediate d525407a... was not promoted. Final artifact/results follow below.

## Physical limits and next operation

No robot was contacted. Reachy endpoint/joint calibration/hold suitability and
Spot's local-grid service semantics, room/footprint policy, body feasibility and
actual acoustic/control loop must be qualified in the prepared separate H1/H2
trials. Proposed Spot defaults are software trial policies, not measured hardware
limits. Existing H1-S evidence/deferral remains unchanged. Each physical action
must have its own acceptance before participant use. Missing required capability
remains visible rather than silently reducing the MVP.

## Packaged regression and final artifact lineage

The full nine-command regression passed on
`f44223a4248c4eec5fa67e68ba2a90ce60095e556df3f639d4df82e8f1e18efb`:
`test trainer` (10/10), `test hardware` (22/22), `test integration` (including
shutdown veto/fixture-process checks), both explicit robot/app `test simulation`
suites, `smoke`, four-process `test credentials`, `output-smoke` and `input-smoke`.
The output check used 9 unmuted WASAPI endpoints with silent PCM completion and
cancellation. Input capture/reopen/stop uses RAM-only discard, not an acoustic
recognition/physical-robot trial. No raw microphone audio was retained.

Final candidate:
`429448c4bb7d742361f0e3140bd7a883fd3aae71380bb6e0ab80a191294d1544`.
Only four packaged files differ from that full-regression baseline: Reachy/Spot
README updates, Spot trainer summary wording and its regression assertion.
All executable/Unity data/managed/native runtime bytes are unchanged; no files
were removed. Exact diff is in `test-results/p09-artifact-delta.json`. The final
real-bridge trainer and shell checks are run again for the changed package.
Baseline records remain under `test-results/p09-baseline-f44223a4/`; source SDK
checks/logs are in `test-results/p09-sdk-tests.json` and `p09-*.py.log`.

Final 429448c4... trainer (10/10) and shell checks passed. Its complete 160-file
manifest was verified in both candidate and promoted copies. The Desktop shortcut
metadata targets this checkout's builds/latest/windows/RobotHub.exe, that folder
as working directory and empty arguments. Previous 996aa7b7... is preserved in
builds/latest/windows-before-p09-20261025/. Normal visible startup and responsive Reachy library navigation were verified
after promotion with no active robot session. Local records: p09-final-targeted.json,
p09-promotion-20261025.json. No SDK/motion acceptance follows from this launch.
