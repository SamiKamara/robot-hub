# Decisions

Dated decision history: later decisions supersede earlier designs. For current
implementation status and next action, use ../status/CURRENT.md and ROADMAP.md.


## U001 — Unified application, owner decision 2026-09-24

One Unity project and standalone executable. Start with robot selection, then the selected robot's application library. Initial catalog: Reachy/Personal Trainer Software and Spot/Exercise Trainer Software. Replaces two independent applications and duplicate global roadmaps. Original scenario requirements and separate hardware gates remain.

## U002 — Extensible robot and application modules

Robot providers supply simulation/hardware connectivity and bounded capabilities; applications supply scenario/UI/persona/session behavior. Stable data-driven registrations create the menu hierarchy. Common shell and optional verbal services are reusable for future apps. Additional production robots/apps, downloadable plugins and multi-robot orchestration are outside current thesis scope.

## U003 — One repository and source location

Gradu remains the only repository and management root. The Unity project is robot-hub/unity; common code lives inside it. Prior shared/VerbalInteraction producer/consumer packaging is superseded. Runtime code and module specifications have distinct documented locations. There are no independent module builds.

## U004 — Session ownership and switching

One active robot/app/backend session. Stop/cancel/verify cleanup/release before changing it. Reject old generation/context messages. An unresolved hardware stop retains operator controls and blocks new activation. Mode changes never silently connect to hardware.

## U005 — Source preservation and honest status

Previous two-application Markdown plans moved into a dated historical archive with AGENTS.md renamed to avoid active instruction discovery. Original thesis source DOCX/PDFs remain unchanged. Newer owner scope controls implementation; no implementation, study or hardware success is claimed.

## U006 — Match current Revola Unity version, 2026-09-24

Owner requested the same Unity version as Revola Post Hyper and explicit recognition of old Reachy reuse complications. Inspected C:/Users/samin/Desktop/Revola/ProjectSettings/ProjectVersion.txt: 2022.3.62f3 (96770f904ca7), checkout HEAD e5f141e6103da7189d55a66929276a61da3237c6. Robot Hub uses this exact version. The Reachy reference's 2021.3.24f1 is a migration source only. Version selection is no longer open; compatibility and installed tooling remain unverified. P00 gains component inventory and import/build checks; P02/H1/H2 retain runtime/physical verification. Preserve the reference checkout. No actual Unity migration or installation was performed by this documentation change.

## U007 — P00/P01 shell and bounded source reuse, 2026-09-24

Use an SDK-independent IMGUI shell with inert, validated provider/application factories and explicit session identity. No connection or service startup during catalog construction/navigation. Production registration contains only the two planned branches; extension fixtures stay in an isolated check catalog. Initial providers advertise no executable capabilities and Start is disabled.

Use the pinned editor with a minimal built-in package manifest/lock and one Python standard-library runner calling Unity. Keep full logs and generated artifacts local; retain summary evidence and artifact hashes. Import only the unchanged Reachy JointController compatibility sample with source/license/notice; all remaining source migrations retain P02 gates. The sample's construction/public API checks do not establish physical or simulator-motion correctness. New scene/build flow replaces old bootstrap and voice postprocessing.

## U008 — P02 selective Reachy visual reuse and deterministic local simulation

Reuse the source Reachy prefab/mesh/material/transform hierarchy under its original license, with source scripts, cameras, colliders and ArticulationBodies removed. Replace physics/RPC with a new in-process kinematic joint service for the initial bounded preview. This avoids importing global server state, insecure network binding and unverified native dependencies merely to visualize a joint. Preserve source/LFS hashes and original GUIDs; guard the prefab against source scripts before instantiation. The P02 requirement for a simulated joint service is met locally; no transport or physical compatibility is inferred.

Use the same IRobotSession context/result/stop boundary and deterministic clock for Reachy and the new authored Spot room. All numeric preview ranges are simulation-only. Pause requires explicit resume; stop/fault/disconnect require a fresh session. Full hardware adapter/stop proof and full shell service lifecycle remain separate packages.

## U009 — Hardware guard preparation does not close live-adapter acceptance (2026-09-24)

Implement the SDK-independent guard and doubles in the existing Unity project before binding robot-specific transports. Keep production hardware unavailable until actual identity/version, reviewed presets and verified stop semantics are implemented. Do not treat a stop RPC acknowledgement as stopped-state evidence. Both adapter packages remain open; continue independent P03 lifecycle work while those prerequisites are unresolved. See HARDWARE_PREPARATION.md and adapter preparation evidence.

## U010 — Retain unresolved sessions during shutdown (2026-09-24)

The shell uses a common coordinator to cancel pending work, verify stop, then clean resources. Failed stages retain the session and prevent replacement; cancellation exceptions do not suppress the stop attempt. Normal quit uses the same path. Physical bridges remain disabled; simulator success does not validate SDK service shutdown or forced-termination handling.

## U011 — Scoped ephemeral preview settings and owned service startup (2026-09-24)

