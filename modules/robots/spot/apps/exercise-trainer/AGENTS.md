# Spot Exercise Trainer Software module instructions

Read the Gradu root instructions and [Robot Hub AGENTS.md](../../../../../AGENTS.md) first. This directory holds the module specification; runtime code lives in the single `robot-hub/unity/` project. Do not create an independent Unity project, executable, repository, runner or duplicate status tree here.

Use [PLAN.md](PLAN.md) for the scenario. Robot connection, simulation and safety primitives belong to the Spot provider; trainer UI, persona and exercise flow belong to this application module. Keep catalog IDs and session context explicit; never dispatch another module's action. Update the unified plan/roadmap/current/work log and Gradu PROJECT_STATUS.md after meaningful work.

Read the [reported lab visit](../../../../../docs/testing/LAB_VISIT_REPORTED_2026-10-03.md)
before hardware work. Own-Wi-Fi management IP 192.168.80.3 and guided tablet practice
are reported; SDK identity/authentication/stop still need verification. The owner
may operate a prepared test under lab rules; do not reimpose the old missing-guidance
assumption. Follow CURRENT's next-task order, explicit lease handover and verified
independent emergency arrangement. P09 implements actual routes/body actions; H2-S
calibrates and validates them, rather than assuming simulator or tablet equivalence.

Owner clarification 2026-10-25: preserve native obstacle avoidance and adapt the
logical station layout within the approved room/envelope from fresh perception.
Do not force an occupied fixed target or let the LLM select coordinates. Use the
shared P09 contract's streamlined prepared startup and automatic profile reuse;
ordinary qualified layout updates are not new manual approval gates.
Default setup is CENTER placement only: capture the initial pose/heading, resolve
LEFT/RIGHT automatically from the two sides' free space, and freeze the session
axes. No manual station coordinates, taught map or markers are prerequisites.
Unavailable side space holds/refuses walking; CENTER is not silently moved.
