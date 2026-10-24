# P08-Z automatic voice acceptance — complete for simulation

**Current status, recorded 2026-10-25: accepted.** The owner reports both
simulated trainers working with a real microphone and explicitly accepts this
phase. Controlled voice/lifecycle regressions and published build evidence are
combined with that functional report in
[the acceptance record](P08_AUTOMATIC_VOICE_ACCEPTANCE_2026-10-25.md).
Continue P09; do not retain the former basic microphone-acceptance blocker.
Physical voice, hardware qualification and research evaluation remain separate.

## Historical preparation draft (2026-10-04 to 2026-10-13)

The checklist below preserves the earlier draft and its then-pending labels.
It is superseded by the dated acceptance record above and is not the current
next-task list. It does not retroactively claim detailed human observations.

Prepared 2026-10-04; build/regression record updated 2026-10-13. **Implemented and
bundled in the tested Spot preparation build; full P08-Z acceptance pending.**
The [Spot preparation report](SPOT_READBACK_PREPARATION_2026-10-13.md) records
the source/artifact, controlled regressions, actual native endpoint smoke and
promotion. It does not supply an automatic live speech or human acoustic trial.
No item below is a pass until its corresponding result is recorded.
Scope: automatic hands-free voice in both ready simulated trainer branches,
actual Windows default devices, persisted On/Off and cancellation. Physical
automatic startup remains P09 work; all H1/H2 and study gates stay open.

The owner explicitly authorized automatic startup/listening and automatic ended-turn
submission. Old per-session voice opt-in is superseded for this default flow;
credentials, provider/device readiness and protected secret storage remain required.
See [AUTOMATIC_VOICE.md](../architecture/AUTOMATIC_VOICE.md). The existing P08
acceptance remains a separate milestone on artifact
`04b2ca36a2895ac83efb6eb009cd41c91e838535552c44ddd47a99fe33899fc1`.

## Required evidence

| Item | Result / exact evidence |
| --- | --- |
| Source revision plus uncommitted snapshot captured before build and checked after tests | PASS for bundled candidate; HEAD `0641dadcd1bd54d9461a224f14641767d56948be`, dirty snapshot `9ad4d7cf73275ae463bdff5e1cad1ded59fe921fad50202d62d598b3989d156d`; preparation report |
| Unity 2022.3.62f3 build and whole artifact hash | PASS; `99c4773faed1c9b661c03dbc60717dc44feae5785cbf14247e91172064dc1050`, 145 files; preparation report |
| On/Off persistence and both ready simulation branches; startup without manual device/enable steps | PENDING |
| Default capture/render resolution, manual override and missing-device/key behavior | PENDING |
| Controlled onset/end-of-turn, thresholds/bounds and busy-stage/rearm checks | PENDING |
| Off/STOP/switch/Closing and late provider/transcript/playback cancellation | PENDING |
| Motion pause at speech onset, held progress and no automatic Resume | PENDING |
| Core, rendered simulations, relocated lifecycle/hardware doubles and relevant audio regression | PASS for bundled candidate; fast, both offline rendered simulations, integration, 17 hardware cases, credentials, actual input capture/discard and silent output smoke; preparation report. Full automatic live flow remains below. |
| Authorized synthetic cloud speech/provider tests, if required by changed paths, with exact artifact identity | PENDING |
| Actual Windows-default microphone/output trial on Reachy and Spot simulations | PENDING |
| Complete tested artifact promotion and responsive Desktop shortcut launch | PASS; full manifest verified at `builds/latest/windows/`; shortcut metadata/launch and Spot library responsiveness checked, no active session; preparation report |

Run maintained commands from `C:/Users/samin/Desktop/Gradu/robot-hub`; record exact
commands, source/build hash, robot/application/backend/provider/audio mode and
failed attempts. Existing `test fast`, `build windows`, `smoke`, `test integration`,
both explicit `test simulation` branches, `test hardware` and relevant output/speech
commands retain their normal scopes. Add meaningful controlled automatic-voice
coverage to the maintained suite. Ordinary regression uses doubles with no real
microphone/cloud call. Network or actual audio trials are separately identified.

