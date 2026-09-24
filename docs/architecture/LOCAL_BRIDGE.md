# P03 local process integration and acceptance

2026-09-24. P03 software infrastructure is complete for the implemented simulation
and fixture services. Physical SDK adapters remain in P02-R/S-ADAPTER; live model
and audio integration remain P05/P06 and require their own cancellation checks.

LocalBridgeFixture launches a Python standard-library child over redirected stdio,
with an explicit runtime path, no shell/window, no sockets, credentials or SDK.
The built artifact includes TestServices/bridge_fixture.py. Only --bridge-smoke
registers this service; ordinary simulation has no Python/process dependency.
The developer runner supplies its own Python executable. A matching generation
is required for readiness and stop acknowledgement; wrong output faults the service.
The Unity thread polls readiness/exit/protocol errors and closes the owning session
on failure. The stop write runs off-thread and cleanup polls process exit without
blocking or force-killing. Unresolved exit retains ownership and the retry screen.

This is deliberately a fixture transport, not a general command bridge or secure
hardware protocol. Readiness timeout exists (5 seconds); this milestone executes
normal, stale-generation and immediate-crash cases, not every possible hang.
Process exit releases this fixture's resources only; it never proves a robot stopped.
A future hardware bridge must use independently verified stop semantics.

Acceptance combines the prior coordinator/settings/service-double evidence with
real child-process tests. Packaged integration copies the artifact outside checkout,
runs six simulation switches, actual quit veto/recovery, and all three process cases.
Normal startup receives matching readiness and stop feedback; wrong-generation and
crashed services invalidate the old session; Reachy runs afterward. Both rendered
simulation suites also pass on the final artifact. No physical robot was contacted.

P03's cancellation seam is exercised with failing/successful services. There is no
claim that absent TTS/model providers were actually cancelled. Their implementation
must adopt this contract and repeat applicable checks. Scope settings currently
contain only the implemented in-memory preview pace, not cloud or hardware values.

P04 proposals, strict validation, idempotent request IDs and priority cancellation
are now implemented for simulation/fixtures. Follow ../status/CURRENT.md for the
next P05 work; physical H1/H2 gates remain pending.
