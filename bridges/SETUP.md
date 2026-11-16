# Robot Hub operator bridge setup

Current-device preparation 2026-11-10: see
[the preflight handoff](../docs/testing/LAB_PREFLIGHT_2026-11-10.md). The
C:/Users/samin device has pinned Reachy/Spot environments under local
`RobotHub/Runtimes/`, with their paths saved in the app. Its Spot venv uses a
persistent local CPython 3.12.14 core at `RobotHub/Runtimes/python312-base/`
rather than a versioned Codex installation. The core's license and file-hash
provenance are retained locally outside Git. This preparation preserves existing
credentials and physical policy; the prefilled trainer drafts still require
their actual configuration review. Other devices retain their own setup.

## Reachy one-click trainer (2026-11-13)

Open **Reachy → Personal Trainer Software → Hardware → Start hardware trainer**.
The Windows build includes the Reachy SDK runtime. A fresh installation uses
the built-in Reachy 2023 profile, prepares the arms at the measured pose, and
moves them to Neutral Arms before opening the trainer. The built-in profile
enables conversational arm gestures. A saved OpenAI key enables automatic voice
when Voice is on. The trainer can run with typed local commands without a key.

Ethernet is checked first. The saved editable endpoint defaults to the lab's
`192.168.1.118:50055`. A valid saved custom trainer profile takes precedence.
**Prepare / repair saved trainer profile** is available for a custom device
configuration and the separate participant-acceptance workflow.

## P09 prepared trainer (2026-10-25)

The same executable now also contains **Start hardware trainer**. After one-time
profile preparation it automates connection, checks, permitted control/power/
stiffness/stand, measured setup, ready voice and normal verified cleanup. H1's
separate **Connect / Read state** remains read-only diagnostic operation. Use
H2_TRAINER_OPERATOR.md shipped in this directory for the prepared operator trial;
software tests do not qualify physical actions for participants.

On a Windows CPython 3.12 machine Reachy additionally supports the same pinned API
versions through `requirements-reachy-py312.txt` (hash-checked binary wheels):

```powershell
py -3.12 -m venv "$env:LOCALAPPDATA\RobotHub\Runtimes\reachy"
& "$env:LOCALAPPDATA\RobotHub\Runtimes\reachy\Scripts\python.exe" -m pip install --require-hashes --only-binary=:all: -r .\requirements-reachy-py312.txt
```

Keep Reachy and Spot in separate environments. The earlier 3.14 lock/procedure
below remains supported. Save each absolute Python path inside the app once.

For a custom profile, open **Prepare / repair saved trainer profile** in Hardware
and load its draft. The custom Reachy draft expects measured joint calibrations.
Spot uses built-in bounded search/body trial policies to review and
qualify; it needs only initial CENTER placement/heading at each session, without
manual station coordinates or a taught map. Save the reviewed operator profile.
An unchanged profile reloads without repeated forms. Relevant changes/failed
checks give a repair reason. Participant mode remains gated by per-action H2.
Saved Local fixture/Voice Off choices are preserved. With a saved key, unsaved
trainer provider scopes default OpenAI; voice opens only after trainer readiness.
Host Windows audio is used; robot speaker operation is not assumed.

The following sections describe the retained H1 diagnostic preparation path.

Prepared 2026-10-03. One Unity executable contains both simulations and the two
operator views. Python runs only for explicit **Connect / Read state**. No SDK
is required for browsing or simulation. This setup is software preparation,
not proof of compatibility with either lab robot and not H1/H2 acceptance.

## Install once on the development/test computer

Use Windows x64 CPython 3.14 for Reachy and CPython 3.12 for Spot; tested exact
runtime versions and dependency evidence are in the robot-specific bridge notes.
Install into separate local virtual environments outside the source/build. From
PowerShell, with `HardwareBridges` as the directory containing this document:

