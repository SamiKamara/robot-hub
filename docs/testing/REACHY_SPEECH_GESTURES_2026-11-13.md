# Reachy speech gestures — 2026-11-13

**19 November update.** The built-in Reachy 2023 operator profile now uses
a clear two-arm gesture, with the leading elbow at 0.54 rad and the other
at 0.30 rad from rest. The shoulder pitch and roll add visible motion, and
the first leading arm alternates between replies. The default uses the
configured 0.30 rad/s rate and stays inside the existing exercise joint spans.
Saved custom calibrations continue to use the smaller gesture documented
below. [Comparison, verification and trial](../status/WORK_LOG.md#2026-11-19--clearer-reachy-speech-gestures).

In the 15:39 EET operator trial, the owner saw clearer movement. The initial
speech gesture verified its return to rest. The right-leading gesture in
the second reply timed out, followed by a verified STOP and channel release.
The corrected build `e9e67177…` allows small tracking errors in outward
poses and verifies rest at the original tolerance. The same owner retested
two replies in one wired session. Both gestures returned to neutral, and
STOP verified the hold and released the channel.
[Trace and regression](../status/WORK_LOG.md#2026-11-19--reachy-speech-gesture-tracking).

The Reachy 1 application's alternating arm gestures during **Speech A** informed
the Hub animation. Hub uses new arm poses for its visual model and maps separate
physical poses through the reviewed arm calibration. [Reference implementation](https://github.com/SamiKamara/reachy1-unityproject/blob/35bab2783c40ab704f93d99aac09914401ee7516/Assets/ReachyControlApp/Scripts/ReachyRuntimeControlUI.cs#L3918)

## Try it

The later [one-click Reachy 2023 startup](REACHY_ONE_CLICK_2026-11-13.md)
enables gestures by default. The manual profile instructions below apply when
using a custom profile.

In **Reachy → Personal Trainer Software**, use the OpenAI provider with voice
enabled and choose **Just talk** or start a conversation. Gestures begin during
eligible replies when audio starts. Exercise instructions, exercise-result
reports, refusals, and test tones use audio alone. In simulation, the arms blend
back to rest at the end of the reply.

On hardware, set `"speech_gestures": true` in the Reachy configuration under
**Prepare / repair saved trainer profile**, then save the reviewed calibration.
The current template includes the flag. Start the prepared trainer with Reachy
at the calibrated rest pose and try the same conversation. Each physical gesture
starts only from fresh verified rest. Targets stay within the reviewed joint
bounds and are limited to 0.12 rad and one quarter of the configured maximum
joint displacement from rest, with a speed cap of 0.15 rad/s and the lower
reviewed rate taking precedence. A short playback lease prevents another pose
if renewals cease. The bridge verifies rest at the end before accepting new
movement. STOP cancels the sequence and uses the existing measured hold. The
gesture is outside the language-model action list and repeat history.

## Verification

Windows artifact `6787fe64008ef02d7d32e036e806bfea93a90ac137c7bfb300e7adf3549d9203`
contains 167 manifest files. Commands ran from `robot-hub/` using the pinned
Unity 2022.3.62f3 and the existing isolated bridge runtimes. `$reachy` and `$spot`
denote `%LOCALAPPDATA%/RobotHub/Runtimes/<robot>/Scripts/python.exe`.

| Command | Result |
| --- | --- |
| `python tools/task.py build windows` and `python tools/task.py test fast` | Build and Unity contracts pass. Deferred audio checks cover no gesture during synthesis, alternating visual motion during playback, return to rest, the exercise announcement boundary and STOP holding the displayed pose. |
| `& $reachy -B bridges/reachy_tests.py --sdk -q` and `& $reachy -B -m unittest discover -s bridges -p test_reachy_trainer_sdk.py -q` | 35 Reachy bridge/loopback tests and 3 Reachy trainer SDK tests pass. |
| `& $spot -B -m unittest discover -s bridges -p test_trainers.py -q` | 64 pass. Speech tests verify alternating targets, measured return, replay/expiry, independent acceptance, exercise exclusion and verified STOP. |
| `& $spot -B -m unittest discover -s bridges -p test_wired_discovery.py -q` and `& $spot -B -m unittest discover -s bridges -p 'test_spot*.py' -q` | 25 Ethernet and 79 Spot bridge/SDK tests pass. |
| `python tools/task.py test trainer --bridge-python $spot` | 11 packaged cases pass. The real Unity/Reachy bridge gesture case observes the synthetic joint pose during playback and return to rest before the usual exercise and cleanup checks. |
| `python tools/task.py test ethernet --bridge-python $spot` | 12 packaged cases pass. |
| `python tools/task.py test simulation --robot reachy --app personal-trainer` and `python tools/task.py smoke` | Packaged visual simulation regression and shell launch pass. |

Both build directories matched the complete 167-file manifest. The Desktop
shortcut opened a responsive window with the correct target, working directory
and empty arguments. The previous `6a16f02d…` build was retained. The local
publication record is `test-results/reachy-gestures-promotion.json`.

H2-R still requires a trial on the physical Reachy, including the actual motion,
acoustics, interruption and verified hold. The tests use synthetic state and
audio for the gesture and do not award `speech-gesture` participant acceptance.
[Physical procedure](H2_TRAINER_OPERATOR.md#reachy-h2-r)
