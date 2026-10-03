# P07-R — Reachy simulated exercise/gesture library

Current Reachy preview (2026-09-29) starts with arms down and slight elbow flexion.
All six motions are authored relative to that relaxed pose, with return on normal
completion; STOP holds. Catalog revision: `reachy-relaxed-motions-v3`.
Historical T-pose geometry notes are superseded; see the current pose evidence
in `docs/testing/RELAXED_POSE.md` (from the Robot Hub root).

Six authored visualization animations are implemented in the single Robot Hub
application. Five are repeat-eligible exercises; the sixth is an explicitly requested
celebration gesture. This qualifies a software simulation library, not physical
robot movements, exercise technique or health effects.

| Stable ID | Visible sequence | Duration | Repeat eligible |
| --- | --- | --- | --- |
| elbow-preset | Both elbows bend, return | 4 s | Yes |
| shoulder_mobility | Both shoulder roll offsets, return | 4 s | Yes |
| side_reach | Left shoulder roll/elbow offset, return | 4 s | Yes |
| alternating_elbows | Left elbow bend, right elbow bend, return | 6 s | Yes |
| front_reach | Both shoulder pitch/elbow offsets, return | 4 s | Yes |
| celebrate | Two-arm gesture, smaller gesture, return | 6 s | No |

Durations exclude admission delay and speech. Each animation starts and ends at the
app-authored relaxed zero-offset reference pose (not an asserted physical neutral pose).
Two-second keyframe segments use smoothstep interpolation. Authored offsets remain
within 45 degrees and a tested 35 degrees/second visualization envelope. These
values are not hardware limits or participant exercise prescriptions. Pause holds
the current pose; explicit resume continues. STOP invalidates the session and holds
the pose without an automatic return. There is no queued next animation.

## Source and architecture

Original Reachy/Spot DOCX scenario plans and both current module specifications were
read before implementation. The source plans propose 5–8 motions including gestures,
named demonstrations and repeat; their older separate-app structure remains superseded
by the owner's shared-app decision. Existing imported Reachy meshes/hierarchy and
license attribution remain. The motion catalog/keyframes, additional shoulder binding,
parameter validation, repeat state and tests are new Robot Hub work; these motions
are not copied from an unverified hardware trajectory library.

`Applications/Reachy/PersonalTrainer/ReachyExerciseCatalog.cs` owns immutable IDs,
descriptions and keyframes. `ReachySimulation` executes them through the existing
context/fault/stop boundary. `ReachyVisual` applies all six elbow/shoulder channels
to the imported transforms. No hardware transport or arbitrary joint API is exposed.

## Command and repeat contract

The validated high-level command is `demonstrate_exercise` with exactly
`parameters: {"id":"<repeat-eligible catalog ID>"}`. `repeat_last` and `celebrate`
have empty parameters. The old `elbow-preset` action and direct catalog IDs remain
bounded aliases for developer simulation controls. Extra fields, unknown IDs,
celebration as an exercise parameter, wrong types and cross-robot requests reject.
Request fingerprints include the exercise ID, so reusing an ID for another exercise
cannot dispatch it. Existing context/generation and stop checks remain.

The model selects one catalog action ID in the existing three-field wire schema.
The provider maps a supported nonlegacy exercise ID to demonstrate_exercise plus its
validated ID parameter. This avoids contradictory action/parameter pairs from the
model. The legacy elbow-preset wire action remains its bounded alias. Application-
authored catalog narration replaces model motion prose and completion still requires
correlated adapter feedback. A failed spoken announcement blocks motion. Shared
execution uses an exercise-session capability and app-catalog descriptors; Reachy's
keyframes remain in its application module.

The adapter remembers an exercise only when it has actually reached completion.
Celebration does not overwrite that state; failed/rejected/unfinished exercises do
not replace it. A fresh session has no eligible exercise. Explicit repeat/again
requests resolve against this state, including completed direct simulation controls,
independently of what the model infers from conversation. No eligible exercise yields
a clarification in dialogue and rejection at the command boundary. Easier/another
remain clarifications; micro-breaks belong to P08-R. A user's “done” stays a verbal
acknowledgement and never automatically triggers celebration or validates performance.

## Testing and trying the build

Core checks cover all six trajectories, reference endpoints, sampled offset/rate
bounds, pause/resume, STOP at multiple points, repeat eligibility/reset, invalid IDs,
request conflicts, and announcement success/failure. The packaged Reachy simulation
suite exercises all six through the fixture → JSON → validator → adapter path,
compares rendered joint magnitude to model telemetry and captures each animation.
Live provider corpus and context tests add the four new parameterized exercise selections, legacy elbow requests,
celebration and invalid selection. Synthetic speech acceptance now asks for shoulder
mobility to exercise the new parameter through STT/model/speech/motion.

For natural-language/voice trials, try “Show shoulder mobility”, “Show a side reach”,
“Show alternating elbows”, “Show a forward arm movement”, then “Repeat that”.
“Celebrate” explicitly requests the gesture. In the local exact-phrase fixture,
use `show shoulder_mobility`, `show side_reach`, `show alternating_elbows`,
`show front_reach`, `repeat that`, or `show a celebration`.
Direct simulation buttons bypass speech and are labelled accordingly.

