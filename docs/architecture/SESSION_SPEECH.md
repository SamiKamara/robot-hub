# P06 English session speech preview

Implemented 2026-09-25; owner selected English. This is a push-to-record software
milestone, not closure of P06 acoustic/interrupt/output-routing acceptance.
The original scenario/source plans and manuscript remain unchanged.

## Structure and ownership

SessionVoice belongs to a single SimulationSession and its gateway cancellation
token. It owns the microphone clip, HTTP provider, playback clip/source and transient
transcript. Construction is inert except device enumeration; the user explicitly
enables voice in an OpenAI live session and presses Record a turn. Microphone
selection is session-local and never silently falls back at recording time if the
selected device disappears. Refresh/reselection is explicit. No voice preference
is persisted, so a new session starts with voice disabled.

Use Unity 2022.3.62f3 built-in audio module 1.0.0, no sidecar or external runtime.
New direct HTTPS providers replace the old project's proposed LocalVoiceAgent
reuse for this slice: none of its Python environment, endpoint, audio code or secrets
were copied. Existing shared DPAPI credentials remain the only key source.
The shell and simulated adapters remain in one Unity project/build.

## Input

English gpt-4o-mini-transcribe via /v1/audio/transcriptions; mono PCM16 WAV in RAM.
Unity microphone capture requests 24 kHz and encodes the actual clip frequency.
Recordings shorter than 250 ms, silence/very low level (RMS < 0.003), missing samples
and device loss are rejected locally. At 15 seconds recording is discarded without
upload. Only Finish & send starts transcription; Discard never sends. The level
threshold is not a speech detector and cannot establish recognition reliability.
No raw recording, transcript or cloud payload is logged or written to disk.

Transcription JSON is bounded at 8 KiB, with nonempty text limited to 512 characters.
A bare recognized stop (case/terminal punctuation ignored) cancels locally without
an LLM call. Other transcripts use the same dialogue, memory, proposal validation
and adapter paths as typed input. Input and output are half duplex: microphone is
off while processing, speaking and moving. Text/manual motion is disabled during
capture/transcription; operator STOP remains outside these gates.

## Output and motion ordering

English gpt-4o-mini-tts, built-in coral voice, /v1/audio/speech. Request text is at
most 600 characters. Raw mono PCM16 at 24 kHz is capped at 45 seconds / 2,160,000
bytes and decoded into a transient Unity AudioClip. HTTP has a 30-second timeout,
redirects disabled, cancellation and bounded bodies; errors expose only fixed
codes/status. There are no automatic retries. A session watchdog also closes a
stalled input request; synthesis/playback errors fail the pending announcement.

FixtureDialogue accepts an ITrainerSpeech output. Talk/refusal/clarification, fixed
action announcements and actual terminal feedback are spoken. Proposed motion
waits for the announcement playback task to complete successfully before queuing.
A failed/cancelled announcement discards the pending proposal and records Failed,
never Completed. A failed final spoken report cannot undo the already executed
motion; the displayed result remains and shows a speech failure. Text-only sessions
retain their original ordering and behavior.

STOP/end/disconnect/switch cancel microphone capture, HTTP, playback and retained
transcript, and invalidate pending dialogue. Late synthesis/transcript tasks cannot
play or submit into a closed/new session. Native resource release is main-thread
owned. Completed playback means Unity finished its source, not proof a human heard
it: OS mute, disconnected speakers or acoustic problems require operator testing.

## User disclosure and current boundary

UI identifies AI-generated voice, English, Windows default output, upload on Finish
& send and no app recording storage. This says nothing about provider retention.
Speaker selection currently follows the Windows default Unity output; independent
per-session/robot output-device selection remains pending. Microphones are listed
and chosen per session. No physical robot speaker support is claimed.

This release has no continuous recognition, acoustic echo cancellation, voice
activity detection or spoken interruption during an in-flight turn/motion. Use the
operator STOP button. The full P06 spoken-stop-during-processing/speaking/motion gate
remains open; the half-duplex design prevents self-triggering by not listening then.
Do not describe synthetic audio round-trips as a real microphone or listening study.

## Documentation checked 2026-09-25

- [OpenAI text to speech](https://developers.openai.com/api/docs/guides/text-to-speech):
  speech endpoint, built-in voice, PCM sample format and AI-voice disclosure.
- [OpenAI speech to text](https://developers.openai.com/api/docs/guides/speech-to-text):
  file transcription and supported existing transcription models.
- [Unity Microphone.Start](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Microphone.Start.html):
  device-specific bounded capture and sampling frequency.

[Tests and operator procedure](../testing/P06_SPEECH.md).

## Local listener update (2026-09-25)

The optional session-owned Windows STOP listener now supports cancellation events
while turn processing/playback/motion is active. It requires explicit enabling and
headphone confirmation and uses Windows speech input, separate from Unity's selected
recording device. It is not continuous cloud dictation and is not started by tests.
Main-thread dispatch, late-event rejection and listener-loss behavior are tested
with injected events. Native recognition and acoustic qualification remain open.
The earlier no-busy-spoken-stop statement describes the initial half-duplex release;
ordinary turn recording remains half duplex. Audio output device changes now stop
the voice session. Stage timing is visible. See [listener evidence/procedure](../testing/P06_STOP_LISTENER.md).

## Selected Windows output update — 2026-09-25

This update supersedes the earlier Unity-default playback implementation above.
SessionVoice now owns ISpeechOutput/WindowsSpeechOutput. A session resolves its
initial Windows multimedia default to an endpoint ID and allows explicit idle
selection. No automatic fallback, persistence or Windows default/volume mutation.
Selected endpoint loss/master mute stops the session (250 ms poll); actual acoustic
and per-app mixer state require operator verification. Test tone is local and blocks
turn capture while playing. Changing output disables native STOP/headphone consent.

Pinned NAudio WASAPI shared-mode playback, bounded WDL resampling and captured
per-playback completions preserve the spoken-announcement gate and late-result
isolation. The modified dependency uses explicit unmanaged format marshalling at
Initialize for this Mono runtime. Source/hash/license/rebuild provenance is retained.
See [output implementation and tests](../testing/P06_OUTPUT_ROUTING.md).
