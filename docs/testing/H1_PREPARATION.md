# Separate H1 preparation records

Status: NOT RUN. No live adapter or operator controls yet. Do not execute physical
trials from this worksheet until the robot-specific connection/command/stop
implementation and exact operator procedure have been reviewed and recorded.
The current executable only supports local simulation.

## H1-R — Reachy

Fill before enabling hardware:

| Required item | Value / evidence |
| --- | --- |
| Operator and date | pending |
| Actual model / serial / firmware | pending |
| SDK/API version and dependency/license audit | pending |
| Endpoint and authentication source (no secrets here) | pending |
| Joint name, telemetry units and known starting pose | pending |
| Reviewed preset, numeric range, rate and timeout | pending |
| Freshness threshold and completion criteria | pending |
| Stop primitive and fresh stopped-state evidence | pending |
| Independent emergency procedure and safe disconnection | pending |
| Hub artifact hash / profile revision | pending |

Once the above and adapter acceptance are complete, the separate supervised
trial must verify identity and readback before any movement; perform the selected
small motion; compare observed motion and fresh telemetry; run a separate
mid-motion stop trial; verify no late command restarts movement; and release only
after the defined stopped-state evidence. Record each outcome, including failure
and uncertainty, in EVIDENCE_TEMPLATE.md. Do not reuse simulation bounds.

## H1-S — Spot

| Required item | Value / evidence |
| --- | --- |
| Operator and date | pending |
| Serial / software / compatible SDK version | pending |
| Dependency/license audit and authenticated endpoint | pending |
| Time-sync acceptance and state freshness | pending |
| Lease/keepalive lifecycle and loss procedure | pending |
| Independent E-stop arrangement and operator check | pending |
| Cleared test area and supported starting state | pending |
| Reviewed stand/body preset, units, bounds and timeout | pending |
| Command completion and stop-feedback criteria | pending |
| Safe end posture and lease-release procedure | pending |
| Hub artifact hash / profile revision | pending |

After adapter/procedure readiness, verify identity, authentication, telemetry,
time sync, ownership and independent emergency readiness before motion. Under
the operator, test stand and one small supported body change separately; compare
actual motion and fresh command/state feedback; test the established stop and
ownership-loss procedure; confirm the safe end state before releasing control.
Walking, routes and push-up routines are outside this first trial.

Keep H1-R and H1-S evidence separate. A successful RPC, test-double result or
visual simulation never passes these gates. Missing robot access leaves H1
pending and does not block independent simulation/lifecycle development.
