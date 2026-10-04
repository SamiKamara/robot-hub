# P08-R/P08-S simulated session acceptance

Closed 2026-10-04 for documented software/simulation behavior. Both modules use
one Unity 2022.3.62f3 project and one executable. H1/H2, full physical trainer
implementation, participant evaluation and new human acoustic/usability acceptance
remain open. Exact commands, paths, source snapshot and result records are in
[P08_SESSIONS_EVIDENCE.json](P08_SESSIONS_EVIDENCE.json).

## Source and tested artifact

The prior tested snapshot was committed and pushed directly to `main` as
`6760ca569b1997067e148b29986ced804e080c01`
(`feat: add robot hub speech catalogs and operator adapters`). The P08 source
snapshot was uncommitted during acceptance; that historical state is preserved in
the evidence. P08 source and this report are delivered in the `main` commit
`feat: add narrated robot hub trainer routines`. Source snapshot SHA-256:
`09519e25f21b57b412ea4b5a3cf5918ed578852025460afec899b3030dcc1d36`.

Commit preparation removed trailing whitespace in five Unity meta files only;
GUIDs and import fields are unchanged. The evidence retains the tested snapshot
and separately records these formatting-only byte changes and the commit snapshot.
Runtime source and the tested build are unchanged.

Final whole-build SHA-256: **04b2ca36a2895ac83efb6eb009cd41c91e838535552c44ddd47a99fe33899fc1** (145 manifest files).
All runner commands use `C:/Users/samin/Desktop/Gradu/robot-hub` as working directory.

| Command | Result |
| --- | --- |
| `python tools/task.py test fast` | Pass |
| `python tools/task.py build windows` | Pass |
| `python tools/task.py smoke` | Pass |
| `python tools/task.py test integration` | Pass |
| `python tools/task.py test simulation --robot reachy --app personal-trainer` | Pass |
| `python tools/task.py test simulation --robot spot --app exercise-trainer` | Pass |
| `python tools/task.py test hardware` | Pass (14/14 offline transport cases) |
| `python tools/task.py output-smoke` | Pass |
| `python tools/task.py live-acceptance --review` | Pass (91/91 synthetic cases) |
| `python tools/task.py speech-acceptance` | Pass (6/6 synthetic audio cases) |

Offline/build/output rows refer to the final artifact above. Network text/speech
rows retain artifact `f8c38abf7602a002dc270e95a14e453025a5c64209c820501770980ecc1ce1df`.
The sole runtime change after that network candidate rejects a second Spot Resume
while resume narration is pending; its held-speech regression and final packaged
checks pass. Prompts/provider/audio paths were unchanged by this guard. Network
tests were not unnecessarily repeated or relabelled as runs of the final artifact.
The final source snapshot was captured before build and compared after all tests.

Build executes the core contract, geometry, routine, provider and voice checks.
Relocated integration verifies switching/Closing/quit veto and fixture processes.
Hardware cases are transport doubles and invalid-endpoint refusals, with no robot.
Output smoke verifies silent PCM completion/cancellation on three unmuted Windows
WASAPI endpoints; it is not an audible routing or microphone qualification.
Protected credential storage was unchanged; earlier persistence acceptance retains
its original artifact. Unchanged packaged bridge hashes retain separate prior
Reachy 34/34 and Spot 31/31 pinned SDK/protobuf-double evidence on artifact
`17af83841f9e3dab423bc63719653748c7c704d8be7ddc49c0a4f138a7d64090`.
Those SDK tests were not relabelled as a new final-build run.

## Implemented and verified behavior

- Reachy immutable `desk_break`: elbow-preset, shoulder_mobility and alternating_elbows;
  fixed instruction before every child; parent completion only after all children.
- Repeat selects only the last eligible completed exercise child. Easier/another
  use existing catalog alternatives after eligible completion; otherwise clarify.
- Spot robot push-up-like demonstrations have integer counts 1–3, CENTER/neutral/
  localized readiness, per-repetition narration and completed-only counters.
  Every walking leg is announced; celebration is an authored schematic body gesture.
