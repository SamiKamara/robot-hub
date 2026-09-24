# OpenAI live text setup — P05 pending live verification

**Superseded product workflow (2026-09-24):** the owner requires in-app key entry and persistent local reuse. Implement [LOCAL_CREDENTIALS.md](../architecture/LOCAL_CREDENTIALS.md) next. The instructions below describe only the existing temporary launcher, not the intended normal workflow. The user confirmed it launched, then closed it; no live API result was verified.


No API key was available during implementation. Live requests have NOT been run.
Offline fake-HTTP, build and packaged regression checks pass; P05 remains open.

## Local launch

1. Double-click tools/start-live.cmd in the repository.
2. Enter a model ID available to your API project. Enter uses gpt-4o-mini as the
   documented structured-output example; account access has not been verified.
3. Paste your API key at the hidden local prompt. Do not paste it into a chat,
   source file or command argument. The launcher does not write a key file or
   change persistent environment variables. It passes key/model to the new app's
   process environment and restores the launcher's old environment afterward.
4. Choose either robot and its simulation. Confirm the header says OpenAI live.
5. Try a non-identifying request such as "Say hello without moving", then a
   supported simulated preview. STOP remains available and cancels the HTTP task.
6. Close this app and launch normally for the entirely local phrase fixture.

The app launches only simulated robots. No cloud request occurs merely by opening
menus or starting the simulator. Submitted text and the selected app prompt go to
OpenAI when Send test text is pressed. Avoid identifying participant material.
Exact stop input is handled locally. No voice/audio is sent. No conversation
history is sent; every request is stateless. The API call sets store:false; this is
not a claim about all provider retention policies.

## Implementation and limitations

OpenAiTrainerProvider sends HTTPS POST to the fixed api.openai.com/v1/responses
endpoint, disables redirects, uses a strict structured text schema, limits output
tokens, bounds response bytes, verifies completed status and rejects refusal,
malformed output, unknown actions and extra reply fields. HTTP failures have a
sanitized status-only message and are never automatically retried. Input text,
response bodies and the key are not logged by this provider. The gateway creates
session/request IDs locally; the model cannot pick another session. Requests use
cancellation and a 25-second timeout. Completed network replies still go through
application capabilities and the existing JSON/action validation pipeline.

Motion proposals are data, never direct SDK calls. The response envelope uses
Unity DTO decoding; the generated reply uses the strict local object parser.
Model reply text is untrusted output; live refusal/health/technique behavior still
needs evaluation, and prompts alone do not establish safe behavior. Final trainer
routines, live speech and physical SDKs remain unavailable.

Regression smoke flags force the local provider, even if --live-provider was also
provided. Ordinary launch needs no credentials. The live launcher was syntax-
checked but not interactively run with a real key. Current Windows policy was
RemoteSigned; no machine policy was changed.

Official documentation inspected 2026-09-24:
- [Structured outputs](https://developers.openai.com/api/docs/guides/structured-outputs)
- [Text generation / Responses API](https://developers.openai.com/api/docs/guides/text)

## Evidence still required

Record the actual model, prompt revisions, build hash, robot/app, live text mode,
input category and validated action outcome for each robot. Test talk/refusal,
allowed action, wrong-robot request, ambiguity, stop while waiting, timeout and
missing/invalid credentials. Retain sanitized metadata only. No live success may
be inferred from fake HTTP tests. Broader corpus/A–F mapping also remains open.
