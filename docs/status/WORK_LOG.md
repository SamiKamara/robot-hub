# Technical work log

These entries document the development checks referenced by the application guides. Historical builds and original commit IDs are retained for context. See [current verification](CURRENT.md) for the standalone release.

## 2026-11-16 — Reachy direct-cable preflight
The on-site operator reported the cable ran directly from the PC to Reachy.
`Get-NetAdapter`, `Get-NetIPConfiguration` and `Find-NetRoute` identified the
active Realtek USB GbE adapter (`Ethernet 2`, interface 34) at 1 Gbit/s with
automatic IPv4 `169.254.240.95/16`. Source-bound TCP connects with four-second
timeouts to `169.254.42.1` on ports 50055 and 3972 timed out. `Get-NetNeighbor`
showed no MAC for that address. IPv4 and IPv6 mDNS queries for `reachy.local`
bound to the wired adapter received no replies. `Get-NetAdapterStatistics`
reported zero received bytes during the check. A separate probe to the previous
Wi-Fi endpoint `192.168.1.118:50055` also timed out on the current Wi-Fi route.

Later in the same check, receive counters increased and the Ethernet neighbour
`169.254.42.1` returned MAC `F4-6B-8C-90-95-5A`. Repeat source-bound TCP probes
connected to ports 50055 and 3972. `Find-NetRoute` confirmed on-link interface 34.
From `robot-hub/`, `builds/latest/windows/HardwareBridges/ReachyPython/python.exe`
from artifact `3c9d1ad251458d42b5708d17f1c9e602cdf59dd2724a560a4a6b7803189db9bc`
ran the packaged `ReachyRpcClient.discover()` and `read()` at `169.254.42.1:50055`.
The SDK identified `reachy1-generation-2023` and returned two complete samples
of 21 finite joint positions, including all six trainer arm joints. The channel
was closed after the reads. No network setting, stiffness or motion was changed.

Hub H1 logs confirm an initial failed wired attempt beginning at 09:32:22 EET
and a successful retry at 09:40:15. The retry recorded `EthernetSelected`,
Reachy 2023 state and `ReadOnlyClosed`/`Released Completed` at 09:47:34, with
zero movement requests. Both ran build `3c9d1ad2…`. Local logs are under
`%LOCALAPPDATA%/RobotHub/H1/` (`3b635dc4…`, `878727d5…`). Why the robot began
replying after the network checks is unconfirmed.

The updated bridge issues a bounded IPv4 `reachy.local` query on the wired
source and gives a source-bound TCP connection to `169.254.42.1` up to four
seconds. Normal Connect and trainer Start share the updated discovery. In
artifact `2e1ff0e51c6569490791213d5da737a5e983f6eec48ffd2317c3a54f7a4181c6`,
the packaged `ReachyTrainerBridge` selected the live Ethernet endpoint in
0.69 s with an empty neighbour list. Read-only checks accepted the built-in
operator profile, all 21 positions and all six required arm joints. Three
reads showed advancing SDK timestamps and starting positions within the profile
limits. Confirmed six available trainer actions, the speech-gesture setting and
read-only STOP/release. The saved provider credential was readable, voice was
set to its default On, and Windows listed working-status microphone and speaker
endpoints. Live cloud/audio operation remains a trainer trial.

Software verification from `robot-hub/`: `python tools/task.py build windows`,
`python tools/task.py test fast`, `test ethernet --bridge-python <Spot runtime>`
(12 cases, including name discovery after late wired IPv4 and STOP during the
wait), and `test trainer --bridge-python <Spot runtime>` (11 cases, including
Reachy gestures, micro-break, repeat, side/front reach, celebration and STOP).
The Python suites passed 213 checks: Ethernet 28, trainers 68, Spot 79,
bundled Reachy SDK/loopback 35, and Reachy trainer SDK 3.

Promoted all 918 verified manifest files to `builds/latest/windows/`. Retained
`3c9d1ad2…` in `builds/latest/windows-before-reachy-wired-trainer-20261116-095248/`.
The inspected **Robot Hub - Latest Build** shortcut targets `RobotHub.exe`
with its containing directory as the working directory and no arguments. It
opened a responsive window. In the new UI, **Connect / Read state** selected
`169.254.42.1:50055` about 0.94 s after start at 09:53:59 EET. It read 41 states
and recorded `ReadOnlyClosed` and `Released Completed` at 09:54:08. The local
H1 trace begins `e12f095d…`. The app was left on its Reachy Hardware start page.
Physical arm preparation, exercise motion, measured STOP, cold boot and cable
interruption on the updated build remain open.

## 2026-11-16 — Spot Manual Control physical dance
The earlier Reachy app and bridge were already closed when testing resumed.
The remaining old Hub showed no active session and closed normally. The
Desktop shortcut then opened the first dance build. Live read-only checks
found a matching, upright Spot 5.2.1 with fresh telemetry, motors off, no
faults and no body lease owner. Prepare motors + stand stayed disabled
because the saved external-cutoff profile expected an empty E-stop
configuration. The active configuration and endpoint IDs were both `1`,
with the existing **Estop NoGUI** endpoint clear. Its repeating check-ins
were 0.15–1.49 s old in the probe, inside its configured 5 s timeout.

Updated the backed-up local Spot profile to match the existing SDK E-stop
endpoint. Manual Control now evaluates the check-in against that endpoint
timeout, while fresh robot state, exact IDs, clear stop levels and the
non-takeover lease remain required. No robot E-stop configuration RPCs were
sent. The Spot SDK suite passed 85 tests and the trainer bridge suite passed
70. From `robot-hub/`, `python tools/task.py build windows`, `test manual`
and `smoke` passed. All 920 files in artifact
`c0386d666f445cee72ca619cf458915c65c160677dacf726397b2c9a2bd0d694` matched
the tested manifest before promotion. The earlier builds were retained.
The Desktop shortcut had the verified stable executable, its working
directory and empty arguments. A normal launch from the shortcut was visible.

Using Computer Use on that build and the saved Wi-Fi address `10.63.53.6`,
Connect admitted the reviewed profile and **Prepare motors + stand** completed.
**Play dance** accepted the built-in routine at 11:41:15.517 and completed
at 11:41:34.035 EET. The app confirmed the final stand. The trace contains
46 powered state samples during playback. **STOP / Exit** was accepted at
11:41:47.163, motor-off was verified at 11:41:55.214 and lease release was
acknowledged at 11:41:55.325. The UI returned to the settings page with no
active session and the bridge exited. This is one operator utility trial
with motion evidence from telemetry. Local trace
`%LOCALAPPDATA%/RobotHub/ManualControl/67b44cacc1da40b3ac3f76f77148d6d2.jsonl`.

## 2026-11-16 — Spot Manual Control continuity and camera
One owner trace recorded a STOP about 5.7 s into playback with no preceding
bridge error. The earlier UI sent STOP automatically if focus was lost or a
controller disconnected during dance. Another trace recorded a bridge error
followed by STOP. Its exact SDK exception was absent from the old trace.
Removed focus/controller-triggered shutdown during a deliberate dance.
Both dance paths now verify neutral stand and retain the operator's lock
setting. Manual driving uses directional input without Shift or LB.
The bridge uses the latest fresh sample for velocity admission instead of
repeating all state RPCs for each velocity update. Recoverable command and
state delays pause drive with motor power retained, and a recoverable dance
transport fault settles back into verified stand when state returns.

