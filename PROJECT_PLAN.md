# Robot Hub technical overview

Robot Hub uses one Unity project and executable for Reachy and Spot. The shell selects a robot, one of its applications and a backend. The backend defaults to simulation. Runtime code is under `unity/Assets/RobotHub/`.

| Code | Responsibility |
| --- | --- |
| `Core/` | Menus, catalog, session ownership, local/OpenAI dialogue, speech, command validation and response handling |
| `Applications/` | Trainer personas, exercises and routines for each robot |
| `Robots/` | Robot providers, simulation models, visuals and robot-specific controls |
| `bridges/` | Python SDK adapters, trainer profile validation and hardware tests |
| `services/` | Local process fixtures used by packaged integration checks |
| `tools/task.py` | Toolchain checks, Windows build, launch and test entry points |

## Command and session flow

Typed or transcribed input goes to the selected dialogue provider. The local fixture recognizes known phrases without a network connection. The OpenAI provider can propose a high-level action from the active trainer's capabilities. The gateway checks the command shape, application, session and action parameters before dispatch. The robot provider executes the allowed action in the simulator or through its hardware adapter. Measured or simulated outcomes inform the next trainer response. The STOP path cancels pending work independently of the dialogue provider, and a new session waits for verified cleanup.

[Provider contracts](docs/architecture/TRAINER_PROVIDERS.md) · [Command gateway](docs/architecture/COMMAND_GATEWAY.md) · [Session lifecycle](docs/architecture/SESSION_LIFECYCLE.md) · [Automatic voice](docs/architecture/AUTOMATIC_VOICE.md)

## Robot integrations

Reachy demonstrates upper-body exercises and desk breaks. Spot uses CENTER and lateral stations for walking rounds and offers a push-up-like body demonstration. Each trainer has its own capability and motion profiles. Physical Spot walking with the selected fixed-40-cm profile uses the device's measured starting pose, initial heading and native obstacle avoidance. The separate Spot Manual Control utility uses the same robot provider and is independent of trainer dialogue.

[Simulations](docs/architecture/SIMULATION.md) · [Prepared hardware sessions](docs/architecture/P09_HARDWARE_TRAINER.md) · [Ethernet startup](docs/architecture/ETHERNET_FIRST.md) · [Platform source provenance](docs/architecture/SOURCE_AUDIT.md)

## Release and history

The standalone history was extracted from the original application subtree. Git reassigned commit IDs after filtering paths. The original software baseline is `1caaf8afbfeab31c478c4919938d7d8a51e4601b` in the former repository. Source, assets, bridge code, tests and their development history are available here. Historical technical notes refer to the checkouts and artifact IDs in use at the time. The Windows build published from this repository has its own artifact identity in the [verification record](docs/status/CURRENT.md).
