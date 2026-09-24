# Test and milestone evidence template

Copy into a dated sanitized evidence record when an actual test runs. This template is not a test result.

- Package / requirement IDs:
- Robot ID / application ID / session generation:
- Date / tester / on-site operator for hardware:
- Source revision or local checkpoint / build hash:
- Toolchain / provider / model / prompt / shared-package version:
- Robot backend: simulated or hardware:
- Dialogue: fixture or live; audio: text-test or microphone-and-speaker:
- Actual hardware / firmware / SDK / non-secret configuration revision:
- Preconditions / environment / calibrated limits / emergency control readiness:
- Exact command or manual procedure:
- Expected behavior and predeclared acceptance criterion:
- Actual observations / telemetry / timings / sanitized evidence paths:
- Result per criterion: PASS / FAIL / NOT RUN (reason):
- Stop: utterance-to-recognition, accepted-stop-to-dispatch, observed cessation; distinguish these measurements:
- Recovery / outstanding issues / features disabled:
- Next required software or physical regression:

For H1 record identity and fresh state, commanded versus observed small motion, completion and interruption, no queued restart and safe disconnect. A ping or RPC acknowledgement alone is insufficient. For H2 include each enabled motion/route, full scenario and failure/recovery behavior. Never perform disruptive failure injection on hardware without the operator's prepared safe procedure.

For user-study evidence use approved participant codes, actual task outcomes and build IDs; keep consent and identifying media outside the repository under the agreed storage/retention plan.

For shared releases, record one build hash and separate results for each module/backend. Include catalog selection, active-session switching, late-response rejection and failed-cleanup behavior.
