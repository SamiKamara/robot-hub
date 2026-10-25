# Spot Manual Control operator utility

Requested 2026-10-25. `Spot → Manual Control` is an auxiliary program to move and
reposition Spot, **outside the master's thesis research scope and participant
evaluation**. Sharing the Hub build does not make it a trainer application or
change RQ1–RQ3, the trainer MVP, study conditions or physical trainer acceptance.

## Operation

Start in simulation to try the controls. Hardware is an explicit selection.
Prepare the existing Spot standard-stand profile once (identity, SDK pair,
motor-start and independent emergency shutdown), then review/save the utility's
speed policy. Connect only reads state. **Prepare motors + stand** is explicit;
**Unlock controls** is separate. The operator keeps direct sight of the robot.
No AI key, voice, microphone or cloud service is used.

Keyboard W/S or Up/Down move forward/back, A/D strafe, Q/E or Left/Right turn;
hold Shift to drive. L locks/unlocks, F stands and V sits. Xbox left stick moves, right stick turns; hold LB. Start
locks/unlocks; X sits, B stands, Back stops/exits. Touch uses two virtual sticks
and the same large action buttons. Space/Esc and the visible STOP button invoke
the shared stop/release lifecycle, rather than a model or trainer action.

Only one input source controls a sample; sources are not summed. An input-source
change requires neutral/released deadman before moving. Lock, lost focus and
controller removal disarm motion. Touch controls appear on touch and yield to
other active controls; Always keeps the overlay visible. Controller axes have
an 18% deadzone. Translation is normalized, including diagonals. Slow mode starts
enabled and halves velocity. Suggested policy: 0.35 m/s forward, 0.25 m/s lateral,
0.50 rad/s turn; these still require lab qualification. The bridge enforces
the reviewed limits and combined vector, identity, lease/readiness, a monotonically
increasing input sequence and a 300 ms input delivery deadline. Actual SDK velocity
commands expire robot-side after 350 ms without refresh. STOP has priority over
queued requests. Stale/failed input acknowledgement triggers retained cleanup.

The original SDK API is used with default/native obstacle avoidance explicitly
enabled. The utility does not expose avoidance-disable, stairs, self-right,
arm control, Autowalk or Touch-to-Go. No equivalence to the proprietary tablet
application or physical robot acceptance is claimed.

Optional individual front-left/front-right/rear/side fisheye images use bounded,
low-quality JPEG SDK requests. Requests refresh while stationary so video cannot
queue ahead of continuous driving. Old/unavailable frames are hidden after 3 s.
This is an observation aid, not continuous driving video, stitched tablet vision,
an obstacle map or a replacement for line of sight. Simulation uses a schematic
local robot-frame kinematic view, not a physics/balance/avoidance simulation.

## Implementation and boundaries

Application registration lives in `Core/ProductionCatalog.cs`; the inert module
is `Applications/Spot/ManualControl/ManualControlModule.cs`. Robot-specific input,
limits and session wrapper live in `Robots/Spot/ManualInput.cs` and
`Robots/Spot/ManualSession.cs`. The shell partial draws the utility only for its
explicit session; it creates no trainer runtime or shared verbal service.

`ManualSession` composes the existing `HardwareSession` for read-only connection,
control/motor/stand admission and verified stop/release. Its selected process is
`spot_manual_bridge.py`, using `SpotManualBridge` and `ManualSDK`; the regular
trainer still uses its own allowlisted bridge/application context. The manual
bridge inherits the same Spot identity/version/E-stop/non-takeover lease and
Ethernet-first policy. No OS network settings change. Settings/passwords stay
in the existing local settings/DPAPI store. The reviewed manual policy is bound
to the actual serial/version. Its traces use the existing sanitized whitelist
and do not record camera payloads, secrets or participant data.

## Source inspection and attribution

- Boston Dynamics [Spot App controls](https://support.bostondynamics.com/s/article/spot-app-menus-and-general-controls)
  informed the menu concepts: driving controls, cameras, motor/control state and
  a persistent STOP. This is an independent Unity implementation.
- Official [Xbox example](https://dev.bostondynamics.com/python/examples/xbox_controller/readme)
  and [WASD source](https://github.com/boston-dynamics/spot-sdk/tree/v5.2.0/python/examples/wasd)
  informed left-stick translation/right-stick turn and familiar keyboard axes.
  The deliberate held drive permission, input handover and utility lifecycle are
  Hub-specific. No SDK example or tablet source/assets were copied; installed
  pinned SDK 5.2.0 remains an external runtime under its own license.
- Read the owner's local `C:/Users/Sami/Desktop/Revola` checkout, HEAD
  `9ebbeb7241cccf0a5df5d32906ccbd877a08fce5` (ProjectSettings had a pre-existing
  local modification; reference files were not edited). Inspected
  `Assets/Scripts/LatestInputInformerScr.cs`, `GameManagerScr.cs`,
  `AlternativeControlManagerScr.cs`, `EnsureEventSystemHasModules.cs` and
  `PadUIAutoSelector.cs`: latest-device tracking, deadzone/noise handling,
  multi-input/UI separation and persistent input preference patterns informed
  the new design. The inspected custom informer tracks mouse/keyboard/gamepad;
  it does not itself establish the complete touch-overlay behavior. Hub's touch
  overlay/finger ownership is newly implemented. Rewired/Steam/third-party
  packages and the Revola project were not imported or changed.

Software evidence and pending device checks are in the dated test report.