## Software acceptance cases

| Case | Required observation | Status |
| --- | --- | --- |
| Fresh preference and ready live simulation | Voice defaults On; actual Windows defaults resolve automatically; listening starts without Enable/Record/Finish & send | PENDING |
| Stored Off and relaunch/session switch | Off remains Off in both branches; no capture, silent reenabling or network attempt | PENDING |
| Explicit Local fixture | Offline text simulation remains usable; no cloud request or automatic microphone capture | PENDING |
| Missing key/provider/default device | Visible unready reason; offline mode remains available; no repeated network attempt | PENDING |
| Automatic utterance | Valid speech onset and quiet interval yield one bounded turn; minimum/cap/noise cases discard as specified | PENDING |
| Busy turn/narration/output | Capture pauses during STT/provider/TTS/narration/playback; no duplicate submission or own-response turn | PENDING |
| Idle rearm | Same live ready generation rearms after output settles; Off/fault/Closing/old generation never rearms | PENDING |
| Speech during motion | Movement pauses at onset, partial progress is held; only explicit Resume or replacement/skip continues | PENDING |
| Off during capture/STT/provider/narration/playback | Captured/pending turn and late results cancel immediately; no pending movement dispatch or automatic restart | PENDING |
| STOP/end/switch/disconnect/failed startup | Capture/resources dispose and old callbacks cannot affect another session | PENDING |
| Manual devices and device loss/mute | Override is explicit/stable; existing loss/mute cancellation and truthful state remain; no silent fallback | PENDING |
| Existing trainer scenarios | Reachy break/repeat and Spot rounds/repetitions/pace/skip/readiness retain their P08 limits and narration ordering | PENDING |

Record the actual onset/quiet/minimum/cap thresholds used by the final implementation
and test their meaningful boundaries. No numeric recognition reliability follows
from chosen preview thresholds or controlled synthetic audio.

## Actual local audio trial

After a software candidate passes, the operator uses normal Settings/simulation
startup with the saved credential and Voice On. Keep Windows default recording/
playback devices selected. Run this separately for Reachy and Spot; record devices,
build and provider revisions. No robot or participant is required.

1. Start the selected simulation. Confirm automatic listening and the correct
   Windows default devices without per-session device/enable/record steps.
2. Speak an English supported request and let quiet end the turn. Confirm one
   transcript/action, audible fixed narration, movement and honest terminal feedback.
3. Speak during movement. Confirm pause at speech onset and no automatic restart
   after the response; explicitly Resume or choose replacement/skip.
4. Confirm turn capture is suspended during spoken output and rearmed afterward;
   the app's own speech must not dispatch another action.
5. Switch Voice off during a turn and confirm immediate cancellation. Start a new
   session/relaunch and confirm Off persists. Enable again explicitly.
6. Check manual input/output overrides and missing/lost-device feedback. Restore
   a usable setup explicitly; use visible STOP at any point.

Retain unsuccessful cases and observed timing; do not infer acoustic reliability
or usability from one successful trial. Normal raw audio/transcripts remain unsaved.
Actual local checks are pending, not supplied by historical P06 owner acceptance.

## Closure

- P08-Z implementation: bundled; full software acceptance: PENDING.
- Actual microphone/output observations for both simulated branches: PENDING.
- Source/artifact/promotion/shortcut record for the current candidate: PASS;
  [2026-10-13 preparation evidence](SPOT_READBACK_PREPARATION_2026-10-13.md).
- Remaining limits: no automatic live speech/provider or human acoustic trial on
  this artifact; native capture/discard and silent output do not prove recognition,
  audible narration or usability. Finish the remaining cases before closing P08-Z.
- H1-R/H1-S, P09 physical trainer/automatic voice, H2-R/H2-S and participant study:
  still pending independently of this milestone.
