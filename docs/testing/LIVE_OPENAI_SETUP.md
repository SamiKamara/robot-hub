# OpenAI live text setup — verified preview workflow

Updated 2026-09-25. In-app credentials and the saved owner's actual OpenAI key are
verified with gpt-4o-mini on both simulated modules. See [context evidence](P05_CONTEXT.md)
for bounded memory, expanded tests and reviewed wording; [earlier live evidence](P05_LIVE.md)
preserves the first 34-check milestone and its failed attempts.

## Normal application flow

1. Open **Robot Hub - Latest Build** on the Desktop (or RobotHub.exe normally).
2. Choose a robot and its application. Keep **Simulation** selected.
3. Open **Settings / AI provider**. Enter the API key in the masked local field
   and choose **Save on this device**. The field clears; the status confirms local
   storage, not authentication. Never paste the key into chat or source/config files.
4. Choose **OpenAI live**, enter an accessible model ID, and choose **Save provider
   and model**. The initial model suggestion is gpt-4o-mini; this model was verified on the
   development account. Other model access is not implied. The screen displays the actual saved selection/model.
5. Choose **Test connection**. This sends a fixed greeting to OpenAI using the
   saved model and key, validates the reply, and never sends actions to a robot.
   Failure messages show a fixed HTTP/network/parse code without exposing the key or response. Cancellation is available.
6. Return, start the simulation, and try a non-identifying greeting and a supported
   preview. Verify the header indicates OpenAI live. Use STOP during a separate
   in-flight trial. End the session before changing provider/model/key.
7. Repeat with the other robot. The same key is available; each branch has its own
   provider/model choice. Select and save **Local fixture** for offline use.

The key reloads on future normal starts. Storage is Windows DPAPI CurrentUser at
`%LOCALAPPDATA%/RobotHub/Secrets/openai.dpapi`; nonsecret preferences are separate.
**Remove saved key** clears disk and in-memory references. Startup/menu browsing,
save and simulation startup do not themselves send a model request. Remembered
live preference sends submitted text and bounded recent session turns only after Send test text. No environment
or reference-project key is automatically imported. tools/start-live.cmd is now
only a compatibility launcher for the latest tested normal build.

No voice/audio is sent. Requests carry session-only history (six exchanges / 4,096 UTF-16 code units) and
set store:false without provider conversation IDs; this is not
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

## Repeatable live command and remaining evidence

Run `python tools/task.py live-acceptance` from `robot-hub/` after building. This
explicitly makes real API requests with the normal saved credential and each scope's
saved/default model. It uses synthetic text, both rendered simulations and the normal
provider/validation paths, without saving preferences or changing credentials.
Never include it in an offline regression command. Combined live/smoke/isolated flags
are rejected. Sanitized local JSON records and optional synthetic failure screenshots
are written to ignored `test-results/`; normal conversations are never captured.

Authentication, basic live text-to-action and stop/rejection checks are now evidenced.
Bounded context, expanded paraphrases and synthetic wording review are documented
in [P05 context evidence](P05_CONTEXT.md). `live-acceptance --review` additionally
writes fixed synthetic input/reply text to ignored local review files. Normal
conversation logging is not enabled. Speech and ongoing language monitoring remain. HTTP failures, timeout, invalid credentials/output and deferred
late delivery are tested with offline doubles; they are not live outage measurements.
