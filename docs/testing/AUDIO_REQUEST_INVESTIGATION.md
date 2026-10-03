# Audio request timeout investigation — 2026-09-28

The historical 30-second speech failures are real, but their original network or
provider cause remains unproven. Removing Unity's development listener did not
remove every timeout. There is no evidence that pressing Windows Allow slowly was
the sole cause, nor evidence supporting a firewall exception or a longer timeout.

## Reproduction and fixes

Added explicit, fixed-input `python tools/task.py audio-diagnostics` to the normal
packaged player. It measures response headers, first audio bytes, total request
time, byte count, HTTP status and failure phase. No key, headers, transcript or
audio payload is recorded. It performs four sequential TTS requests without
microphone capture, playback or a robot session. Normal app startup does not run it.

The first diagnostic-only build produced all four samples in 1.05–2.25 seconds;
the normal full speech acceptance also passed 4/4 before changing timeout behavior.
This establishes intermittent behavior, not a root-cause diagnosis or permanent
service reliability. No connection-reuse workaround, model change, retry or timeout
increase was justified by these observations.

Inspection did identify an independent timeout gap: HttpClient's timeout with
ResponseHeadersRead ends when headers arrive. The audio provider now uses one
30-second linked cancellation deadline across headers and body. Caller cancellation
remains distinguishable from timeout. Session speech owns a cancellable operation,
cancels it when abandoning failed synthesis and releases it after playback. A failed
announcement still blocks motion; STOP and session switching still invalidate work.
Sanitized speech failure codes now survive into the UI and synthetic test records.

Injected tests cover a stalled response before headers and during body download,
each with timeout and caller cancellation. They check classification, phase, exactly
one request (no retry), and release of the timed-out body. Existing speech gating,
STOP, late-result and output-endpoint tests remain part of the core suite.

The unrelated live-text failure (Reachy context-completed-report returned Refuse)
had no retained response prose in its original run. Reachy profile v8 clarifies
that reporting a verified simulated outcome is Talk, with no action, and that
"do not repeat" is not a request to repeat. Rejection/failure must still be reported
truthfully. Final live acceptance saves only the fixed synthetic review corpus.

## Evidence and limits

See AUDIO_REQUEST_INVESTIGATION_EVIDENCE.json for exact artifact, final outcomes,
source hashes and any promotion. Earlier attempts remain in P07_SPOT_ROUTES_EVIDENCE.json
and NETWORK_PERMISSIONS_EVIDENCE.json; a later pass does not erase them.
Raw developer logs are ignored under `test-results/audio-investigation/`.
Human microphone, acoustic quality, participant and physical robot acceptance are
not established by these synthetic tests. Physical Reachy and Spot gates stay separate.

References: [Microsoft HttpCompletionOption timeout scope](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpcompletionoption),
[OpenAI speech streaming and PCM format](https://developers.openai.com/api/docs/guides/text-to-speech).