```powershell
py -3.14 -m venv "$env:LOCALAPPDATA\RobotHub\Runtimes\reachy"
& "$env:LOCALAPPDATA\RobotHub\Runtimes\reachy\Scripts\python.exe" -m pip install --require-hashes --only-binary=:all: -r .\requirements-reachy.txt
py -3.12 -m venv "$env:LOCALAPPDATA\RobotHub\Runtimes\spot"
& "$env:LOCALAPPDATA\RobotHub\Runtimes\spot\Scripts\python.exe" -m pip install -r .\requirements-spot.txt
```

The runtime stays outside the build and credentials remain in the app's protected
local store. Enter the appropriate absolute `Scripts\python.exe` path in the
selected robot's Hardware view and save. The setup does not contact a robot.
Missing one runtime affects only an explicit connection for that robot.

## Connect and inspect

Select robot → application → **Hardware**. Check the instance label and endpoint.
The displayed addresses are editable observations from the reported lab visit.
Reachy requires its verified `host:service-port`; no port is inferred. For Spot,
enter the SDK host, username and masked password inside the app. Save keeps the
password encrypted with Windows CurrentUser DPAPI, separate from the OpenAI key.
Blank password keeps the saved one; removal is available in the same view.

**Connect / Read state** performs read-only discovery. It does not restart robot
services, change compliance, configure an E-stop, take a lease, power on or move.
The operator view shows discovered version and joint state (Reachy) or actual
serial/software, measured body pitch and E-stop configuration IDs (Spot).
An incomplete/unreviewed motion profile leaves this read-only view usable.
Copy the discovered identity into the reviewed local profile before a new trial.

## Prepare the physical trial

For a motor/standard-stand trial, use the explicit Spot **Motor + standard stand
only** scope. It retains actual identity, shutdown and monitoring checks while
disabling custom pitch. No calibrated pitch target/range/rate is required for the
standard SDK stand primitive. Connect → Acquire control → Start motors → Stand
remains a sequence of separate explicit operations. See SPOT.md for criteria.

Use [H1_PREPARATION.md](../docs/testing/H1_PREPARATION.md) in the source checkout
and the robot-specific bridge notes. The on-site operator fills the actual
identity/API, joint units, starting pose, physical bounds/rate/displacement,
freshness, completion and stop criteria. Simulation angles are not motor targets.
The review switches record a prepared procedure; they do not certify a test pass.

Reachy supports one selected stiff joint, with a measured hold-position stop;
there is no automatic stiffness/neutral/restart setup. Review whether that hold
is appropriate for the actual robot. Spot requires explicit **Acquire control**
with a non-force lease and an existing independent E-stop. Power preparation
can use the separate **Start motors (no stand command)** button after explicit
power-on review and fresh readiness. A supported upright starting pose, clear
area and independent emergency shutdown are required. Spot's reviewed external
radio cutoff mode supports an observed empty SDK E-stop endpoint list without
changing its configuration; see SPOT.md. **Operator test: stand** and
the one reviewed body-pitch preset require measured readiness. Spot STOP uses
the reviewed safe-position/power-off operation, which is distinct from a freeze.

STOP ends the session. Disconnect requests stop, waits for verified feedback,
then waits for release and process exit. Unknown stop/release retains the
operator controls and prevents switching or normal quit; follow the independent
lab emergency procedure when communications fail. No action retries or motion
restart follow reconnection. A new connection begins a fresh session.

The trainer, AI, speech, walking routes, exercise library and participant actions
are unavailable on hardware in this preparation view. P09/H2 implement and
qualify the full hardware trainer separately. Keep Reachy/Spot H1 evidence separate.

## Spot Manual Control utility (2026-10-25)

Spot → Manual Control uses the same pinned Spot runtime as the trainer, with
`spot_manual_bridge.py` selected only on explicit connection. See
[MANUAL_CONTROL.md](MANUAL_CONTROL.md). This is a robot-repositioning operator
utility outside the thesis research/MVP/evaluation; it uses no AI/voice service.
For an existing runtime, install `bosdyn-choreography-client==5.2.0` with
that environment's `python -m pip` to enable the optional licensed dance action.
