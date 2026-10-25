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
is default. Require deliberate preparation/unlock and continuously held input.
Source changes/focus loss/controller disconnection must not leave motion active.
Document physical checks separately from software/SDK-double results.
