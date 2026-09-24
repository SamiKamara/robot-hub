# Local dialogue fixture and P04 software acceptance

2026-09-24. The simulation screen accepts two fixed text inputs: demo and stop.
Other text is refused; this is not natural-language understanding, a trainer
persona, a model response, speech recognition or synthesized audio.

Demo creates a fresh request, simulates 0.4 seconds of processing, displays a
text-only pre-motion announcement for 0.5 seconds, serializes a contextual JSON
proposal, queues it, validates/parses it and dispatches through CommandGateway.
Reachy uses elbow-preset; Spot moves to RIGHT. Completion text is based on the
matching adapter result, never the processing timer. Concurrent demo requests
are refused. Session replacement resets the fixture and its input field.

Stop text is matched exactly (case-insensitive/trimmed) and calls PriorityStop;
it bypasses processing/announcement/result queues. The gateway cancellation token
clears pending JSON, cancels the fixture and closes its inbox. Operator STOP and
session shutdown use the same token. No late work resumes after cancellation.
The announcement is text-only: actual TTS playback/recognition/provider cancellation
must be tested in P05/P06 when those systems exist.

Both robots pass deterministic completion, unsupported-input and cancellation
cases at processing, announcement and motion stages. Packaged simulation suites
also run the real Update-driven text-to-JSON-to-motion path, capture the screen,
stop it and verify pose retention. Build and expanded integration regression pass.
The visible Spot fixture screen was inspected for readable status and fixed STOP.

P04 shared software infrastructure is complete for implemented simulation and
fixture services: versioned proposals/results, strict schema/JSON validation,
scoped capabilities, idempotent IDs, bounded sanitized records, cancellation and
truthful feedback. This is not acceptance of unqualified live model/audio behavior,
physical stop, or final trainer motion/routine catalogs. Those remain their own
later packages and must reuse/retest this boundary. P05 profiles, local corpus and provider seam are implemented with offline tests;
see ../status/CURRENT.md for persistent credentials and remaining P05 acceptance.
A fixed script cannot establish live-provider acceptance.
