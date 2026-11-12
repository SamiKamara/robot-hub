# Spot: short motion without the trainer grid gate

## Result and scope

On 12 November 2026, one actual lateral SDK goal completed with measured arrival,
verified safe power-off and acknowledged lease release. The owner independently
confirmed that the short leftward movement and final lowering looked normal.
The goal was 0.40 m left with nominal per-axis velocity limit 0.05 m/s. Measured
lateral displacement was 0.366 m, net displacement 0.366 m and the sum of distances
between 45 odometry samples was 0.449 m. These are robot telemetry, not external
metrology or a measured mechanical speed/stop guarantee.

This was a **separate local diagnostic using the published Hub Python bridge**,
not the Unity trainer's station-discovery/action flow. The inactive Hub was closed
before acquisition. It did not qualify LEFT/CENTER adaptation, blocked-side
behavior, the managed STOP-poll repair, full H2-S or participant use. No production
code, build, saved profile or normal unknown-cell policy changed.

## Authorization and bounds

The owner requested allowing unknown cells for this blind test, clarified slow
movement of at most one metre, and confirmed a clear area and readiness to use
independent physical cutoff. This one-off exception to normal observed-space
admission is not a new trainer default.

- One 0.40 m left goal relative to the initial measured heading; no return,
  extension, replanning or navigation retry.
- Existing `TrainerSDK.navigate`: x/y limit 0.05 m/s per axis, native body/foot/
  terrain avoidance retained, stairs prohibited, degraded perception disallowed.
  This request does not bound instantaneous body velocities during stepping.
- Robot-side expiry 10 s. Diagnostic abort thresholds: sampled path 0.65 m,
  lateral displacement outside [-0.10, 0.60] m, forward deviation above 0.20 m
  or heading deviation above 0.25 rad. These are not certified physical boundaries.
- Same reviewed serial/version, supported pose, time sync, independent emergency
  arrangement, non-takeover lease and advancing state. One-second freshness remains.
- Arrival requires native feedback plus measured distance within 0.06 m, heading
  within 0.15 rad and three distinct low-velocity samples. Early native `AT_GOAL`
  feedback alone did not complete the test.
- Existing safe-power-off, distinct motor-off measurements and release ACK.
  Cleanup cannot abandon an owned session on a timer.

The test bypassed the **whole supplemental trainer local-grid gate** for this one
motion. It did not relabel cells or change robot perception. Native avoidance
remained active; this result does not establish that unknown space is generally
safe or that the current trainer footprint/coverage predicate is correct.

## Actual attempts

Times: Europe/Helsinki. Endpoint `10.63.53.6`; serial `spot-BD-21510010`, robot
5.2.1, SDK 5.2.0. All three sessions verified safing and acknowledged release.

| Attempt | Observation | Navigation |
| --- | --- | --- |
| 12:54:53–12:55:07 | Motor startup completed; standard-stand feedback check failed. First release recheck refused, then fresh safing verified again. | None |
| 12:55:58–12:56:10 | Instrumentation found PROCESSING stand feedback with age **-0.000627 s**, rejected by the nonnegative-age gate. | None |
| 12:57:42–12:58:04 | Local wrapper waited for a near-future reply to age. Stand completed, one left goal dispatched and measured arrival confirmed. | One |

Successful navigation: 12:57:49.455–12:57:58.326. Lateral displacement 0.365959 m,
forward drift 0.014828 m, sampled path 0.449231 m, maximum pose-sample age
0.119664 s. StopVerified at 12:58:04.365; release at 12:58:04.476. No navigation
retry or independent cutoff activation was required/reported. The owner confirmed
normal visible movement and lowering.

## Posture and clock findings

Fresh checks of the 0.60 m current footprint before power and **after completed
standard stand** both reported unknown `obstacle_distance` cells. Ground posture
alone does not explain this run's refusal. The unknown-cell cause remains open:
investigate intended grid coverage, self-occlusion, footprint and frame/projection
before changing normal trainer admission.

The SDK estimates clock offset ([vendor explanation](https://dev.bostondynamics.com/docs/concepts/base_services.html#time-sync),
[pinned endpoint implementation](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/python/bosdyn-client/src/bosdyn/client/time_sync.py)).
Small negative feedback ages are consistent with estimation error; the full cause
is not proven. The local diagnostic requests waiting for the **same received
reply** only when original age is between -10 ms and zero, then adds actual
monotonic elapsed time. No clipping to zero or freshness increase. Larger future
offsets, stale and nonfinite ages retain their failures. Windows scheduling can
exceed the requested at-most-11 ms wait; the full elapsed time is counted.

This wait exists only in the ignored diagnostic wrapper. The published bridge
can still reject tiny negative age: **HW-S-CLOCK-010**, a production fix/review
task distinct from authentication timeout and stale telemetry.

## Software and local evidence

Workdir: `C:/Users/samin/Desktop/Gradu/robot-hub`. Unchanged artifact:
`22e261cad16512a845c7bc630e34431ac52bb5664a1b86199263e2e8fe3cf8ec`.
The helper imports `spot_bridge.py` and `spot_trainer_sdk.py` directly from
`builds/latest/windows/HardwareBridges/`, without patching them. Protected saved
credentials were used in memory through stdin; no secrets in output/arguments/files.

Ignored local directory: `test-results/spot-short-motion-20261112/`:

- `run_trial.py`: explicit `--execute-short-trial`; otherwise read-only. A local
  `STOP` file cancels preparation/travel between bounded RPCs.
- `test_trial.py`: nine offline checks pass: read-only default, one bounded goal,
  failed authentication, stale readiness, native refusal, measured envelope,
  speed/expiry budget, actual elapsed-time aging and retained invalid-age failure.
- Traces `20261112T105452Z.jsonl`, `20261112T105557Z.jsonl`,
  `20261112T105741Z.jsonl`; successful generation
  `ba9383cdaec74681a8ec7bb65f4d8e1d`.
- `summary.json`: terminal events, measurements and SHA-256 of traces/helpers.

Commands, with saved connection/profile supplied on stdin:

```text
<spot-runtime-python> -B test-results/spot-short-motion-20261112/test_trial.py -q
<spot-runtime-python> -B test-results/spot-short-motion-20261112/run_trial.py --bridges builds/latest/windows/HardwareBridges --execute-short-trial
```

No Unity rebuild needed. Existing complete build/Desktop shortcut retained;
ordinary Hub startup reopened without a robot session after cleanup. No commit,
push, manuscript edit or study-acceptance change.

Final handoff: all 167 files match each complete build manifest; shortcut target,
empty arguments, working directory and paths checked. Ordinary shortcut launch
showed the responsive robot selector without a session. Closed that extra fresh
window while leaving the owner's separately opened Hub intact. No test/bridge
Python process remained. Nine offline checks and `git diff --check` passed.
