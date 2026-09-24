# P05 local trainer profiles and provider seam

**Credential plan update 2026-09-24:** in-app key entry and persistent protected storage are now required by [LOCAL_CREDENTIALS.md](LOCAL_CREDENTIALS.md). Runtime implementation is pending; launcher-only/process-only persistence is not the target design.


2026-09-24. P05 in progress; no live model call or P05 completion claim.

Reachy and Spot own separate Resources/TrainerProfiles prompt texts in their app
folders, revision reachy-preview-v1 and spot-preview-v1. These specify optional,
non-pressuring interaction, truthful feedback, scope refusal and supported preview
actions. They are packaged/checked at startup; the phrase fixture does not execute
them through a language model. Any future live provider must explicitly use them.

ITrainerProvider returns Task<TrainerReply> with Action/Talk/Clarify/Refuse, short
text and optional action. FixtureDialogue validates response type, text length,
capability and action presence before building a contextual JSON command. Motion
still passes the strict gateway/adapter. Async providers must return promptly,
observe their request CancellationToken, and never perform robot actions directly.
Each request has a 5-second local simulation-clock deadline. Timeout and stop
cancel its token; late completions are ignored and faults observed without logging
raw content. No movement retry occurs. Actual network/provider behavior is untested.

LocalTrainerProvider fixture-v1 matches exact case-insensitive trimmed phrases:

| Input | Result |
| --- | --- |
| hello / hi / just talk | Robot-specific introduction without movement |
| demo / show me a demo | Reachy elbow preview or Spot RIGHT preview |
| show the elbow preview | Reachy-only elbow preview |
| go left / go to left | Spot LEFT |
| go center / go to center | Spot CENTER |
| go right / go to right | Spot RIGHT |
| body preview / show the body preview | Spot body demo, adapter still requires CENTER |
| again / easier / another / repeat | Clarify; no inferred motion |
| stop | Priority cancellation before provider call |
| Other input | Fixed scope refusal; no movement |

No transcript/conversation history is retained. The UI input resets with the session.
This is a deterministic fixture, not general language understanding or personalized
training. Planned micro-breaks, repeat/celebration and full routines remain absent.
Pace/pause/resume remain direct operator controls, not this phrase provider's actions.

TrainerProviderChecks is the executable local corpus: prompt presence/distinction,
paraphrase mappings, talk, ambiguity, injection/health/technique/unsupported and
cross-module refusals, deferred timeout, token cancellation, invalid action output
and late reply. FixtureDialogueChecks and packaged simulation tests retain full
JSON-to-motion cancellation checks. All pass on the recorded build.

Remaining P05: broader corpus and manuscript A–F traceability, additional malformed
provider result cases, session context policy, provider configuration and a real
text-to-action live-provider run with recorded model/prompt/provider versions.
Fixture results cannot close that acceptance. No SDK, network, speech/audio,
physical robot or participant evidence was produced.
