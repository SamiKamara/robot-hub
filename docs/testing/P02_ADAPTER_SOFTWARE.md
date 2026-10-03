# P02 Reachy/Spot operator software acceptance

Completed software handoff 2026-10-04; development began 2026-10-03. **No physical
robot was contacted. H1-R/H1-S/H2-R/H2-S remain pending.** Actual compatibility,
endpoints, physical profiles and emergency/stop procedures need device review.

One Unity 2022.3.62f3 Windows build: `17af83841f9e3dab423bc63719653748c7c704d8be7ddc49c0a4f138a7d64090` (145 manifest files, plus artifact.json).
Source HEAD `8c0fe81c11b83e58632b978d133d0751042ce45d` with substantial earlier and new uncommitted
work; no commit/push performed. Exact commands, modes, source hashes and results:
[sanitized evidence](P02_ADAPTER_SOFTWARE_EVIDENCE.json).

## Resulting behavior

Both branches now provide Hardware operator settings, explicit read-only Connect,
identity/state display, reviewed bounded test, priority STOP and managed disconnect.
Factories/browsing remain inert and simulation remains the default. No trainer,
model, speech or participant hardware path is enabled. Connect performs no
restart/compliance/lease/power/motion setup. Spot passwords are saved separately
from provider keys using CurrentUser DPAPI; no secrets appear in tracked files,
process arguments or logs. Settings tests used isolated dummy values only.

HardwareSession owns its bridge before startup, clones its profile, rejects old
generations and drains stop/release callbacks during Closing. One poll is
outstanding at a time and telemetry age includes local queue dwell. Acceptance,
running, physical completion, read-only closure and verified stop remain distinct.
Unresolved stop/release retains controls/ownership, blocks switching/quit and never
retries motion automatically. Explicit stop/release retry reuses the original ID.

Reachy uses only official pinned unary joint/config API, reviewed radian targets
and a stiff-joint measured hold verified with advancing physical samples. No old
high-level SDK recovery/compliance behavior was copied. Generation/fingerprint
are configuration checks; actual unique instance/server identity is reviewed
externally. Spot uses authenticated pinned SDK, measured serial/software/body
state, time sync, existing independent E-stop, non-force lease/keepalive and
separate external power preparation. Stand and one measured bounded pitch preset
are the only movements. Its reviewed safe-power-off stop needs fresh SDK feedback
and distinct powered-off/low-velocity samples; freeze is unused.

## Verification

All commands use `C:/Users/samin/Desktop/Gradu/robot-hub` unless the evidence
records a temporary copied-build cwd. No ordinary test contacts physical robots.

| Command/suite | Result and scope |
| --- | --- |
| `python tools/task.py doctor` | Pinned Unity editor and Windows support present |
| `python tools/task.py test fast` | Common contracts, lifecycle/profile/password checks and both simulations passed; build repeats them on final sources |
| `python tools/task.py build windows` | Final artifact passed core, six-arm geometry and both simulation checks |
| `python tools/task.py test hardware` | **14/14** relocated process cases: read-only, normal, delayed stop, stale replies, crash, release refusal and real production invalid-endpoint cleanup, for both robots |
| Packaged `reachy_tests.py --sdk` | **34/34**, actual pinned protobuf/gRPC loopback and stdio; no skips; fresh hash-lock installation also passed |
| Packaged `test_spot_bridge.py -v` | **31/31**, actual SDK command protobufs plus auth/ownership/time/state/stop/cleanup doubles and stdio exit; no skips |
| `python tools/task.py test simulation --robot reachy --app personal-trainer` | Packaged visible Reachy simulation/catalog/dialogue/STOP passed |
| `python tools/task.py test simulation --robot spot --app exercise-trainer` | Packaged visible Spot station/body/walking/pause/dialogue/STOP passed |
| `python tools/task.py test integration` | Relocated switching, quit veto/recovery and local fixture processes passed |
| `python tools/task.py smoke` | Shell/catalog/imported-component and backend views passed |
| Complete promotion/shortcut launch | 145 file hashes verified; previous build retained; actual shortcut target/empty args/working directory verified; responsive Robot Hub window launched |

SDK suites ran against copies of final packaged HardwareBridges outside checkout,
using their recorded isolated runtimes. Locks and setup are packaged; runtime
installation is reproducible and inactive missing SDKs do not affect simulations.
Screenshots of read-only/executing/unverified-stop and backend views were reviewed.
Live AI/audio tests were not repeated; previous evidence retains its own artifacts.

## Corrected failed attempt

Candidate `214616d30cb3960c6d824e94cc0f1e1c0f78ca11598b1d30fe5057b3fa062540`
passed 13 process cases but failed Spot startup-refusal cleanup. Unity expanded a
null nested profile into an extra object in operational messages, so the strict
bridge refused STOP/release; the unresolved session vetoed quit. The runner timed
out. Operational serialization now omits connect-only fields, the offline harness
reports failures without its deliberate quit veto, and all 14 final cases pass.
No failed candidate replaced the previously tested desktop build.

## Next physical/software work

Use [setup](../../bridges/SETUP.md), [H1 blanks](H1_PREPARATION.md),
[Reachy procedure](H1_REACHY_OPERATOR.md) and [Spot procedure](H1_SPOT_OPERATOR.md).
Reachy needs verified service port, actual generation/server/joint units and
reviewed starting pose/limits/hold. Spot needs actual software/SDK/serial,
authenticated endpoint and independent E-stop/lease/power/stop profile. The pinned
Spot 5.2.0 client does not prove the robot uses that release; mismatch blocks motion.
Operator review authorizes a trial, not an already completed physical pass.

The adapter packages retain their actual-configuration checkboxes open. Run each
H1 at suitable access; without robots continue P08-R then P08-S. P09 still implements
the full hardware trainer/catalog/routes before H2 and participant use.
