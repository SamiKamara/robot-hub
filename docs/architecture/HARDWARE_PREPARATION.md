# Hardware operator preparation

Scope note 2026-10-25: this document describes the current narrow H1 diagnostic
implementation. Its separate Acquire/Power/Stand controls and manual initial
profile preparation are not the intended complete-trainer workflow. P09 uses
[a one-action prepared startup and automated cleanup](P09_HARDWARE_TRAINER.md),
with saved-profile reuse and automatic checks. Full Reachy development need not
wait for current-Hub H1-R; Spot additionally requires native obstacle avoidance
and bounded station adaptation. These are planned P09 behaviors, not implemented
by this documentation update.

2026-10-22 current: the owner reports successful physical Spot motor/stand/STOP/
shutdown/release. The remaining pitch and failure trial controls are software-tested
and promoted; [procedure/evidence](../testing/SPOT_H1_REMAINING_READY_2026-10-22.md).
The proposed pitch draft clears review and does not claim calibrated mechanical
limits. Native confirmed stand gates pitch. The intentional lease interruption
requires a fresh owned, settled motor-off session with no actuator delivery.
Only that no-actuation/off case can verify passive safing from distinct fresh
measurements plus final recheck and acknowledged lease return. Any possible power/
motion delivery retains the SDK safe-power-off/pending-power proof requirements.
Hardware UI sessions write only whitelisted local H1 metadata/state/results, with
no raw messages/credentials. All remaining physical criteria remain separate.

Updated 2026-10-04. Reachy and Spot now have separate narrow production SDK
bridges and an operator hardware view in the single Unity build. The managed
session uses the existing SessionCoordinator and HardwareGate. Offline software
acceptance is recorded in [P02_ADAPTER_SOFTWARE.md](../testing/P02_ADAPTER_SOFTWARE.md).
No physical robot was contacted. Actual compatibility/profiles and H1/H2 remain open.

## Connection and ownership

Provider factories remain inert. Hardware selection opens local settings;
only explicit Connect launches the selected Python bridge and contacts its endpoint.
Connect reads identity/state and performs Spot authentication/time synchronization.
It does not restart/setup Reachy, change compliance, register/configure E-stop,
acquire a Spot lease, power on, stand or move. Observed lab addresses are editable
instance data. Reachy's service port is deliberately unfilled.

Bridges use bounded JSON lines over redirected stdin/stdout, a protocol version,
session GUID, ordered state samples and correlated action/stop/release IDs.
The selected runtime path is explicit, and inactive dependencies never start.
Spot passwords use a separate CurrentUser DPAPI store outside checkout/build;
passwords enter the child via stdin, never process arguments/config/logs.
See [setup](../../bridges/SETUP.md), [Reachy API audit](../../bridges/reachy_README.md)
and the Spot bridge notes. SDK pins are tested client dependencies, not evidence
of compatibility with either actual robot.

## Motion and stopping

Unreviewed profiles allow readback only. Actual identity/API, joint units,
starting pose, numeric range/displacement/rate/timing, completion and stop
criteria must be filled and reviewed before an operator trial. The bridge
independently validates the profile against actual readback; checkboxes cannot
override missing identity, fresh telemetry, control or E-stop readiness.
Simulation catalog offsets/rest never become physical motor targets.

Reachy uses only the narrow joint/config API, one stiff selected joint and a
reviewed measured-position hold. STOP requires independent advancing sensor
timestamps, physical position/goal agreement and stable samples. No compliance,
neutral movement or service restart is implicit. The API provides generation
and joint-map fingerprint, not serial/software-version authentication; the
operator verifies the actual instance and server externally. Its unauthenticated
gRPC transport is restricted to the reviewed lab network; it is not a secure
remote-control deployment. Unknown generation or clock/timestamp disagreement
blocks motion. The actual suitability of hold remains H1-R evidence.

Spot uses the pinned SDK, fresh serial/software/state, time sync, existing
independent emergency shutdown and explicit non-force lease acquisition/keepalive.
The 2026-10-22 operator extension adds a separately reviewed **Start motors** action,
with bounded PowerService feedback and distinct fresh motor-on state. It never
stands automatically. An inverted/sideways starting pose is rejected. The existing
endpoint mode remains the default; explicit external-cutoff mode supports a reviewed
independent physical cutoff with an unchanged empty SDK endpoint list, as permitted
by the current SDK. No E-stop configuration is created or disabled. Acquisition,
motor startup and motion readiness are separate. Only stand and one
reviewed body-pitch test exist. STOP is the reviewed balance-aware safe-position
and motor-power-off command, requiring fresh SDK completion plus distinct
powered-off state/low-velocity samples. It is not freeze or a claimed certified
emergency control. Lease loss, stale state or an ambiguous RPC cannot restart motion.
STOP during motor startup retains any pending power request until terminal feedback
and subsequent fresh motor-off samples resolve late power delivery before release.

## Managed lifecycle

The hardware session owns the transport before Start. Partial startup remains
owned until cleanup. Polling continues while Closing; normal action admission
is disabled. At most one state poll is outstanding. Sensor age includes queue
dwell at the C# boundary. STOP invalidates action work before sending its own
idempotent request; no automatic movement retry is possible.

An unresolved physical stop/release retains the operator screen and ownership,
blocks replacement/normal quit and keeps STOP available. RPC acceptance or
process exit never proves physical stop after control/movement delivery was
possible. Strictly read-only cleanup is separate from physical StopVerified.
Release requires its correlated acknowledgement and process exit. Explicit
stop/release retries reuse their original IDs; repeated lifecycle polling does
not resend ambiguous motion/release automatically.

## Handoff boundary

The build packages bridge source, locks, tests and setup notes, with reproducible
external runtime setup. Relocated SDK/process-double and simulation evidence
are software results. Before live motion, follow the separate H1 worksheets and
robot-specific operator procedure, filling every device-only blank. Actual
robot/version/endpoint changes require review. Keep Reachy and Spot evidence separate.
P09 still implements the full hardware trainer/catalog/routes before H2; the
operator view has no LLM, voice, participant actions or full trainer fallback.

## P09 implementation (2026-10-25)

The complete prepared trainer is now implemented separately from the retained H1
diagnostic connection/buttons. One explicit Start hardware trainer performs the
saved-profile sequence and normal End automates verified cleanup. The provider
contains the Reachy catalog and Spot automatic CENTER/side discovery, bounded
native-avoidance routes and supported body routines. See P09_IMPLEMENTATION.md
and ../testing/P09_SOFTWARE.md. Preparation review is not per-action physical
acceptance; operator trials are available before H2, participant actions remain
gated by actual action acceptance. The earlier H1-only descriptions are history.
