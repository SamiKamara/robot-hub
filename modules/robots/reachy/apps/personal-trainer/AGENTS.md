# Reachy Personal Trainer Software module instructions

Owner update 2026-11-13: the ordinary physical trainer is a one-click workflow
with the bundled SDK and Reachy 1-derived Reachy 2023 arm profile. Keep manual
profile entry optional for this workflow. Preserve measured feedback and STOP,
and record physical results separately from software tests. See
[the current startup evidence](../../../../../docs/testing/REACHY_ONE_CLICK_2026-11-13.md).

Read the Gradu root instructions and [Robot Hub AGENTS.md](../../../../../AGENTS.md) first. This directory holds the module specification; runtime code lives in the single `robot-hub/unity/` project. Do not create an independent Unity project, executable, repository, runner or duplicate status tree here.

Use [PLAN.md](PLAN.md) for the scenario. Robot connection, simulation and safety primitives belong to the Reachy provider; trainer UI, persona and exercise flow belong to this application module. Keep catalog IDs and session context explicit; never dispatch another module's action. Update the unified plan/roadmap/current/work log and Gradu PROJECT_STATUS.md after meaningful work.

Read the [reported lab visit](../../../../../docs/testing/LAB_VISIT_REPORTED_2026-10-03.md)
before hardware work. Own-Wi-Fi IP 192.168.1.118 is observed editable instance data;
the old locally changed app run is not Hub H1 evidence. Follow CURRENT's next-task
order and existing managed lifecycle; readback precedes an explicit reviewed preset.
P09 owns full physical catalog/trainer binding; H2 validates the actual motions.

Owner clarification 2026-10-25: continue full Reachy P09 software from the working
reference without waiting for current-Hub H1-R. Follow the shared P09 contract's
one-action prepared startup and automated cleanup; H1's manual sequence is not
the normal trainer workflow. Keep actual Hub physical evidence distinct from
the already working legacy foundation.
