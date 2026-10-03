# Separate H1 preparation records

Status: Robot Hub H1-R/H1-S NOT RUN. Operator hardware views and SDK bridges
are now implemented and tested offline. Install the isolated runtime using
[SETUP.md](../../bridges/SETUP.md); explicit read-only discovery may fill the
identity/state blanks. Motion requires every actual reviewed profile/procedure
field below. See [Reachy procedure](H1_REACHY_OPERATOR.md) and Spot operator notes.
The tested build does not provide a qualified physical trainer.

Updated 2026-10-03 with the [owner-reported visit](LAB_VISIT_REPORTED_2026-10-03.md).
Old Reachy application testing and guided Spot tablet control have occurred.
The owner reports readiness and may be the on-site test operator under the lab's
rules; no second instructor is required solely by the pre-visit assumption.
Actual Hub command/telemetry/stop outcomes still require this separate procedure.
Observed fields below are preparation data, not passed H1 criteria. Exact visit
date was not supplied; the report date is not a fabricated H1 run date.

## H1-R — Reachy

Fill before enabling hardware:

| Required item | Value / evidence |
| --- | --- |
| Operator and date | Owner ready for a prepared test; H1 date pending |
| Actual model / serial / firmware | pending |
| SDK/API version and dependency/license audit | pending |
| Endpoint and authentication source (no secrets here) | Own-Wi-Fi host 192.168.1.118 reported; exact SDK service/port/auth and identity pending |
| Joint name, telemetry units and known starting pose | pending |
| Reviewed preset, numeric range, rate and timeout | pending |
| Freshness threshold and completion criteria | pending |
| Stop primitive and fresh stopped-state evidence | pending |
| Independent emergency procedure and safe disconnection | pending |
| Hub artifact hash / profile revision | Read tested build hash from artifact.json; actual profile revision pending |

Once the above and adapter acceptance are complete, the separate supervised
trial must verify identity and readback before any movement; perform the selected
small motion; compare observed motion and fresh telemetry; run a separate
mid-motion stop trial; verify no late command restarts movement; and release only
after the defined stopped-state evidence. Record each outcome, including failure
and uncertainty, in EVIDENCE_TEMPLATE.md. Do not reuse simulation bounds.

## H1-S — Spot

| Required item | Value / evidence |
| --- | --- |
| Operator and date | Owner practiced tablet control with experienced-user guidance; H1 date pending |
| Serial / software / compatible SDK version | pending |
| Dependency/license audit and authenticated endpoint | Own-Wi-Fi management address 192.168.80.3 reported; SDK authentication/version/license pending |
| Time-sync acceptance and state freshness | pending |
| Lease/keepalive lifecycle and loss procedure | pending |
| Independent E-stop arrangement and operator check | Pending for SDK control; tablet STOP must not be assumed independent while SDK owns lease |
| Cleared test area and supported starting state | pending |
| Reviewed stand/body preset, units, bounds and timeout | pending |
| Command completion and stop-feedback criteria | pending |
| Safe end posture and lease-release procedure | pending |
| Hub artifact hash / profile revision | Read tested build hash from artifact.json; actual profile revision pending |

After adapter/procedure readiness, verify identity, authentication, telemetry,
time sync, ownership and independent emergency readiness before motion. Under
the operator, test stand and one small supported body change separately; compare
actual motion and fresh command/state feedback; test the established stop and
ownership-loss procedure; confirm the safe end state before releasing control.
Walking, routes and push-up routines are outside this first trial.

Keep H1-R and H1-S evidence separate. A successful RPC, test-double result or
visual simulation never passes these gates. Missing robot access leaves H1
pending and does not block independent simulation/lifecycle development.
