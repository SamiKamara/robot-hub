# Spot → Manual Control

Owner request: 2026-10-25. Catalog key `spot/manual-control` in the same Robot Hub
application library, Unity project and executable as the trainers.

**This is an auxiliary operator utility for moving and repositioning the robot.
It is not a thesis research application, trainer MVP feature, intervention,
participant task, evaluation condition or source of research outcomes.** The
thesis research questions and Reachy/Spot trainer scenarios remain unchanged.

The utility provides robot-relative forward/backward, strafe and turn, standard
stand/sit, locked controls, slow mode, STOP/verified shutdown, optional camera
views and a local kinematic simulation. It requires no AI key, LLM, microphone,
speech or cloud connection. There is no trainer command gateway in this session.

| Input | Move | Turn | Other |
| --- | --- | --- | --- |
| Keyboard | W/S or Up/Down forward/back, A/D strafe | Q/E or Left/Right | L lock, F stand, V sit, Space or Esc STOP/exit |
| Xbox / Windows XInput | Left stick | Right stick horizontal | A Fun Dance V3, B Play dance, Y stand, X sit, Start lock/unlock, Back STOP/exit |
| Touchscreen | Left on-screen stick | Right on-screen stick | Large buttons for preparation, sit, lock and STOP |

After unlocking or switching input devices during movement, release controls to
neutral once before driving. Touch controls follow the active device unless the
overlay is pinned. Releasing directions stops velocity. Recoverable telemetry
and velocity delays pause driving until fresh state returns. STOP ends the
session using the shared verified safing/release process.

Hardware flow: reuse a prepared standard-stand identity/safety profile and the
bounded manual speed policy, then connect read-only. Explicit **Prepare motors + stand**
acquires the lease without takeover, starts motors if needed and waits for
standard-stand feedback. Unlock separately. No automatic handover from the tablet.
When the prepared standalone E-stop controller has expired, explicit preparation
can reconnect its existing role with motors off and the independently operated
physical cutoff recorded. Hub keeps the recovered software E-stop alive during
the session and stops its check-ins after cleanup. The UI shows preparation
blockers and explains when the software stop link will be reconnected.
An empty software-stop configuration after reboot is prepared with a Hub
endpoint and five-second watchdog. The exact battery firmware-maintenance
warning is advisory for this utility; native power admission, low charge and
other/critical faults remain enforced.
The initial proposed policy is 0.35 m/s forward, 0.25 m/s strafe and 0.50 rad/s
turn, halved by default slow mode. These are software policy values to qualify
in the lab, not measured mechanical limits. Native avoidance stays enabled.

On licensed Spot hardware, **Play dance** uploads and runs the bundled 17-move
Boston Dynamics example with the held lease after preparation. On other Spot
hardware, the button runs a Hub-authored rendition with bounded steps, leans,
and a turn using the standard Spot commands. Driving and other pose commands
wait until playback ends in verified stand. The earlier lock setting and motor
power carry through completion. STOP/Exit uses the same verified safing/release path.
Choreography availability is reported on read-only connect.

**Fun Dance V3** uses the active movement sequence in the owner's
`spot_dance_sdk.py.zip` with standard Spot SDK commands. It uses the
same preparation, verified final stand, lock restoration and priority STOP.
Xbox A starts Fun Dance V3 and B starts Play dance (owner request 2026-11-18).
The previous B stand action moves to Y. Dance input requires a new press in the
focused app after connection, uses the same readiness gate as the screen buttons,
and never queues a dance while unavailable or already playing. Back takes priority.

See [implementation/source audit](../../../../../docs/architecture/SPOT_MANUAL_CONTROL.md)
and [test scope/operator checks](../../../../../docs/testing/SPOT_MANUAL_CONTROL_2026-10-25.md).
Physical controller, touchscreen, camera orientation, robot motion and shutdown
must be checked at suitable device access. Software tests do not award these.
