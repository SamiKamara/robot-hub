# P05 saved-key live preview milestone — 2026-09-25

> Historical credential/live milestone. Current session-context evidence is in
> [P05_CONTEXT.md](P05_CONTEXT.md). The results below describe the earlier build.

**Final acceptance: 34/34 structured/action checks passed on both simulations.**
Provider/model: OpenAI `gpt-4o-mini`; prompts `reachy-preview-v3` and
`spot-preview-v4`; local exact-phrase provider `fixture-v2`.
Unity 2022.3.62f3, Windows Mono, base Git revision
`8c0fe81c11b83e58632b978d133d0751042ce45d` plus this milestone's working changes.
Artifact: `f729acf7a515aa0925434235d1dd0339af5ab081601e7bb6d76426be3c673877`.
[Portable evidence, including failures](P05_LIVE_EVIDENCE.json) ·
[Corpus and manuscript A–F mapping](P05_CORPUS.md).

## Scope and implementation

The owner entered the credential locally before this task. The packaged application
loaded it through ProviderSettings/Windows DPAPI and authenticated against the actual
OpenAI endpoint. The key was not read into a shell, printed, exported, saved anew or
placed in source/logs. Existing nonsecret preferences were not changed by the test.
Both branches used their saved/default model; normal live selection is still an
explicit scoped setting. These runs contain fixed synthetic text, no participant data,
no microphone/audio and no physical robot.

Added the explicit `live-acceptance` developer command and shell coroutine using the
normal connection test, simulation session, provider, inbox and validator. Normal
startup is unchanged; offline regression/isolation flags cannot be combined with live
acceptance. The guard was verified in two packaged negative launches (exit 1 before
any live case; unchanged guard implementation in final build). Live reports contain
only model/prompt/build, category, response kind/action, final state, failure code and
elapsed seconds. Optional failure screenshots are restricted to the synthetic corpus
and ignored output directory; the final passing run needed no such screenshots.

26 corpus inputs are tested offline through the full dialogue/validator/adapter
pipeline and live. Additional live checks: two connections, two rejected executions,
two immediate stops while HTTP is pending and two post-stop no-restart observations.
All five current model-selectable motion IDs are covered. Current hardware readiness
and future routine catalogs are not inferred from this preview.

The fixture now acknowledges "done" without claiming observed posture, repetitions
or fitness. Prompts explicitly distinguish supported motion, ambiguity, opt-out and
unsupported/cross-robot requests. Generic Reachy demo means its sole elbow preview;
Spot includes CENTER even if already there, with adapter-enforced body readiness.
The provider text limit now agrees with the 500-character response validator.
Failure messages expose fixed HTTP/network/parse codes, never exception payloads.

## Executed commands and outcome

Working directory for all commands: `C:/Users/samin/Desktop/Gradu/robot-hub`.

| Command | Outcome |
| --- | --- |
| `python tools/task.py doctor` | PASS: pinned editor and Windows support present |
| `python tools/task.py test fast` | PASS during development; the final build reran the same core/fixture/provider/simulator checks |
| `python tools/task.py build windows` | PASS on the final source, artifact above |
| `python tools/task.py live-acceptance` | Final run PASS, 34/34; both robots, live provider, text, simulated backend |
| `python tools/task.py test credentials` | PASS on final artifact; four dummy-key processes, relocated build, no plaintext |
| `python tools/task.py test integration` | PASS on final artifact; both modules, service/process lifecycle and shutdown veto |
| `python tools/task.py smoke` | PASS on final artifact; shell render/captures |
| `python tools/task.py test simulation --robot reachy --app personal-trainer` | PASS on final artifact |
| `python tools/task.py test simulation --robot spot --app exercise-trainer` | PASS on final artifact |

Final packaged simulation screenshots were inspected. Native click-through tooling
was unavailable; no new manual settings UI trial is claimed. Credential settings UI
has the separate earlier evidence in P05_CREDENTIALS.md. Live automation runs actual
rendered player sessions, not a Python reimplementation of the provider.

## Earlier failures and limitations

Four earlier runs failed and remain in the JSON report:

1. Generic Reachy demo returned Clarify instead of its sole Action; prompt clarified.
2. Spot body preview was rejected before a valid dialogue reply. At that point no
   failure code was retained, so the original cause remains unknown. Added sanitized
   diagnostics; later final body-preview request passed.
3. Spot elbow request returned Clarify instead of Refuse; cross-module rule clarified.
4. Spot CENTER request returned Refuse instead of Action; supported station behavior
   clarified, including the already-at-CENTER case.

All observed failed cases dispatched no movement. Tests were not relaxed to accept
the wrong kind/action. One final passing run is not an estimated reliability rate,
and kind/action checks do not establish semantic correctness of every response.
The earlier body rejection is not presented as diagnosed or definitively resolved.
Additional repeated-run language and wording review remain P05 work.

Action timings include simulated execution and are not pure model latency.
Priority-stop timing rounded to milliseconds was 0.000 s in the final local checks;
this is only a synchronous software-path observation, not a zero-latency or physical
stop claim. Live no-restart observation was one second; offline deferred-provider
checks separately deliver late responses after cancellation. HTTP 401, timeout,
invalid output and disconnection tests use doubles/injected faults, not measured
live outages. Dialogue remains stateless. Audio, hardware and participant evaluation
were not exercised; P05 and all physical gates remain open.

## Local release handoff

Verified all 199 manifest files before/after promoting the entire build to
`builds/latest/windows/`. Retained previous stable copy at
`builds/latest/windows-previous-20260925-043938/`. Graceful close of the old application
succeeded before replacement. Desktop `Robot Hub - Latest Build.lnk` has the correct
stable executable target, empty arguments and matching working directory; all paths
exist. Launched through the shortcut: responsive Robot Hub window, PID 36556, nonzero
window handle and correct stable process path. Left the normal application open.
No commit/push, manuscript edit or source-plan modification.
