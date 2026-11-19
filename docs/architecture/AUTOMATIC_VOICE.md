# Automatic voice in ready simulated sessions

Specification updated 2026-10-04 for **P08-Z**, a bounded simulation milestone
between accepted P08-R/P08-S and P09. Implemented and bundled in the tested
2026-10-13 Spot preparation build with controlled and native endpoint regressions.
The owner's successful real-microphone tests on both simulated branches now
close functional simulation acceptance, recorded 2026-10-25 in
[the P08-Z acceptance record](../testing/P08_AUTOMATIC_VOICE_ACCEPTANCE_2026-10-25.md).
Physical voice remains P09; quantitative acoustic and study claims remain separate.

The owner requested automatic voice startup with Windows default input/output and
explicitly confirmed hands-free listening and automatic speech turns. This newer
authorization replaces the old per-session Enable voice / Record / Finish & send
requirement as the default interaction. It does not supply credentials, bypass
device/provider prerequisites, authorize robot connection/motion or close H1/H2.
Both original trainer scenarios and the single Unity project/build remain unchanged.

## Preference, readiness and devices

The shared nonsecret Voice preference defaults to **On** on a fresh installation
and persists across launches and both robot/application branches. An explicit
Voice off persists; readiness polling, pause/resume and a new session must not
silently turn it back on. The operator can enable it again. Provider/model choices
retain their existing scope; the OpenAI key remains in its protected local store.

Automatic startup occurs once an eligible live simulated session is ready, has
usable configured credentials and can resolve input/output devices. Catalog
browsing, Settings, connection testing, rejected startup and session Closing do
not activate microphone capture. Explicit Local fixture remains an offline text
mode and does not silently switch to a cloud provider. Missing key, provider or
devices produces a visible unready voice reason and leaves offline simulation
available; it must not cause repeated network attempts or collect unusable audio.

Use the actual Windows default recording and playback endpoints at startup, not
an assumed first enumeration entry. If the input mapping cannot be established,
show that limitation and allow explicit manual selection. Keep the existing
input/output selectors and output test. Do not modify Windows defaults or volume.
Resolved devices belong to the active session. A disconnected or unavailable
output and actual device changes retain the visible failure/cancellation
boundary. An active muted or zero-volume output still plays the scheduled audio
stream. Windows applies the selected volume. A manual override remains stable
while that session uses it.

## Hands-free turns and motion

After eligible startup, listen locally without a Record button. Detect speech
onset, accumulate one bounded utterance in RAM and end the turn automatically
after the documented quiet interval. The implementation must record its onset,
quiet, minimum-duration and maximum-duration thresholds; they are preview values,
not validated recognition or participant thresholds. Silence/noise-only/too-short
or over-limit recordings are discarded without cloud submission. The duration cap
must not silently upload an unfinished utterance.

An accepted turn follows the existing STT → dialogue → validated proposal →
announcement → adapter/result → spoken-feedback path. Automatic listening never
bypasses allowlists, readiness, request IDs, parent completion or the narration gate.
No manual Finish & send is needed for the default flow; retain manual controls as
an explicit fallback/test mode rather than another compulsory setup step.

Suspend turn capture during transcription, provider processing, synthesis,
narration and playback. Rearm only when these stages are idle, output has settled,
the same session/generation remains ready and Voice is still On. Avoid hearing the
app's own response as a new command; no acoustic echo cancellation or full-duplex
recognition is assumed. This remains half-duplex turn-taking.

When speech begins during an executing simulated movement, pause that movement
before further utterance processing. Preserve its partial progress. After the
turn, continuation still requires explicit Resume and renewed readiness/narration,
or a requested replacement/skip. Idle rearming, discarded silence, a failed request
or the end of spoken feedback cannot resume movement automatically. Pace changes,
early-pause cancellation, skip, local opt-outs and STOP retain their P08 behavior.

## Off, cancellation and data