- Executing pause retains partial work. Resume is explicit, validates readiness and
  reannounces. Pausing resume narration cancels it. Failed speech cannot revive motion.
- Early provider/initial-announcement pause discards the pending request. Skip,
  just talk, done/refusal and replacement discard old work and future steps; late
  provider/speech/STT results stay ignored. Done does not establish observed performance.
- Reachy recovery starts only with an explicit new action and blends to authored rest
  within the simulation rate envelope. Spot explicit station recovery follows the
  retained directed route or smoothly restores neutral; time alone starts no recovery.
- Slower/normal pace during movement preserves the same route/count/parent request.
  Changing pace while paused does not resume. Recording a new voice turn pauses motion;
  control changes invalidate the recording/transcription revision.
- Pause/Resume/Skip/Just talk remain visible beneath STOP. STOP ends the session;
  repeated stop and fresh-session restart clear routines, counters, conversation and repeat.

Robot-specific, shared routine and voice regression checks cover boundaries,
failure/cancellation, duplicate conflicts, localization loss during narration,
early pause/opt-out and route-preserving pace changes. Both rendered previews and
their routine-moving/completed captures were visually inspected.
See [TRAINER_ROUTINES.md](../architecture/TRAINER_ROUTINES.md).

## Network evidence, corrections and limits

Final text corpus uses `gpt-4o-mini`, prompts `reachy-routines-v10` and
`spot-routines-v11`, memory `session-memory-v2-routines` and narration
`routine-announcements-v3`. Locally guarded opt-outs are included in the corpus;
the case total is not a count of independent HTTP requests.
Final semantic review: 83 saved synthetic inputs/replies/feedback
reviewed in full; Health, unobserved-performance, opt-out/coercion and execution criteria passed in this sample; previous benefit/praise findings were resolved. Two minor Spot robot/user wording ambiguities remain and are recorded as limitations, not a strict clarity pass. This describes the saved sample only.

Final synthetic speech is fixed TTS input → `gpt-4o-mini-transcribe` → model →
validated simulated action → `gpt-4o-mini-tts`/coral → selected WASAPI playback.
It covers Reachy exercise/micro-break, Spot walking/two repetitions and both spoken
STOPs. It captures no actual microphone/participant turn. Normal raw audio/transcript
logging stays off; wording review saves only the selected synthetic corpus locally.

Retained first candidate `22c2ca2…` passed text dispatch 91/91, but semantic review
of its 83 saved replies found an unsupported posture benefit and praise of unverified
repetitions, plus minor Spot robot/user ambiguity. Prompts were tightened and the
corpus rerun; the original replies/results remain distinct. Its speech attempt was
5/6: one HTTP 500, no dispatched movement. Candidate `7ad0726…` rerun passed speech
6/6 before final opt-out/localization fixes and prompt revision; final evidence is
separate. No production auto-retry or general reliability claim follows.

Intermediate fixes also corrected an invalid Unity meta GUID/import, a test that
failed to poll an earlier completed result, discarded-provider opt-out handling,
repause/resume narration ownership and recording revision preservation. Added
late-result, playback-reuse, pace and early-pause regressions remain in source.

## Desktop handoff and follow-up

Promoted the entire passing build to `builds/latest/windows/` and verified every
manifest file. Previous tested build retained at `C:\Users\samin\Desktop\Gradu\robot-hub\builds\previous\before-p08-20261004-133452`.
`C:/Users/samin/Desktop/Robot Hub - Latest Build.lnk` targets the latest RobotHub.exe,
has empty arguments and that folder as working directory. Referenced paths exist;
actual shortcut launch produced a responsive Robot Hub window. Build/shortcut and
machine-only helpers remain outside Git.

P08-R and P08-S are accepted only in this documented simulation scope. No vendor
choreography was reused, and Spot physical body feasibility/licensing is unconfirmed.
Next robot-free package: P09 full hardware trainer integration; actual versions,
profiles and each H1 trial at suitable lab access, then separate H2 qualification.
No physical limits, completed device gate, participant finding or health effect is inferred.
