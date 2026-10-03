# Handoff and completion-path audit on 2026-10-03

This documentation review follows the owner's [reported lab visit](../testing/LAB_VISIT_REPORTED_2026-10-03.md).
Observed lab addresses and guided Spot practice are now recorded. The current
Robot Hub has no live hardware adapter and none was implemented in this task.

## Findings and corrections

| Finding | Correction |
| --- | --- |
| Active documents still assumed no Spot experience or instructor | Record guided tablet practice and owner readiness; the owner may be the on-site operator for a prepared test under lab rules. Preserve historical records with their dates. |
| Root next-work instruction only selected P08 despite available hardware | Select P02-R-ADAPTER then P02-S-ADAPTER; run each H1 at first suitable access. Progress the other adapter or P08 during device-only waits. |
| HardwareGate was described without a concrete shell/session path | Make managed hardware-session/coordinator wiring, read-only connection, explicit operator test controls, SDK dependencies and relocated packaging mandatory P02 tasks. |
| Stop callbacks need a live processing path during Closing | Add Closing-time telemetry/stop handling and partial-start/timeout/cleanup tests to adapter acceptance. Current simulation cleanup is not physical stop proof. |
| H1's small preset jumped to H2's complete scenario with no implementation task | Explicitly assign full backend-neutral trainer execution, physical catalogs and Spot navigation/body implementation to P09 before H2. |
| Disabling all unqualified actions could prevent their qualification trial | Separate prepared operator-only H1/H2 controls from participant action availability. Physical H2 is not required to execute the trial that establishes it. |
| H1/preparation fallback pointed to already completed P03 work | Route hardware waits to the other adapter or P08. P03 lifecycle is reused rather than restarted. |
| Manufacturer IP example could overshadow lab observation | Keep 192.168.1.118 / 192.168.80.3 as editable observed lab data; retain generic examples as such. Model/API/service port/SDK cannot be inferred from IP. |

## Concrete dependency path

1. **P02-R-ADAPTER / P02-S-ADAPTER:** minimal real connection/readback and managed
   hardware execution with operator-only bounded test controls, stop, ownership,
   packaging and offline SDK/transport-double tests. Actual physical profile and
   procedure are complete before live movement. No LLM, speech or P08 prerequisite.
2. **H1-R / H1-S:** each robot independently, using its new Hub artifact/profile.
   Identity/telemetry → selected small motion → verified stop/no late restart →
   release/disconnect. Owner-reported legacy/tablet tests do not substitute for this.
3. **P08-R / P08-S:** complete trainer/session software in simulation. This work can
   progress while robot access is unavailable; each H1 is still scheduled promptly.
4. **P09:** depends on P08 and both minimal adapters. Implement full physical action
   profiles and the shared trainer path, actual Spot navigation/arrival/body support,
   and packaged software regression. Prepare operator-only H2 procedures and keep
   participant-facing unqualified actions disabled. Relevant H1 regression follows
   later control changes; software/doubles do not validate physical feasibility.
5. **H2-R / H2-S:** each depends on its H1 plus P09 and actual robot access. Calibrate
   and validate every required physical action, full scenario, stop and acoustic flow.
   Unsupported required actions remain blockers pending an explicit scope decision.
6. **P10–P14:** protocol/pilot, formative evaluation and iteration, release freeze,
   final evaluation/analysis and handoff. P10 document preparation can advance earlier;
   participant sessions need the relevant H2 and final combined acceptance needs both.

The graph has no circular phase dependencies. Offline preparation is allowed while
device data are pending; physical tests and studies still require actual access and
researcher execution. Instructions lead to concrete implementation and acceptance
steps rather than assuming a robot can move merely because a guard or simulator exists.

## Code evidence inspected

- [HubShell.cs](../../unity/Assets/RobotHub/Core/HubShell.cs): active session and startup
  are simulation-specific; Hardware is explicitly rejected.
- [CommandGateway.cs](../../unity/Assets/RobotHub/Core/CommandGateway.cs),
  [FixtureDialogue.cs](../../unity/Assets/RobotHub/Core/FixtureDialogue.cs) and
  [PreviewActionProfiles.cs](../../unity/Assets/RobotHub/Core/PreviewActionProfiles.cs):
  concrete simulated adapter/backend assumptions must be replaced for full hardware
  trainer integration, not disabled to bypass validation.
- [HardwareGate.cs](../../unity/Assets/RobotHub/Core/HardwareGate.cs) is a preparation
  boundary without a production managed-session/SDK implementation.
- [SessionCoordinator.cs](../../unity/Assets/RobotHub/Core/SessionCoordinator.cs)
  and shell Closing/update paths need explicit asynchronous hardware-stop processing.
- [HubTasks.cs](../../unity/Assets/RobotHub/Editor/HubTasks.cs) currently packages a
  fixture process; [session.example.json](../../config/session.example.json) is not
  a functioning robot configuration loader.

## Verification boundary

Changes are documentation and instructions only. No robot was contacted, no SDK
installed, no application rebuilt/launched/promoted, and no H1/H2 result inferred.
The existing build/shortcut and prior software acceptance remain as documented.
No manuscript, original source plan, reference checkout, commit or remote was changed.

Document checks passed: 105 local links across 18 entry/plan/guide/evidence files
resolved; six PowerShell snippets parsed without errors. Both PROJECT_PLAN and
ROADMAP contain the same explicit dependencies for 24 packages, with no cycle.
Generic references to the relevant robot's H2/access/study arrangements remain
human-reviewed conditions, not inferred completed gates. `git diff --check` and
`python tools/task.py status` (from robot-hub) exited 0. Independent reviews found
and corrected a stale P08-next footer and duplicate Spot operator row before handoff.
