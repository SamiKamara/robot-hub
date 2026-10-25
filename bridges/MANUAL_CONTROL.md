# Manual Control — Spot operator utility

**Auxiliary utility to move/reposition Spot. Outside the thesis research, trainer
MVP and participant evaluation.** Same Hub executable; no AI, microphone or cloud.

Choose Spot → Manual Control → Simulation to practice. Hardware requires the
existing pinned SDK/runtime from SETUP.md and a prepared standard-stand identity,
motor-start and independent emergency-shutdown profile. This process does not
take over a tablet lease. Hand control over explicitly under the lab's practice.

1. Choose Hardware, check/reuse the saved connection and review/save the manual
   speed policy for the actual robot/clear area. Ethernet is checked first unless
   disabled. No automatic network-setting changes occur.
2. Connect Manual Control reads state only.
3. Prepare motors + stand explicitly acquires control, starts motors if needed
   and waits for completed standard stand.
4. Unlock controls; release inputs to neutral once, then hold drive permission.
5. Release drive permission to hold. STOP/Exit verifies safing, then releases
   control and closes the bridge. If unverified, controls remain available and
   navigation/quit is blocked; retry STOP/release or use independent shutdown.

| Device | Translation | Turn | Hold to drive | Actions |
| --- | --- | --- | --- | --- |
| Keyboard | W/S or Up/Down; A/D strafe | Q/E or Left/Right | Shift | L lock; F stand; V sit; Space/Esc STOP |
| Xbox, Windows XInput | Left stick | Right stick horizontal | LB | Start lock; B stand; X sit; Back STOP |
| Touch | Left virtual stick | Right virtual stick | Finger on either stick | Large on-screen buttons |

Automatic overlay follows the last active input; Always keeps sticks visible.
An input-source change requires neutral/released drive permission before moving.
Lost focus and controller removal lock controls. The default slow mode halves
the proposed policy (0.35 m/s forward, 0.25 m/s strafe, 0.50 rad/s turn). Native
obstacle avoidance stays on. Input delivery expires after 300 ms; robot velocity
commands expire after 350 ms without refresh. These bounds are software policy,
not physical qualification or an independent emergency stop.

Keep direct sight of Spot. Camera selection offers individual fisheye views,
refreshed while stationary, not stitched/continuous tablet video. Frames older
than 3 s are hidden. Simulation is kinematic and does not reproduce balance or
obstacle avoidance. Physical input devices, camera orientation, robot motion,
signal loss and independent/normal stopping still need their prepared lab checks.

Original Unity/bridge implementation informed by Boston Dynamics' public Spot
App controls and SDK Xbox/WASD examples plus the owner's Revola input patterns.
No proprietary tablet app, Rewired package or SDK example code is bundled.
