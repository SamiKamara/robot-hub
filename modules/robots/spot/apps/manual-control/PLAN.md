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

| Input | Move | Turn | Drive permission | Other |
| --- | --- | --- | --- | --- |
| Keyboard | W/S forward/back; A/D strafe; Up/Down forward/back | Q/E or Left/Right | Hold Shift after unlocking | L lock; F stand; V sit; Space or Esc STOP/exit |
| Xbox / Windows XInput | Left stick | Right stick horizontal | Hold LB after unlocking | Start: lock/unlock; X: sit; B: stand; Back: STOP/exit |
| Touchscreen | Left on-screen stick | Right on-screen stick | Keep a finger on a stick after unlocking | Large buttons for preparation, sit, lock and STOP |

After unlocking or switching input devices, release controls to neutral once
before driving. Touch controls appear with touch input and disappear when a
different input device becomes active; an Always option keeps them visible.
Releasing the deadman/sticks stops velocity; STOP ends the session and uses the
shared verified safing/release process. A new session is needed after STOP.

Hardware flow: reuse a prepared standard-stand identity/safety profile, review
the manual speed policy and connect read-only. Explicit **Prepare motors + stand**
acquires the lease without takeover, starts motors if needed and waits for
standard-stand feedback. Unlock separately. No automatic handover from the tablet.
The initial proposed policy is 0.35 m/s forward, 0.25 m/s strafe and 0.50 rad/s
turn, halved by default slow mode. These are software policy values to qualify
in the lab, not measured mechanical limits. Native avoidance stays enabled.

See [implementation/source audit](../../../../../docs/architecture/SPOT_MANUAL_CONTROL.md)
and [test scope/operator checks](../../../../../docs/testing/SPOT_MANUAL_CONTROL_2026-10-25.md).
Physical controller, touchscreen, camera orientation, robot motion and shutdown
must be checked at suitable device access. Software tests do not award these.
