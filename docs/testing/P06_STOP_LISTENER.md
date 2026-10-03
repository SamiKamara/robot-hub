# P06 optional local STOP listener and stage timing — 2026-09-25

**Subsequent owner acceptance (2026-09-25):** all outstanding user-facing P06 checks
are now reported functional. [Acceptance record](P06_USER_ACCEPTANCE.md) supersedes
the pending operator-test status below; implementation and earlier evidence remain
historical records. This is functional acceptance, not new measured error rates.

The owner reports testing the previous voice build with a real microphone on
Reachy and says it seemed to work well. This is user-reported functional evidence
for Reachy, not a measured recognition/latency study, a Spot result, or validation
of the new local listener. Previous tested artifact: c24e6a06aa0ecdd4d556bf222f6a401d826ae64d53ce9d7275362524c198ffe6.

## Implemented

An optional Unity Windows KeywordRecognizer listens for the single keyword stop
independently of OpenAI, turn recording, processing, playback and motion. It starts
only when the user confirms headphones and presses Enable local STOP listening.
Turning off the headphone confirmation disables it. It is off in every new session.
Windows chooses its speech input/language, which may differ from the Unity recording
microphone; UI explicitly identifies this distinction and English Windows support.
No automated test starts the native listener or captures microphone audio.

Recognition callbacks only latch a monotonic timestamp; session-owned main-thread
Tick dispatches gateway STOP before the next simulation tick. Stop cancels capture,
requests, playback and old commands. Cancellation unregisters/disposes recognition;
late callbacks cannot affect a closed session. Unexpected loss of an enabled
recognizer stops the session. Startup failure is visible; operator STOP remains.

Headphones reduce the chance of hearing the application's own TTS. This is an
operator precondition, not measured acoustic echo cancellation or proof against
false recognition. Do not enable on loudspeaker output. Recognition can miss or
misinterpret speech; the new native path has not yet been acoustically qualified.

AudioSettings device-change notification now stops the active voice session instead
of continuing after an output configuration change. Independent output selection
is still pending; output remains Windows default. Last STT, model, TTS and playback
times are displayed and recorded by synthetic acceptance. Values describe the last
completed stage (TTS/playback usually terminal feedback), not sums across all speech.
Model timing includes dialogue polling; these are application observations.

## Checks

SpeechChecks injects keyword events and recognizer loss during Processing,
Announcing (deferred playback) and Acting for both robots (12 combinations), then
delivers late callbacks and advances the simulator to verify no restart/movement.
Existing deferred speech/STT tests, bounded audio HTTP checks and session tests also
run. This qualifies the event-to-cancellation software path, not native recognition.
The explicit speech-acceptance command exercises the existing cloud audio/model/
motion/playback path with fixed synthetic input and records new stage timings.

## Next operator test

1. Use headphones and configure Windows English speech recognition/input. Start an
   OpenAI live simulation, enable voice, confirm headphones and enable local STOP.
2. Check the status actually says listening; unsupported/failed startup is not success.
3. Say stop during a separate model response, spoken announcement and active motion.
   Verify voice and motion halt, session ends and no delayed result restarts it.
4. Test disabling, switching sessions and reconnecting devices; verify the next
   session is not listening until explicitly enabled. Check own audio does not trigger
   the listener and record false/missed recognition separately.
5. Repeat on Reachy and Spot. Spot's ordinary microphone trial also remains pending.

Do not close P06 until actual native recognition, both branches, acoustic behavior,
output routing and device failures are qualified. All robot hardware gates remain open.

References checked: [Unity KeywordRecognizer](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Windows.Speech.KeywordRecognizer.html)
and [PhraseRecognitionSystem](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Windows.Speech.PhraseRecognitionSystem.html).

## Observed synthetic recognition failure

An intermediate candidate (c66c3337b494d28cf2be1a9a49cad8bdd9870054f626695078e0ab944a8cfca5)
passed both motion cases and Reachy stop, but the generated Spot stop clip left the
dialogue Completed rather than Cancelled (3/4). The old report did not retain the
transcript/action, so the precise cause is unknown. The failed record is preserved
as stop-stage-initial-failure.json. Failure-only fixed-synthetic transcript/feedback
diagnostics and action/failure metadata were added; no normal conversation logging.
This is separate from the local keyword path and demonstrates why a cloud-recognized
stop cannot replace immediate operator stop. Later passes do not erase this failure.

## Final handoff

Final artifact `fc8e3600fd03e1122e442c9f9bd8f56e1b7e9f781952035f15d101142c90f278`: build/core and all five packaged regressions PASS; synthetic speech 4/4 PASS. Earlier diagnostic candidate passed 4/4 twice. These do not erase the earlier failure or qualify native acoustic recognition. All 199 manifest files and the complete file set verified after promotion; previous stable retained, desktop shortcut verified and launched responsive. See [structured evidence](P06_STOP_LISTENER_EVIDENCE.json).
