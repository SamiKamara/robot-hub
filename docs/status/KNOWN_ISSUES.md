# Known issues and unresolved decisions

| ID | State | Effect / next action |
| --- | --- | --- |
| ENV-001 | Core resolved; bridge pins pending | Installed Unity 2022.3.62f3, Windows x64 support, clean import/build/player verified. Optional SDK/voice dependencies await their integration packages. |
| ADAPTER-001 | Preparation only | Shared HardwareGate and doubles implemented; live SDK transports, identity/readback, robot-specific stop verification, operator UI and packaging still pending. Both P02 adapter packages remain open. H1 worksheets are not yet executable physical procedures. Continue P05 live/corpus acceptance per CURRENT.md. |
| MIG-001 | Visual/kinematic migration verified; hardware dependencies pending | P02 imports mesh/material/prefab hierarchy and replaces source physics/RPC with an in-process joint service. Visual motion and stop pass; no physical/dynamic validation. Original gRPC/native stack stays unimported; audit versions/notices before adapter work. See SIMULATION.md. |
| HW-R / HW-S | Unconfirmed | Actual robot model, firmware, SDK, numeric limits and operator access; block relevant H1/H2 only. |
| VOICE-001 | Open | Providers, audio endpoints and study language need selection and actual testing. Fixtures remain available. |
| STUDY-001 | Open | Protocol, sample, consent, privacy/retention and external processing before recruitment. |
| DOC-001 | Recorded source discrepancy | Original plans/manuscript contain separate-build wording; owner decision in PROJECT_PLAN.md governs implementation. Align the manuscript in the next relevant writing task; do not copy outdated wording into new reports. |
| BUILD-001 | Local simulations resolved | One Windows build passes both rendered simulation suites. Packaged fixture lifecycle/quit-veto/process checks also pass. Real SDK/audio services and full release clean-machine qualification remain later acceptance. |
| MIG-002 | Resolved with documented visual omission | Unity 2022.3.62f3 visual guard found missing shoulder-cap mesh IDs 4300002/4300004 in the reused prefab. Removed only the two decorative renderer/filter pairs; transforms retained. Build/runtime still reject unresolved retained meshes. Source physics/hardware unaffected because unimported. |
| SIM-001 | Fidelity limitation | Reachy visual offsets and Spot kinematic route/body preview are schematic. No balance/contact/collision/localization/physical stop claims; simulation limits must not become hardware defaults. |
| SHELL-001 | Fixed and retested | Player smoke stalled while unfocused with default background execution disabled. HubShell now enables background execution; seven-view capture and exit pass. No hardware involved. |

Repository layout and one-app/two-level navigation are settled decisions, not questions to reopen. New issues require version, mode, reproduction, blocked packages and next action. Missing hardware does not justify fabricated validation.

## Current software limitations

- P03: scoped in-memory preview settings, service ownership, packaged shutdown
  veto and real local Python fixture-process lifecycle are verified. The fixture
  has no SDK/network. Real SDK/TTS/STT lifecycle and physical watchdog/stop remain
  unqualified; process hang coverage can be broadened in P09.
- P04: strict restricted JSON parser, preview allowlists, result queue, priority
  cancellation and fixture dialogue are verified. Supported JSON types are
  objects/strings/int32; final trainer routines are P07/P08, speech is P06.
- P05: local phrase fixture and OpenAI transport pass offline tests. Actual model
  authentication/access, live latency/prompt behavior, broader corpus and A–F
  mapping remain open. Dialogue is stateless and there is no live speech support.
- CRED-001 (offline implementation resolved): in-app DPAPI storage and scoped
  provider/model settings pass packaged/UI checks; see [evidence](../testing/P05_CREDENTIALS.md).
  Actual owner-key authentication/model access is still unverified. No real key
  was read, imported or saved during these dummy-key tests. Normal launches now
  use Settings; the legacy helper only opens the latest tested build.

Historical intermediate limitations and their resolutions are retained in
WORK_LOG.md and dated evidence, not as competing current next-step instructions.
