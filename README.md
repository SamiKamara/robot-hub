# Robot Hub

**P05 credential milestone implemented and tested:** save the API key in Settings / AI provider, reload it on future starts, and replace/remove it there. One Windows-protected key serves both robots; provider/model preferences are scoped. See [local credentials](docs/architecture/LOCAL_CREDENTIALS.md) and [live setup](docs/testing/LIVE_OPENAI_SETUP.md). Actual live-provider acceptance remains pending.


One Unity application, managed from the Gradu repository. Startup: **robot → application → session configuration**, with simulation as default.

- Reachy → Personal Trainer Software
- Spot → Exercise Trainer Software

Start with [AGENTS.md](AGENTS.md), [PROJECT_PLAN.md](PROJECT_PLAN.md), [CURRENT.md](docs/status/CURRENT.md) and [ROADMAP.md](docs/status/ROADMAP.md). Module specifications are under `modules/robots/`. Additional robots and applications can be registered later; no extra implementation is included now.

P00/P01 and P02 provide the catalog and both local kinematic simulations in one Windows build. Choose a robot and its application, keep Simulation selected, then Start local simulation. Reachy offers an elbow preset; Spot offers station travel, pace and a CENTER-only body preview. STOP holds the current pose; New simulation starts fresh. Failure injection controls are available below the motion controls. Hardware remains disabled. Full trainer dialogue, speech and hardware adapters are not implemented.

On the development PC, open **Robot Hub - Latest Build** on the Desktop. It points
to the latest tested complete build in `builds/latest/windows/`, starts normally
and does not require a terminal. Select a robot and application, then open
Settings / AI provider to save the key and provider/model selection. Save sends
no request; Test connection explicitly sends a fixed greeting to OpenAI.

## Run locally

Requirements: Windows, Python 3.10+ and Unity **2022.3.62f3** with Windows standalone support and a working editor license. No pip packages, robot SDK or cloud keys are needed for the shell or these local simulations. The editor defaults to Unity Hub's standard Windows installation path; set `UNITY_EDITOR` if installed elsewhere. Close the project's editor before batch commands.

From `C:/Users/samin/Desktop/Gradu/robot-hub`:

```powershell
python tools/task.py doctor
python tools/task.py test fast
python tools/task.py build windows
python tools/task.py test credentials
python tools/task.py test integration
python tools/task.py smoke
python tools/task.py test simulation --robot reachy --app personal-trainer
python tools/task.py test simulation --robot spot --app exercise-trainer
python tools/task.py launch
```

Alternatively open `unity/` in the pinned editor and open `Assets/RobotHub/Scenes/Hub.unity`, then Play. The Windows executable is `builds/windows/RobotHub.exe`; retain its entire containing build directory when copying it. `artifact.json` identifies all build files with hashes. Outputs and full local editor/player logs are ignored by Git.

`python tools/task.py test fast --intentional-failure` must exit **1**; it checks failure propagation and is not a passing suite. Normal fast tests and build exit 0 only after their Unity success marker and exit code agree. `test integration` runs packaged lifecycle, process and fault checks outside the checkout. Simulation tests require explicit matching robot/app IDs and exercise the real built player, including visible movement and stopping; build first. No CLI command activates hardware. `test credentials` uses isolated dummy values and four separate player processes, including a relocated build. It never reads the normal credential store or makes network requests.

`smoke` opens the player briefly, runs contract and imported-component checks, captures robot/library/backend views in `test-results/`, and exits. It is a shell check, not an interactive robot simulation or hardware qualification. `status` prints the current handoff. Configuration example: `config/session.example.json` (documentation only, not yet a runtime loader).

See [source audit](docs/architecture/SOURCE_AUDIT.md), [contracts](docs/architecture/CONTRACTS.md) and [evidence](docs/testing/P00_P01.md). Previous separate-project plans are archived and superseded.

P02 fidelity and reuse: [simulation architecture](docs/architecture/SIMULATION.md). Test evidence: [P02](docs/testing/P02.md). These previews do not validate physical safety, balance or actual robot motion limits.
