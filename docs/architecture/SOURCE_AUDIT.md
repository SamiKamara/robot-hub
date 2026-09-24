# P00 source and migration audit

Inspected 2026-09-24. Target: Unity **2022.3.62f3 / 96770f904ca7**, Windows x64, Mono.
Source: [SamiKamara/reachy1-unityproject at 40767e74639ccbd934e29bb0639c992bd068d310](https://github.com/SamiKamara/reachy1-unityproject/tree/40767e74639ccbd934e29bb0639c992bd068d310), Unity 2021.3.24f1.
The GitHub recursive tree was not truncated. The accompanying [inventory](REACHY_SOURCE_INVENTORY.json) records 201 relevant source files, sizes and Git blob IDs, including original meta files. Only selected source files were downloaded for inspection; this is not a full clone or an executed old application. No reference checkout was modified and no nested repository was created.

## Source scope

Read the existing text extractions of both original trainer DOCX plans, the v2 research/supervision PDFs and the manuscript, together with the current module plans. The latest owner decision replaces separate executables with one hub. Reachy's six bounded actions and Spot's room/station scenario remain planned. RQ1–RQ3 and the distinction between planned implementation, physical qualification and user evaluation remain unchanged. Manuscript/source documents were not edited.

## Component decisions

| Component / source path | Decision and status | Evidence and remaining check |
| --- | --- | --- |
| `Packages/ReachySimulator/Scripts/JointController.cs` | Keep unchanged as a limited compatibility sample; compile/API compatible in the tested scope | Imported in `Assets/RobotHub/ThirdParty/ReachySimulator/`; Unity editor and Windows player construct it with an ArticulationBody and invoke speed, target and compliance APIs. Physics stepping, position readback and stopping are **not** validated. SHA-256 is in NOTICE.txt. |
| Rest of `Packages/ReachySimulator` 1.2.0 | Needs migration/isolation for P02-R; not imported | Package declares Unity 2021.3. JointServiceServer.Start finds a globally named Reachy, starts an insecure gRPC server on `0.0.0.0:50055`, then calls native kinematics setup. Refactor ownership, loopback binding, initialization, cancellation and shutdown before session integration. Never instantiate it during catalog browsing. |
| Generated protobuf/gRPC sources (`Joint`, `Trajectory`, `ArmKinematics`, `CameraReachy`, etc.) | Blocked from compatibility acceptance pending dependency audit | Preserve source/protocol provenance. Generated APIs and exact runtime assembly versions need a targeted compile once imported; do not infer compatibility from net45 filenames. |
| `Assets/Plugins` Google.Protobuf, Grpc.Core.Api, Grpc.Core, System.Buffers, System.Memory, System.Runtime.CompilerServices.Unsafe | Not imported; version/license/native dependency verification pending P02-R | Tree contains six net45 managed DLLs and `grpc_csharp_ext.dll` for Windows x64. Exact binary versions and upstream notices were not established in this pass. Isolate assembly dependencies to the robot integration; shell has no SDK requirement. |
| `Packages/ReachySimulator/Plugins/Arm_kinematics.dll`, `.so`, `.dylib` | Not imported; blocked from runtime acceptance | Server uses P/Invoke. Need Windows architecture, transitive native dependencies, export/license checks and packaged execution; Unix binaries are not Windows dependencies. |
| Reachy/Server/Support prefabs, meshes, 22 material assets and source scenes | Keep candidates, migrate selectively in P02-R | Inventory preserves paths/blob IDs. Do not import OfficeScene or SampleScene as the hub. GUID dependencies, shaders, materials, serialized articulation settings and visual correctness remain untested. New shell uses its own scene and built-in rendering. |
| `ReachyGrpcClient.cs` | Refactor, not copied | `ConnectWithRecovery` can send restart signals between attempts. Disable unsolicited restart/setup in the new hardware adapter, bind command/readback to session context, and verify stop on the actual robot in H1-R. Cancelling a task is not proof of physical stop. |
| `ReachyControlBootstrap.cs` and runtime control UI | Replace with new shell | Existing bootstrap is application-specific. No bootstrap, robot auto-connect, Oz Mode, general joint editor, Animation Creator or VR UI is imported. |
| `VoiceCommandRouter.cs` | Replace unrestricted dispatch with application whitelists in P04 | Existing move_joint/custom-pose access must not become the trainer LLM interface. Trainer actions remain unimplemented. |
| `VoiceAgentBridge.cs` / LocalVoiceAgent | Refactor candidate for P05/P06; not imported | Source uses local HTTP intent/speech endpoints (8099). Do not copy bundled `.venv`, credentials, provider settings or user personalities. Select/pin a reproducible service environment separately. |
| `ReachyStandaloneBuildPostprocessor.cs` | Replace | Old postprocessor copies voice configuration, custom personalities and portable Python files. New build only builds the hub and copies the compatibility sample's attribution/license. No source service is launched. |
| ReachySimulator Editor DownloadTask/MenuConfiguration | Replace/omit | The inspected DownloadTask actually validates hardcoded Assets/Plugins paths; it does not install the new hub's dependencies. Avoid importing editor hooks before the integration exists. |
| Old package manifest | Replace with minimal pinned built-in modules | Old manifest includes test-framework 1.1.33, TMP 3.0.6, timeline 1.6.5, ugui 1.0.0 and IDE/collaboration packages. None are needed by the initial IMGUI shell. New manifest and generated lock contain only built-in modules. |
| Spot bridge | Deferred, optional | No SDK, credential, robot generation or firmware assumed. A narrow separately started Python SDK service remains the proposal for P02-S-ADAPTER. Shell and local Spot simulator must remain independent of it. |

## Attribution and contribution boundary

The source package names Pollen Robotics and declares CC-BY-NC-SA-4.0, matching the repository LICENSE. The unchanged imported JointController retains that full license with a separate provenance NOTICE. Both are copied beside the Windows artifact. This is the only reused runtime source in P00/P01. Other third-party binaries/assets have not been copied or relicensed; their exact provenance remains a prerequisite for later import.

New thesis implementation in this work: single Unity project, robot/application contracts, generic catalog/navigation, inert Reachy/Spot provider and application registrations, session identity value object, shell, validation checks, runner and build pipeline. No trainer functionality, SDK connectivity, speech, physics simulation or study outcome is claimed by these foundations.

## Compatibility limits

The successful import/build/smoke establishes compatibility of the new shell and the one imported component's tested construction/public API only. It does not establish compatibility of the entire Reachy package, gRPC/native libraries, scenes or robot services. Those unimported dependencies are explicitly pending in MIG-001 and P02-R. Hardware gates remain separate and unexecuted.

## Subsequent P02 migration on 2026-09-24

The inventory/table above records the P00 baseline. P02 subsequently imported the 56 visual prefab/mesh/material files with original GUIDs and license attribution. The prefab was stripped of source scripts, cameras, colliders and articulations; a new in-process kinematic joint service drives a bounded elbow preset. No gRPC/native binaries/server were imported, so their dependency validation remains a prerequisite for future hardware reuse rather than a simulator blocker. See [SIMULATION.md](SIMULATION.md) and [REACHY_VISUAL_IMPORT.json](REACHY_VISUAL_IMPORT.json) for exact modifications, hashes, tests and fidelity limits. This selective migration does not establish compatibility of the old full physics/RPC simulator.

## Credential interaction audit — 2026-09-24 supplement

At the previously pinned Reachy revision 40767e74639ccbd934e29bb0639c992bd068d310,
inspected ReachyRuntimeControlUI.cs and local_voice_agent_sidecar.py specifically
for in-app API-key save/reload. The UI provides masked input, permanent local save,
input clearing and startup reload; preferred storage is LocalApplicationData/
ReachyControlApp/Secrets/online_ai_api_key.json. The writer serializes plaintext
JSON and the sidecar reads it. Robot Hub adopts the requested user flow but plans
DPAPI CurrentUser protection in its own stable local directory. No source code
was copied into runtime and no credential file/value was inspected. See
LOCAL_CREDENTIALS.md for exact source locations, links, differences and tests.
