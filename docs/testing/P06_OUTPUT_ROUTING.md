# P06 Windows speech output selection — 2026-09-25

**Subsequent owner acceptance (2026-09-25):** all outstanding user-facing P06 checks
are now reported functional. [Acceptance record](P06_USER_ACCEPTANCE.md) supersedes
the pending operator-test status below; implementation and earlier evidence remain
historical records. This is functional acceptance, not new measured error rates.

This milestone replaces Unity AudioSource speech playback with session-owned
Windows WASAPI playback. It adds host output selection, a local half-second test
tone and device health checks. It does not implement a robot speaker transport or
close full P06/hardware acceptance.

## Behavior

Enable voice, choose an output from the Windows render endpoint list and press
**Test selected output**. The initial choice is the current Windows multimedia
default resolved to a specific endpoint ID when voice is enabled. It remains
pinned: refreshing does not change selection and losing it never selects another
speaker. Selection is per-session/in-memory and resets with a new session; it does
not change Windows defaults, system volume, saved API credentials or provider settings.

Output changes are blocked during input, dialogue and playback. Changing output
disables local STOP and clears the UI headphone confirmation: verify headphones
again before enabling local recognition. The short test tone uses no cloud service,
transcription, microphone or motion command. Ordinary recording is blocked during it.

Speech PCM is resampled to the selected endpoint's mix rate using NAudio's managed
WDL resampler. Mono speech goes to front left/right (one channel for mono devices);
other surround channels remain silent. Supported mix formats are float32 or PCM
16/24/32-bit, 8–192 kHz and 1–8 channels, with a 128 MiB conversion bound. An
unsupported mix or playback failure blocks the pending speech-gated motion.
WASAPI is shared mode; other apps retain their audio access.

Every 250 ms of application time, voice checks the pinned endpoint's active
state. Failure stops the session, requests and motion. Following the owner's
19 November decision, an active muted or zero-volume output continues playback
and Windows applies the volume. The completion signal still comes from WASAPI.
This is polling, not an acoustic stop-latency guarantee. Existing Unity audio-device
notifications conservatively stop voice sessions too. A Windows per-application
mixer mute, downstream virtual-device routing, disconnected physical speakers or
inaudible hardware cannot be proven by endpoint state; operator listening is required.

STOP/session disposal cancels the playback completion, flushes and disposes the
WASAPI player and releases its stream/device. A callback captures only its own
completion; a late callback cannot complete a new playback. Motion still waits for
the complete application-authored announcement. No audio files are written.

## Dependency and compatibility finding

Pinned NAudio.Core 2.2.1 and the modified NAudio.Wasapi 2.2.1-robothub.1 target
netstandard2.0 for the Unity 2022.3 Mono player. The unmodified WASAPI assembly
returned `AUDCLNT_E_UNSUPPORTED_FORMAT` (`0x88890008`) in the packaged player, even
when sending the endpoint mix format; the same endpoints initialized successfully
under .NET. Explicitly marshalling the Initialize format to an unmanaged pointer
resolved the packaged failure. The narrow source patch, upstream/package/DLL hashes,
MIT/WDL notices and rebuild instructions are in the vendored dependency directory.
`python tools/rebuild_naudio.py` downloads hash-pinned source and rebuilds the patch;
normal Unity builds need no dependency download. Notices ship with the build.

Preserved initial failure: `test-results/output-format-failure.json/.log`, artifact
`d79a431583ec8f036c5162ea1333d17243afc920ce30b8ee87d1090b3c9dfe48`.
That candidate was never promoted. Tests of intermediate mix-only changes also
failed before the explicit pointer fix. No Windows audio settings were changed.

Primary references: [NAudio 2.2.1 source](https://github.com/naudio/NAudio/tree/v2.2.1),
[NAudio.Wasapi package](https://www.nuget.org/packages/NAudio.Wasapi/2.2.1), and
[Microsoft IAudioClient.Initialize](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-initialize).
The wrapper, UI, session controls and tests are new Robot Hub work; the audio library
and resampler retain their external authorship.

## Verification scope and operator procedure

Core tests verify resampling duration/channel mapping/bounds and both robot
sessions' endpoint selection, blocked switching during playback, recording exclusion,
output-loss stop and late-completion rejection. `python tools/task.py output-smoke`
initializes each available render endpoint with silent PCM, waits for normal
completion and checks cancellation of a subsequent stream. It never captures
microphone/loopback audio or edits settings. These are driver/software results, not
evidence that a person heard the right speaker.

`speech-acceptance` exercises the full synthetic cloud speech/model/simulated-action
path on both robots with the selected WASAPI output, retaining per-stage timings.
See [structured final evidence](P06_OUTPUT_ROUTING_EVIDENCE.json) for the exact
artifact, commands, outcomes and desktop promotion.

Remaining operator tests, separately for Reachy and Spot:

1. Select two physical outputs in turn; use Test selected output and confirm the
   expected speaker/headphones are audible. Verify the other output stays silent.
2. Run an English microphone turn and confirm announcement completion precedes
   simulated motion, with audible truthful terminal feedback.
3. With headphones confirmed, test local spoken STOP during processing, announcement
   and movement. Keep operator STOP accessible; false/missed recognition is open.
4. Disconnect/mute the selected device during a turn and movement; verify session
   stop and no fallback. Start a new session, explicitly select/verify devices again.
5. Switch robot/session during playback and verify old audio stops and the new
   session uses its displayed endpoint. Confirm Windows application-mixer settings.

The previous positive user microphone report applies only to Reachy on the earlier
Unity-output build. Do not treat it as acceptance of this new output route or Spot.
