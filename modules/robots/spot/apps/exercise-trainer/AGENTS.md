# Spot Exercise Trainer Software module instructions

Owner push-up update 2026-11-12: allow explicit unknown obstacle cells for
stationary push-ups in the reviewed fixed-40cm operator profile. Require
four-foot contact, settled CENTER before dispatch, and a fresh obstacle grid
throughout. Detected obstacles and unusable maps still refuse. Keep the
exception scoped to push-up presets and the equivalent body-demo.

Owner update 2026-11-12 supersedes the default walking-layout choice below:
selected `native_fixed_40cm` captures measured starting CENTER/heading and fixes
LEFT/RIGHT at +/-0.40 m on the initial lateral axis. Rely on native avoidance for
walking without the Hub local-grid gate or automatic station adaptation. Retain
fresh localization, measured arrival, bounded speed/envelope/expiry and verified
stop/release. Body clearance and H2 acceptance stay separate. Legacy observed
profiles retain their previous behavior; do not silently convert them globally.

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
