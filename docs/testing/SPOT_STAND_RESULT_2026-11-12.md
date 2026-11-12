# Spot basic stand test — 2026-11-12

The owner requested launching Robot Hub and repeating the previously successful
basic standing test. **The actual robot returned successful motor-start and stand
completion, followed by verified STOP/motor-off and acknowledged control release.**
Evidence is the agent-observed Hub UI and its real hardware trace; the owner has
not separately reported a visual movement outcome for this run.

## Context and preparation

- Owner confirmed the current normal supported belly-down starting pose, clear
  level area and the previously used independent physical shutdown at hand.
- PC Wi-Fi: `Samin netti`, `10.63.53.171/24`; Spot endpoint `10.63.53.6`.
- Authenticated identity: `spot-BD-21510010`, robot `5.2.1`, SDK `5.2.0`.
- App: Spot → Exercise Trainer Software → Hardware operator diagnostics,
  no AI/voice, `stand_only=true`, custom pitch disabled.
- Existing approved identity, stop/emergency policy and monitoring criteria were
  retained. Only endpoint and scope (`stand_only`, preset `stand`) changed.
  The earlier pitch numbers remain unused in this restricted scope.

The Desktop shortcut initially opened a Hub with default settings. The prepared
Spot profile/protected password existed in the Codex package's redirected
`LocalCache/Local/RobotHub`, while this ordinary shortcut launch used the standard
`C:/Users/samin/AppData/Local/RobotHub`. With no active session, the app was closed;
the existing Spot JSON and unchanged DPAPI-encrypted password file were copied to
the standard store. Source settings were backed up under that store's
`Backups/spot-stand-20261112-115626/`. No password was displayed/decrypted by this
repair, and the original package store was preserved. Normal shortcut restart
then loaded the saved runtime/username/profile and authenticated successfully.
Other robot/provider settings were not migrated in this narrow repair.

## Observed actual sequence

Times are 12 November 2026, Europe/Helsinki, taken from UTC trace events.

| Step | Recorded result |
| --- | --- |
| Connect / Read state | Correct serial/version, motors off, time sync ready, E-stop clear, faults none; fresh samples around 0.04–0.08 s |
| Acquire control | Accepted at 11:58:08; control held shown in fresh state |
| Start motors | Completed at 11:58:20; measured motors on |
| Operator test: stand | Completed at 11:58:35; standard SDK stand and fresh settled measurements admitted completion |
| STOP | StopVerified at 11:58:52; safe-power-off path completed |
| Release | Acknowledged Completed at 11:58:52; Hub returned to settings without an active session |

Final measured motor-off sample was valid, age `0.06796 s`, maximum velocity
component `0.005269` (SDK linear/angular units). This is an observed sample, not
a measured safety-performance guarantee. No custom pitch, walking, trainer,
fault injection or independent radio-cutoff activation was attempted.

## Artifact, evidence and handoff

Unchanged artifact:
`a08d610a91f8036d000f6e254e74e8ee20b1c42ad14736797bb209a2639f6607`.
All 167 manifest files matched in both `builds/windows/` and
`builds/latest/windows/`. Desktop shortcut target/empty arguments/working directory
and referenced paths were checked; actual shortcut launch produced the responsive
tested UI. No rebuild, commit or push was needed.

Local whitelisted trace, outside Git:
`C:/Users/samin/AppData/Local/RobotHub/H1/a85e6bb300204695b9d38e5573812e16.jsonl`.
Parsed event/manifest summary: ignored
`test-results/spot-stand-20261112/summary.json`. No bridge Python process remained;
Robot Hub stayed open at Spot Hardware settings with no active session.

This adds current-build physical SDK/telemetry evidence for the narrow basic path.
It does not close the deferred pitch-guard regression, full trainer H2-S, Manual
Control qualification, independent-cutoff test, Reachy gates or participant use.
