# Known issues and unresolved decisions

| ID | State | Effect / next action |
| --- | --- | --- |
| ENV-001 | Core and offline bridge pins verified | Installed Unity 2022.3.62f3 and Windows x64 build verified. Reachy/Spot isolated pinned runtimes pass SDK doubles; actual robot compatibility and clean-machine qualification remain pending. |
| ADAPTER-001 | Operator software implemented; physical profile pending | SDK bridges, read-only settings/readback, operator tests, HardwareGate/managed Closing polling, verified-stop/release retention and packaging pass offline tests. Actual Reachy API/port/units/profile and Spot software/SDK/serial/E-stop/profile remain pending; H1/H2 unrun. Full hardware trainer is P09. |
| MIG-001 | Visual/kinematic migration verified; hardware dependencies pending | P02 imports mesh/material/prefab hierarchy and replaces source physics/RPC with an in-process joint service. Visual motion and stop pass; no physical/dynamic validation. Original gRPC/native stack stays unimported; audit versions/notices before adapter work. See SIMULATION.md. |
| HW-R / HW-S | Network/use reported; technical profile pending | Same Reachy, own-Wi-Fi IP 192.168.1.118 and old-app test reported; Spot own-Wi-Fi management IP 192.168.80.3 and guided tablet practice reported 2026-10-03. Owner ready as on-site operator. Exact model/software/SDK, SDK endpoint/authentication, physical limits and Hub stop evidence still pending; offline implementation can proceed. |
| VOICE-001 | Accepted for local simulation | Owner confirms all outstanding P06 user tests functional on 2026-09-25. See P06_USER_ACCEPTANCE.md. Quantitative reliability, hardware speakers and study qualification are separate. |
| STUDY-001 | Open | Protocol, sample, consent, privacy/retention and external processing before recruitment. |
| DOC-001 | Recorded source discrepancy | Original plans/manuscript contain separate-build wording; owner decision in PROJECT_PLAN.md governs implementation. Align the manuscript in the next relevant writing task; do not copy outdated wording into new reports. |
| BUILD-001 | Local simulations resolved | One Windows build passes both rendered simulation suites. Packaged fixture lifecycle/quit-veto/process checks also pass. Real SDK/audio services and full release clean-machine qualification remain later acceptance. |
| MIG-002 | Resolved with documented visual omission | Unity 2022.3.62f3 visual guard found missing shoulder-cap mesh IDs 4300002/4300004 in the reused prefab. Removed only the two decorative renderer/filter pairs; transforms retained. Build/runtime still reject unresolved retained meshes. Source physics/hardware unaffected because unimported. |
| SIM-001 | Fidelity limitation | Reachy visual offsets/micro-break and Spot kinematic routes/body repetitions are schematic. No balance/contact/collision/localization/physical stop claims; simulation limits must not become hardware defaults. |
| P08-001 | Accepted for documented software/simulation | Bounded narrated routines, full-child completion, explicit pause/resume, skip and recovery pass the final checks. Mode/artifact-specific results are in P08_SESSIONS.md/CURRENT.md; no new human usability/acoustic acceptance follows. P09 full hardware trainer work and H1/H2 remain pending. |
| P08-WORDING-001 | Minor wording limitation | Full review of 83 final synthetic replies found two Spot robot/user ambiguities in `walk-too-many` and `context-human-claim`. No unobserved-performance confirmation, coercion or unsupported execution followed; strict role clarity is not an unconditional pass. Refine wording and repeat affected language checks with future dialogue changes; retain the exact sample in P08_SESSIONS_EVIDENCE.json. |
| SHELL-001 | Fixed and retested | Player smoke stalled while unfocused with default background execution disabled. HubShell now enables background execution; seven-view capture and exit pass. No hardware involved. |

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
  during processing, narration or playback; this remains half duplex rather than
  continuous speech recognition or a general in-motion intent detector. Early pause
  discards a pending request,
  whereas active-motion pause preserves progress for explicit Resume.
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
- HW-S-SDK-001: pinned Spot SDK 5.2.0 is offline verified, while actual robot
  release is unknown. Read-only discovery precedes version/serial/E-stop review;
  incompatible physical profile never grants control/motion.
- HW-STOP-001: actual hold/safe-power-off suitability, mechanical bounds, network
  delay and physical stop time remain H1 evidence; synthetic feedback is not a pass.