Voice off immediately stops capture and cancels the captured/pending utterance,
transcription, associated dialogue/speech work and late results. No pending voice
proposal may dispatch after Off. The switch does not start replacement motion or
silently resume held work. Operator STOP remains available and ends the session;
session switch/end/disconnect/Closing dispose listening and invalidate old callbacks.
The optional native Windows STOP listener retains its separate enable/headphone
requirements; automatic turn listening does not silently enable that feature.

Expose the active microphone/output, listening/busy/unready state, AI-generated
voice and automatic cloud submission behavior. The owner's authorization permits
automatic submission of ended turns in eligible live sessions; no fresh per-turn
confirmation is required. Audio/transcripts remain bounded and transient, with no
normal raw recording/transcript log. Do not change provider retention claims or
secret storage. Regression tests use controlled audio/provider/device doubles;
ordinary tests must not open a real microphone or send cloud requests.

## Hardware and evidence boundary

P09 workflow clarification 2026-10-25: one explicit Start hardware trainer
authorizes the coordinator's saved/permitted connection and robot preparation,
followed by automatic voice at trainer readiness. The voice component itself
does not acquire/power/move; browsing/diagnostic Connect remain read-only.
See [the prepared startup contract](P09_HARDWARE_TRAINER.md). This avoids requiring
the diagnostic H1 button sequence on every normal trainer start.

P08-Z implements and accepts only the two simulated trainer branches. The future
physical path belongs to P09: start automatic voice only after an explicitly
requested actual robot connection reaches the defined trainer readiness state.
Read-only discovery alone, browsing Hardware or lease acquisition alone is not
trainer readiness. Voice startup must never connect, acquire control, power or move
a robot. Reviewed physical profiles and H1/H2 gates remain independent; participant
motion stays disabled until its required physical acceptance.

Preserve the accepted [P08 session evidence](../testing/P08_SESSIONS.md), including
its distinct offline/network artifacts. P08-Z needs its own source/build identity,
software cases, actual microphone/output trial and promoted shortcut record. A
synthetic pass does not establish real-room acoustics, speech recognition reliability,
human usability, observed exercise or physical safety.

## P09 implemented extension (2026-10-25)

AutomaticVoiceStartup now uses the adapter-neutral trainer runtime for explicitly
started, measured-ready hardware trainers as well as simulations. Saved explicit
Local fixture/Voice Off stays in effect. An unsaved provider scope with a saved
key defaults live, including hardware, but browsing and read-only Connect never
attach capture or acquire/move a robot. Prepared startup owns control separately.
Controlled hardware readiness/listening/Off checks pass; real robot acoustics and
physical action acceptance remain separate H2 trials. See P09_IMPLEMENTATION.md.

## Reachy Hardware audio route

Reachy Hardware setup defaults to computer audio each time Hub launches.
Selecting **Use Reachy's microphone and speaker** before Start pins both
audio endpoints to the onboard ReSpeaker for the session. The trainer uses
the verified SDK endpoint. A wired selection also supplies the local Ethernet
source address to the audio socket. The packaged Reachy runtime starts SSH
only for capture or playback once the trainer is ready and voice is enabled.
TCP/SSH operations and PCM streaming run outside the motion bridge.

The existing voice pipeline handles VAD, transcription, synthesis and
gesture timing. It suspends capture while speaking. STOP closes both audio
processes and the existing motion adapter handles verified hold and release.
The optional Windows local STOP recognizer is available in computer audio
mode. Reachy audio uses the regular trainer STOP button and spoken turns.

Reachy's automatic activity detector reduces low-frequency hum with a 160 Hz
[NAudio high-pass filter](https://naudio.github.io/NAudio/api/NAudio.Dsp.BiQuadFilter.html).
It estimates room noise from the median of the first 30 analysis windows
(0.6 s), then follows gradual changes between turns. The learned level raises
both activity thresholds. The 0.8 s pause is measured against that background
level. Transcription receives the original PCM. Automatic capture rearms using
the learned background. **Recheck room noise** in Audio options measures it
again. Computer audio uses the original thresholds.
