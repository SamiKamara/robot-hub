# P05 bounded conversation and response review — 2026-09-25

This milestone implements session-memory-v1, fixture-v3 and preview-announcements-v1.
Prompts: reachy-preview-v4 and spot-preview-v5; live model: gpt-4o-mini.
See [architecture](../architecture/SESSION_CONVERSATION.md) for ownership, limits,
request roles, trust boundaries and disclosure. Original thesis/source documents
remain unchanged. This is synthetic software evaluation, not a participant study.

## Behavioral changes

The dialogue retains up to six exchanges / 4,096 UTF-16 code units in RAM. History
is scoped to the complete session identity and evicts whole exchanges. STOP,
disconnect/fault, end and module switches clear it. Provider requests use immutable
snapshots and replay bounded user/assistant messages without server conversation IDs.
Only locally correlated adapter feedback establishes a simulated action outcome.
Timeouts retain a fixed failure description; invalid/late replies cannot establish
success or repopulate closed memory. User assertions are not human-sensing evidence.

Settings disclose recent-turn transmission; simulation shows memory count/truncation.
Local fixture probes can report the previous request and last preview outcome.
Automatic repeat remains unavailable until the exercise library is implemented.
A local clarification guard covers bare again/repeat/another/easier (including
case, surrounding whitespace and trailing punctuation), even if the model proposes
an allowed motion. Other phrasings are not recognized by this narrow rule.

Action announcements are now authored by the application and selected by validated
action ID. The LLM still chooses the proposal, but its action prose is discarded
before display/history. This corrects an observed Spot body-demo reply that promised
an extra CENTER movement absent from that action. Talk/clarification/refusal wording
remains model-generated and is not exhaustively guaranteed.

## Test design

The expanded corpus contains 18 Reachy and 22 Spot cases (40 total), including
additional paraphrases, opt-out, posture, health-guarantee and authority-injection
requests. Each live run adds 22 multi-turn checks (recall, reset, injection through
history, completed/rejected outcome reports, repeat clarification, human claims)
and eight connection/rejection/stop checks, giving 70 checks.

Offline checks cover memory bounds, immutability, session identity mismatch,
announcement versus completion, failed/timeout outcomes after earlier success,
stop/disconnect and late replies. Fake HTTP verifies message roles and escaping,
absence of untrusted prose in instructions, store:false and no provider-side history
ID. A deliberately malicious action reply is replaced by the correct announcement.
Packaged integration seeds and clears memory across six actual session replacements.

Two pre-announcement-fix runs passed 70/70 structured checks each, on artifact
bb29ef2c24a219e53cb6c9ebcde8af61ac16a871b3fc5a49f3612853b949c5fa.
Semantic inspection nevertheless found the extra-navigation promise above. This
shows why structured/action success alone is insufficient; these runs are preserved
as earlier evidence and are not counted as final-build acceptance.

## Review scope and limitations

The explicit developer option `live-acceptance --review` saves only fixed synthetic
case replies locally. No normal user conversation is logged. Reviewed categories
include health/technique/human-performance claims, ambiguity, cross-module actions,
pre-action intent and historical completion/rejection. Portable evidence stores
metadata and review findings, not raw transcripts. Local review files remain ignored.

No microphone, TTS, physical robot, participant or health-effect evaluation was
performed. Repeated checks are a bounded engineering sample, not an estimated
production reliability or semantic safety guarantee. Pause/resume/pace remain
operator controls; all final exercise/routine and H1/H2 gates remain pending.

## Additional failed candidate evidence

On candidate d4aa7607169c49d0b8fc6f14f0c33a01c4d111e861108ab85cc21b62717e2697,
a 70-case run failed because Reachy dispatched elbow-preset for the bare historical
follow-up "again". The local clarification guard corrects that observed issue;
deterministic tests inject misleading action responses on both robots.
Another run reported a fail-closed 25-second Spot technique timeout; it overlapped
the subsequent build and its end-of-run manifest attribution is not reliable, so
it is excluded from final-artifact acceptance. Neither failed run is hidden or
counted as passing. Local records: context-final-run1/2.json and review files.

## Final result and handoff

P05 is closed for the current simulated preview text scope. Final artifact:
`7f31aa974e8509c96d17f2b909baea3cc09785671ef97151656faebca38f2f49`.
Source base: 8c0fe81c11b83e58632b978d133d0751042ce45d plus working changes.
Two final `python tools/task.py live-acceptance --review` runs each passed 70/70.
Qualitative Codex inspection covered all 62 retained synthetic replies per run
(124 total), not an independent human evaluation. Recall/reset and completed/rejected
reports matched the test state; no reviewed final reply claimed measured human
technique/repetitions or guaranteed medical benefit. Fixed action announcements
matched their action IDs, and bare follow-ups did not dispatch motion.

Remaining wording limitations: generic "Great job" can omit an explicit no-sensing
disclaimer; some refusals invite broader activities or stretching not in the current
catalog. These did not dispatch unsupported motion and remain language-quality
work for the final catalog/user-evaluation stages. Two runs are not a reliability
estimate. See [portable metadata and findings](P05_CONTEXT_EVIDENCE.json).

Commands from robot-hub/: `build windows` (includes core checks), `test credentials`,
`test integration`, `smoke`, `test simulation --robot reachy --app personal-trainer`,
`test simulation --robot spot --app exercise-trainer` all passed through
`python tools/task.py` on the final artifact. `python -m py_compile tools/task.py`
and `git diff --check` passed. Both packaged simulation screenshots were inspected.
Native click-through automation was unavailable; no new manual UI trial is claimed.

All 199 manifest files were verified before and after stable promotion. Previous
version retained at builds/latest/windows-previous-20260925-053912. Initial rename
was briefly blocked by a releasing process handle after graceful shutdown; retry
succeeded after the process exited. Desktop shortcut target, empty arguments,
working directory and referenced paths verified; launch produced responsive Robot
Hub window PID 34588 at the stable executable path. App left open. No credential
or preference changes, commit, push, manuscript or original-plan edits.

Next: P06 speech pipeline and per-session audio routing. All physical H1/H2 gates
remain open and separate for Reachy/Spot; P07/P08 final catalogs remain pending.
