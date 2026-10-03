# P06 English speech — software preview milestone

**Subsequent owner acceptance (2026-09-25):** all outstanding user-facing P06 checks
are now reported functional. [Acceptance record](P06_USER_ACCEPTANCE.md) supersedes
the pending operator-test status below; implementation and earlier evidence remain
historical records. This is functional acceptance, not new measured error rates.

2026-09-25. Scope: both simulated modules, English (owner choice), existing saved
OpenAI key, gpt-4o-mini dialogue, gpt-4o-mini-transcribe STT, gpt-4o-mini-tts / coral
TTS. P06 remains open. [Architecture and limits](../architecture/SESSION_SPEECH.md).

## Implemented

Explicit voice enable per session, microphone selection, Record / Finish & send /
Discard, bounded RAM-only recording, no-sample/silence/length checks, STT, normal
validated dialogue, AI voice playback, and pre-motion speech completion gate.
Operator STOP cancels all session audio/network work; late results cannot restart
it. No automatic microphone capture, transcript log or preference/key mutation.
At the 15-second limit the recording is discarded rather than automatically sent.

## Tests

`python tools/task.py build windows` runs core tests before packaging. SpeechChecks
covers WAV/PCM framing, malformed PCM, audio request shapes, cancellation before
HTTP, sanitized 401/no retry, blank/oversized transcript rejection, both adapters'
announcement waiting/completion/failure and terminal speech, stop during deferred
playback, and late transcription after stop. Real microphone device enumeration
is allowed, but no regression starts recording or makes real API calls.

`python tools/task.py speech-acceptance` explicitly uses the normal saved key in
Unity, generates fixed synthetic English commands, transcribes them and exercises
the live model/validator/adapter and Unity playback on each robot. It additionally
submits synthetic spoken stop to each fresh session. Reports contain metadata,
aggregate timing, device count and states, never raw speech/text/key. Synthetic
screenshots stay ignored. Artifact hash is checked before and after the run.
No microphone is activated by this command. A passing playback task is not an
independent listening check. Timings include input synthesis, STT, model, response
synthesis/playback and motion; they are not individual stage latencies.

An initial build exposed Unity Mono MultipartContent double-disposal; the request
now owns the form once. Subsequent core tests pass. An initial candidate's 4/4
synthetic live cases passed; final-build records are listed in the handoff below.

## Operator test (still pending; run on both Reachy and Spot)

1. Open Desktop Robot Hub - Latest Build. Select robot and application. In Settings,
   select OpenAI live and save provider/model if not already selected; keep Simulation.
2. Start local simulation. Scroll to Enable voice for this session. The key already
   saved in-app is reused. Choose the intended microphone from the list. Configure
   the Windows default output device and its volume before the test.
3. Choose Record a turn. Say "Show the elbow preview" for Reachy or "Go right" for
   Spot, then Finish & send audio within 15 seconds. Check Heard text, audible
   announcement before motion, actual simulation completion and spoken feedback.
4. After completion record "Stop" and submit. Verify stopped session and no restart.
   Use operator STOP during a separate synthesis/playback/motion attempt; it must
   interrupt immediately. Spoken stop while busy is not supported in this preview.
5. Check Discard and silent/short recording: no request/action. Check unavailable
   microphone and selected-device removal, muted/missing output, network loss and
   end/switch during input/response. Document what was actually heard and recognized.
6. Repeat on the other module. Record endpoint/language, misrecognitions, stage
   timings and pass/fail separately. Do not include identifying recordings in Git.

## Still open for full P06

Actual microphone capture and human listening on both branches; recognition quality
and acoustic/self-trigger checks; spoken interruption during processing/speaking/
motion; independent output-device routing; per-stage timing; device-loss and output
failure qualification on real endpoints. All physical H1/H2 and later exercise
catalog gates also remain open. No participant or health evaluation performed.

## Final build and handoff

Artifact `c24e6a06aa0ecdd4d556bf222f6a401d826ae64d53ce9d7275362524c198ffe6`. Source base
8c0fe81c11b83e58632b978d133d0751042ce45d plus working changes.
Final synthetic live speech acceptance: 4/4 PASS. Reachy action pipeline 17.205 s,
spoken-stop clip 1.413 s; Spot action pipeline 14.406 s, spoken-stop clip 1.093 s.
These are aggregate synthetic test times, not human recognition or stage latency.
Three microphone devices were enumerated; none was activated by automated tests.

Final build/core, credentials, integration, shell smoke and both explicit robot/app
simulation suites PASS. Conflicting --speech-acceptance / --hub-smoke flags exit 1
before credential loading. Python compilation and diff check PASS. Both rendered
voice views inspected; no native click-through or human listening test claimed.
[Portable evidence](P06_SPEECH_EVIDENCE.json) records the exact artifact, models,
commands, results, screenshot hashes and the earlier passing candidate separately.

All 199 manifest files verified before/after promotion. Previous tested build kept
at builds/latest/windows-previous-20260925-060259. Desktop shortcut target, empty
arguments, working directory and referenced paths verified; normal shortcut launch
produced responsive Robot Hub PID 45628 at the stable path. App left open. Saved
key/preferences, manuscript and original plans unchanged. No commit or push.

## Subsequent user observation and listener work

Owner reports a successful-looking real microphone trial on Reachy. Spot and
specific failure/latency conditions were not reported. Treat this as Reachy-only
user evidence, separate from automated synthetic tests. New optional local STOP
listener and stage-timing work supersede the initial limitations where indicated:
[P06_STOP_LISTENER.md](P06_STOP_LISTENER.md). Native listener acoustic tests remain open.
