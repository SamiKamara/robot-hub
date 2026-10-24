# Spot physical motor, stand, STOP and release result — 2026-10-22

**The on-site owner confirms the Hub button sequence succeeded on the physical
Spot: control acquisition, motor startup, standing, STOP, motor shutdown and
control release.** This is owner-reported physical acceptance of that narrow
operator path, following agent-observed read-only setup. It is not a simulation
result or an independently observed post-motion telemetry capture.

## Test context

- Robot Hub: Spot → Exercise Trainer Software → Hardware, operator view,
  `stand_only` profile, no AI or voice.
- Authenticated pre-test identity: `spot-BD-21510010`, robot software **5.2.1**,
  pinned SDK **5.2.0**, visit endpoint **10.156.242.6**.
- Owner corrected the starting pose to normal supported belly-down and reported
  sufficient clear space and an independent custom physical radio power switch.
- Whole tested artifact:
  `9ddaefb8663e85d14c7073d28c2683990ef31ba50c464748f6a2165b6f9c702e`,
  145 manifest files, at `builds/latest/windows/`, launched through the maintained
  Desktop shortcut. [Preparation, exact profile and software checks](SPOT_STAND_READY_2026-10-22.md).
- Build-time source snapshot:
  `4d3f796cc46e53ba375a8b32e29397d7e909254cf25a9d55a25afbabc62822c1`,
  289 files; HEAD `19dc828` plus uncommitted work.

## Physical outcomes reported by the owner

| Step | Recorded outcome | Evidence |
| --- | --- | --- |
| Acquire control / Start motors | Successful as part of the tested button sequence | Owner performed the prepared sequence and confirmed the robot stood up; subsequently confirmed motor shutdown and control release |
| Operator test: stand | Robot rose to standing | Owner: “testi onnistui robotti nousi seisomaan” |
| STOP | Successful | Owner: “myös stop, moottorien sammutus ja ohjausvastuun vapautus onnistuivat” |
| Motor shutdown | Successful | Same explicit owner confirmation |
| Control release | Successful | Same explicit owner confirmation |

Reports were received on **22 October 2026, Europe/Helsinki**, during this lab
session. Exact physical action times, latency, number of repetitions and final
posture were not separately supplied. No numerical performance claims follow.
The agent did not click acquisition, power, stand or STOP on the owner's behalf.

## Acquire restoration before the trial

After an earlier interruption, the read-only session displayed “Hardware telemetry
expired; stop and cleanup are required” and “Read-only connection closed; release
is permitted.” Acquire was correctly disabled by the fault latch. The agent used
Disconnect / Complete cleanup and explicitly reconnected read-only, preserving
freshness and fault guards. The new live state showed motors off, time sync ready,
E-stop clear, no faults, pitch **-0.01870 rad**, sample age **0.064 s** and an enabled
Acquire button. No code change or bypass was required for this restoration.
The cause of the telemetry interruption and repeatability remain unresolved.

After the owner's stand report, a further computer-use observation was stopped
by the physical Escape key. No post-motion screenshot or detailed SDK feedback
trace was obtained. The subsequent explicit owner report is the evidence for
STOP, shutdown and release; these outcomes are recorded as reported successes.
No new robot connection or physical action was made to document this result.

## Acceptance boundary and remaining work

The tested **motor → standard stand → STOP → power off → release** path is
accepted as an owner-reported physical result for this robot, profile and build.
Read-only authentication, identity and fresh preflight state also have direct UI
evidence. These completed subtests must not continue to be described as untested.

The existing full **H1-S** package remains partially complete: the additional
small body-pose change, calibrated custom-pitch profile, detailed command/state
completion record, STOP specifically during movement, controlled connection/
ownership-loss recovery and independent radio-cutoff functional test were not
separately reported. The radio switch's existence and purpose were confirmed;
its activation during this trial was not. Do not infer these outcomes from a
successful normal STOP. Stand-only scope continues to disable custom body pitch.

Full trainer walking/routes/body routines and physical voice remain P09/H2-S
work. Reachy H1-R/H2-R, study and clean-machine release qualification are unchanged.
No manuscript, original source document, runtime code, profile, firmware or network
setting was modified for this result update. No new build, commit or push was made.
