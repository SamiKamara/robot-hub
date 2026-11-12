# First Spot trainer walking trial — 2026-11-12

**Outcome: attempted, blocked during station discovery; no walking command sent.**
The owner requested the next untested real movement trial and confirmed the
physical safety arrangements. The intended bounded case was slow LEFT, then
CENTER, through the existing trainer operator path. It did not reach either leg.
This is an unsuccessful preparation case, not a walking or H2-S acceptance.

## Configuration and procedure

- Current unchanged artifact: `a08d610a91f8036d000f6e254e74e8ee20b1c42ad14736797bb209a2639f6607`.
- Spot `spot-BD-21510010`, robot `5.2.1`, SDK `5.2.0`, endpoint `10.63.53.6`.
- Spot → Exercise Trainer Software → Hardware → Local fixture → Operator trial.
  No OpenAI, microphone or speech trial was started.
- Reused the basic test's reviewed stand/power/safe-power-off identity profile.
  Saved the existing trainer draft through the normal review/save UI after
  backing up the local Spot JSON outside the repository. No numeric values were
  loosened; no per-action acceptance was granted (`accepted_actions=[]`).
- Station policy: radius 0.6 m, body clearance 0.75 m, half-width/depth 2.0/1.5 m,
  minimum/preferred leg 0.8/1.2 m, slow/max speed 0.12/0.20 m/s. These are existing
  proposed operator-trial policies, not measured manufacturer or room limits.
- Saved review digest:
  `56cfe3d472fd33dae0b9eeada47e63fb6f4d53a882ac27bee34580632ffa2247`.

Read-only SDK preflight confirmed the three required local-grid sources could
be read. The current CENTER footprint was not admitted. The explicitly started
trainer was allowed its existing standard-stand preparation before rechecking
actual settled CENTER/side space; no walking was released without that check.

## Actual Hub sequence

Times are Europe/Helsinki on 12 November 2026, from UTC trace events.

| Step | Actual result |
| --- | --- |
| Connect and non-takeover acquire | Succeeded; acquire request at 12:05:31 |
| Motor startup | Completed at 12:05:37 |
| Standard stand | Completed at 12:05:41 |
| Capture CENTER / discover stations | Rejected at 12:05:43 |
| Automatic STOP / safe power off | StopVerified at 12:05:49 |
| Automatic lease return | Acknowledged Completed at 12:05:50 |

The visible rejection was: “Fixed CENTER is blocked, unobserved or lacks
body-routine clearance. No automatic retry.” Hub returned to settings with the
failure retained. No bridge Python process remained. A later independent
read-only sample confirmed motors off. There were **zero `trainer_action`
requests**, hence no LEFT, CENTER, route-navigation or body-routine dispatch.

## Read-only diagnosis and compatibility gap

The robot advertised `terrain`, `terrain_valid`, `no_step`, `obstacle_distance`,
`fixed_obstacle_distance` and `intensity`. Required responses were successful and
fresh, approximately 0.17 s old in the later capture. Grid dimensions were
128 × 128, cell size approximately 0.03 m.

Two independent observations require resolution before another walking attempt:

1. The current decoder requires scaled `no_step` values to equal zero. Actual
   robot 5.2.1 returned `CELL_FORMAT_INT16`, RLE, scale approximately 0.001 and a
   nonzero offset (0.271318 in one capture), producing nonbinary values. This
   payload is incompatible with the implemented Boolean-value assumption. Its
   allowed/forbidden semantics must be established rather than guessed.
2. `obstacle_distance.unknown_cells` marked the sampled current footprint as
   unknown in the separate post-cleanup capture, even at its center. The same
   footprint also included invalid `terrain_valid` cells. Changing only the
   `no_step` comparison would not establish a verified free starting footprint.

These post-cleanup snapshots are diagnostic evidence, not the exact in-motion
snapshot from the earlier standing check. The generic startup error alone does
not identify which check first failed then. Neither observation proves an actual
physical obstacle or a camera fault; no such conclusion was made.

Primary reference checked: [Boston Dynamics robot-services documentation](https://dev.bostondynamics.com/docs/concepts/robot_services.html#local-grid)
describes `no_step` as Boolean, in contrast to this measured scaled payload.
[LocalGrid protocol fields](https://dev.bostondynamics.com/protos/bosdyn/api/proto_reference.html#localgrid)
define cell scale/offset and explicit unknown-cell flags. Documentation is not
proof that this particular response can be treated as free space.

No footprint/freshness/clearance limits were reduced, no unknown cells were
accepted, no native avoidance was disabled and no alternate manual-control path
was used to bypass the failed trainer admission. No new application build or
source change was made. Original basic standing evidence remains valid.

## Evidence and next step

Local Hub trace, outside Git:
`C:/Users/samin/AppData/Local/RobotHub/Trainer/d63f6fa9e5b2472392a7aa1d8896d3c6.jsonl`.
Ignored `test-results/spot-walking-20261112/` contains the parsed attempt summary,
read-only preflight, detailed footprint checks, actual protobuf grid captures
and metadata. Passwords were handled only in memory for read-only authentication;
no credentials were written to evidence or emitted as output.

A separate read-only pose observer failed its startup before collecting any
samples; it made no control/motion request and is not trajectory evidence.

Next work is HW-S-GRID-007: establish this robot's `no_step` semantics and unknown
coverage, implement/test compatible decoding and useful rejection details as
needed, then repeat the actual free-space check before LEFT → CENTER. Keep native
avoidance and refusal of unobserved space. Full H2-S and the other physical gates
remain open; the owner has not separately reported visual outcomes for this run.
