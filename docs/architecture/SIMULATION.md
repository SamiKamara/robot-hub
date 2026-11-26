# P02 local simulation architecture and fidelity

Both robot previews run in the existing Unity project and Windows executable. A deliberate Start local simulation creates an ISimulationProvider session, an IRobotSession adapter and its rendered visual. Catalog factories remain inert. Hardware selection cannot create a simulator or fall back to hardware. No robot address, credential, speech service or robot SDK is required.

## Common execution boundary

SessionContext binds robot, app, instance, backend and generation. IRobotSession exposes contextual command dispatch, activity state, action phase, feedback and stop/disposal. SimulatedAdapter implements a deterministic Tick(seconds) clock and separate Accepted/Running/Completed/Interrupted/Rejected/Failed results. It accepts only one command at a time, rejects foreign/expired contexts and unknown commands, and never treats acceptance as completion.

The interactive view advances the same model in 20 ms steps from unscaled frame time. It caps accumulated time after a long frame instead of jumping across a motion. Test code advances explicit time deterministically and also exercises actual player Update-driven motion. Pause freezes execution and needs explicit Resume. Stop/disconnect/timeout invalidate the session, hold the pose and reject later commands and feedback. Recovery creates a fresh simulation; it never resumes an interrupted motion automatically. Ending/replacing a preview stops the old adapter and deactivates/destroys its isolated visual/camera/material resources. The fixed header retains robot, app, mode and STOP while the remaining controls scroll.

Fault injection is available before the next command: rejection, two-second timeout with no movement, disconnect during execution, two-second initial latency and an injected wrong-generation reply. The stale-reply diagnostic does not mutate motion or mark a command complete. These are deterministic simulator failures, not transport or hardware failure measurements.

P03 still owns full coordinator/service shutdown, failed/unknown cleanup handling, settings isolation, cross-module lifecycle regression and clean-environment packaging. P04 owns versioned external proposals, command IDs, numeric/field validation and dialogue priority cancellation. The current preview command strings are developer controls, not an LLM interface or complete trainer action schema.

## Reachy migration

Source: SamiKamara/reachy1-unityproject at 40767e74639ccbd934e29bb0639c992bd068d310, Packages/ReachySimulator 1.2.0. Imported 56 mesh/material/prefab files including original metadata (5,768,483 downloaded bytes). The 5,046,604-byte FBX was fetched from Git LFS and verified against its pointer SHA-256. Original GUIDs retain mesh/material references. [Import manifest](REACHY_VISUAL_IMPORT.json) retains original blob IDs and SHA-256 hashes.

The adapted Reachy prefab keeps its transform hierarchy, MeshFilters and MeshRenderers. Removed 64 nonvisual components: source MonoBehaviours, cameras, colliders and ArticulationBodies. The strict retained-mesh check then found two decorative shoulder-cap references (IDs 4300002/4300004) that do not resolve from the source FBX under Unity 2022.3.62f3. Their four MeshFilter/Renderer components were removed while preserving the transforms; the 26 retained mesh references must all resolve. No guard was disabled, and the missing source geometry is not replaced with invented robot parts. The runtime checks that no source MonoBehaviour or articulation remains before instantiation and that every mesh reference resolves. Source server, robot client, generated RPC code, native kinematics and voice/bootstrap code are not imported or executed. No network simulator port is opened. The unchanged P00 JointController sample remains for its original API compatibility test; the preview uses the new in-process kinematic joint service rather than pretending that the old physics server migrated unchanged.

The new joint service provides one four-second elbow-offset preset, 0→45→0 degrees, applied to both existing elbow transforms with readback of the displayed transform. These are authored visual offsets relative to the imported T-pose, not calibrated physical joint angles or safe hardware limits. Camera framing follows the retained eye-camera transform direction; new lights make the mesh readable. The original package/license attribution is preserved in NOTICE/LICENSE and copied alongside the build. The adapted visual assets retain CC-BY-NC-SA-4.0.

This is selective reuse and replacement of the old simulator's transport/physics, not validation of its whole gRPC/native stack. The original checkout remains untouched. Actual robot angle mapping, neutral pose, mechanical range, speed, compliance, dynamics, torque, self-collision and stopping still require the hardware adapter and H1/H2. No exercise library or micro-break is implemented yet.

## Spot preview

The room displays a Spot model with articulated legs and LEFT/CENTER/RIGHT markers at -0.40/0/+0.40 simulated metres. The body and leg meshes are adapted from the BSD 3-Clause MuJoCo Menagerie Spot package. The [third-party notice](../../unity/Assets/RobotHub/ThirdParty/SpotMenagerie/NOTICE.txt) identifies the source revision and modifications.

Walking uses distance-driven diagonal steps along the lateral route. The legs fold at the hips and knees during a push-up, with all four foot targets held in place. Pause and STOP hold the displayed body and leg pose. Station travel starts at 0.15 m/s, with 0.08 m/s available as slow. At CENTER, a push-up lowers and raises the body by 5 cm at 2 cm/s, taking five seconds per repetition before dialogue delays. The Unity checks compare these values with the bundled fixed-40cm Spot template.

The preview runs walking rounds and counts body repetitions in a kinematic model. A pace change can affect the current simulated travel segment, while the hardware trainer applies the selected pace when it submits a new segment. Balance, physical foot contacts, localization, native obstacle avoidance and hardware STOP/release are covered separately by physical verification.
