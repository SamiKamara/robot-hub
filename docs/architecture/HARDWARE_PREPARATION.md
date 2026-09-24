# Hardware preparation boundary

2026-09-24. Partial P02-R-ADAPTER/P02-S-ADAPTER work, not a live adapter or H1 pass.

`Core/HardwareGate.cs` is a new, SDK-independent Unity boundary. Both robot/app
contexts exercise the same gate using an in-memory bridge double. Production
providers still refuse Hardware activation; no bridge is registered or started.
The existing simulation contract is unchanged. This boundary is not yet wired
to `IRobotSession` or the shell; that integration belongs with the actual adapters
and P03 coordinator. It does not enforce process-wide single ownership by itself.

## Implemented behavior

- An immutable profile requires robot, app, instance, version, preset and finite
  reviewed bounds. There are no physical defaults; test values are synthetic.
- Fresh ordered telemetry must match identity/version and report capability and
  control readiness. Wrong context and out-of-order samples cannot change state.
- Only the profile's preset can dispatch, with one request in flight. Receipt and
  running feedback remain distinct from completion. Expired completion fails.
- Stop invalidates the action before calling the bridge, using a separate request
  ID. Timeout, readiness loss, invalid clock, disconnect and ambiguous dispatch
  enter StopUnverified. No movement retry or readiness-based restart occurs.
- Stop acceptance is insufficient. Only a matching StopVerified result allows
  release; a release exception retains unresolved ownership. Explicit stop retry
  uses the same idempotency key. New motion requires a new session after stop.

## Required bridge implementation (still pending)

Bridge methods must enqueue promptly rather than block the Unity thread on RPCs.
Callbacks must be serialized onto the gate's owner thread. A bridge must bind the
reviewed immutable preset configuration to its SDK command, validate telemetry
age before translating timestamps into the host monotonic clock, and verify
identity, capabilities and robot-specific readiness. A boolean from an arbitrary
remote caller is not sufficient evidence. The future transport must authenticate
its peer and correlate generation/request IDs; no wire protocol is implemented.

StopVerified must be derived from robot-specific fresh feedback and a reviewed
stop procedure. The gate tests only its handling of this assertion; they do not
validate the assertion itself. Loss of communications cannot establish stop.
Operator controls must remain visible while stop/release are unresolved. The
application must not terminate the bridge or discard the session in that state.

Reachy: old source recovery can restart/setup the robot, and cancellation of its
pose task is not physical-stop evidence. Do not import those behaviors implicitly.
Identify the actual model, supported joint API, telemetry units, control mode and
stop primitive before implementing the live bridge. No stiffness or neutral-pose
change is an implicit connect/stop operation.

Spot: select SDK against actual robot software; authenticate, read identity/state,
establish time sync and explicitly acquire ownership without forcibly taking it.
Independent E-stop readiness and ownership keepalive loss must gate motion.
Command acceptance and feedback are separate. The documented freeze command
does not maintain balance, so it must not be substituted for a verified stop.
No automatic power-on, stand, walk or release is part of connection.

Primary references inspected (not dependency pins):
[SDK setup](https://dev.bostondynamics.com/docs/python/quickstart),
[command API](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/robot_command.html),
[E-stop](https://dev.bostondynamics.com/docs/concepts/estop_service).
No SDK installed or vendored by this preparation step.

## Remaining acceptance

Live connection/readback, robot-specific readiness, transport, stop verification,
operator UI and bridge packaging remain open for both adapters. H1 preparation
records are in [H1_PREPARATION.md](../testing/H1_PREPARATION.md). They are gated
worksheets, not executable live-test instructions until those missing pieces exist.
Continue independent P03 software work while hardware details remain unavailable.
