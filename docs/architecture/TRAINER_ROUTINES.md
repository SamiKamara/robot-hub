# Trainer routines and session controls

Implementation described 2026-10-04 for P08-R/P08-S. Software/simulation acceptance is
recorded in [P08_SESSIONS.md](../testing/P08_SESSIONS.md). This document describes
the software/simulation path, not physical robot execution or study acceptance.
Both modules remain inside the single Unity 2022.3.62f3 project and executable.

## Ownership and validated commands

Application catalogs define exercise order, fixed instructions and bounded
repetition choices. Robot simulators own pose/route execution, readiness and
completion. `CommandGateway` validates proposals and owns a parent request until
all its children complete; pause/resume control requests have separate results.
`RoutinePlan` snapshots two to four immutable `RoutineStep` entries. Its steps
contain a catalog command and an application-authored announcement, rather than
model-generated joint targets or a downloaded script.

The common contextual proposal remains version 1, bound to robot, application,
instance, simulated backend and session generation. A unique request ID identifies
its result. Fingerprints include the selected routine ID or repetition count;
reusing an ID with changed parameters cannot dispatch another action. Pending
parents prevent a competing motion request. A failed or skipped child never
marks the parent complete, and late provider/speech/transcription completion
cannot revive a discarded parent.

| Validated action | Parameters and scope |
| --- | --- |
| Reachy `run_micro_break` | Exactly `{"id":"desk_break"}` |
| Reachy `demonstrate_exercise` | Exactly one repeat-eligible catalog `id` |
| Reachy `repeat_last` | Empty parameters; last eligible completed exercise child |
| Spot `demonstrate_pushups` | Exactly `{"count":n}`; integer 1–3 |
| Spot `run_walk_round` | Exactly `{"count":n}`; integer 1–3 |
| Spot `go_to_station` | Exactly `{"id":"LEFT"}`, `CENTER` or `RIGHT` |
| Spot `set_pace` | Exactly `{"level":"slow"}` or `normal` |
| `pause`, `resume`, `stop`, `celebrate` | Empty parameters; selected module readiness still applies |

Extra fields, missing/unknown routine IDs, invalid count types/ranges,
cross-module parameters and stale contexts reject. The existing live provider
uses finite wire choices (`micro-break`, `pushups-1` … `pushups-3`) mapped locally
to typed commands. `TrainerReply.RoutineId` and `Count` are checked before the
proposal reaches the gateway. Conversation outcomes retain the typed ID/count
and describe robot simulation results, never observed human performance.

## Reachy short desk break and follow-ups

`Applications/Reachy/PersonalTrainer/ReachyMicroBreakCatalog.cs` owns the single
`desk_break` plan:

1. `elbow-preset`: both elbows bend and return to the authored rest pose.
2. `shoulder_mobility`: shoulder movement and return.
3. `alternating_elbows`: one elbow, then the other, and return.

Each existing validated simulation motion has its own fixed instruction before
playback. The parent completes only after all three child motions complete.
`ReachySimulation.LastCompletedExerciseId` changes only on an eligible completed
exercise, including a completed child inside this break. Repeat selects that
exercise, **not the entire micro-break**. An unfinished/skipped/rejected motion
and celebration do not replace the previous eligible completion. A new session
starts without repeat history.

For a bare `easier` or `another` request, the application first checks this
completed exercise state. With an eligible completion, `easier` selects the
existing elbow-bend animation; `another` selects shoulder mobility unless that
was the last completed exercise, in which case it selects alternating elbows.
Without a completed eligible exercise it clarifies. This is a catalog choice,
not a determination of a person's fitness, technique or exercise difficulty.
Explicit repeat likewise clarifies when no eligible completion exists.

Skip holds the visible pose. The next explicitly requested Reachy exercise
captures that pose and smoothly returns to its authored initial/rest pose before
playback. The return takes at least 0.8 seconds and extends when necessary to
stay inside the existing 35°/s visualization envelope. Skip alone, idle time and
STOP do not trigger this return. The offsets/rates remain simulation settings;
they are not physical joint limits or human exercise instructions.

