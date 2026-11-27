# Prepared P09 operator trial — Reachy and Spot remain separate

Use the single integrated Windows build with an on-site operator and the lab's
independent physical emergency shutdown. This procedure prepares qualification;
it does not record any successful physical trial. No participants before that
robot's relevant action acceptance. Record build hash, actual identity/software,
SDK, profile digest, operating context, command, telemetry and observed outcome.

## Once per configuration

1. Verify read-only diagnostic connection and actual identity. Reachy uses the
   discovered joint-map fingerprint and API radians; Spot uses actual serial,
   supported SDK/robot versions and the independent shutdown arrangement. Do not
   overwrite an existing robot E-stop configuration or take another owner's lease.
2. Open **Prepare / repair saved trainer profile**, load its configuration draft.
   Reachy: record measured bounds, rest, signed exercise spans, displacement/rate
   limits for all six joints. Zero draft values deliberately fail validation.
   Permit stiffness only if reviewed for this robot's supported starting pose.
   Cleanup keeps a verified stiff hold; assess that procedure on the actual robot.
3. Spot: use the reviewed standard-stand/power/safe-power-off identity profile.
   Review the built-in local station envelope/footprint/body clearance, pace,
   freshness/arrival/stop criteria and body lowering/pitch policy for this room.
   These are software trial settings, not measured mechanical limits. No taught
   map, station coordinates, distances or markers are needed for default setup.
4. Save the reviewed trainer configuration in **Operator trial** mode. Review
   binds hardware and trainer settings; it never awards per-action H2 acceptance.
   Keep participant mode disabled until accepted actions and the exact accepted
   digest are recorded following physical qualification.

## Each trial session

1. Prepare normal starting pose and clear area. Spot starts at intended CENTER
   facing forward. Check independent shutdown is available; normal startup does
   not require repeating unchanged profile review.
2. Select **Start hardware trainer** once. Observe connection, identity/readiness,
   non-takeover acquisition (Spot), permitted power/stiffness, standard stand
   (Spot), measured settled CENTER/initial heading and the selected station policy.
   Voice starts only after trainer readiness with saved OpenAI/live selection,
   key and available host audio. Local fixture remains offline. Voice Off persists.
3. Interrupt each startup stage with STOP in separate fresh sessions. No later
   preparation/voice/motion may start after cancellation. A fault must retain
   stop/cleanup controls and must never resume automatically after network repair.
4. Request individual actions with spoken or text input. Observe pre-action and
   segment announcements, actual measured completion, pause/explicit resume,
   skip, repeated STOP and normal **End trainer** cleanup. Record accepted-stop
   latency and observed cessation separately from speech recognition delay.

## Reachy H2-R

For the wired connection check, start with a direct Ethernet cable and Wi-Fi
still available. Use **Connect / Read state** while Reachy boots. Record when
the wired IPv4 address and the first verified joint positions appear, which
endpoint wins, and the result of STOP during the wait in a separate session.
The optional robot-side link-local address is `169.254.42.1`. See
[Ethernet setup](../architecture/ETHERNET_FIRST.md).

Qualify elbow-preset, shoulder_mobility, side_reach, alternating_elbows,
front_reach and celebrate individually, then the three-movement desk break and
repeat of the last completed exercise. Test interruption at each pose, new
request after skip, held-joint stability and fresh hold verification before
release. Missing/changed joints, compliance, stale timestamps, bounds violations
or uncertain RPC delivery must lock motion. Compare reference operation with
new integrated Hub results; the reference does not constitute an H2 pass.

For an operator startup with the built-in Reachy 2023 profile, the startup
prepares Neutral Arms and enables speech gestures automatically. To qualify a
custom participant profile, enable `"speech_gestures": true` in that calibrated
profile and save its review. Begin at the calibrated resting pose
and use **Just talk** with voice on. Observe the alternating arm gestures and
verified return to rest, then request a demo. In separate sessions, interrupt
playback and use STOP during an active gesture. Confirm STOP holds the measured
pose and that no gesture resumes. Record `speech-gesture` as a distinct physical
action in the H2 evidence for this profile.

