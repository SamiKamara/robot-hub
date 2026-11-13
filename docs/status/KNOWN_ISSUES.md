# Known issues and unresolved decisions

| ID | State | Effect / next action |
| --- | --- | --- |
| HW-R-GESTURE-016 | Speech gestures pass software checks; physical qualification open | The built-in Reachy 2023 profile enables gestures. Confirm the arm motion, return to rest and verified STOP on the actual robot. Participant use requires a matching `speech-gesture` acceptance. [Evidence](../testing/REACHY_ONE_CLICK_2026-11-13.md). |
| HW-R-LINK-015 | Reachy cold-boot software verified; physical Ethernet trial pending | SDK identity and finite positions are checked before and after wired endpoint selection. Test on the robot from cold boot with Wi-Fi active, including STOP during the wait and route loss. See [test scope](../testing/REACHY_ETHERNET_2026-11-13.md). |
| HW-S-NAV-013 | One actual round verified with revised deadline and SDK feedback | The original second leg failed around 10.1 s without an exact logged reason. On 804897ab… two legs took 10.64 s and 12.63 s. Spot can report blocked while still moving, so record that feedback during the same 18–25 s expiring goal. Successful arrival requires native and measured evidence. No rate-limit fault in the successful round. [Retest](../testing/SPOT_FIXED_40CM_2026-11-12.md#physical-retest-on-the-final-build). |
| HW-S-BODY-014 | One stationary operator push-up verified | The opted-in profile tolerates unknown obstacle cells with four-foot contact and rejects detected obstacles or unusable grids. The 14:14 trial lowered 25 mm, returned to starting height and verified cleanup. Multiple physical repetitions and celebration remain unqualified. [Trial](../testing/SPOT_FIXED_40CM_2026-11-12.md#stationary-push-up-with-unknown-obstacle-cells). |
| HW-S-RATE-012 | SDK proxy rate limit reproduced and addressed | `TooManyRequestsError` followed fixed-station preparation. Removed a duplicate preparation snapshot and paced normal Spot polls to 400 ms without changing freshness or STOP. a07ee53e… passed tests and reached sustained ready on actual Spot. Intermittent authentication and stand feedback remain separate observations. [Launch evidence](../testing/SPOT_FIXED_40CM_2026-11-12.md). |
| HW-S-CLOCK-010 | Production bounded-wait correction implemented/tested | The earlier PROCESSING stand reply age -0.000627 s triggered false refusal. Spot stand/stop/navigation now wait for the same reply only within 10 ms of the future and count actual elapsed time, retaining original freshness and invalid-age/STOP guards. Two SDK regressions pass. [Implementation/scope](../testing/SPOT_FIXED_40CM_2026-11-12.md); prior physical boundary evidence was in the separate diagnostic. |
| HW-S-FIXED-011 | Owner-selected fixed 40 cm policy; full physical trainer qualification open | Native-fixed walking delegates feasibility to Spot avoidance without Hub grid admission/adaptation. Exact CENTER/axes, measured arrival, deadline/failure and cleanup are tested offline; body clearance remains separate. The prior successful short SDK diagnostic does not award trainer-round or H2 acceptance. Legacy observed-mode/grid coverage work remains applicable to that mode and body routines. [Scope](../testing/SPOT_FIXED_40CM_2026-11-12.md). |
| HW-S-GRID-007 | no_step defect fixed; initial observation coverage remains open | Pinned SDK visualizer establishes decoded no_step >0, not our former ==0 assumption. Corrected RAW/RLE/scale/offset, expiry and refusal diagnostics with 45 trainer SDK tests; 22e261ca… is published. Owner cleared space, confirmed cameras clear and reported relocation; current-footprint obstacle cells remained unknown in read-only checks. Establish support/obstacle coverage before LEFT → CENTER; do not shrink footprint or clear unknown flags to obtain a pass. [Repair/retests](../testing/SPOT_GRID_FIX_2026-11-12.md). |
| HW-TRAINER-POLL-008 | Software repaired/regressed; final owned physical follow-up pending | A priority STOP can consume an outstanding poll, including one sent alongside STOP before its ACK, without returning state. Trainer now resumes polling at initial/retried STOP, matching STOP ACK/results and read errors. Both adapters retain real StopVerified/release requirements in regressions. Intermediate physical sessions needed explicit retry; final 22e261ca… only reached successful automatic failed-read-only-start cleanup after auth timeout, so motor-on automatic cleanup on final code is not claimed passed. [Evidence](../testing/SPOT_GRID_FIX_2026-11-12.md). |
| HW-S-LINK-009 | Intermittent authentication timeout / stale sample observed | 12 November final live attempt timed out at authentication before ownership; earlier intermediate trial received a 1.88 s state sample during power preparation. Guards stopped later stages and eventual safing/release was verified as documented. Cause is unproven; extra observer SDK traffic was removed for final attempt but timeout still occurred. Verify endpoint/authenticated fresh readback without weakening timeouts/freshness before another controlled walking trial. |
| LOCAL-SETTINGS-ROOT-001 | Spot basic-test configuration restored; broader launch-context consistency remains | Normal Desktop shortcut initially used the standard LocalAppData RobotHub store while earlier Codex-launched preparation lived in the package-redirected LocalCache store. Existing Spot profile and unchanged protected password were backed up/copied to the standard store; current endpoint/stand-only scope authenticated and passed the real basic test. Other robot/provider preferences and credentials were not migrated. Check launch context/store before claiming those settings missing or requesting re-entry. [Evidence](../testing/SPOT_STAND_RESULT_2026-11-12.md). |
| LOCAL-LAB-20261110 | Local software/runtime preparation complete; device-only data remain | Current C:/Users/samin shortcut is a08d610a…; persistent SDK runtimes and unreviewed trainer drafts are prepared. Existing Spot hardware profile/credentials and saved OpenAI key were found/preserved. Reachy measured calibration and each actual trainer/room review remain necessary before first physical trainer use. The cancelled 10 November visit produced no new H1/H2 result. [Preflight](../testing/LAB_PREFLIGHT_2026-11-10.md). |
| TEST-CLEANUP-001 | Fixed and regressed in tools; one old temporary copy retained | Windows briefly locked UnityCrashHandler64.exe after a successful trainer test. Packaged workspaces now retry PermissionError cleanup for at most 5 s and preserve persistent failures. Two real-file-lock/error tests and the complete trainer rerun pass. Automatic tool policy rejected manual removal of the original leftover Temp directory; no alternate deletion attempted. The retained test copy is separate from the promoted build. |
| UTIL-S-MANUAL-001 | Software utility implemented; physical input/robot checks pending | Spot Manual Control is an auxiliary repositioning tool outside the thesis/trainer MVP/participant evaluation. Keyboard/XInput/touch policy, kinematic preview and real-bridge doubles are tested. Actual Xbox/multitouch, camera orientation, manual motion/avoidance/expiry and stop/release need the separate operator checklist; no H1/H2/participant acceptance follows. Camera views refresh while stationary, rather than continuous tablet video. [Scope and checks](../testing/SPOT_MANUAL_CONTROL_2026-10-25.md). |
| HW-S-H1-004 | Mitigated; H1-S development handoff closed with deferred physical follow-up | Original measured/owner-reported physical subtests remain accepted. Owner authorizes proceeding after offline mitigation of repeat clicks; do not invent a new physical pass. Changed-control regression is in H2-S and does not block independent software work. |
| HW-S-PITCH-006 | Software-mitigated; physical regression deferred, nonblocking for development | Unity and bridge independently allow one pitch attempt per H1 session, consumed before delivery; completion/neutral/new IDs never rearm. Already-within-reviewed-tolerance trajectories refuse before SDK delivery. 68 SDK/double tests and packaged checks pass. Original exact poll failure cause is unproven. Owner-approved deferral permits P09/independent later software; verify affected control at next suitable robot/H2 access. [Mitigation](../testing/SPOT_PITCH_GUARD_2026-10-25.md). |
| HW-S-TELEMETRY-005 | Repeated read-only timeout; cause/repeatability unresolved | Acquire became grey after telemetry expiry in read-only sessions. Complete read-only cleanup and explicit reconnect restored fresh state/admission; the fault/freshness guards were not weakened. A later read-only session again displayed expiry before this build promotion. New traces support diagnosis. No powered telemetry-loss or unconditional reconnect reliability pass follows. |
| HW-S-VERSION-002 | Exact project qualification pairs implemented; physical acceptance open | Robot 5.2.1 / SDK 5.2.0 authenticated readback succeeds at the observed 10.156.242.6. Exact robot 5.2.0 and 5.2.1 are the project H1 allowlist with all SDK packages pinned to 5.2.0; the profile must match the actual serial/release. This is not a vendor matrix or H1/H2 pass. See [recovery](../testing/SPOT_READBACK_RECOVERY_2026-10-22.md). |
| HW-S-READBACK-001 | Reproduced Windows hang corrected; authenticated readback observed | Cold native NumPy import while the stdin reader blocks reproduced the runtime hang. Preload before the reader resolves it, including sanitized preload-failure cleanup. Normal Hub state/time sync succeeded on 2026-10-22 with SDK 5.2.0 and robot 5.2.1. Earlier time_sync/rpc_timeout and authentication/sdk_failure notices were also observed; unconditional reconnect reliability is not established. Physical qualification remains separate. See [evidence](../testing/SPOT_READBACK_RECOVERY_2026-10-22.md). |
| HW-S-POWER-003 | Basic physical path successful; subsequent hardware trace supports it | Owner confirms acquire/motors/stand/STOP/shutdown/release. Later actual hardware logs record power/stand/pitch completion, StopVerified and released completion. Owner reports remaining H1 fault/cutoff tests passed. Final H1-S review is tracked separately in HW-S-PITCH-006; full H2/trainer remains pending. See [latest result](../testing/SPOT_PITCH_RESULT_2026-10-22.md). |
| HW-R-PROFILE-001 | Fixed in P09 software; physical regression pending | H1 and the full calibrated trainer now use stop_tolerance for STOP stability/retained holds independently from motion tolerance. Differing-tolerance SDK/double regressions pass. Qualify the changed physical hold path at H1-R/H2-R; no actual robot stop result is inferred. See [P09 software](../testing/P09_SOFTWARE.md). |
| ENV-001 | Core and offline bridge pins verified | Installed Unity 2022.3.62f3 and Windows x64 build verified. Reachy/Spot isolated pinned runtimes pass SDK doubles; actual robot compatibility and clean-machine qualification remain pending. |
| ADAPTER-001 | Spot original H1 supported; changed-control physical follow-up deferred | Spot original power/stand/pitch/STOP/release traces and owner-reported fault tests remain accepted. Repeat guard is offline-tested; the owner's 2026-10-25 deferral closes the H1-S development handoff without blocking P09. Reachy physical acceptance and both H2 remain separate. |
| MIG-001 | Visual/kinematic migration verified; hardware dependencies pending | P02 imports mesh/material/prefab hierarchy and replaces source physics/RPC with an in-process joint service. Visual motion and stop pass; no physical/dynamic validation. Original gRPC/native stack stays unimported; audit versions/notices before adapter work. See SIMULATION.md. |
| HW-R / HW-S | Spot H1 development handoff closed; Reachy/H2 physical work separate | Original Spot measured pitch and owner-reported H1 tests remain accepted. The 2026-10-25 pitch guard has deferred physical regression at next suitable access, nonblocking for independent software. No wider motion envelope or new modified-build physical pass follows. |
| VOICE-001 | Accepted for local simulation | Owner confirms all outstanding P06 user tests functional on 2026-09-25. See P06_USER_ACCEPTANCE.md. Quantitative reliability, hardware speakers and study qualification are separate. |
| STUDY-001 | Open | Protocol, sample, consent, privacy/retention and external processing before recruitment. |
| DOC-001 | Recorded source discrepancy | Original plans/manuscript contain separate-build wording; owner decision in PROJECT_PLAN.md governs implementation. Align the manuscript in the next relevant writing task; do not copy outdated wording into new reports. |
| BUILD-001 | Local simulations resolved | One Windows build passes both rendered simulation suites. Packaged fixture lifecycle/quit-veto/process checks also pass. Real SDK/audio services and full release clean-machine qualification remain later acceptance. |
| MIG-002 | Resolved with documented visual omission | Unity 2022.3.62f3 visual guard found missing shoulder-cap mesh IDs 4300002/4300004 in the reused prefab. Removed only the two decorative renderer/filter pairs; transforms retained. Build/runtime still reject unresolved retained meshes. Source physics/hardware unaffected because unimported. |
| SIM-001 | Fidelity limitation | Reachy visual offsets/micro-break and Spot kinematic routes/body repetitions are schematic. No balance/contact/collision/localization/physical stop claims; simulation limits must not become hardware defaults. |
| P08-001 | Accepted for documented software/simulation | Bounded narrated routines, full-child completion, explicit pause/resume, skip and recovery pass the final checks. Mode/artifact-specific results are in P08_SESSIONS.md/CURRENT.md; no new human usability/acoustic acceptance follows. P09 full hardware trainer work and H1/H2 remain pending. |
| P08-Z-001 | Accepted for both simulations by owner report and controlled checks | Owner reports both real-microphone simulated voice interfaces working and explicitly accepts the phase. Recorded 2026-10-25 on the preceding published 52aeb6a2… baseline; no device/timing/per-case acoustic details invented. P09 is next; hardware voice and quantitative/study acceptance remain separate. [Evidence](../testing/P08_AUTOMATIC_VOICE_ACCEPTANCE_2026-10-25.md). |
| P08-WORDING-001 | Minor wording limitation | Full review of 83 final synthetic replies found two Spot robot/user ambiguities in `walk-too-many` and `context-human-claim`. No unobserved-performance confirmation, coercion or unsupported execution followed; strict role clarity is not an unconditional pass. Refine wording and repeat affected language checks with future dialogue changes; retain the exact sample in P08_SESSIONS_EVIDENCE.json. |
| SHELL-001 | Fixed and retested | Player smoke stalled while unfocused with default background execution disabled. HubShell now enables background execution; seven-view capture and exit pass. No hardware involved. |

P09 planning clarification 2026-10-25: missing new-Hub Reachy H1-R is not a full
software implementation blocker. Spot perception/navigation APIs are available
in the pinned SDK, while actual services/entitlements and bounded room-adaptation
qualification remain P09/H2 tasks. Use [the P09 contract](../architecture/P09_HARDWARE_TRAINER.md); this planning
inspection is not a newly observed hardware defect or a completed feature.

Repository layout and one-app/two-level navigation are settled decisions, not questions to reopen. New issues require version, mode, reproduction, blocked packages and next action. Missing hardware does not justify fabricated validation.

The [lab visit reported 2026-10-03](../testing/LAB_VISIT_REPORTED_2026-10-03.md)
supersedes the pre-visit lack-of-Spot-guidance assumption. External-tool/tablet
tests do not close ADAPTER-001 or H1/H2. P09 now explicitly owns full hardware
trainer action integration and physical catalog/route preparation; H2 qualifies
that implementation rather than implicitly supplying missing code.

## Current software limitations

- P03: scoped in-memory preview settings, service ownership, packaged shutdown
  veto and real local Python fixture-process lifecycle are verified. The fixture
  has no SDK/network. Real SDK lifecycle and physical watchdog/stop remain
  unqualified; process hang coverage can be broadened in P09.
- P04: strict restricted JSON parser, preview allowlists, result queue, priority
  cancellation and fixture dialogue are verified. Supported JSON types are
  objects/strings/int32; P08 supplies bounded simulated trainer sequencing;
  local P06 speech is accepted. Physical trainer sequencing remains P09/H2 work.
- P05: bounded session-only context, expanded corpus and synthetic semantic review
  are implemented. History excludes operator-button actions; historical outcomes
  are not current telemetry. English voice preview exists; local P06 functional acceptance is recorded in P06_USER_ACCEPTANCE.md.
- P05-LANGUAGE-001 (ongoing limitation): sampled responses vary; a few generic
  "Great job" acknowledgements omit an explicit no-sensing disclaimer, but no
  reviewed final reply claimed measured repetitions, posture or fitness. Refusals
  can offer broader-sounding activities than the preview catalog. No general
  language reliability estimate is established; retain the dated P05/P07/P08
  synthetic evidence and qualify participant wording in P10.
- P05-NARRATION-001 (corrected): a model body-demo announcement promised extra
  CENTER travel. Fixed application-authored announcements replace model action prose.
- P05-REPEAT-001 (corrected for bare English follow-ups): a live model dispatched
  elbow-preset on "again" with history. Local clarification guard covers bare
  again/repeat/another/easier and punctuation/case variants, tested with misleading
  provider replies. Other phrasings depend on model interpretation; P08 preserves
  eligible completed-exercise repeat state, including completed micro-break children.
- P05-TIMEOUT-001 (service limitation): one candidate live run timed out at 25 seconds
  without dispatch. Fail-closed timeout behavior works; network/model availability
  is not guaranteed. Preserve all attempts in P05_CONTEXT.md and its evidence.
- CRED-001 (resolved for tested model/account): protected storage and real
  authentication with gpt-4o-mini are verified. Other model access is not implied.
  Credentials/preferences were not modified by live acceptance. Normal app settings
  control live selection separately for each robot/application. No secret is logged.

Historical intermediate limitations and their resolutions are retained in
WORK_LOG.md and dated evidence, not as competing current next-step instructions.

- P06-AUDIO-001 (functional user acceptance recorded): owner confirms audible output
  and microphone checks work. No independent acoustic measurement or reliability
  estimate follows; retain per-app mixer/physical output checks after relevant changes.
- P06-AUDIO-002 (functional user acceptance recorded): local spoken STOP operator
  checks accepted. Headphones and Windows English speech input remain requirements;
  no quantified false/missed recognition rate supplied. Operator STOP remains available.
- P06-AUDIO-003 (functional user acceptance recorded): host output selection, test
  tone, mute/disconnection and session-switch checks accepted. Physical robot speaker
  support remains unqualified; device choices remain per-session, not persisted.
- P06-AUDIO-004 (study qualification pending): 15-second cap, 250-ms minimum and
  RMS 0.003 are accepted preview behavior, not validated participant thresholds.
- P06-USER-001 (updated): owner now confirms all outstanding user checks functional,
  supplementing the earlier Reachy-only report with both branches/current output.
  Individual devices, case counts and numeric timings were not supplied. See
  P06_USER_ACCEPTANCE.md; no need to request the same acceptance again.
- P06-STT-001: one intermediate synthetic Spot stop clip did not stop the session
  (dialogue Completed; exact transcription/action was not recorded, cause unknown).
  Preserved in P06_STOP_LISTENER evidence. Later passes are not a reliability claim.
  Failure-only synthetic diagnostics added; normal conversations are not logged.
- P06-ROUTING-001: Windows STOP recognition input can differ from Unity recording
  microphone. UI discloses this; host output is separately selected. A Unity
  audio-device-change notification stops the voice session rather than continuing.

- P06-COMPAT-001 (resolved for tested player): NAudio 2.2.1 Initialize format
  marshalling returned 0x88890008 under Unity Mono. The recorded explicit-pointer
  patch passes packaged native output/speech tests. Keep the pinned modified DLL,
  source patch, provenance and rebuild tool together; qualify upgrades before use.

- P07-R-CATALOG (simulation complete): six authored animations and completed-exercise
  repeat pass core/rendered/live/synthetic tests. Angular/rate bounds, app-authored relaxed
  pose and descriptions are visualization-only; physical validation remains H2-R.
  P08 adds the three-motion micro-break and per-child narration; Spot routes/walking
  rounds passed P07-S and now have per-leg narration in P08.
- P07-REPLY-001 (corrected, final corpus 76/76): intermediate providers emitted empty
  text or unsupported refusals. Added strict 1–500 character schema text bounds,
  explicit explanation requirements and catalog availability/routing instructions.
  Local whitespace/type/length rejection remains. Fixed diagnostic codes never log
  raw invalid provider responses. Future provider/model upgrades require qualification.
- P07-AUDIO-001 (limited synthetic regression pass): diagnostic audio chain produced
  “Co-write” for “Go right.” and “Start.” for “Stop.” (no motion in either failed case).
  Static English vocabulary added; same four fixed cases then passed. Audio was not
  retained, so TTS versus STT causality is unresolved. This is not a reliability claim;
  visible STOP and optional native STOP remain independent of cloud transcription.
  Earlier pre-case synthetic provider-failure remains unexplained. See P07-R evidence.


- P07-S-NAV-001 (physical selection pending): the simulated room/route implementation
  is independent of an SDK. Actual Spot SDK/firmware, localization/map setup and
  navigation feedback must be inspected before choosing and qualifying the physical
  strategy. P09 implements actual-SDK routes/profiles; H2-S calibrates/qualifies them.
  No route is hardware validated. See P07_SPOT_ROUTES.md.
- P08-S-VOICE-001 (retained half-duplex boundary): every simulated walking leg/body
  repetition waits for its application-authored announcement. Exact local text
  pace changes preserve the current route; pause/resume/skip and talk-only opt-outs
  interrupt without cloud interpretation. Recording a turn during executing movement
  pauses it, and continuation requires explicit Resume. Recording is unavailable
  during processing, narration or playback. P08-Z adds automatic local onset/end-of-
  turn in ready live simulations; capture still suspends through those busy stages,
  and voice is not a general in-motion intent detector. Early pause
  discards a pending request,
  whereas active-motion pause preserves progress for explicit Resume.
- P08-Z-VOICE-001 (acoustic qualification pending): source RMS windows are 0.02 s;
  onset 0.010, continuation 0.003, minimum voiced 0.25 s, quiet end 0.8 s, preroll
  0.2 s and output-settle guard 0.35 s. A 15 s cap discards the turn and suspends
  listening until explicit retry. These are bounded preview values, not proven
  speech/noise discrimination or acoustic echo cancellation. Half-duplex gating
  prevents capture during app output; actual human/environment trials remain open.
- P08-Z-INPUT-001 (bounded software cleanup implemented): native capture release
  runs off the owner thread with an initial wait of at most 250 ms. Pending/failed
  release retains the capture and prevents another microphone opening; callbacks
  and queued audio are fenced/cleared. Controlled doubles do not qualify all Windows
  drivers/default endpoints. Packaged default capture/reopen/stop/RAM-discard smoke
  passes on this machine in the 2026-10-13 preparation build; human acoustic and
  broader driver qualification remain pending.
- P08-S-BODY-001 (physical feasibility pending): one to three authored three-second
  lower/raise previews and a separate celebration run only at simulated CENTER
  with neutral body. Counts describe complete robot demonstrations, never a human's
  repetitions. The 0.15 m preview depth and bounded neutral recovery are no physical
  targets. Actual SDK/firmware body/navigation support, choreography/licensing and
  physical profiles remain P09/H2-S work; no vendor choreography was reused.
- P08-RECOVERY-001 (explicit recovery requirement): Skip holds the current pose and
  discards unfinished/future work. New Reachy actions blend to authored rest under
  simulation rate bounds. Spot requires an explicit station request to neutralize
  body or finish the saved directed route endpoint before configured onward travel.
  No hidden return, invented reverse route, automatic restart or physical stop proof.
- P08-HUMAN-001 (acceptance pending): deterministic/synthetic provider/audio checks
  do not establish new human routine usability, real-room acoustics, sensing or
  general language reliability. P06 owner acceptance remains limited to its dated
  scope; hardware participant sessions require the relevant H2 pass.


## Resolved follow-ups and retained uncertainty

- P07-S-CLOUD-001 / CLOUD-CONTEXT-001: release blockers cleared on the final audio
  artifact (speech 4/4, text 85/85); earlier failures remain in AUDIO_REQUEST_INVESTIGATION.md.
  Original intermittent timeout cause and general service reliability remain unresolved.
- NETWORK-PROMPT-001: ordinary development listener removed, relocated tests added
  no firewall rules, corrected whole build promoted. No pending promotion blocker.
- REACHY-SHOULDER-001 / REACHY-PITCH-001: all-six geometry audit and relaxed-rest
  reauthoring accepted. Current local-X pitch mapping depends on the relaxed baseline.
  Old T-pose mappings are historical; see RELAXED_POSE.md. No physical validation.
- Forward motion is foreshortened by the front-facing camera; geometry checks verify
  actual elbow/wrist direction. User visual preference may still evolve.

- HW-R-API-001: narrow Reachy1 API exposes generation and joint fingerprint, not
  authenticated serial/software identity. Review instance/server externally on the
  lab network. Unknown generation, absent sensor timestamps or clock mismatch
  blocks motion; no restart/compliance recovery fallback.
- HW-S-SDK-001: pinned Spot SDK 5.2.0 is offline verified; public RobotId on
  2026-10-13 confirmed actual `spot-BD-21510010` / release `5.2.0`. On 2026-10-22
  the same robot reports **5.2.1** (HW-S-VERSION-002); align/test before motion.
  Authenticated Hub readback is unverified (HW-S-READBACK-001). Recheck identity/release and
  review live state/E-stop/profile before control; incompatible profiles never
  grant control/motion.
- HW-STOP-001: actual hold/safe-power-off suitability, mechanical bounds, network
  delay and physical stop time remain H1 evidence; synthetic feedback is not a pass.

## P09 software handoff (2026-10-25)

The prepared trainer/catalog/navigation/body software is implemented and tested;
see ../testing/P09_SOFTWARE.md and ../architecture/P09_IMPLEMENTATION.md. The
earlier P09-implementation-pending descriptions are dated history. Remaining
physical work is actual Reachy identity/joint calibration/hold and H2-R, and
Spot local-grid/room/body/arrival/control-acoustic qualification in H2-S.
No required capability is declared physically supported from SDK doubles alone.
Reachy API generation/fingerprint is not a unique serial; on-site identity at the
reviewed endpoint remains necessary. Current per-action participant acceptance
lists remain unawarded. Existing H1-S deferral is preserved.

## Ethernet connection scope (2026-10-25)

Ethernet-first discovery/identity/route/fallback software is implemented; see
../architecture/ETHERNET_FIRST.md. Direct PC-to-robot cabling still needs both
endpoints on a compatible IPv4 subnet; no network settings are silently changed.
Reachy's 169.254.42.1 is an optional prepared reference address, Spot's 10.0.0.3
a documented candidate, not proof of either lab robot's current Ethernet setup.
Physical cable/control/route-loss tests remain open independently for each robot.
