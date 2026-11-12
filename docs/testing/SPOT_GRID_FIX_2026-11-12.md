# Spot grid interpretation and cleanup polling — 2026-11-12

Subsequent 12:58 result: the owner authorized a separate slow sub-metre diagnostic
without the supplemental trainer grid gate. One SDK left goal and verified cleanup
succeeded; unknown cells persisted after standing. This adds narrow SDK evidence,
not a trainer/station/poll-regression pass. Normal policy/build unchanged.
See [subsequent test](SPOT_SHORT_MOTION_RESULT_2026-11-12.md); the attempts below
retain their original scope and chronological results.

The owner clarified that the earlier left side was probably cramped and that
the intended test included checking movement refusal. The owner then cleared
more space and requested a repair/retest. These are owner reports, not measured
clearances or a passed obstacle-response case. All body cameras were subsequently
confirmed unobstructed by the owner.

## Corrections

The root cause of the `no_step` incompatibility was our predicate and its test
fixture, not an established robot firmware regression. The pinned vendor SDK's
[actual no-step visualizer](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/python/examples/visualizer/basic_streaming_visualizer.py#L320-L348)
uses positive decoded values for steppable cells and nonpositive values for
unsafe cells. Its general prose describing a Boolean grid had been interpreted
incorrectly. The implementation and synthetic fixture now use **decoded > 0**.
Signed INT16, RLE and nonzero scale/offset are covered by regression tests.

Unscaled data follows the pinned SDK unpacker (scale zero leaves raw values
unchanged); nonfinite metadata, duplicate/mismatched grids and invalid extents
are rejected. A cached footprint cannot outlive its acquisition timestamp's
remaining freshness. No unknown cell, invalid terrain, occupied/boundary cell or
out-of-grid footprint becomes free. Native avoidance and saved numeric limits
are unchanged. CENTER/side refusals now identify the failed grid/check.

The first repaired-build trial also exposed a separate managed polling defect:
priority STOP can interrupt an outstanding poll without returning that poll's
state. The trainer retained its outstanding flag and stopped asking for the
samples needed to verify safe power-off. An explicit cleanup retry recovered it.
The final build clears that old poll wait at initial STOP and explicit retry,
allowing fresh cleanup polling. A second ordering, where the replacement poll
is also interrupted before the worker acknowledges STOP, was subsequently found
on the robot. The final repair also resumes polling at matching STOP
acknowledgements and read errors, while retaining the polling rate limit.
It still requires actual StopVerified and lease
return acknowledgements. Both robot adapters have a regression that first failed
on the old code, then passed with the repair; no fake stop/release was introduced.

## Software validation and published artifact

Commands ran in `C:/Users/samin/Desktop/Gradu/robot-hub`. Spot tests use the
managed Spot SDK 5.2.0 Python runtime; Reachy SDK tests use its separate runtime.

- Spot SDK/manual 77, trainer/profile/layout/SDK 45 and Ethernet 21 tests passed.
  Reachy SDK 35 plus its trainer SDK 3 passed: **181 Python/SDK cases** in total.
- Six added Python tests cover signed/scaled no-step values, blocked/unknown
  footprints, expiry of cached observations, unscaled data, malformed metadata
  and explicit missing-side refusal. Replaying the earlier captured grids
  offline still refuses the unknown CENTER footprint.
- Unity build includes shared contracts and both controlled simulations; the
  new interrupted-poll regression runs for both robots and passes.
- Final packaged trainer 10 cases, shell smoke and lifecycle/bridge/quit-veto
  integration passed on artifact below. The 22 packaged H1 cases also passed on
  the preceding `4c7c51e0…` build; the subsequent change affects trainer polling,
  and those 22 cases are not presented as rerun on the final artifact.
- An initial all-module Python discovery used the Spot environment for three
  Reachy SDK cases and failed on missing reachy_sdk_api. Correct robot-specific
  environments above passed. The initial new C# regression deliberately failed
  with “STOP waited forever for an interrupted poll”; before-fix evidence is kept.

Final published artifact:
`22e261cad16512a845c7bc630e34431ac52bb5664a1b86199263e2e8fe3cf8ec`,
167 manifest files. Complete candidate/stable copies were verified, the previous
`7ae8d240…` build retained at `builds/latest/windows-before-final-grid-fix-20261112-124019/`,
the intermediate `4c7c51e0…` retained at `builds/latest/windows-before-poll-fix-20261112-123057/`,
and original `a08d610a…` retained at
`builds/latest/windows-before-grid-fix-20261112-121948/`. The Desktop shortcut
target, empty arguments, working directory and referenced paths were checked;
actual normal shortcut launch is verified at each promotion. Settings/secrets were not
copied into a build. No commit or push was requested/performed.

## First repaired-build physical retest

Actual Spot `spot-BD-21510010`, robot 5.2.1 / SDK 5.2.0, endpoint `10.63.53.6`.
Trial mode was Local fixture / Operator trial, unchanged saved review digest and
no accepted participant actions. Artifact was intermediate `4c7c51e0…`.

- Power Completed 12:21:30; standard stand Completed 12:21:33 Europe/Helsinki.
- Station preparation Rejected 12:21:33 with the specific reason:
  `obstacle_distance: required footprint contains unknown cells.`
- No trainer_action/walking request was sent. A read-only observer collected
  290 pose/state samples, ending with measured STATE_OFF and 0.0232 s sample age.
- Automatic safing removed motor power, but managed verification stalled as
  described above. One explicit same-session cleanup retry recovered it:
  StopVerified and acknowledged release at 12:23:32. Two stop Failed results
  preceded the eventual StopVerified; this is not a clean automatic-cleanup pass.
- Hub returned to settings, no bridge process remained, and the original failure
  was retained. The subsequent final build contains the reproduced polling fix.

Local evidence: ignored `test-results/spot-grid-fix-20261112/`, including captured
replay, before-fix C# result/log, promotion manifests, read-only observer and
`retest-summary.json`. Real local trace:
`RobotHub/Trainer/e50aa951ea264190be671797bc735c30.jsonl` under LocalAppData.
Passwords remained in memory for read-only SDK authentication, never in evidence.

## Remaining physical observation

Unknown starting-footprint coverage remains a distinct measured refusal, not
proof of a camera fault or of an occupied LEFT target. The owner confirmed
relocation to another open CENTER with motors off. A new read-only sample there
still refused the footprint for unknown obstacle-distance cells. The subsequent
intermediate `7ae8d240…` Hub trial received a 1.88 s stale sample during power
preparation, exceeding the unchanged 1.5 s trainer criterion, so it stopped before
standing/station discovery. No walking action was sent. Measured motor-off and
verified stop/release followed an explicit retry at 12:35:21. That trial exposed
the additional pre-acknowledgement poll ordering repaired in the final candidate.

The read-only observer used in those two intermediate trials is disabled for
the final live follow-up, to avoid additional concurrent SDK traffic. A causal
link between that traffic and the stale sample has not been established.
No walking/H2-S/participant acceptance has been awarded.

## Final-build live follow-up and handoff

Final artifact `22e261ca…` was promoted and launched through the maintained
Desktop shortcut. Both complete 167-file manifests and current packaged Python
sources match; the normal UI is responsive. No observer SDK session was running
during the final actual Hub attempt.

The 12:41 follow-up failed at authentication with `rpc_timeout`, before acquire,
power, stand or station preparation. It closed automatically: ReadOnlyClosed
and acknowledged release at 12:41:12 Europe/Helsinki. No retry button was used
in this final session. Hub remains open at Hardware settings, no active session
or bridge process remains. This verifies read-only failed-start cleanup, **not
the final repair's owned/motor-on physical cleanup**. That regression remains
pending with valid telemetry; earlier explicit-retry safing results are retained.

Final actual trace:
`RobotHub/Trainer/f29e24968d5b433199b9ea1b6ed0ac18.jsonl` under LocalAppData.
The relocation attempt's trace is
`RobotHub/Trainer/6c2d73c83cea457e8543b5a1d413892d.jsonl`.
`test-results/spot-grid-fix-20261112/final-summary.json` records the terminal
events, zero trainer_action counts, current manifests and final software checks.

Next physical work requires a reliable authenticated/fresh-state path and a
justified way to establish starting support/obstacle coverage. The unknown-area
predicate was preserved; no blind initial move or inferred clear cells were
added to make a walking test pass. Resolve the perception/initial-coverage issue
before LEFT → CENTER and explicit blocked-side qualification. Neither the
owner's earlier probable cramped side nor the generic first rejection alone
constitutes acceptance of obstacle stopping.
