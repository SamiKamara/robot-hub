# Spot Manual Control utility instructions

Read [Robot Hub instructions](../../../../../AGENTS.md) and [PLAN.md](PLAN.md).
Runtime code belongs to the existing Unity project and build. Keep this utility
separate from Exercise Trainer, its dialogue/voice services and its study data.

Owner decision 2026-10-25: `spot/manual-control` is an auxiliary operator tool
for moving/repositioning Spot. It is **outside the master's thesis research,
trainer MVP and participant evaluation**. Its existence in the application
library does not expand the research questions or close H1/H2 trainer gates.

Use the shared Spot provider's identity, Ethernet-first connection, non-takeover
lease, independent emergency arrangement and verified stop/release lifecycle.
Keep native obstacle avoidance on. Never enable motion from browsing; simulation
is default. Require deliberate preparation/unlock and live directional input
for driving. The owner's 2026-11-16 request adds deliberate one-click playback of
the bundled Spot SDK choreography from the prepared session, with verified
STOP/release. The owner's follow-up requests an original rendition with normal
Spot motion commands if the robot cannot use the SDK choreography.
Source changes during driving, focus loss and controller disconnection stop
manual velocity. A deliberately started dance runs to a verified stand. Keep
motor power and the control lock setting on normal completion and pause manual
input during recoverable network delays. STOP/Exit retains verified safing.
The owner's 2026-11-16 preparation fix authorizes the Prepare action to reconnect
the prepared expired standalone SDK E-stop role while motors are off, using
the already recorded independent physical cutoff. Keep actively asserted
stops and other controller configurations protected.
After a reboot leaves the software configuration empty, that same deliberate
Prepare action may create the Hub software endpoint. A battery firmware-update
maintenance warning alone is advisory; preserve native motor-start admission,
low-charge faults and other/critical faults.
Document physical checks separately from software/SDK-double results.

Owner request 2026-11-18: Xbox A starts Fun Dance V3 and B starts Play dance
through the same prepared-session admission as the screen buttons. Y replaces
the former B stand binding. Require a fresh focused press; do not replay held
buttons on connection/reconnection, readiness changes or dance completion.
Back STOP retains priority over simultaneous dance input.
