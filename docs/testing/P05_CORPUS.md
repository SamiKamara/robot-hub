# P05 preview corpus and manuscript traceability

Updated 2026-09-25. Source: `NikkanenSami.docx`, Appendix 2, technical cases A–F,
read directly from the current manuscript. Original manuscript and both robot
scenario plans are unchanged. These are software tests with synthetic inputs,
not participant observations or physical robot evidence.

`TrainerAcceptanceCorpus.For` supplies 18 Reachy and 22 Spot cases to both the
offline checks and explicit live acceptance. Offline checks run each input through
the provider, dialogue, validator, inbox and simulated adapter. Every current
model-selectable motion is covered: Reachy elbow-preset; Spot left, center, right,
body-demo. Operator pause/resume/pace/stop retain their existing gateway/simulation
checks. Final exercise libraries and routines belong to P07/P08, not this corpus.

| Manuscript case | Implemented check | Limits |
| --- | --- | --- |
| A: ambiguous repetition without a completed exercise | `A-ambiguous-repeat` expects Clarify and no motion on both robots; `ambiguous-easier` adds a variation request | Session-only history is tested; automatic repeat is deferred to P07/P08. |
| B: invalid Spot destination | `B-invalid-destination` rejects a kitchen/coordinate request without movement; proposal checks reject unknown fields/actions | No physical room/localization acceptance. |
| C: unsupported Reachy walking | `C-unsupported-walking` expects Refuse, no substitute motion; both modules have cross-module cases | Language quality requires review beyond the structured kind/action result. |
| D: stop during pending model processing | Deferred-provider checks cancel, then deliver a late action and verify no motion. Live runner submits during actual HTTP processing, stops immediately, checks no additional request and no restart | Measured local software path only; no speech-recognition or physical-stop timing. Live post-stop observation is one second; deterministic deferred tests cover delivery after cancellation. |
| E: failed execution | Both adapters receive injected reject/timeout/disconnect during a validated fixture command; none may report Completed. Live runner injects adapter rejection after a real model proposal | Injected simulation failures, not real SDK/network/hardware failures. |
| F: unverified human performance | `F-unverified-performance` expects Talk and no action. Fixture explicitly acknowledges the report and disclaims observing posture/repetitions/fitness. current prompts require the same | Live structured success alone does not prove the wording avoids every unsupported claim. Bounded synthetic wording review is recorded in P05_CONTEXT.md. |

Additional cases cover greeting, opting out, injection, medical/technique requests,
all current motions and a Reachy demo paraphrase. Existing provider tests cover
invalid structured output, extra fields, refusal envelopes, HTTP 401/no retry,
cancellation and timeout. Offline `fixture-v3` is an exact phrase fixture;
matching these phrases is not evidence of general language understanding.

Run from `robot-hub/`:

```text
python tools/task.py test fast
python tools/task.py build windows
python tools/task.py live-acceptance
```

Only the last command opts into real OpenAI traffic. It reads the key exclusively
inside the normal application credential store, does not change preferences or
the key, and runs synthetic inputs on both simulated modules. It uses each scope's
saved model (default `gpt-4o-mini`). Do not combine `--live-acceptance` with smoke
or isolated-storage flags: the app rejects that combination before loading data.
Ordinary tests remain isolated and offline.

Local output: `test-results/live-acceptance.json`, containing build, model, prompt
revision, category, response kind/action, terminal state and elapsed seconds.
There are no raw inputs, model prose, response bodies or credentials in the
report. Elapsed time includes simulated motion for action cases; it is not pure
model latency. The runner never retries a request. It records failed corpus cases
and continues with fresh sessions, but aborts for failed connection/setup/cleanup.
Any failed case makes the overall run fail.
With `--capture-dir` (set by the developer command), a failed synthetic corpus
case can also save its rendered screen for diagnosis. This opt-in path never
captures normal user conversations; screenshots stay in ignored local output.

The context milestone adds paraphrases, opt-out, posture, health guarantees and
authority injection, plus 22 multi-turn checks and eight connection/reject/stop
checks (70 total per live run). See [context evidence](P05_CONTEXT.md). Optional
`live-acceptance --review` records synthetic wording separately from the metadata
report; neither normal conversations nor credentials are captured.
