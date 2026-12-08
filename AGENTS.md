# Robot Hub development

Read the [README](README.md), [technical overview](PROJECT_PLAN.md) and [current verification record](docs/status/CURRENT.md). Read the relevant module's `AGENTS.md` and `PLAN.md` before changing its behavior.

- Maintain one Unity 2022.3.62f3 project in `unity/` with a single executable. The shared shell owns selection, session lifecycle and verbal services. Robot providers own their adapter, simulation and bounds. Application modules own their scenario, interface and permitted actions.
- Start in simulation. Opening menus must never connect to robot hardware. Keep a single control owner and reject stale/cross-session commands. STOP bypasses model completion. A failed cleanup blocks session replacement until verified.
- Keep hardware tests separate for Reachy and Spot. Use a prepared procedure and an on-site operator. Record offline, physical and cloud results with their actual scope.
- Run `python tools/task.py` from the repository root. Preserve provenance and third-party notices. Keep credentials, generated builds, local logs and settings outside Git.
- For local Windows handoff, publish the complete verified build to `builds/latest/windows/` and verify the Desktop shortcut **Robot Hub - Latest Build** opens that executable with its directory as working directory and no arguments. Retain the previous verified build when replacing it.