An authenticated read-only Spot 5.2.1 probe reproduced
`UnsupportedResizeRatioRequestedError` for the old 0.5 resize. The same
camera returned a 640×480 JPEG with no resize request. The body camera
service limitation is documented in the
[Spot image protocol](https://dev.bostondynamics.com/protos/bosdyn/api/proto_reference.html#imagerequest).
The bridge now fetches native-size JPEGs asynchronously and the UI orients
and fits them in the camera panel. A Computer Use test of the final build
showed distinct front-left and front-right images, then closed the read-only
connection. The trace recorded 14 camera responses, zero actuation requests,
ReadOnlyClosed and Completed release.
`%LOCALAPPDATA%/RobotHub/ManualControl/28a9ad74ae954d58aa8d00ab018e3333.jsonl`.

From `robot-hub/`, the Spot test runtime passed 86 Spot bridge tests,
70 trainer bridge tests and 28 wired-discovery tests. `python tools/task.py test fast`,
`build windows`, `test manual` (six packaged cases) and `smoke` passed.
The final artifact
`af21d51956e070d01b8b3f5c627a091034d12151b4885acc3995a6f510762ccf` contained
920 verified files. The Desktop shortcut target, directory and argument checks
passed, and the camera test ran after a normal shortcut launch. The earlier
physically danced build `c0386d66…` remains in previous builds. Direct drive
and recovery on the new build still await a physical motion trial.

## 2026-11-16 — Spot Prepare motors recovery
The owner's grey Prepare screenshot was reproduced on physical Spot 5.2.1
(`spot-BD-21510010`) over the saved Wi-Fi address. The existing `Estop NoGUI`
endpoint had a five-second timeout and check-ins hundreds of seconds old.
The profile/identity matched and motors were off. Native E-stop level NONE
alone did not establish a live endpoint. The operator panel now displays the
preparation reason and explicit Prepare reconnects the reviewed software stop
using the independently operated physical cutoff already recorded locally.

An intermediate replacement registered a new endpoint and acquired control,
but motor startup failed. The old generic error left an unconfirmed power
request without a command ID and prevented cleanup completion. A separate
native motor-OFF command returned SUCCESS, three advancing fresh settled OFF
samples were verified and ReturnLease was confirmed at 13:02:12 EET before
closing those retained processes. Ignored recovery evidence is
`test-results/manual-prepare-recovery.json`. Native negative power responses
now mark that request terminal, report only its enum and allow verified
cleanup; ambiguous RPC delivery still retains responsibility.

A subsequent read-only probe measured charge 4.56% and native `battery_fault`
code 21. The owner replaced the battery and restarted Spot. The new battery
reported 89.45% with a code-29 firmware-maintenance WARN, no behavior fault,
no body lease owner and an empty E-stop configuration. Manual Control treats
only that exact maintenance warning as advisory. Native power admission,
low charge, other faults and critical severity remain enforced. Explicit
Prepare may create a single Hub endpoint after an empty-configuration reboot,
with compare-and-set and a five-second watchdog. It never replaces another
controller configuration or proceeds while another body owner is present.

On intermediate build c6e2bd30..., Prepare completed motor startup and stand
at 13:21:55 EET. STOP verified motors off at 13:22:18.007 and release at
13:22:18.133. Local trace `90d16e0d8b9e4c0d8b072947507a00cf.jsonl`.
A repeat was refused. Build 71f741e5... recorded the exact native refusal:
`STATUS_KEEPALIVE_MOTORS_OFF`, trace `7bf01ec5d17a494386c26e1156028e90.jsonl`.
Native Keepalive status showed expired autogenerated policies for retired
E-stop IDs 0 and 1, plus the current ID 2. The
[vendor Keepalive contract](https://dev.bostondynamics.com/docs/concepts/keepalive_service.html)
explains that E-stop registration adds these policies and permits their removal.

Reconnect now resumes the existing registered endpoint ID. After checking in
the current endpoint, it removes only expired `supervisor_autopolicy` entries
for absent endpoint IDs, with the exact autogenerated E-stop name, no user or
lease association, and only controlled-motors-off actions. Live endpoint rules,
fresh timers, other clients and other actions are preserved. Remaining active
motors-off policy refuses preparation. Build 1dc218bb... successfully started
motors after this reconciliation, then failed a stand-feedback check; normal
motor-off/release completed. Trace `b4400bc8c0304b06aed97015b135a354.jsonl`.

Manual stand now waits for fresh feedback inside the existing preparation
deadline with power retained; it does not treat stale feedback as successful.
Native command failure still ends preparation. Safe status codes are recorded
and the last manual failure stays visible on the setup page after cleanup.

Final software checks from `robot-hub/`: the pinned SDK test Python passed
99 Spot bridge/manual tests, 70 trainer tests and 28 discovery tests.
`python tools/task.py test fast`, `build windows`, `test manual` (seven cases)
and `smoke` passed. Final artifact:
`3721f670b9278012b7910e7012ed4fdc40345292583c8c3b7addd9d12bee232d`.
All 921 files matched the manifest before whole-package promotion to
`builds/latest/windows/`. Previous tested build is retained at
`builds/previous/windows-1dc218bb-20261116-134012/`. Desktop was resolved using
the Windows special folder. `Robot Hub - Latest Build.lnk` targets the stable
RobotHub.exe with its containing directory as working directory and empty
arguments. Normal shortcut launch was responsive; all following actions used
Computer Use in that normally launched build.

Final physical trials on Spot over Wi-Fi:

- First preparation acquired control at 13:41:15.704 EET, confirmed motor-on
  at 13:41:20.750 and verified stand at 13:41:24.283. Explicit STOP/Exit
  verified motors off at 13:41:52.871 and released at 13:41:52.994.
  Trace `05b762b8218b4225839edb9ff8e6e776.jsonl`.
- Reconnect and Prepare acquired again at 13:42:26.374, confirmed motor-on
  at 13:42:30.759 and verified stand at 13:42:33.938.
  Trace `438cf0040da9448c8cdd2edad12b18dc.jsonl`. Both final traces have no
  error events. The second session remains active, standing with motors on,
  drive locked and both dance buttons available; the camera is rendering.
- Independent readback in the second session verified endpoint ID 2 retained,
  its five-second watchdog present, a 0.729 s heartbeat, no active Keepalive
  control action, and the ordinary lease-staleness policies preserved.
  The obsolete E-stop policies for IDs 0 and 1 were absent. Battery was 83.82%.

During the final documentation update, the same physical session recorded
`dance_fun_v3` accepted at 13:44:10.800 EET and Completed at 13:45:03.741,
a 52.94 s run. The assistant issued no dance-button action in this retest;
this completion was observed from the live UI and the session trace. The UI
reported "Dance completed. Spot is standing." Subsequent telemetry at
13:45:23 confirmed motors on, owned control and motion readiness. No failed
result or error event occurred in this session. This adds one physical V3
completion with verified final stand and power retained; no per-movement
qualitative operator acceptance is inferred.

These are Manual Control preparation/reconnect, STOP and one V3 completion
checks. Trainer H1/H2 and remaining physical drive/controller/recovery scenarios
remain separate.

## 2026-11-18 — Spot Xbox dance shortcuts
Owner request: Xbox A starts **Fun Dance V3**, B starts the existing **Play dance**
routine in `spot/manual-control`. B's former stand action moves to Y. X sit,
Start lock and Back STOP remain. The controller and screen buttons use the same
`ManualSession.PlayDance` admission and hardware sequence. New focused presses
are required; buttons held across connection/reconnection or completion cannot
replay, unavailable requests are discarded, playback stays exclusive and Back
STOP wins over simultaneous A/B. Normal completion retains the earlier lock
state and power. Updated on-screen help and module/operator documentation.

Source: `0566024604adf33b460fd579e0ede104992fa3f0` plus preserved existing
uncommitted thesis/Reachy status work and these utility changes. Runtime edits:
`unity/Assets/RobotHub/Core/HubShell.ManualControl.cs`,
`unity/Assets/RobotHub/Robots/Spot/ManualInput.cs`; packaged regressions use the
production button handler in `unity/Assets/RobotHub/Core/HubShell.ManualSmoke.cs`.
Working directory for every command below:
`C:/Users/samin/Desktop/Gradu/robot-hub`, Unity **2022.3.62f3**.

- `python tools/task.py test fast` — passed, including final-source rerun.
- `python tools/task.py build windows` — passed.
- `python tools/task.py test manual` — all seven packaged cases passed with
  synthetic SDK data and sockets denied. B exercised both licensed and built-in
  dance paths; A selected V3. Covered read-only refusal, focused/new press,
  initial/reconnected held-button refusal, Y stand, held B after completion,
  exclusive playback, Back+A+B priority and verified cleanup/trainer switching.
- `python tools/task.py smoke` — passed; manual hardware/simulation screenshots
  inspected, including readable A/B/Y help and unchanged screen dance controls.
- `git diff --check` — passed.

Complete accepted artifact:
`075c49ffc1704310e03edbab64a973182c468c5a5b7b5e8367e5817ed6bf6e67`,
**921 manifest files**. `test-results/promote-manual.ps1` copied and verified the
whole candidate before stable promotion. A second hash comparison verified both
`builds/windows/` and `builds/latest/windows/`, including their aggregate digest.
Previous working build retained at
`builds/previous/windows-3721f670-20261118-115540/`.
Machine evidence: `test-results/spot-xbox-dance-promotion-20261118.json` and
`test-results/spot-xbox-dance-verified-20261118.json`, plus ordinary
`fast.json`, `build.json`, `manual.json`, `smoke.json` and their logs.

Desktop special-folder shortcut `C:/Users/samin/Desktop/Robot Hub - Latest Build.lnk`
exists, targets this checkout's `builds/latest/windows/RobotHub.exe`, has empty
arguments and uses that executable's directory as working directory. Referenced
paths exist. The idle previous app was closed normally before promotion. Launch
through the shortcut opened a responsive app; selecting Spot showed its library.
Left there without an active session. No credential/profile/network change and
no actual robot connection or motion were made. Actual Xbox/XInput buttons with
the prepared robot still need an operator check. This utility remains outside
the thesis trainer MVP/evaluation; no H1/H2 or participant gate is closed.

## 2026-11-18 — Spot link stall and cleanup recovery
Owner reported another stuck Spot session. [Detailed diagnosis and boundaries](../testing/SPOT_LINK_RECOVERY_2026-11-18.md).
The saved IP `10.63.53.6` was reachable; the actual `075c49ff…` Manual Control
trace recorded 45 paused-read events and a maximum 90.415775-second state gap.
Readiness/motor-on disappeared at 14:32:05 EET. STOP was verified at 14:32:10,
but repeated release failures retained Closing. An explicit UI retry completed
release at 14:37:12.356 EET; read-only reconnect/camera then succeeded. The
separate authenticated SDK read showed motors off, no body lease owner,
37.01% charge, no low-battery/behavior fault and only battery firmware warning
code 29. The expired live Hub E-stop policy after closure was preserved.
Neither the exact radio/proxy origin nor a permanent wireless repair is claimed.
No motor-start or movement request was sent during diagnosis/recovery.

Changes in `unity/Assets/RobotHub/Core/HardwareSession.cs` bound optional camera
requests to one correlated outstanding request and add at most three spaced
same-ID release retries after a correlated negative reply, only after verified
STOP. Each bridge attempt still validates fresh safing evidence. Unknown
delivery, other applications and exhausted retries retain explicit operator
handling. No automatic acquisition, power-on or motion restart is introduced.
`HardwareSessionChecks.cs` adds regressions for correlation/backpressure,
stop admission, retry interval/identity/limit, acknowledgement/exit and no restart.

Working directory: `C:/Users/samin/Desktop/Gradu/robot-hub`.
Preserved existing uncommitted thesis, Reachy and Xbox changes; no commit/push.

- `python tools/task.py test fast` — passed, including new recovery regressions
  and the unchanged Reachy explicit-release retry behavior.
- `python tools/task.py build windows` — passed, pinned Unity 2022.3.62f3.
- `python tools/task.py test manual --bridge-python "$env:LOCALAPPDATA\RobotHub\Runtimes\spot\Scripts\python.exe"`
  — all seven packaged cases passed, synthetic SDK and denied networking.
- `python tools/task.py smoke` — passed.
- `git diff --check` — passed.

Accepted artifact `61dbabd418ff9d74a017d5122456f9678d590b2fa4572416e7b310e070031340`,
921 files. `test-results/promote-manual.ps1` preserved the prior desktop build at
`builds/previous/windows-075c49ff-20261118-144419/` and promoted the complete
candidate. Both file manifests and aggregate digests were independently checked
(`test-results/spot-link-recovery-manifests-20261118.json`). Source-trace summary:
`test-results/spot-link-recovery-20261118.json`. Local read-only probe script is
`Gradu/tmp/spot_live_readonly_20261118.py`; it reads protected credentials without
printing them, and requests no lease/power/motion/configuration change.

Desktop special-folder shortcut `C:/Users/samin/Desktop/Robot Hub - Latest Build.lnk`
exists, targets `robot-hub/builds/latest/windows/RobotHub.exe`, has empty arguments
and uses the executable directory as working directory. All referenced paths
exist. The former read-only session was closed normally before promotion;
shortcut launch opened a responsive normal window and the Spot library/settings.
Actual controlled network-loss/cleanup regression remains open; trainer scope,
physical gates and research results are unchanged.

Final desktop read-only check initially reproduced authentication `rpc_timeout`,
also reproduced independently of Hub. ICMP responses were missing to both Spot
and the hotspot gateway (not a direct application-traffic loss measurement).
Later independent authenticated state reading succeeded, and an explicit second
Hub Connect restored measured state and the front-left image on `61dbabd4…`.
Left the app in that live read-only panel with **Prepare motors + stand**
available, driving locked, motors off and no control owner. No preparation or
motion was sent. Final trace is `bd38852dc3234126ae2efdfb358c805f.jsonl`; summary
is `test-results/spot-link-final-readonly-20261118.json`. Battery was 32.70% in
the independent final read. The actual wireless/RPC fault remains intermittent;
this successful reconnect is not a claim of permanent network repair.

## 2026-11-19 — Reachy coaching language
The owner reported that the wired trainer worked in their initial test and
asked for conversational coaching without recurring capability lists or
movement-assessment disclaimers. Rewrote Reachy's prompts in both backends
(`reachy-routines-v11-coaching`, `reachy-hardware-v2-coaching`) and the
application-authored lines for all six catalog actions, repeat and the desk
break. The dialogue acknowledges opting out, clarifies when needed and gives
a short completion cue after verified movement. The break closes with a
check-in. Direct requests to judge posture or form receive a brief
capability explanation.

The application still owns each announcement and waits for it before
dispatching the corresponding action. The speech revision is
`routine-announcements-v4-reachy-coaching`. The refreshed synthetic review
covers a self-report, a request for a description and opting out in the
same Reachy session. These cases expect a conversational reply with an empty
action.

An initial live review found occasional invalid model output for the bare
request “again” and a model response that misclassified a request to describe
the side reach. The final path resolves short Reachy repeat and variation
requests locally from confirmed exercise history, including spoken-text
punctuation. The prompts specify conversational descriptions of robot
movement with no action. The live review can be scoped to Reachy with
`--robot reachy`.

From `robot-hub/`, `python tools/task.py build windows` passed Unity
2022.3.62f3 contracts, including the exercise-specific speech checks in both
contexts. `python tools/task.py test simulation --robot reachy --app personal-trainer`,
`python tools/task.py test trainer` (11 packaged SDK/audio double cases) and
`python tools/task.py smoke` passed on the final artifact. The Reachy-only
`python tools/task.py live-acceptance --robot reachy --review` passed all 43
synthetic cases with gpt-4o-mini. The reviewed greeting, opt-out and self-report
were conversational. Requests to judge form received the single intended
sentence. The side-reach description remained a talk turn with no motion, and
the model used three short sentences for that answer.

Verified all 921 files and promoted artifact
`0f3a9c538164fe5fa30536bd773b474395821804de3110e112b3b62f7dc96ad3`.
Retained `cdb2a7c9…` in `builds/latest/windows-before-reachy-coaching-20261119-1506/`.
Checked the desktop shortcut target, working directory and empty arguments,
launched it and navigated to Reachy Hardware setup. Listening to the updated
coaching in a physical trainer session remains open.

## 2026-11-19 — Muted output and automatic hardware cleanup
On desktop build `0f3a9c53…`, the owner tried three new wired Reachy sessions.
Each verified preparation, then requested STOP 0.70–0.73 s later. The reported
session, `%LOCALAPPDATA%/RobotHub/Trainer/a8547082b2ed42ce96097fdb2c54c132.jsonl`,
kept returning `StopVerified` without issuing a release. The app's STOP button
finished the verified cleanup and channel release at 15:12:06 EET.

The Windows Multimedia default was the active Realtek Speakers endpoint with
master mute enabled. The existing WASAPI readiness predicate treated mute as
endpoint loss, and a stop initiated inside the dialogue did not start the shell's
cleanup. At the owner's request an active muted or zero-volume output now plays
its complete stream under Windows volume control. A genuine endpoint fault still
stops the session and is recorded and shown with its reason. A stop initiated
inside the hardware trainer now enters the normal coordinator cleanup and waits
for verified hold and release.

From `robot-hub/`, `python tools/task.py build windows` passed Unity
2022.3.62f3 contracts. `python tools/task.py output-smoke` completed and
cancelled a real silent WASAPI stream on the muted default endpoint.
`python tools/task.py test trainer` passed all 11 packaged cases, including
Reachy cleanup initiated by the command gateway without clicking another
button. `python tools/task.py smoke` passed.

`python tools/task.py speech-acceptance` completed all six synthetic cases
for both trainers, including Reachy's exercise and desk break, through real
Windows playback with the Realtek Multimedia default still active and
muted.

Verified all 921 files and promoted
`16cbd80478cf6fb3eaac748526c36e458ba013e012e4baf7a4528a6bff21bd27`.
Retained `0f3a9c53…` in `builds/latest/windows-before-muted-output-20261119-1518/`.
The desktop shortcut targeted the promoted executable with its directory as
the working directory and empty arguments. Normal startup opened a responsive
window and navigation reached Reachy Hardware setup.

In the owner's physical retest, local trace
`%LOCALAPPDATA%/RobotHub/Trainer/675ff8c5edf14e3c9f9a1daeb5529adc.jsonl`
shows Ethernet selection and verified preparation at 15:24:58 EET.
The trainer stayed ready for 29.28 s, until STOP at 15:25:27.386.
Hold was verified at 15:25:28.076 and channel release completed at
15:25:28.143 EET. The Windows Multimedia default remained the active muted
Realtek endpoint. This retest covers startup, idle readiness and cleanup.

## 2026-11-19 — Clearer Reachy speech gestures
The owner reported slight arm sway compared with their working Reachy 1 app.
The 15:25 trace records a gesture start and measured neutral return. The
old Hub bridge limited speech offsets to 0.12 rad (about 7°) with a 0.15 rad/s
rate cap. The local Reachy 1 reference at checkout `40767e7…`
authors `Speech A/B/C` shoulder, elbow, wrist and head keyframes. Its
`Speech A` examples keep both elbows flexed around 72–98° and alternate
emphasis around that posture. Its keyframe player uses the legacy pose
transition service. [Reference Speech A poses](https://github.com/SamiKamara/reachy1-unityproject/blob/40767e74639ccbd934e29bb0639c992bd068d310/Assets/ReachyControlApp/Scripts/ReachyRuntimeControlUI.cs#L3904).

The Hub's built-in Reachy 2023 operator gesture now leads with one elbow
at 0.54 rad (31°) and supports the gesture with the other at 0.30 rad (17°).
Both shoulders contribute pitch and roll. The leading arm changes during
speech and the starting side alternates between replies. The existing
0.30 rad/s configured rate and calibrated exercise spans bound the updated
poses. Simulation uses corresponding elbow and shoulder offsets and a
distance-based blend back to rest. Custom profiles retain their previous
gesture for compatibility with their review and acceptance. The gesture
still needs fresh verified neutral state and an active playback lease.

From `robot-hub/`, Unity 2022.3.62f3 `python tools/task.py build windows`
passed the contracts, including visible elbow and shoulder motion during
speech and the return/STOP checks. Isolated Python tests passed 71
`test_trainers.py`, 28 `test_wired_discovery.py` and three packaged
`test_reachy_trainer_sdk.py` cases. A rate-limited bridge double verifies
both beats and neutral return at the reference rate. The commands
`python tools/task.py test trainer`,
`python tools/task.py test simulation --robot reachy --app personal-trainer`
and `python tools/task.py smoke` passed on the candidate. The packaged
trainer case observed both leading-elbow targets during the same reply.

Verified all 921 files and promoted artifact
`1edf5f5d91f08d3eb77734e8edc20abd89828ad98bda0fc1b1d347e6ba7c4f43`.
Retained `16cbd804…` in `builds/latest/windows-before-clearer-gestures-20261119-1535/`.
Inspected the desktop shortcut target, working directory and empty arguments.
Normal shortcut startup reached Reachy Hardware setup without starting a
session.

## 2026-11-19 — Reachy speech gesture tracking
The owner saw clearer motion on `1edf5f5d…` and reported that it stopped
during the trial. In trainer trace `9786af64e5b642d4a2878afd7f1f06b1`,
the first gesture started at 15:39:55.661 EET and verified rest at 15:40:02.214.
The next, right-leading gesture started at 15:40:15.085 and timed out at
15:40:23.231 despite continued lease renewals and fresh state. The app
verified STOP at 15:40:23.864 and released the channel at 15:40:23.893.
The hub process stayed open. A read-only SDK snapshot after cleanup showed
the right shoulder pitch hold goal near −0.186 rad. The hold captured the
measured pose at STOP. This is consistent with a 0.034 rad gap from the
−0.220 rad gesture target, beyond the previous 0.025 rad tolerance.

The built-in operator speech beat accepts up to 0.05 rad of position
following error with the configured goal readback tolerance. At the beat
deadline, a position error up to 0.075 rad with advancing, valid joint
feedback and matching goals can end the gesture early with a verified
return to rest. STOP and return-to-rest verification still use 0.025 rad.
An unmatched goal, excessive error or failed return leads to verified STOP.
Timeout messages now show measured and requested angles for position errors.
Joint targets and profile rates are the same as in the initial gesture build.

The rate-limited regression models the right shoulder stopping at −0.186 rad.
It verifies side changes, continued speech gesture after the old deadline
and measured return to neutral. Other cases cover a bounded early return,
an excessive position error and a mismatched goal. The 73 trainer, 28
wired discovery and three packaged Reachy SDK Python cases passed. Unity
2022.3.62f3 `python tools/task.py build windows`, the 11 packaged trainer
cases, the Reachy trainer simulation and shell smoke passed.

Verified all 921 files and promoted artifact
`e9e6717761dd751f3062f4d2feaba054b4fa723a41b16bd5e8af8d8627eb41de`.
Retained `1edf5f5d…` in `builds/latest/windows-before-gesture-tracking-20261119-154729/`.
Checked the desktop shortcut target, working directory and empty arguments.
Its normal launch reached Reachy Hardware setup.

The owner retested the corrected build with two spoken replies in a single
wired trainer session. Trace `36bf39fd1e774f6dbb1628df97d5d52d` records
verified readiness at 15:48:10.742 EET. The first gesture started at
15:48:23.483 and verified neutral at 15:48:33.921. The second started at
15:48:44.994 and received its end request after 8.21 s, past the previous
eight-second deadline, then verified neutral at 15:48:55.472. Neither had
an early return. The operator pressed STOP at 15:49:00.905. Hold verified
at 15:49:01.556 and release completed at 15:49:01.590. The trace contained
zero errors. The owner confirmed both replies and STOP succeeded.

## 2026-11-26 — Spot trainer motion update
The normal Spot Exercise Trainer Hardware path uses 0.08 m/s slow,
0.12 m/s normal, 5 cm of requested push-up lowering and a 2 cm/s height
rate. The slower pace is selected at session start. The operator's
existing unknown-cell option remains tied to the stationary push-up,
fresh clearance data and measured four-foot support. The saved local
trainer profile was rebound to the existing reviewed Spot E-stop
endpoint. Its previous copy remains in the local hardware settings.

From the main robot-hub directory, the Spot SDK Python ran
`-B bridges/test_trainers.py -q` (74 passed). From
`tmp/spot-motion-2026-11-26/source/robot-hub/`, an isolated copy of
`be000db61522ad8e27cf7260f67bc21cd23ac55d` plus the six scoped source
changes, `python -B tools/task.py build windows` and
`python -B tools/task.py test trainer --bridge-python <local Spot SDK Python>`
passed. The packaged trainer cases used SDK and audio doubles (11 passed),
including Spot walking, push-ups and verified cleanup.

All 1,254 files of d2b67e228e23fddc145d34dbfe2d14ffce50e8d6a339f992e753a8d896d7c278
matched the manifest. The previous complete build was retained. The desktop
shortcut targeted the promoted RobotHub.exe with its containing directory as
working directory and empty arguments. It opened a responsive Robot Hub
window using the ordinary startup path. Evidence is under
`test-results/spot-motion-20261126/`. The operator will conduct the physical
evaluation. No physical result or participant acceptance was recorded.

## 2026-11-26 — Spot trainer default walking pace
Set normal pace to 0.15 m/s at startup in the packaged and local prepared
fixed-40cm profile. Keep the 0.08 m/s slow choice and the old startup
behavior in profiles that omit `default_pace`. The 5 cm push-up target,
separate clearance, and existing E-stop configuration were retained.
The manufacturer documents commands relative to nominal stand height.
The local recorded stationary push-up lowered 25 mm. The evidence does
not establish a 15 cm lowering in this routine and room.

From the main robot-hub directory, the Spot SDK Python ran
`-B bridges/test_trainers.py -q` (74 passed). From
`tmp/spot-default-pace-2026-11-26/source/robot-hub/`, an isolated copy of
`be000db61522ad8e27cf7260f67bc21cd23ac55d` plus the scoped Spot changes,
`python -B tools/task.py build windows` and
`python -B tools/task.py test trainer --bridge-python <local Spot SDK Python>`
passed. The packaged trainer cases used SDK and audio doubles (11 passed).
The walking regression exercises normal pace from startup and a later
explicit change to slow, both on the same fixed station layout.

Published 0e37f0415f6df31a2aefbd3126f03f8a061fb28514d58e820439c7110697c56d with all 1,254 files
verified and the previous build retained. The desktop shortcut opened a
responsive window with empty arguments and its executable directory as
the working directory. The machine-only Spot operator profile uses the new
pace. Evidence is under `test-results/spot-default-pace-20261126/`.
Physical acceptance remains open.

## 2026-11-26 — Reachy conversation invitations
Implemented a session-randomized interval of three to five completed
off-topic Reachy Talk exchanges. The live reply classifies the current
topic and returns a separate invitation. The client appends it only on
a due off-topic Talk reply with no action. An unsuitable opportunity
expires. Explicit opt-out survives history eviction and is released when
the user returns to training. Spot's wire schema and the exact local
phrase fixture are independent of this feature.

From `tmp/reachy-coaching-2026-11-26/source/robot-hub/`, an isolated
snapshot of `8d3c32a` plus the Reachy changes, ran
`python -B tools/task.py test fast`,
`python -B tools/task.py build windows`, and
`python -B tools/task.py test trainer --bridge-python <local Spot SDK Python>`.
The contract suite used mocked HTTP to check invitation timing,
topic and opt-out admission, absence of action and Spot isolation.
The packaged trainer lifecycle passed 11 SDK/audio-double cases.
No live API request or physical robot test was run.

Published a87bf42fde318efa745e0ec0fd0319ca6a00d8679e361bd4fc8ba6c8e477cd1c with the complete manifest verified.
The normal desktop shortcut opened a responsive player and the previous
build was retained. Evidence is under `test-results/reachy-coaching-20261126/`.

## 2026-11-26 — Normal trainer startup audit
Verified the saved hardware configuration through Unity's actual settings
loader, Reachy's bundled profile selection and each trainer's profile
matching. The Reachy wired override is saved and the packaged SDK loads.
Spot's SDK 5.2.0 loads from its saved runtime. The reviewed fixed-40cm
operator profile requests 0.15 m/s at startup, 0.08 m/s slow and a 5 cm
push-up target. OpenAI and automatic voice resolve to enabled for both
saved Hardware choices. The encrypted OpenAI key and Spot login load for
the current Windows account.

A benign live Reachy example exposed a wrongly handled preference to chat
without exercise, and a model reply omitted the scheduled offer. The
ordinary dialogue handles common explicit chat requests locally and
cancels the invitation schedule until the user returns to training.
The client supplies a brief optional offer on an eligible off-topic Talk
turn when the provider omits the invitation. A repeat with synthetic
text, the actual saved Hardware provider settings and no robot transport
verified both robots' model responses and Reachy's speech-only behavior.

From `tmp/reachy-coaching-2026-11-26/source/robot-hub/`, an isolated
snapshot of `8d3c32a` with the scoped Reachy conversation changes,
ran `python -B tools/task.py test fast`, `build windows`, `smoke`,
`test ethernet --bridge-python <local Spot SDK Python>`, `test hardware`,
`test trainer --bridge-python <local Spot SDK Python>` and
`audio-diagnostics`. All passed. Packaged tests used doubles for 14
network, 22 hardware and 11 trainer cases. The speech service returned
audio for four synthetic requests. There was no live audio capture.

Published 34c03137561bd4fd9eec0d97d25da21bab8affcbf93423d91c493edec0eb3ae9 after verifying the entire
manifest. The desktop shortcut targeted the complete package with the
correct working directory and empty arguments. Normal startup was
responsive. The previous complete build was retained. Evidence:
`test-results/startup-audit-20261126/`. No active Ethernet adapter or
direct route to the saved Spot address was present on this workstation.
No physical robot session or H1/H2 result was recorded.

## 2026-11-27 — Stable interface layout
Restyled the robot and application libraries, setup and AI settings pages,
Reachy and Spot trainers, hardware diagnostics and Spot Manual Control.
Action buttons use compact widths and related controls share rows. Changing
dialogue, telemetry and connection feedback can scroll in place. STOP stays
above the trainer scroll area and in the Manual Control header. Simulation
text entry shares a row with Send. The simulator preview keeps its own panel.

Built against the source snapshot of the preceding desktop artifact
`a491ea48…` so this release carries the presentation changes on the same
runtime baseline. The worktree retains the pending Spot controller and
connection recovery edits. `python -B tools/task.py test fast` passed in both
the active `robot-hub/` checkout and the release snapshot at
`tmp/robot-hub-ui-2026-11-27/source/robot-hub/`.

Captured the packaged shell and each trainer simulation at 640 × 480 and
1440 × 900. A 20-line settings diagnostic changed pixels only inside the
fixed connection-status panel. STOP and Send stayed at the same coordinates
across idle, moving and completed captures for both robots. At 1100 × 760,
clicked through Spot's library, started a local trainer, sent test text,
used STOP while the session was active, scrolled and returned to the library.
Also started the Manual Control simulation, used STOP / Exit, and opened
and exited settings with the selected application retained.

In the release snapshot ran `python -B tools/task.py build windows`, `smoke`,
`test simulation --robot reachy --app personal-trainer`,
`test simulation --robot spot --app exercise-trainer`, `test integration`,
`test credentials`, `test hardware`, `test manual --bridge-python <path>` and
`test trainer --bridge-python <path>`. The latter two used the local pinned
Spot SDK Python at `robot-hub/test-results/spot-sdk-setup/venv/Scripts/python.exe`
from the Gradu checkout. All passed, including 22 hardware transport cases,
7 Manual Control cases and 11 hardware trainer cases with test doubles.

Promoted `62ea77d371f5c71215281e4ee8fbee533272588ad940acc0c5791cd18e96ffea`
to `builds/latest/windows/`. Verified all 1,256 manifest entries in the source,
staged and published packages. The desktop shortcut points to `RobotHub.exe`
with its containing folder as the working directory and empty arguments.
Launched the shortcut and confirmed the responsive robot selection screen.
The previous complete package is in
`builds/previous/before-ui-layout-20261127-143039-925873/`.
Local screenshots and evidence are in `test-results/ui-layout-20261127/`.
The Reachy and Spot physical acceptance records retain their separate scope.

## 2026-11-27 — Spot coach-led warm-up
Spot offers a lap and a push-up demonstration when automatic voice is ready.
A current affirmative answer or a request such as “You lead” starts the lap.
After verified arrival back at CENTER, Spot leaves a three-second listening
pause and then starts the demonstration. An intervening speech onset, new
request, pause, skip, STOP or readiness loss cancels the next action. Each
command uses the session gateway and the existing robot-side checks. The
session history attributes the push-up to Spot.

Both Spot voice profiles and the local fixture use short first-person lines.
The simulation and hardware paths announce simple destinations and body cues.
The dialogue omits technical model sentences from Spot's spoken reply while
retaining ordinary conversation. The screen and adapter traces carry mode,
telemetry and diagnostic information.

`python -B tools/task.py test fast` passed in `robot-hub/` and in the release
snapshot `tmp/spot-coaching-2026-11-27/source/robot-hub/`. Synthetic voice
turns covered the initial offer, acceptance through speech recognition,
verified lap and push-up, interruption during the pause and the spoken lines.
Dialogue checks covered expired and declined invitations, unrelated agreement,
rejected movement, STOP before the demonstration and filtering a mixed model
reply. Ran 99 Spot bridge tests and 74 trainer bridge tests using the pinned
Spot SDK Python, and 3 Reachy SDK checks using the bundled Reachy Python.

From the release snapshot ran `python -B tools/task.py build windows`,
`smoke`, `test simulation --robot spot --app exercise-trainer`,
`test simulation --robot reachy --app personal-trainer`, `test integration`
and `test trainer --bridge-python <path>`. The trainer command used the local
pinned Spot SDK Python at `robot-hub/test-results/spot-sdk-setup/venv/Scripts/python.exe`
from the Gradu checkout. All passed. The trainer suite recorded 12 cases,
including `spot/you lead`, which verified a completed lap followed by one
trainer-initiated push-up in the packaged hardware path with the SDK double.

Built on the `62ea77d3…` desktop source snapshot and promoted
`d904088234a0998b132a07b81c097d84d020727ac110c27cc8fbf36b395d57c1`
to `builds/latest/windows/`. Verified all 1,256 manifest entries and the
shortcut target, working directory and empty arguments. The shortcut opened
a responsive Robot Hub window. Retained the previous complete build in
`builds/previous/before-spot-coaching-20261127-151229-f4e5ca/`.
Local evidence is in `test-results/spot-coaching-20261127/`.
The physical Spot trial remains open.

## 2026-11-27 — Spot partner wording
Changed Spot’s warm-up invitation, lap and station cues, push-up calls,
pace cues and closing language to shared invitations. The one-repetition cue
is “Let’s do one push-up.” Both Spot model prompts call for this wording and
attribute confirmed movement to Spot. The SDK bridge uses the shared station
wording before release of each hardware leg.

The Unity checks exercised the exact warm-up, left turn and one-push-up lines
with synthetic voice. The 74 trainer bridge tests passed with the installed
Spot SDK Python. The release uses the `d9040882…` source snapshot plus this
wording change.

Ran `python -B tools/task.py test fast` in `robot-hub/` and in
`tmp/spot-partner-voice-2026-11-27/source/robot-hub/`. In the release snapshot,
`build windows`, `smoke`, both `test simulation --robot ... --app ...` suites
and `test trainer --bridge-python <pinned Spot SDK Python>` passed. The latter
covered all 12 packaged trainer cases with doubles.

Promoted `8d501e71da7b7e2ee67c8523f4f9bb94a85345dec1a50b0f1785e8c8867681c2`.
Verified all 1,256 files and the normal desktop shortcut launch. The preceding
desktop build is stored in `builds/previous/before-spot-partner-voice-20261127-152034-ceff02/`.
The release and test records are in `test-results/spot-partner-voice-20261127/`.
The physical Spot trial remains open.

## 2026-11-27 — Reachy startup invitation
Reachy opens a ready automatic-voice session with a one-time desk-break
invitation. A current reply such as “Yes, please” or a direct request such as
“You lead” selects the existing `desk_break` routine. The opening speaks
while idle. The exercise runs through the gateway after acceptance. Declining
records Reachy’s conversation opt-out and a stale affirmative reply gets a
conversational answer. Both trainers share the invitation expiry and phrase
matching while owning their own greetings and routines.

`python -B tools/task.py test fast` passed in `robot-hub/` and the release
snapshot `tmp/reachy-startup-offer-2026-11-27/source/robot-hub/`. Synthetic
voice verified one greeting, all three authored cues on acceptance, decline,
expiry and priority STOP. The hardware transport test verified the opening
while the prepared Reachy was idle. The release is based on the `8d501e71…`
desktop source snapshot.

In the release snapshot, `python -B tools/task.py build windows`, `smoke`,
`test simulation --robot reachy --app personal-trainer`,
`test simulation --robot spot --app exercise-trainer`, `test integration` and
`test trainer --bridge-python <pinned Spot SDK Python>` passed. The packaged
trainer suite checked all 12 cases, including Reachy’s desk break.

Promoted `e624cd1328291c8c0b22d1169237f1993e8bd07857ec6920f1501aafc8eab42f`.
Verified all 1,256 files and a responsive launch through the normal desktop
shortcut. Retained the prior build at
`builds/previous/before-reachy-startup-offer-20261127-153225-4d7d26/`.
Local evidence is in `test-results/reachy-startup-offer-20261127/`.
The physical Reachy trial remains open.

## 2026-11-27 — Spot one-click hardware start
Two Exercise Trainer attempts at 16:31 and 16:33 EET connected to Spot and
then refused control. Both closed read-only. The same build's Manual Control
prepared, stood and released normally. A read-only SDK probe to Spot 5.2.1
confirmed fresh state, motors off, no faults and an expired five-second Hub
software E-stop endpoint. The robot reported different configuration and
endpoint IDs from the saved profile. The trainer lacked Manual Control's
approved endpoint recovery and its preparation message.

Both applications now use the same preparation before non-takeover lease
acquisition. The trainer makes this request during its existing one-click
startup. The endpoint is prepared while motors are off, with a recorded
independent cutoff. The trainer verifies powered stand before it captures
CENTER. Read-only operator diagnostics keep their own admission policy.

The corrected trainer's read-only probe used the actual saved profile and
reported that the software E-stop could be recovered. The probe closed and
released without acquiring control. In `robot-hub/`, the local Spot SDK Python
passed `-B -m unittest discover -s bridges -p 'test_spot*.py'` (99) and
`-B -m unittest discover -s bridges -p 'test_trainers.py'` (77). The new
regression reproduces the expired Hub endpoint with changed IDs, checks the
full startup and cleanup, and refuses an active stop or other endpoint.

From `robot-hub/`, `python -B tools/task.py test fast`, `build windows`,
`smoke`, `test trainer --bridge-python <local Spot SDK Python>` (12 cases)
and `test manual --bridge-python <local Spot SDK Python>` (7 cases) passed.
The preceding build had confirmed release before its window was closed.
Verified all 1,257 files in artifact
`1cc8f2a9bafb15dcf6aae70e39dade8d8a41c01517671a1730174fe50b947115`
and promoted the complete package. The shortcut target and working directory
point to `builds/latest/windows/` with empty arguments. Launching the shortcut
opened a responsive Robot Hub window. The previous build is retained at
`builds/previous/windows-e624cd13-20261127-164537/`.

The on-site trial verified one-click powered stand, CENTER and automatic STOP
with lease return. See the following session record. H2-S remains open.

## 2026-11-27 — Spot held telemetry and reconnect
The on-site operator started the Spot trainer on `1cc8f2a9…` at 17:19 EET.
Body lease acquisition, motor-on feedback, stand and fixed CENTER completed. The
trainer dispatched the first lowering segment of a push-up demonstration, then
paused it and verified a balanced hold. The operator skipped the remaining
work. The bridge renewed the hold and continued reporting the same pause-style
message, which suggested Resume after the skip had already discarded the work.

At 17:21:28.099 the last delivered measurement was already 0.497 s old. The
next read did not arrive by the 1.5 s trainer freshness deadline. Hub requested
safe power-off, verified low velocity and distinct motor-off measurements at
17:21:35.066, and confirmed lease release at 17:21:35.494. The dialogue's
generic cancellation and memory-cleared message described cleanup. The
physical trace is the operator's session `f1b752b2…` in local Trainer logs.

Skip now reuses a current verified hold and acknowledges the end of the
exercise once. A verified user hold permits up to three additional seconds
for fresh telemetry. New motion is locked and pending input or resume speech
is discarded. A healthy fresh hold restores the existing conversation and
allows explicit input. A delay outside that window, or a telemetry delay
during activity, requests STOP. After confirmed motor-off, lease return and
bridge exit, Hub opens a read-only connection with a new session generation.
**Restart hardware trainer** enables acquisition and stand only with current
read-only admission. Operator STOP cancels the automatic reconnect. The
hardware view reports the shutdown reason and progress.

In `robot-hub/`, the Spot SDK Python passed `-B -m unittest discover -s
bridges -p 'test_spot*.py'` (99) and `-B -m unittest discover -s bridges -p
'test_trainers.py'` (78). `python -B tools/task.py test fast` verified held
telemetry recovery, preserved conversation, motion refusal during the delay,
verified stop/release after expiry, and explicit confirmation for the fresh
session. The build used `python -B tools/task.py build windows`.

`python -B tools/task.py smoke`, both `test simulation --robot ... --app ...`
suites, `test trainer --bridge-python <local Spot SDK Python>` (12) and
`test manual --bridge-python <local Spot SDK Python>` (7) passed on
`abe2fa1cf1d5a1c89d32219c929cbd7679aaaab899ea6ec9bcc0d2ea7bcd21bb`.
The packaged bridge read fresh state from the physical Spot with motors off
and then closed read-only. All 1,257 files were verified before promotion to
`builds/latest/windows/`. The desktop shortcut has the promoted executable
as target, its directory as working directory and empty arguments. It opened
a responsive app window at 17:38 EET. The earlier package remains at
`builds/previous/windows-1cc8f2a9-20261127-173758/`. The new recovery and
confirmed restart still need an on-site retest after a telemetry interruption.

## 2026-11-27 — Spot push-up height reference
Two new physical sessions were recorded on desktop build `abe2fa1c…`. At
17:38 EET, initial `measurement_validation` rejected the read-only measurement.
The trace does not specify the invalid field. In the 17:39 session, the fresh
one-click startup verified stand and CENTER. At 17:40 the push-up started
9 mm above the stored session reference and settled 38–39 mm below it.
Measured lowering was therefore about 47–48 mm from exercise start. Against
the old reference, the bridge reported an 11–12 mm error against its 10 mm
tolerance. The 12-second segment deadline ended the session. Motor-off was
verified at 17:40:44.586 and release at 17:40:44.829. The new logs are
`0b47668e…` and `76833675…` in the workstation's local Trainer folder.

For the reviewed stationary push-up, the bridge now freezes one measured
reference at the first settled neutral CENTER dispatch. Passing still requires
the requested 50 mm setpoint, 10 mm measurement tolerance, SDK completion,
fresh clearance and four-foot support. The existing 12-second deadline
handles a true shortfall. After a verified shutdown it can open the same
read-only reconnect workflow as a telemetry shutdown. A new trainer still
requires the on-screen restart press. Spot startup retries up to two additional
read-only snapshots for otherwise valid stale data within the original
deadline. Invalid or repeatedly stale measurements still fail startup.

In `robot-hub/`, the local Spot SDK Python passed `-B -m unittest discover
-s bridges -p 'test_spot*.py'` (100) and `-B -m unittest discover -s bridges
-p 'test_trainers.py'` (80). The regression uses the recorded heights and
verifies two lowerings and returns, admission of the next set, a refused low
start, and a genuine shortfall. `python -B tools/task.py test fast` verified
that a body deadline requests STOP and blocks reconnect until release. The
packaged SDK bridge read fresh physical Spot telemetry while motors were off
and closed without acquiring the lease.

`python -B tools/task.py build windows`, `smoke`, both `test simulation`
suites, `test trainer --bridge-python <local Spot SDK Python>` (12) and
`test manual --bridge-python <local Spot SDK Python>` (7) passed on artifact
`d90fd5769e954f9dabf2628ab88c7f560617c00eb55f2adc110e573add1b2827`.
Verified all 1,257 files before promoting to `builds/latest/windows/`. The
shortcut points to the promoted executable with its folder as working
directory and no arguments. It opened a responsive app at 17:47 EET. Retained
the previous package at `builds/previous/windows-abe2fa1c-20261127-174732/`.
The following operator-run trial verified the corrected lowering and return.

## 2026-11-27 — Spot walking telemetry
On `d90fd576…`, the 17:48 session lost fresh telemetry during the first LEFT
cue, before the segment release request. The last state was 371 ms old on
receipt. In the 17:52 session the bridge reported the LEFT command active
after a 683 ms old snapshot. The operator's pause was queued, then the
unchanged 1.5 s host freshness watchdog requested STOP. The logs contain no
obstacle or route-blocked result in either incident. Both sessions verified
motor-off and lease return. The second had already verified multiple 44–45 mm
push-up lowerings, returns within 1–2 mm and a later deliberate Pause/Skip.
The following read-only reconnect stayed safe but closed on one 1.578 s old
snapshot. Local logs are `3771ee4a…`, `32856454…` and `ea1fcfdc…`.

The trainer now reads all four live Spot SDK services in parallel with a
shared 700 ms runtime snapshot budget. Priority STOP interrupts pending reads.
A current dispatch snapshot also updates the host watchdog when it is still
fresh. During a previously measured stationary state, a short delay defers
an unreleased cue and resumes with a new announcement and fresh readiness.
No in-flight goal is reissued. Active movement retains its original freshness
deadline. A late sample in read-only reconnect disarms the confirmation button
while polling continues.

An interleaved lab Wi-Fi comparison used 12 sequential and 12 parallel
snapshots with motors off. Median elapsed time was 125 ms sequential and
55 ms parallel. Maximum elapsed times were 203 ms and 125 ms respectively.
Both modes returned all 12 samples in this comparison. The probe closed
read-only and acquired no lease.

Windows WLAN AutoConfig had no matching event from 17:47 to 17:54. The
specific source of the original read latency was not identified. In
`robot-hub/`, the installed Spot SDK passed `-B -m unittest discover -s bridges
-p 'test_spot*.py'` (100) and `-B -m unittest discover -s bridges -p
'test_trainers.py'` (82). `python -B tools/task.py test fast` checked deferred
dispatch, the unchanged active watchdog and recovery of a stale read-only
restart snapshot.

`python -B tools/task.py build windows`, `smoke`, both `test simulation`
suites, `test trainer --bridge-python <local Spot SDK Python>` (12) and
`test manual --bridge-python <local Spot SDK Python>` (7) passed on
`3d748a602a075e8837cdb0049f4a7c837f1ff131114ece601af5c18e021c6f04`.
Verified all 1,257 files before promoting the complete package and retained
`builds/previous/windows-d90fd576-20261127-180145/`. The desktop shortcut's
target and working directory point to the promoted build with empty arguments.
It opened a responsive window at 18:01 EET. A walking round and interruption
on this build still need a physical trial.

## 2026-11-27 — Spot walking stand on telemetry delay
The next operator trial on `3d748a60…` completed LEFT, CENTER, RIGHT and
CENTER between 18:03:01 and 18:03:33 EET. The later round reached LEFT, then
lost a snapshot while returning to CENTER. The last measured position error
was 28 mm and velocity was still above the settled threshold. Hub received
`telemetry_wait` at 18:05:16.465 and the 1.5 s watchdog fired at 18:05:16.851.
At 18:05:22.914 motor-off was verified. Lease release completed at
18:05:22.990. The automatic read-only reconnect remained available. A separate
push-up request was refused because startup neutral admission was not met.
Physical records are local trainer sessions `fb6b197d…` and `d2e37efe…`.

During native fixed-station walking, a retryable snapshot failure now asks
Spot to stop walking with a standard stand. Only a timely SDK acknowledgment
allows a bounded verification window. Fresh SDK stand feedback and distinct
settled measurements verify the pause. Explicit Resume rechecks readiness
and announces the unfinished leg. A missing or unverified stand falls back
to verified safe power-off and read-only reconnect.

In `robot-hub/`, the installed Spot SDK passed `-B -m unittest discover -s
bridges -p 'test_spot*.py'` (100) and `-B -m unittest discover -s bridges -p
'test_trainers.py'` (84). The bridge tests verify one stand command, distinct
settled readback, no trajectory replay, explicit Resume, and an expired stand
verification. `python -B tools/task.py test fast` additionally verifies the host
locks motion while confirming stand and requests full STOP if that expires.

`python -B tools/task.py build windows`, `smoke`, both `test simulation`
suites, `test trainer --bridge-python <local Spot SDK Python>` (12) and
`test manual --bridge-python <local Spot SDK Python>` (7) passed on
`ad20a3519a18820faa3315ade7f83b65323be9871817c31f9e4524417d7d4faf`.
The prior read-only reconnect closed with verified release. Verified all
1,257 files before promoting the full package and kept the previous build
at `builds/previous/windows-3d748a60-20261127-181155/`. The desktop shortcut
points to the promoted executable with its directory as working directory
and empty arguments. It opened a responsive window at 18:12 EET. The new
standing pause and explicit Resume await an operator-run physical retest.

## 2026-11-27 — Spot independent stand feedback
On `ad20a351…`, the physical trainer started a LEFT leg at 18:13:57 EET.
Spot acknowledged the interruption stand at 18:13:59.675. Four subsequent
parallel snapshots expired and Hub reached the three-second verification
deadline at 18:14:02.680. The first recovered full state was recorded during
STOP at 18:14:04.085. Motor-off and lease release were confirmed by
18:14:08.524. A new read-only connection opened and received fresh data.
Local trainer logs are `2fc0045b…` and `955bca46…`. Windows WLAN did not
record a disconnect for the incident. The individual delayed SDK read was
not identified in that build's telemetry.

The trainer now requests command feedback independently on missed snapshots
while confirming the stand. Fresh SDK standing permits one additional
three-second measured-readback window. Movement remains locked until fresh
SDK feedback and distinct settled measurements verify the hold. The test
cases cover recovery after the original deadline and full STOP when measured
confirmation never arrives. New timeout messages name the SDK read when the
bridge can identify it.

In `robot-hub/`, the installed Spot SDK passed `-B -m unittest discover -s
bridges -p 'test_spot*.py'` (100) and `-B -m unittest discover -s bridges -p
'test_trainers.py'` (86). `python -B tools/task.py test fast` verified that
independent SDK feedback preserves the locked wait past the original deadline
and fresh measured verification is required before Resume. A packaged
read-only SDK probe returned all 24 requested snapshots and closed without a
lease. The earlier read-only reconnect also logged intermittent missed reads.

`python -B tools/task.py build windows`, `smoke`, both `test simulation`
suites, `test trainer --bridge-python <local Spot SDK Python>` (12) and
`test manual --bridge-python <local Spot SDK Python>` (7) passed on
`f960eea9cb6a2eeaa867f02d41477bf90c9fdd57ef7b9c0d190deaa78bc37b84`.
The old read-only session closed with confirmed release. Verified all 1,257
files before promotion and retained `builds/previous/windows-ad20a351-20261127-182326/`.
The normal desktop shortcut has the promoted executable as target, its folder
as working directory and empty arguments. It opened a responsive window at
18:23 EET. The revised stand verification still awaits a physical retest.

## 2026-11-27 — Spot trainer offline resilience
The last trial on `f960eea9…` completed LEFT and verified a Pause and Skip on
the return leg. A new `walk-1` at 18:26:34 EET was rejected outside CENTER.
The host treated the refusal as a session fault and issued motor-off. No new
walking goal had been dispatched. Verified release followed. Session
`4887f0ef…` records the sequence. In `b76c6df4…` the earlier startup logged
`FEEDBACK_AGE_INVALID` after the stand was accepted. After motor-off, a
changed safing readback blocked release until verification and retry succeeded.

New offline regressions cover these distinct cases. Known pre-dispatch
refusals leave Spot ready, including a recovery button for the original
CENTER. Startup waits for a fresh result from the already-issued stand.
The trainer waits longer during an existing stationary hold. Active
walking requires timely data or bounded stand recovery. Optional
voice can close and offer text controls instead of ending the trainer. The
lease-return retry is limited to explicit pre-release deferrals with newly
verified stop evidence and the original request ID.

The operator reported that the lab window ended and that the physical
manual cutoff was inaccessible from this workstation. No live robot or
cutoff tests were performed for this change. The offline checks inject the
SDK-side emergency, lease and localization states. Native E-stop and lease
communication remain governed by the robot's configuration and the SDK.
[Boston Dynamics lease and communications loss](https://dev.bostondynamics.com/docs/python/understanding_spot_programming.html#taking-ownership-of-spot-leases).
The [next operator procedures](../testing/H2_TRAINER_OPERATOR.md#recovery-and-shutdown-checks)
record the remaining physical checks.

From `robot-hub/`, the pinned Spot SDK Python passed `-B -m unittest discover
-s bridges -p 'test_spot*.py'` (100) and `-B -m unittest discover -s bridges
-p 'test_trainers.py'` (92). The startup and fixed-station subsets passed ten
seeded reruns of 28 cases each. The Unity `test fast` suite checks forty
consecutive handled refusals, readback and stand deadlines, voice timeout with
late results discarded, and three same-ID release retries after fresh stop
verification. All checks ran without a physical robot connection.

`python -B tools/task.py build windows`, `smoke`, both `test simulation`
suites, `test integration`, `test trainer --bridge-python <Spot SDK Python>`
(12) and `test manual --bridge-python <Spot SDK Python>` (7) passed on
`8103fc0273a1efaf1c9206082432e51f30e221a7103c950ae51d5d324d2bf158`.
Verified all 1,257 files and deployed using the normal desktop shortcut. The
shortcut target and working directory match the promoted package and its
arguments are empty. Robot Hub opened a responsive window at 19:24 EET.
The earlier build remains at `builds/previous/windows-f960eea9-20261127-192446/`.
Next physical faults and the independent cutoff remain operator-run checks.

## 2026-12-08 — Standalone Windows release

The application history was filtered into the standalone repository. The source and runtime inputs match the final application revision from the former repository. Built the Windows x64 player and ran both simulations, session integration, credential storage, transport and SDK-double cases. Verified every manifest entry in the release ZIP, promoted the extracted build and opened it through the Windows Desktop shortcut. [Commands, scope and release hashes](CURRENT.md)
