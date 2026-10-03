# Bounded session conversation — P05

Implemented 2026-09-25 in the shared Unity text dialogue path. Applies to both
current simulated trainer modules. This does not implement the future repeat or
exercise/routine library, audio, or physical robot state estimation.

## Ownership and limits

`FixtureDialogue` owns one `TrainerConversation` for its immutable SessionContext.
Providers receive a read-only `ConversationSnapshot` per request; they do not own
persistent dialogue state. A snapshot checks the full session identity, including
generation, robot, application, instance and backend, before the provider builds
or sends an HTTP request. A provider can be reused with a new session without
bringing history with it.

Keep at most six completed exchanges and 4,096 UTF-16 code units across user and
assistant text. An input is at most 512 and a validated reply at most 600 code units
(live parser limit is 500). Evict whole oldest exchanges until both bounds hold;
never split a user/reply pair. An explicit truncation marker tells the model that
older context is unavailable. No summarizer or hidden long-term memory is used.
The active request has one additional bounded input/reply outside the retained list.

There is no file serialization, transcript log, user profile or cross-session
conversation ID. STOP, disconnect/fault-induced session cancellation and End/switch
close and clear the memory, including pending text references. A closed memory
cannot be repopulated by late callbacks. In-flight immutable request copies are
released when their request ends; clearing managed references is not secure memory
erasure and cannot recall content already transmitted to the provider.

## Grounding and trust boundaries

A no-motion reply is retained with Talk, Clarified or Refused. A proposed action is
not retained as completed during processing, announcement, queuing or execution.
Only the locally correlated gateway result commits Completed, Rejected or Failed.
A provider timeout/invalid reply retains a fixed local ProviderFailed explanation,
not unvalidated generated prose. A newer provider failure must not be masked by
an older successful action when reporting the last attempt.

Action announcements use application-authored text from PreviewActionProfiles
(`preview-announcements-v1`). Free model action prose is discarded before display
or retention. This prevents an allowed body-demo from being described as an extra
CENTER navigation sequence, and prevents unsupported success/health promises in
the pre-motion announcement. Talk/Clarify/Refuse prose remains model-generated.

The request separates data from instructions:

- User text is replayed only as a user message; validated response prose only as an
  assistant message. JSON quoting prevents input from introducing extra message roles.
- The instruction channel contains the application profile and a generated summary
  of locally validated action IDs and outcome enums, with no user/model prose.
- Announcements and user claims are not execution evidence. Human statements such
  as "done" cannot become observed posture, repetition or fitness evidence.
- Outcomes refer to historical dialogue-dispatched simulated actions. Operator-button
  actions are not in this history, and historical completion is not current pose or
  station telemetry. Fresh adapter validation still controls every new proposal.

This limits instruction/data mixing but is not a proof that an LLM will never
misinterpret dialogue. The validator, session generation and priority stop remain
the execution boundary. Repeat/easier/another still require clarification in this
preview, even when a completed preview exists in memory. After validation, the
dialogue replaces any valid response to the four bare English follow-ups (again,
repeat, another, easier; case/whitespace/terminal punctuation ignored) with a fixed
clarification. This prevents a model-inferred repeat observed during live testing.
It is a narrow deterministic rule, not a general natural-language intent detector;
other phrasings still depend on the provider and action validation.

## API and user visibility

Each request carries the bounded user/assistant message array and sets `store:false`.
No `conversation` or `previous_response_id` is supplied. This follows the manual
conversation-input approach described in the [official OpenAI conversation-state
guide](https://developers.openai.com/api/docs/guides/conversation-state), checked
2026-09-25. This setting is not a claim about every provider retention policy.
The currently verified live model remains gpt-4o-mini.

Settings and the live introduction explain that recent turns are sent with each
submitted request. The simulation shows the retained turn count and whether older
turns were discarded. Saving credentials and starting/browsing a session still make
no model request. The fixed greeting connection test has no history or motion path.

The local provider is an exact phrase fixture, not NLU. It supports two explicit
memory probes: "what did i ask last?" and "what happened to the last preview?".
The latter reports retained verified outcomes, including a newer provider failure.

## Verification and review data

TrainerConversationChecks cover bounds/whole-turn eviction, snapshot immutability,
same-session recall, truthful completion/rejection/failure, timeout, stop/disconnect,
late replies, and owner mismatch. Fake HTTP checks inspect message roles, escaping,
absence of raw dialogue from instructions, and lack of server conversation IDs.
Packaged integration checks seed history and verify clearance across six actual
simulation session replacements.

The live command exercises a 40-input corpus plus multi-turn memory/outcome cases.
`live-acceptance --review` additionally writes parsed replies from these fixed
synthetic cases to ignored `test-results/live-synthetic-review.json` for semantic
inspection. Normal app conversations and ordinary live acceptance do not produce
that review file; provider logs and portable evidence stay metadata-only. Review
artifacts are test material, never participant data or user-study results.

See [context evidence](../testing/P05_CONTEXT.md) for actual results and limits.
