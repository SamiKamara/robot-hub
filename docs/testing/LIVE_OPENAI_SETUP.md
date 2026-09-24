# OpenAI live text setup — P05 pending live verification

In-app credential settings are implemented and offline-tested. See
[P05 credential evidence](P05_CREDENTIALS.md). Actual API authentication and
model access have NOT yet been verified. No real key was used in automated tests.

## Normal application flow

1. Open **Robot Hub - Latest Build** on the Desktop (or RobotHub.exe normally).
2. Choose a robot and its application. Keep **Simulation** selected.
3. Open **Settings / AI provider**. Enter the API key in the masked local field
   and choose **Save on this device**. The field clears; the status confirms local
   storage, not authentication. Never paste the key into chat or source/config files.
4. Choose **OpenAI live**, enter an accessible model ID, and choose **Save provider
   and model**. The initial model suggestion is gpt-4o-mini; account access is
   unverified. The screen displays the actual saved selection/model.
5. Choose **Test connection**. This sends a fixed greeting to OpenAI using the
   saved model and key, validates the reply, and never sends actions to a robot.
   Failure messages do not expose the key or response. Cancellation is available.
6. Return, start the simulation, and try a non-identifying greeting and a supported
   preview. Verify the header indicates OpenAI live. Use STOP during a separate
   in-flight trial. End the session before changing provider/model/key.
7. Repeat with the other robot. The same key is available; each branch has its own
   provider/model choice. Select and save **Local fixture** for offline use.

The key reloads on future normal starts. Storage is Windows DPAPI CurrentUser at
`%LOCALAPPDATA%/RobotHub/Secrets/openai.dpapi`; nonsecret preferences are separate.
**Remove saved key** clears disk and in-memory references. Startup/menu browsing,
save and simulation startup do not themselves send a model request. Remembered
live preference sends submitted text only after Send test text. No environment
or reference-project key is automatically imported. tools/start-live.cmd is now
only a compatibility launcher for the latest tested normal build.

No voice/audio is sent. Requests remain stateless and set store:false; this is not
a claim about all provider retention policies. Avoid identifying participant data.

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

Regression commands force fixture mode and isolated settings. `test credentials`
uses four separate processes and a copied build with dummy keys only. Explicit
`--test-settings-root` is restricted to a robot-hub-credentials-* directory under
system temp and disables all live requests. Do not use that flag for normal use.

## Evidence still required

Record the actual model, prompt revisions, build hash, robot/app, live text mode,
input category and validated action outcome for each robot. Test talk/refusal,
allowed action, wrong-robot request, ambiguity, stop while waiting, timeout and
missing/invalid credentials. Retain sanitized metadata only. No live success may
be inferred from fake HTTP tests. Broader corpus/A–F mapping also remains open.
