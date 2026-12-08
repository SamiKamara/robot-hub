# Current verification

Robot Hub v1.0.0 is a Windows x64 build for technical evaluation. It was built on 8 December 2026 from a clean standalone project using Unity 2022.3.62f3 and Windows x64 CPython 3.14. The source tag records the build inputs. [Windows release](https://github.com/SamiKamara/robot-hub/releases/tag/v1.0.0)

## Build identity

- Artifact manifest SHA-256 `c98308e4eb7788b1e269435558f54be5d4e3b073919e2e7389d3090e549e4cab`
- Windows ZIP SHA-256 `c201526cc98a6a670699783d9d04612d4dac85e329cccd49c8ff9cc1496178b4`

## Offline verification

| Command | Result |
| --- | --- |
| `python tools/task.py doctor` | Detected the pinned editor and Windows build support |
| `python tools/task.py build windows` | Passed clean Unity import and standalone build, including the bundled Reachy runtime |
| `python tools/task.py test fast` | Passed Unity contracts |
| `python tools/task.py smoke` | Passed startup, shell and imported-component checks |
| `python tools/task.py test integration` | Passed relocated player, process fixtures and shutdown recovery |
| `python tools/task.py test simulation --robot reachy --app personal-trainer` | Passed offline typed dialogue, exercises and the desk-break routine |
| `python tools/task.py test simulation --robot spot --app exercise-trainer` | Passed offline typed dialogue, walking rounds and body demonstrations |
| `python tools/task.py test credentials` | Passed isolated save, reload, removal and absence checks with dummy values |
| `python tools/task.py test hardware` | Passed 22 transport-double cases across Reachy and Spot |

| `python tools/task.py test trainer --bridge-python <Spot venv python.exe>` | Passed 12 relocated trainer cases with SDK and audio doubles |
| `python tools/task.py test ethernet --bridge-python <Spot venv python.exe>` | Passed 14 discovery and route cases with network and SDK doubles |
| `python tools/task.py test manual --bridge-python <Spot venv python.exe>` | Passed seven relocated Manual Control cases with SDK doubles |

All 1,257 files listed in the artifact manifest matched their SHA-256 values after extracting the archive. The extracted build launched to a responsive Robot Hub window through the local Windows Desktop shortcut.

## Physical use

The release verification used no physical robot or live OpenAI endpoint. Prior hardware observations and open cases are documented separately for each platform. Use the operator profile and device-specific procedures for physical trials. [Physical robot guide](../USING_HARDWARE.md) · [Known hardware cases](KNOWN_ISSUES.md)
