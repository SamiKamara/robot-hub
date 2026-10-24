# Spot pitch trace analysis and other H1 results — 2026-10-22

**Recorded hardware telemetry confirms two small pitch changes toward the +2°
target.** The owner could not confidently see them by eye. These are distinct
findings: measured body pitch changed; visual recognition remains uncertain.
The owner also explicitly reports that all other open H1 tests were performed
and passed. This updates the earlier preparation-only records.

## Measured pitch results

All times below are **Europe/Helsinki (UTC+03 on 22 October 2026)**. The source
JSONL timestamps are UTC. Times refer to application trace reception/request
events; they are not separately instrumented physical latency measurements.

| First pitch request in session | Pitch before request | Maximum measured pitch before next command | Hub Completed after request | Pitch at the Completed event |
| --- | --- | --- | --- | --- |
| 13:23:12.669 | +0.061° | +1.847° | 4.945 s | +1.664° |
| 13:24:22.771 | +0.048° | +1.880° | 4.544 s | +1.511° |

The change was about **1.79° / 1.83°** relative to each initial measured angle.
The configured target was +2° at 0.4°/s with a **±0.5° completion tolerance**.
Accordingly, the bridge could report completion within 1.5–2.5°, provided SDK
standing feedback, freshness and newer measured-state conditions also passed.
The measured angles continued toward roughly 1.85–1.88° afterward. `Completed`
does not mean exactly 2.000° or a visually large movement.

Both logs record explicit acquisition, motor startup and completed standard
stand before pitch. The first requests were accepted and then completed, with
45 and 104 state samples respectively before the next pitch request. No simulator
data was used: the trace artifact is the promoted hardware build and the bridge
reads measured body pitch from Spot's robot-state frame transform.

## Why repeated clicks produced little additional visible motion

`h1-pitch-2deg` is an **absolute pitch target**, not a +2° increment or a repeated
back-and-forth routine. After the first movement, the robot was already around
1.84–1.88°. Further clicks requested the same target, with much smaller remaining
displacement and shorter command duration. In these two logs there was no separate
standard-stand/neutral-return request between the repeated pitch requests.

Eight pitch requests are recorded across the two sessions. Seven have a Completed
result; the fourth request in the first session was accepted but had no completion
before a subsequent error and STOP. Repeated near-target completion is not evidence
of an additional two degrees of travel per click.

## Errors after repeated requests

| Session | Poll error time | STOP request | StopVerified | Released / Completed |
| --- | --- | --- | --- | --- |
| `5da0d812…` | 13:23:31.124 | 13:23:31.125 | 13:23:36.669 | 13:23:55.235 |
| `2449241b…` | 13:24:47.693 | 13:24:47.694 | 13:24:53.227 | 13:24:53.377 |

The owner clarified that these were probably associated with repeated pitch-button
presses while pitch had occurred/was occurring, rather than deliberate injected
faults. The trace confirms the ordering, **not the exact SDK exception or causal
mechanism**. Both errors occur while processing a poll, without a command request
ID on the error. This logger deliberately omits raw messages, and the bridge's
operational error is generic. Do not claim a specific timeout, invalid-trajectory
error, duplicate in-flight dispatch or lease loss from these records alone.

Both sessions subsequently record verified SDK/state safing and acknowledged
release. The unplanned poll failures remain **HW-S-PITCH-006** for diagnosis,
separate from the first successful measured pitch movements and the owner's
passed fault tests. The near-target repeat handling and sanitized operation/error
diagnostics are candidates for the next correction; neither was changed here.

## Other H1 tests: owner-reported passes

The owner states: “muut avoimet h1 testit btw ovat jo läpäisseet. testasin ne.”
Record the prepared remaining non-pitch tests as **passed by owner report**:
separate mid-motion STOP, read-only/owned-motors-off network loss and recovery,
lease check-in interruption and manual independent radio cutoff. No per-case
timing or extra physical observations were supplied; do not invent them.

One trace also directly supports the dedicated lease-interruption case:
`eb01051033904643aee4cf0b7ab3273d.jsonl` records test_lease_loss at 13:13:52.565,
StopVerified at 13:13:53.243 and release completion at 13:14:12.470. The prepared
test intentionally emits a failure; this is distinct from the later unplanned
poll errors following pitch repeats.

Normal stand/pitch/STOP/release now has actual trace evidence, and other required
tests have the owner's explicit pass report. Keep those completed subtests checked.
Final H1-S package closure remains open for the unplanned repeat/poll failure review;
do not reset successful tests or present this as full trainer/H2 acceptance.
Reachy physical gates, P09/H2-S and study qualification are unchanged.

## Source logs and preserved analysis

- `C:/Users/samin/AppData/Local/RobotHub/H1/5da0d812b99049888ec40bff1436fc11.jsonl`
- `C:/Users/samin/AppData/Local/RobotHub/H1/2449241b74204abfb4abcbce47649c23.jsonl`
- Frozen copies, SHA-256 provenance, parsed results and per-sample CSV:
  `robot-hub/test-results/spot-pitch-analysis-20261022/analysis.json` and
  `pitch-samples.csv`.
- Whole artifact:
  `fca501a175fc34a6b3a236f2528d00d5f85128d6f97552c7d47e7cda76bb25f6`.
- Serial `spot-BD-21510010`, robot 5.2.1 / SDK 5.2.0; exact prepared profile is
  present in each trace header. All inspected rows match the artifact hash.

Analysis used the existing local files and current source only. It contacted no
robot, clicked no controls and changed no target, profile, source runtime, build,
shortcut, credential or network setting. No new physical trial, commit or push.