The owner's earlier P06 acceptance remains recorded. New catalog-specific user
observations are not invented; automated/synthetic evidence does not imply physical
validation. See [final evidence](P07_REACHY_CATALOG_EVIDENCE.json) for exact outcomes,
artifact and desktop promotion. At that historical milestone P07-S was next; Spot's
current station/body preview behavior remains unchanged.

## Preserved development failures

The first candidate (9aba0c1e2c5bb8d33f0d7bef0d96957b3da068e5f6c1d184f144cba5c6461361)
failed live cases: reply-validation errors under the two-field selection design, a Reachy cross-
module request answered as Talk, a valid elbow alias differing from the expected
wire command, and a Spot body request incorrectly mapped to CENTER. Raw rejected provider output was not retained, so the precise invalid field is
unknown. The schema was simplified to one catalog ID and persona routing clarified; acceptance expectations
remain bounded, with original failures retained. Its synthetic speech attempt also
failed before any case completed with sanitized provider-failure; exact cause unknown.
These are preserved separately from subsequent passes, not evidence of user failure.

The second candidate e1cb6f7f1ac23b07a4138a967566b0048959f6b5029c875660e4dc9052faf025
still showed unsupported refusals/invalid replies for supported Reachy requests and
context knock-on failures. Persona instructions were clarified about the implemented
simulation catalog and missing-context responses; sanitized reply diagnostics were
split into fixed field/text/action categories. Its shoulder speech case actually
completed the correct new exercise, but the test still also expected the legacy elbow
action; that contradictory assertion was corrected to require demonstrate_exercise
and shoulder_mobility. Original results remain preserved, not relabelled as passes.

The third candidate 8ba89e11d5984b3f35ba66034bcf7134ff4f3cf49f2f19554a0fd2dc9005bc62
passed 73/76 live cases; three Reachy refusals failed text validation. Its synthetic
speech preparation failed before case completion. A diagnostic candidate separated
missing/type, empty and oversized explanations without recording raw provider text.
It reproduced `empty-provider-text` for a refusal. The final request schema therefore
requires 1–500 text characters and the instructions explicitly require a nonempty
explanation for every reply kind. The parser still rejects whitespace-only responses;
no fallback action or silent truncation was added. This schema constraint follows the
[official Structured Outputs documentation](https://developers.openai.com/api/docs/guides/structured-outputs)
(non-fine-tuned model). Offline tests cover empty, whitespace-only and oversized text.

Diagnostic candidate 3044d7c3777aa884e4593da4a3b1c844e8df2fc2f35c835f12b118e0513e24e7
confirmed three empty-text failures (73/76). Its speech test completed Reachy's new
shoulder action and spoken stop, but Spot's fixed synthetic “Go right.” was
transcribed “Co-write” and refused without movement; Spot's synthetic “Stop.” was
transcribed “Start.” and answered without movement (2/4). Audio was not retained,
so this isolates an audio-chain recognition mismatch, not TTS versus STT causality. The fixed sentence and
acceptance condition were retained. A static English trainer vocabulary prompt was
added to STT, without session history, credentials, transcript rewriting or forcing
an action. See the [transcription API prompt field](https://developers.openai.com/api/reference/resources/audio/subresources/transcriptions/methods/create).
This is a recognition aid, not guaranteed accuracy; subsequent passes cannot erase
this failure or establish acoustic reliability. Normal speech remains unlogged.

## Delivered result (2026-09-26)

Final artifact `278e06461802ba92bf9266045757f67ccfd5f65ce4b71d66c8b788f9ec4e8dbd`:
core/build and all packaged regressions passed; live corpus **76/76**, synthetic
speech **4/4** with the original fixed phrases. Selected catalog/refusal/context
outcome replies and rendered motion screenshots were reviewed. Full 203-file build
promoted, hashes/file set verified and desktop shortcut launched a responsive app.
Previous stable retained at `builds/latest/windows-previous-20260926-014838`.
P07-R closes for simulation only. No new catalog human acceptance or physical motion
qualification is claimed. P07-S was the next continuation at that historical milestone. Current next work is in CURRENT.md.

## 2026-09-28 visual correction

The original rotation-only verification missed a shoulder roll axis bug. Corrected
local X binding with mirrored right sign; shoulder_mobility peak is now 30 degrees.
At this historical milestone the reference T-pose was unchanged; superseded by RELAXED_POSE.md. Actual elbow descent/pause/return checks and all rendered
catalog motions pass. See REACHY_SHOULDER_FIX_EVIDENCE.json for current build/promotion;
older evidence above remains historical. No hardware validation follows.

Full follow-up audit found and fixed the analogous shoulder pitch axis bug in front_reach. All six motions now have actual elbow/wrist displacement, laterality, pause and return assertions. See REACHY_ALL_ARM_AUDIT_EVIDENCE.json for final build and promotion.