Store only validated preview pace, scoped to robot/app/backend, in memory. Do not persist secrets or execution state. Register optional service factories by the same scope, construct inert objects, and retain ownership before startup so partial-start failures cannot leak untracked resources. Concrete SDK/process adapters remain separate work.

## U012 — Keep shutdown failure controls outside scrolling content (2026-09-24)

Show unresolved shutdown feedback immediately beneath the fixed STOP control, and expose explicit retry through that control. Verification invokes actual Unity Application.Quit with a test-only cleanup failure; it must observe veto before recovery. Ordinary launches never register the failure fixture.

## U013 — Exercise optional service lifecycle with a real robot-free process (2026-09-24)

Package a standard-library Python lifecycle fixture and launch it only from explicit integration mode. Correlate generation over stdio; monitor faults and retain pending cleanup without blocking Unity. No shell, network, SDK or physical commands. This closes P03 process infrastructure evidence, not physical adapter or future live-provider acceptance. Next P04.

## U014 — Validate typed proposals before external-provider integration (2026-09-24)

Use a versioned exact-field in-memory boundary first, with contextual request IDs and bounded result retention. Reject conflicting reuse and arbitrary motion parameters; priority stop bypasses request capacity and invalidates provider tokens. Keep external parsing and final trainer actions explicitly pending.

## U015 — Bounded JSON subset and owner-thread dispatch (2026-09-24)

Accept only JSON types required by the current command schema, with decoded duplicate-key and size/depth checks. Background producers enqueue bounded raw responses; the Unity owner thread parses/dispatches one at a time. Priority stop bypasses the inbox and clears it through the gateway cancellation token. Preview application allowlists intersect actual adapter capabilities.

## U016 — Prove the command pipeline with a visible fixed dialogue fixture (2026-09-24)

Expose demo/stop as local text-only test inputs. Use timed processing/announcement but require adapter feedback for motion completion. Shared token cancels every fixture stage and inbox; reset input on new sessions. Close P04 infrastructure with explicit fixture scope, retaining live-provider/audio and physical qualification in later packages.

## U017 — Separate app trainer prompts and cancellable provider requests (2026-09-24)

Package per-app prompt specifications, but label the local exact-phrase provider explicitly as a fixture. Replaceable providers return data only, with one token per request and a deadline; stop/timeout cancel and discard late results. All actions still pass app/context/schema/adapter validation. Live-provider acceptance remains open.

## U018 — Explicit live text launch and local credential input (2026-09-24)

Use the OpenAI Responses API with strict structured output and independently validated actions. Ordinary launch/regression stays local. Only explicit --live-provider enables submitted-text network requests. A local hidden prompt passes credentials in the child process environment, not command arguments/files. No network attempt without user-provided credentials. Offline HTTP doubles do not close live acceptance. Official schema/source links and setup are in LIVE_OPENAI_SETUP.md.

## U019 — In-app persistent local API key replaces launcher-only setup (2026-09-24)

Owner explicitly requested reference-Reachy-style entry inside the application and
reuse on the same device across future launches. This supersedes U018's temporary
process-only launcher as the product workflow; previous test evidence is unchanged.
Add hub Settings for masked entry, save/replace/remove, status and explicit test.
One Windows-protected provider credential is shared deliberately by both robots;
model/provider preferences remain scoped. Use DPAPI CurrentUser outside repo/build,
verify Unity compatibility, and never silently fall back to plaintext. The reference
UI's save/reload pattern was inspected at 40767e74639ccbd934e29bb0639c992bd068d310;
its plain JSON storage is not the target storage format. No reference secret file
was read or copied. See LOCAL_CREDENTIALS.md for design and acceptance.

Planning only: implementation is the next P05 task before another user-key live run.

## U020 — Local Desktop shortcut to latest tested build (2026-09-24)

Owner requests the DinosMathventure practice on this development device. Maintain
`Robot Hub - Latest Build.lnk` outside Git, targeting the complete passing build
in `builds/latest/windows/`. Refresh and launch-check at each testable milestone;
never promote failed/untested output. Reference: dinosmathventure-source/AGENTS.md
Before stopping item 10 and Local machine instructions, inspected read-only.
No commit cadence or other reference-repository instructions are imported.

## U021 — Credential implementation and regression isolation (2026-09-24)

U019 is now implemented and offline-tested. Unity's current API profile lacks
managed ProtectedData, so use native Windows DPAPI CurrentUser via P/Invoke;
there is no plaintext fallback. Separate protected shared key and versioned scoped
nonsecret settings. Atomic replacement preserves old credentials on failure.
Do not import process/reference-project credentials. The legacy helper now opens
the ordinary latest tested build. Explicit connection testing sends a fixed
hello and cannot dispatch an action. Session/test activity blocks mutations.

Regression launches use fresh isolated stores; explicit test roots are restricted
to robot-hub-credentials-* under system temp and disable live calls. Four-process
standalone persistence/relocation and real masked UI checks passed with dummy
values. Actual API/model acceptance and corpus/context tasks remain open; see
../testing/P05_CREDENTIALS.md. Earlier U018/U019 planning wording is historical.
