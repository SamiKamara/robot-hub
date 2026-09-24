# In-app provider settings and persistent local API key

Owner decision 2026-09-24. **Implemented and offline-tested 2026-09-24.**
This replaces the temporary launcher/environment workflow. Native Windows DPAPI
CurrentUser is called through P/Invoke because Unity's current API profile does
not expose managed ProtectedData. There is no plaintext fallback or automatic
environment/reference-key import. See [evidence](../testing/P05_CREDENTIALS.md).
Actual live API authentication/model access remains pending.

## Required user flow

Open RobotHub.exe normally → Settings → AI provider. Show a masked API-key input,
model field, key status and **Save on this device**, **Test connection** and
**Remove saved key** actions. A saved key can be replaced through the same input.
Clear the input after successful save; display status, not the stored secret.
Saving and testing are separate: saved does not mean authenticated or model-access
verified. Saving/browsing settings must not make API calls or activate a robot.

On subsequent starts, load the saved credential automatically for the same Windows
user on that device. Do not ask for the key again when loading succeeds. Show the
selected dialogue provider and model, and allow choosing local fixture or live
OpenAI inside the app. Remember provider/model preferences by robot/app/backend;
a fresh installation defaults to fixture and simulation. Remembering live mode
does not send a request until the user submits text or explicitly tests connection.
The robot backend remains simulation by default regardless of provider preference.

## Storage and ownership

- One hub-owned provider credential store, shared deliberately by Reachy and Spot
  when OpenAI is selected. Do not duplicate the key per robot/application. Module
  settings contain provider references and model choices, not secret values.
- Windows target: protect the secret with DPAPI CurrentUser and store the encrypted
  blob at `%LOCALAPPDATA%/RobotHub/Secrets/openai.dpapi`. Nonsecret preferences go
  into a separate versioned settings file under `%LOCALAPPDATA%/RobotHub/`.
  Verify the chosen API in Unity 2022.3.62f3 and the standalone Mono build. If
  unavailable, report a storage error; never silently fall back to plaintext.
- Keep storage outside the repo, Unity assets, build directory, tracked JSON,
  PlayerPrefs, logs, screenshots and evidence exports. Builds/updates or moving
  the executable must not discard a saved key. This is local Windows-user storage,
  not cross-device synchronization or sharing between Windows accounts.
- Save atomically; a failed replace must leave the previous credential usable.
  Missing, corrupt, inaccessible or undecryptable storage gets a clear status and
  leaves the local fixture usable. Do not overwrite unreadable data on startup.
- Only allow credential/model/provider changes when no session/request is active,
  or first complete the existing cancel/stop/cleanup path. Remove clears disk and
  in-memory credential references and invalidates authentication status. No pending
  request may retain the old credential and dispatch after replacement/removal.
- UI storage is the normal source of truth. Do not automatically import secrets
  from the reference project or environment. Keep a developer environment override
  only if explicit and visibly identified; removal must not silently reactivate it.
- Temporary PowerShell launchers may remain as marked developer helpers during
  migration. They must no longer be necessary for normal live use after acceptance.

## Reference audit

Inspected SamiKamara/reachy1-unityproject at
`40767e74639ccbd934e29bb0639c992bd068d310` (source only, no secret files read):

- `Assets/ReachyControlApp/Scripts/ReachyRuntimeControlUI.cs`: masked input and
  Save key permanently around lines 24347–24379; SaveOnlineApiKeyFromRuntimeInput
  around 12553 clears the input and applies the stored key to the process;
  startup loads the local store around 2432.
- The preferred location is LocalApplicationData/ReachyControlApp/Secrets/
  online_ai_api_key.json (around 9535). TryWriteStoredOnlineAiApiKeySecret around
  10174 serializes the key into JSON. Robot Hub reuses the **interaction pattern**,
  but specifies Windows-protected storage instead of copying that plaintext format.
- `Assets/ReachyControlApp/LocalVoiceAgent/local_voice_agent_sidecar.py`, functions
  around 2008–2091, resolve/read that persistent store. Robot Hub's direct provider
  does not need to inherit its multiple fallback paths or sidecar environment sync.

[Inspected UI source](https://github.com/SamiKamara/reachy1-unityproject/blob/40767e74639ccbd934e29bb0639c992bd068d310/Assets/ReachyControlApp/Scripts/ReachyRuntimeControlUI.cs)
and [sidecar source](https://github.com/SamiKamara/reachy1-unityproject/blob/40767e74639ccbd934e29bb0639c992bd068d310/Assets/ReachyControlApp/LocalVoiceAgent/local_voice_agent_sidecar.py).
DPAPI scope reference: [Microsoft DataProtectionScope](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope).

## P05 acceptance additions

1. Save a nonproduction test credential through the actual packaged UI; fully quit
   and relaunch the executable, then verify automatic availability without re-entry.
2. Verify replacement, removal, failed save preserving the old value, corrupt store,
   absent store and decrypt/read failure. Use isolated test storage, never the owner's
   actual key. Confirm no plaintext secret in saved files or test output.
3. Verify one shared credential can serve both robot branches while provider/model
   settings stay scoped. Local fixture and menu browsing make no network requests.
4. Test save/load across copying or rebuilding the executable. Confirm model/key
   removal or change cannot leak into active/old-session requests.
5. Run explicit live checks from the in-app settings with the owner's key after
   offline acceptance. Record sanitized success/failure separately from save status.
   Real authentication, model access and both text-to-action branches remain open
   until observed; no hardware access is required for these tests.
