# P04 command gateway — initial implementation

CommandGateway consumes an in-memory dictionary with exactly nine fields:
version (int 1), requestId and generation (canonical GUID strings), robot,
application, instance, backend (simulated), action and parameters (dictionary).
It validates the complete context before dispatch. ProposalJson now provides a restricted JSON decoder; there is no externally exposed network endpoint.

Capabilities reflect current adapter preview commands plus pause/resume/stop and,
for Spot, set_pace(level: slow|normal). Motion preview parameters are empty;
therefore arbitrary numeric targets, including NaN/infinity, are rejected. These
are development previews, not the final trainer action library. PreviewActionProfiles now intersects adapter capabilities with the selected robot/application allowlist. Unknown applications are refused. Final trainer routines and their calibrated bounds remain P07/P08 work.

The session retains up to 256 request results; duplicate requests return current
feedback without replay. Reusing an ID for another validated payload is rejected.
The limit refuses new ordinary commands; stop bypasses it. A motion ID is reserved
before dispatch, so an ambiguous exception stops/invalidate the session, never
retries it. Acceptance, running, completion, rejection and interruption remain
separate. Poll reads adapter feedback; no elapsed-time inference of completion.

STOP invalidates dispatch before cancelling the exposed CancellationToken and
stopping the adapter in finally. Throwing cancellation callbacks cannot suppress
stop. Disconnect/fault invalidates pending provider results. The OpenAI provider adopts the token and generation contract and passes offline
checks; live model/audio cancellation still needs actual integration acceptance.

The shell's motion, pause/resume, pace and STOP buttons use this gateway. Internal
simulator regression helpers can still exercise adapters directly. There is no
hardware gateway and no recognition/STT connection yet. P04 is complete for the simulation/fixture scope.
Strict JSON decoding, preview app profiles and the bounded provider-result inbox are now implemented. The fixture dialogue flow and cancellation checks are also implemented; see FIXTURE_DIALOGUE.md. Current continuation is specified in ../status/CURRENT.md.

A bounded 128-entry memory ring records fixed event codes, opaque IDs and local
simulation time; it never stores raw proposals, speech or credentials. No event
export or real stop-latency measurement is claimed. Unit/packaged checks cover
wrong context, cross-robot actions, extra fields/parameters, invalid numbers,
duplicate/conflicting IDs, completion replay, stop with callback failure and
late proposal after stop/disconnect. Build and packaged integration pass.


## Restricted JSON decoder and bounded inbox

ProposalJson accepts JSON objects, strings and int32 only, matching the current
schema. Arrays, null, booleans, fractions/exponents and nonfinite numbers are
rejected because no current field accepts them. Limits: 4096 characters, 512
characters per decoded string, 16 fields/object, root plus one nested object.
Duplicate keys are rejected after escape decoding. Unicode surrogate pairs,
control characters, integer overflow, leading zeros and trailing data are checked.
Schema validation still rejects unknown/missing fields and wrong value types.
This is intentionally not a general-purpose JSON library.

ProposalInbox accepts at most eight raw results and drains one per Unity update.
Producer enqueue is lock-protected; parse/dispatch and PriorityStop run on the
owner thread. Stop cancels the gateway token, clears/closes the inbox and refuses
late results. Recognized stop must call PriorityStop directly, never enqueue behind
motion proposals. Actual speech recognition is not implemented. There is no
motion retry or automatic resume after a busy rejection. Invalid JSON returns the
fixed code invalid-json without recording its content.

Session construction owns an inbox. Tests cover malformed/duplicate/escaped keys,
unsupported values, bounds, valid JSON-to-motion, queue saturation, stop before
processing, stop during motion and disconnect clearing pending results for both
robot profiles. These run in the editor build checks and packaged ContractChecks.
