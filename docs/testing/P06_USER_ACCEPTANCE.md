# P06 owner functional acceptance — 2026-09-25

The owner reports: “testasin kaikki aukiolevat minulle testattavat ja totetan ne tässä kohtaa toimiviksi”.

This accepts the outstanding operator-facing checks in the latest handoff: audible
output selection/test tone, English microphone turns on Reachy and Spot, local STOP
during processing/speech/motion, output mute/disconnection/recovery, and session/robot
switching with old playback cancellation. Coverage is interpreted from “all” and the
previous handoff; no separate detailed trial log was supplied. Do not repeatedly
request these already accepted tests merely to restate this confirmation.

Latest delivered build: `c417f9e4603e12c0134be97079ba65051205318f999cb624f326e786e7bf4475`.
The artifact association comes from conversation/delivery context, not a hash supplied
by the owner. Existing automated build, native endpoint, cloud speech and regression
evidence remains in P06_OUTPUT_ROUTING_EVIDENCE.json.

**P06 is accepted for the current local simulation preview.** This combines existing
software evidence with owner-reported functional checks. No new numeric stage/acoustic
latencies, trial counts, device inventory or recognition error rates were supplied;
existing synthetic stage measurements remain separately labelled. The earlier Spot
synthetic STOP failure is retained and this acceptance is not a reliability estimate.

Reachy and Spot physical H1/H2, robot speaker support, participant evaluation and
clean-machine release qualification remain open. Headphones/English speech support
remain operating requirements. Future regressions or materially changed behavior
justify new targeted checks; this confirmation is not acceptance of future changes.

[Structured acceptance](P06_USER_ACCEPTANCE.json) ·
[Build/software evidence](P06_OUTPUT_ROUTING_EVIDENCE.json).
