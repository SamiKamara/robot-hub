# Adapter preparation test evidence — 2026-09-24

Scope: shared Unity hardware guard and in-memory bridge doubles for
reachy/personal-trainer and spot/exercise-trainer. Hardware context labels in
these tests identify the contract under test; no physical backend is connected.

From `C:/Users/samin/Desktop/Gradu/robot-hub`:

| Command | Outcome |
| --- | --- |
| `python tools/task.py test fast` | PASS; catalog, simulations and hardware doubles |
| `python tools/task.py build windows` | PASS; same checks and one Windows build |
| `python tools/task.py smoke` | PASS; doubles also run inside packaged player; shell regression |

The logs contain `HUB_HARDWARE_DOUBLE_PASS` for both contexts. Cases include
readiness refusal, invalid targets/bounds, wrong identity/version/capability,
lost control readiness, stale/out-of-order samples, wrong session and request,
busy rejection, acceptance versus completion, timeout/late completion,
disconnect, nonfinite clock, ambiguous send, failed stop, explicit stop retry,
verified-stop-only release and release failure. Tests use synthetic values only.

Artifact manifest SHA-256:
`ce4acb346fd644bc9b2434a7829defdf9e099472b8efc5a46302704a680bc7b1`.
Exact commands/result records/base revision and source hashes are preserved in
[ADAPTER_PREPARATION_EVIDENCE.json](ADAPTER_PREPARATION_EVIDENCE.json).
Working tree is uncommitted. Prior P02 evidence identifies its earlier artifact;
the full rendered motion suites were not rerun because simulation code was unchanged.

No live SDK transport, operator hardware UI, physical telemetry/motion/stop or
H1/H2 execution is demonstrated. Both adapter packages remain open. See
[boundary and remaining work](../architecture/HARDWARE_PREPARATION.md).