On 2026-11-16 the lab's wired Reachy 2023 passed the updated trainer bridge's
read-only starting-position check with this profile. With the robot supported
and area clear, open **Reachy → Personal Trainer Software → Hardware → Start
hardware trainer**. After Ready, send **Demonstrate shoulder mobility.** as a
single-action trial. The application can stiffen the arms and move them toward
Neutral Arms during Startup. [Lab evidence](../status/WORK_LOG.md#2026-11-16--reachy-direct-cable-preflight).

## Spot H2-S

### Recovery and shutdown checks

Run the offline trainer and bridge suites before the next physical trial. The
lab's separate manual emergency cutoff requires local operator verification.
The software checks inject the E-stop and lease states available to Hub.

| Scenario | Required outcome |
| --- | --- |
| Start, then request a round at LEFT or after Pause and Skip between stations | The round is refused, dialogue and motor power stay available, and an explicit **Return to CENTER** is offered. After measured arrival, a fresh round is available. |
| Delayed initial stand feedback and one missed read | Keep waiting for the original stand. Preparation advances only after fresh SDK and measured stand evidence. Invalid SDK status or a persistent timeout still ends preparation. |
| Missed idle or verified-hold snapshots | Motion stays disabled during the bounded readback wait. Fresh stationary state restores controls without clearing conversation. |
| Missed snapshot or navigation feedback during native walking | Request standard stand. Fresh measured stand can restore **Resume** and **Skip**. The old goal stays interrupted until explicit Resume with a new cue. |
| Audio endpoint disappears or transcription times out | Keep the trainer open and make text controls available. A pending spoken command expires and current movement pauses. |
| Active stop indication, lost lease or pose outside the approved envelope | Block further movement. Keep verified STOP and release in the cleanup path. |
| Temporary loss during pre-release verification | Verify motor-off again, then retry the same release request within its retry budget. Uncertain SDK lease-return results require retained cleanup. |

For the first physical retest, exercise the normal round, then **Pause** and
**Skip** after leaving CENTER. Request a new round before using **Return to
CENTER** and verify that the session stays available. Use recorded or
synthetically injected delays for the longer fault cases. Record any naturally
observed delay, SDK feedback, motor state and lease result separately.

For `native_fixed_40cm`, verify CENTER capture, fixed +/-0.40 m side goals under
rotated headings, the reviewed profile paces and native avoidance. The updated
operator profile starts at 0.15 m/s normal and offers 0.08 m/s slow. The
Hub grid gate is not used for walking; unknown/missing grids must not prevent
station setup. Test native refusal, stalled/expired goals, false early AT_GOAL
feedback, measured arrival, localization loss and envelope escape. No automatic
station shift, replan or goal retry. Body trajectories require a separate fresh
clearance check. For the opt-in stationary operator push-up, test measured
four-foot support, settled CENTER, known obstacles, unknown obstacle cells,
unavailable observations and the 12 s segment deadline. Qualify the routine at
up to the configured 5 cm lowering and 2 cm/s. Celebration retains three-layer clearance.
Qualification requires its own evidence.

For the retained `observed` station policy:
Qualify native local-grid service/units and SDK SE2 navigation before walking.
Test rotated initial heading, asymmetric free space, blocked preferred endpoints,
one missing side, unknown/stale grids, newly blocked corridor, valid detour,
blocked fixed CENTER, footprint leaving the envelope, localization jumps and an
explicit new-session recenter. LEFT/RIGHT remain on the initial sides when Spot
turns; normal layout revisions need no repeated profile approval. Replanning
requires terminal measured hold of the old goal and announcement of the new goal.
SDK feedback plus measured settled pose must confirm arrival; elapsed time and
command acceptance must not count as success. Native obstacle avoidance stays on.

Qualify one to three walking rounds (CENTER–LEFT–CENTER–RIGHT–CENTER per round),
slow/normal pace on future legs, body lowering/raising at CENTER and celebration.
Test speech-onset pause, explicit resume, skip, ownership loss, failed/late power
delivery and safe-power-off/release. Include the deferred H1 one-pitch diagnostic
guard regression in its separate new diagnostic session; trainer repetitions
use the separate calibrated catalog rather than that H1 test button.

## Record and acceptance

For every case record expected/actual result, robot-observed movement and stop,
source timestamps, failures, changes and retest. Keep H1-R/H2-R and H1-S/H2-S
separate. Failed or untested required actions remain unavailable to participants.
Changed identity/software/context/control limits invalidate affected acceptance.
Software/SDK/transport doubles close no physical gate. An unavailable required
primitive remains a visible gap requiring a scope decision, never a fabricated
success or simulator fallback.
