# Robot Hub

Robot Hub is a Windows Unity application for trying and inspecting AI-mediated trainer interaction with Reachy and Spot. One executable contains Reachy **Personal Trainer Software**, Spot **Exercise Trainer Software**, and a separate Spot **Manual Control** operator utility.

## Try the Windows release

1. Download `Robot-Hub-v1.0.0-windows-x64.zip` from the [v1.0.0 release](https://github.com/SamiKamara/robot-hub/releases/tag/v1.0.0).
2. Extract the entire ZIP and run `RobotHub.exe` from the extracted folder.
3. Choose a robot and trainer, keep **Simulation** selected, then choose **Start local simulation**. In Settings, choose **Local fixture** for offline dialogue if the app already has a saved provider.
4. Use the on-screen controls or type a command. Try an elbow demonstration or a desk break with Reachy, or a walking round or a push-up demonstration with Spot. Use **STOP** to end the session.

The simulation runs without Unity, an external Python installation, a robot, or an API key. Keep the executable beside its data and runtime folders.

[Simulation walkthrough with example commands](docs/USING_SIMULATION.md) · [Physical robot setup and use](docs/USING_HARDWARE.md)

### Try voice with OpenAI

Open **Settings / AI provider**, save your OpenAI API key, select the live provider for the chosen trainer and enable Voice. Start a simulation, speak English and pause to end your turn. The app uses the Windows default microphone and output. It sends the captured turn to OpenAI and plays the generated reply. The key stays in the Windows-protected local store. See [simulation voice setup](docs/USING_SIMULATION.md#try-spoken-interaction) and [automatic voice](docs/architecture/AUTOMATIC_VOICE.md).

## Build from source

Use Windows x64, Unity **2022.3.62f3** with a working editor license and Windows Standalone support, and **CPython 3.14 x64** with pip. The first build needs internet access to restore Unity packages and download the pinned Reachy SDK runtime.

Open PowerShell in the folder where you want the checkout. Close this Unity project in the editor before running the build.

```powershell
git clone --branch v1.0.0 https://github.com/SamiKamara/robot-hub.git
cd robot-hub
python tools/task.py doctor
python tools/task.py build windows
python tools/task.py launch
```

The runner uses the default Unity Hub install path. If your editor is elsewhere, set `$env:UNITY_EDITOR` to the full path of `Unity.exe`. The output is `builds/windows/RobotHub.exe`. Its sibling directories contain the complete runtime. `artifact.json` records file hashes. For editing, open `unity/` with the pinned editor and use the scene `Assets/RobotHub/Scenes/Hub.unity`.

## Verify an offline build

Run these commands from the repository root after building. The player tests open Windows windows, so run them in an interactive Windows session.

```powershell
python tools/task.py test fast
python tools/task.py smoke
python tools/task.py test integration
python tools/task.py test simulation --robot reachy --app personal-trainer
python tools/task.py test simulation --robot spot --app exercise-trainer
```

The tests cover Unity contracts, startup and menus, session switching and both interactive trainers. The `test credentials` and `test hardware` commands add isolated credential and transport-double checks. Logs and screenshots are written to `test-results/`. See the [release verification and physical limits](docs/status/CURRENT.md).

## Explore the implementation

- [Application structure and data flow](PROJECT_PLAN.md)
- [Session lifecycle](docs/architecture/SESSION_LIFECYCLE.md) and [validated command gateway](docs/architecture/COMMAND_GATEWAY.md)
- [Reachy trainer](modules/robots/reachy/apps/personal-trainer/PLAN.md), [Spot trainer](modules/robots/spot/apps/exercise-trainer/PLAN.md) and [Spot Manual Control](modules/robots/spot/apps/manual-control/PLAN.md)
- [Robot bridge setup](bridges/SETUP.md) and [operator procedure](docs/testing/H2_TRAINER_OPERATOR.md) for prepared hardware trials
- [Third-party source and asset provenance](docs/architecture/SOURCE_AUDIT.md). The Windows release includes `ThirdPartyNotices/` and the Python runtime's dependency notices.