## Spot body routines and step announcements

`Applications/Spot/ExerciseTrainer/SpotBodyCatalog.cs` owns one to three robot
push-up-like repetitions and a brief body celebration. These are newly authored
schematic body offsets. No vendor choreography is reused. Every entry reports
`HardwareValidated=false`. Full robot SDK feasibility, physical balance/contact,
actual choreography availability and any required license are unconfirmed and
belong to P09/H2-S.

Push-up-like routines and celebration require confirmed simulated CENTER,
neutral body, valid room and localization. A repetition completes only after
its lowering/raising cycle returns to neutral; the counter counts the robot
demonstration, never a person's repetitions. The existing `body-demo` is retained
as a single-repetition preview alias. Ordinary body requests cannot silently
move to CENTER first.

The Spot simulator exposes `ISequencedSimulation` readiness for an announcement
before each route leg and each body repetition. Dialogue enables this sequencing;
the gateway waits for narration and releases only the current approved segment.
Explicit resume repeats the segment instruction before continuing its unfinished
part. Missing/failed/timed-out speech blocks that segment. Text-fixture operation
uses the same visible step state with a bounded announcement interval and no
network or audio requirement. Direct developer simulation controls retain their
explicit UI labelling and do not establish spoken-session acceptance.

## Pause, skip, replacement and STOP

During an executing child, pause holds the current pose, preserves its remaining
partial work and the parent progress, and cancels current narration. Explicit
resume checks readiness and repeats the appropriate instruction before continuing
that same remaining part. A second pause during resume narration cancels the
resume. Failed resume narration discards the paused child, so a later generic
Resume cannot revive motion that has lost its parent/result ownership.

During initial provider processing, initial pre-dispatch narration or the pending
proposal stage, pause discards that pending request. It requires an explicit new
request; Resume does not restore the discarded proposal. This differs from
pausing an already executing child, whose partial progress is retained.

Skip discards the **entire current request**, its unfinished partial movement,
queued future children/legs/repetitions and pending narration/provider result.
It records interruption and holds the pose while leaving the simulation session
available for a new request. Explicit `just talk`, refusal or replacement also
abandons prior work before starting the requested new dialogue/action. A user's
`done` is verbal acknowledgement and cannot claim physical completion or trigger
an automatic celebration. Exact opt-outs/done are handled locally, including while
provider or narration work is pending, before any new model request.

After a skipped Spot body pose, only an explicit station request initiates
neutral recovery, with an announcement before travel. A skipped route between
stations retains only the verified simulated edge/held coordinate needed for an
explicit station recovery. New rounds/body routines reject until CENTER/neutral
readiness is restored. No travel or body return runs merely because time passes.
Reachy follows the explicit-new-exercise recovery described above.

STOP invalidates the session and queues, cancels provider/speech/recognition work
and holds the simulated pose. It requires a new session to continue. Recording a
turn pauses active movement; recording and STT preserve the dialogue revision
captured when the recording started. A later control change discards that old
recording/transcript. Cancellation closes only the affected utterance for
pause/skip; session audio stays reusable until session-ending STOP.

Exact `slower`, `slow pace` and `normal pace` while acting or paused change the
validated pace only; they retain the same route/parent/count and cannot resume a
paused action. Other explicit replacements discard old work before new selection.

## Evidence limits

Shared tests cover parent completion/result correlation, per-step narration,
pause/resume, speech failure/cancellation, skip/replacement, stale results and
fresh session reset. Robot tests cover Reachy immutable catalog/recovery/repeat
and Spot CENTER/body/repetition/route readiness. Synthetic voice tests use
controlled task/output doubles; any cloud corpus or synthetic speech run has its
own result record. Those runs do not capture a participant microphone turn and
are not new human acoustic/usability acceptance.

P02 operator bridges remain a separate narrow hardware path. These session
actions do not acquire physical control or execute hardware trainer motions.
H1-R/H1-S still need actual device tests; P09 must implement full physical trainer
actions, and H2-R/H2-S must qualify them before participant robot sessions.
