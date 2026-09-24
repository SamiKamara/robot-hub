# P05 credential milestone — 2026-09-24

Implemented and offline-tested on Windows with Unity 2022.3.62f3 / Mono.
Base Git revision: `9c9f4cbd2cf8ddc34e7aa9ab20497110ff6823cd`, plus the uncommitted
credential changes. Artifact:
`f80f3920978b28ca1de2cfa15e7a615eaf08a704dfb0f5e2b3f8278e4228c3bb`.
[Portable summary](P05_CREDENTIALS_EVIDENCE.json).

## Behavior

HubShell exposes Settings outside active sessions, masked key entry, save/replace,
remove, scoped provider/model selection, and explicit cancellable connection test.
ProviderSettings owns one shared key and a separate versioned preference file.
WindowsCredentialProtection invokes native CryptProtectData / CryptUnprotectData,
with UI_FORBIDDEN and without LOCAL_MACHINE (CurrentUser). Managed ProtectedData
was unavailable in the Unity API profile; the initial compile failure was fixed
with the native implementation. No plaintext fallback was introduced.

Save uses a unique adjacent encrypted temporary file, flush, and atomic replacement.
Read/decrypt failures leave the stored data untouched and the fixture available.
Failed replacement/removal preserves the previous disk and memory value. Model/key
changes are blocked while a session or connection test exists. Connection testing
only validates a fixed greeting response; there is no adapter/action dispatch path.
Normal startup ignores old environment credentials. The compatibility start-live
helper now opens the tested normal build and does not collect keys.

API references: [CryptProtectData](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata)
and [CryptUnprotectData](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptunprotectdata).

## Executed checks

All commands below ran from `robot-hub/` and passed:

- `python tools/task.py doctor`
- `python tools/task.py test fast`
- `python tools/task.py build windows`
- `python tools/task.py test credentials`
- `python tools/task.py test integration`
- `python tools/task.py test simulation --robot reachy --app personal-trainer`
- `python tools/task.py test simulation --robot spot --app exercise-trainer`
- `python tools/task.py smoke`

ProviderSettingsChecks runs in the editor and standalone: missing/corrupt/tampered
stores, real native DPAPI round trip, replacement, read-only replacement/removal
failure, exclusive file-lock read failure, previous-key preservation, scoped
preferences, invalid input, active-session/request guard, disk plaintext scans,
removal/reload, corrupt preferences and cleanup of temporary encrypted files.
Tampering exercises decryption failure; a second Windows account was not used.

`test credentials` starts four separate player processes (save/reload/remove/absent),
with the latter three running a full copied build outside the checkout. It checks
shared key availability, isolated module/backend preferences, active simulation
mutation rejection, post-cleanup replacement and absence after removal. Request
counter stays zero; plaintext dummy values are absent from secret/preference files
and player logs. Storage is under a uniquely generated system-temp directory.
No normal user key store is loaded by regression commands.

Windows Computer Use also exercised the real packaged UI with an explicitly
isolated test directory and a nonproduction dummy value: masked entry, save/input
clearing, full quit/relaunch, automatic load status, removal and provider selection
save. The screen labels isolated storage and disables network tests. Owner data
and reference-project secrets were not accessed.

## Promotion and limits

Promoted the complete tested build to `builds/latest/windows/` after passing suites.
All 199 manifest files were checked against source and staged copy. The preceding
working build remains in `builds/latest/windows-previous-20260924-232907/`.
Desktop shortcut target, empty arguments, working directory and file existence
were checked. Launch through the shortcut produced a responsive Robot Hub window
(PID 42324); UI inspected and left at robot selection with no active session.

Actual API authentication, model access, explicit live connection-test success and
both live text-to-action branches are NOT RUN. P05 context/corpus/A–F and live
acceptance stay open. No speech, physical robot or participant evidence is claimed.
Native/managed secret buffers exist while needed; the protection is at rest, not
protection from code running as the same Windows user. No claim of cross-account
or cross-device testing is made. Original plans/manuscript unchanged; no commit/push.

Final review added an idempotent removal case for a never-created store. The final
build repeated fast, credential, integration, both simulation and smoke suites;
all pass, and its shortcut launch was reverified. The detailed UI save/reload test
used the immediately preceding artifact recorded in JSON; only this missing-store
removal branch changed afterward. No normal user credential was added.
