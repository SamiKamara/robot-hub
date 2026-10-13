# Spot H1 bridge and operator procedure

Originally prepared offline 2026-10-03. Public SDK discovery on 2026-10-13
verified Spot `spot-BD-21510010` / software `5.2.0`; authenticated Hub readback
was attempted but not verified. No lease/power/motion; neither H1-S nor H2-S
has passed. Owner has left the lab. Use the
[repository lab handoff](../docs/testing/SPOT_LAB_HANDOFF_2026-10-13.md) (available
in the checkout) for pending startup
repairs and next-visit preparation. The single Robot Hub build contains this
session-owned Python bridge. It implements readback, explicit non-force body-lease
acquisition, operator stand, one reviewed body-pitch change and a reviewed safe
power-off stop. Routes, walking, push-ups and trainer hardware actions belong to
P09/H2 and remain unavailable.

## Reproducible runtime

The tested runtime is **Windows x64 CPython 3.12.14**, with the complete pinned
dependency set in `requirements-spot.txt`: `bosdyn-api`, `bosdyn-client` and
`bosdyn-core` **5.2.0**, plus their exact resolved dependencies. SDK imports and
`pip check` passed locally. The robot reported release `5.2.0` in the visit's
public RobotId readback; live authenticated Hub state/command compatibility
remains unverified and release must be rechecked on return.
Motion requires an exact `5.2.0` robot release and a reviewed matching serial;
other releases allow read-only inspection when their readback APIs work. If the
robot uses another release, repin and test the matching SDK as a software change
before enabling motion. Do not change robot firmware implicitly.

From PowerShell, substitute the installed Python 3.12 executable and the folder
containing this document. This performs dependency setup only:

```powershell
$spotRuntime = "$env:LOCALAPPDATA\RobotHub\spot-sdk-5.2.0"
& 'C:\Path\To\Python312\python.exe' -m venv $spotRuntime
& "$spotRuntime\Scripts\python.exe" -m pip install -r .\requirements-spot.txt
& "$spotRuntime\Scripts\python.exe" -m pip check
& "$spotRuntime\Scripts\python.exe" .\test_spot_bridge.py -v
```

Select that venv's `Scripts/python.exe` in Robot Hub's Spot hardware settings.
The app starts `spot_bridge.py` only on explicit Connect. No credentials belong
in command arguments, environment variables, chat, setup files or test evidence.
Enter/save the robot password in the app's masked hardware settings; the common
app protects it locally with Windows DPAPI, separately from the model API key.
The bridge uses the SDK's default no-op token cache, never filesystem token
caching. SDK exceptions, logging and print output are suppressed; public errors
are fixed messages. Installation does not need a robot or enable hardware in
ordinary tests. Reachy and either simulation work without this optional runtime.

Local exact verification interpreter:
`C:/Users/samin/Desktop/Gradu/robot-hub/test-results/spot-sdk-setup/venv/Scripts/python.exe`.
This generated development runtime is outside tracked source and the app build.

## Contract and readiness

JSONL over redirected stdin/stdout has `protocol: 1` and a GUID-N `generation`.
The app owns the process; credentials occur only in the initial stdin `connect`
request. Operations are `connect`, `poll`, `acquire`, `move`, `stop`, `release`.
`disconnect` aliases release. No arbitrary SDK methods, navigation, coordinates,
scripts, fault clearing, power-on, E-stop registration or lease takeover exist.

State reports a monotonically increasing sequence, the logical app instance,
actual measured software version/body pitch/sample age, `capability`,
`control_ready` and `control_owned`. The actual robot serial is displayed in the
summary and must match `profile.expected_serial` before acquiring control.
Changing serial/version, stale state, E-stop configuration/endpoint changes or
keepalive loss blocks motion; recovered readiness never clears a latched fault.
Acquisition with motors off is permitted and reports ownership separately from
motion readiness. The operator powers motors through the lab's established
external procedure; this bridge never powers on.

Empty, unreviewed or invalid motion profiles allow read-only connection. A valid
immutable operator profile requires all of the following, with **no suggested
physical numeric values**:

- Actual `expected_serial`, `expected_version`, `sdk_version` and identity review.
- `joint: body_pitch`, `units: rad`, a distinct body `preset`, and `stand_preset: stand`.
- Reviewed `minimum`, `maximum`, `target`, `rate` in rad/s and `maximum_delta` in
  rad. Bounds contain neutral and target. Both stand-to-neutral displacement and
  the selected pitch change must fit the single-test delta from measured state.
- Reviewed `timeout`, `freshness` in seconds and angular completion `tolerance`.
- `estop_config_id`, `estop_endpoint_id` for an existing independent endpoint,
  plus operator confirmation `estop_verified`. The SDK checks current system and
  endpoint levels, endpoint check-in age and current configuration identity.
- `stop_mode: safe_power_off`, `stop_reviewed`, `stop_samples` (2–100 distinct
  fresh samples), and `stop_velocity_tolerance`. This threshold is reviewed for
  **each** linear velocity component in m/s and angular component in rad/s; the
  bridge compares their largest absolute component conservatively.
- `reviewed` and `identity_reviewed` explicitly true after the on-site review.

Stand uses the supported SDK stand primitive. Completion requires fresh
`STATUS_IS_STANDING` feedback, a newer measured body sample and neutral pitch
within the reviewed tolerance. The pitch test uses a two-point linear body-pose
trajectory in measured `odom`, preserving measured translation, roll and yaw;
duration is displacement/rate. Robot saturation is possible: only fresh SDK
feedback **and** measured pitch within tolerance establish completion.

Stop invalidates motion before calling `safe_power_off_command`: the robot moves
to a safe position if required, then powers its motors off. This is a reviewed
safing operation, potentially including sitting or positioning, so the test area
must accommodate it. Freeze is never used. `Accepted` is not `StopVerified`.
Verification requires fresh, matching SDK safe-power-off feedback, time sync,
distinct newer motor-off/body-state samples and reviewed low-velocity bounds.
The bridge rechecks safing before replaying verified stop or returning the lease.
It returns ownership only after those checks and waits for the return-lease RPC
before stopping keepalive. Failed cleanup retains the session.

`ReadOnlyClosed` only means no control was attempted. `ControlNotAcquired` is
reserved for a conclusive lease refusal or priority admission refusal before the
Acquire RPC; ambiguous delivery and acquired-lease/keepalive failures retain
possible ownership. Known tablet ownership is never forcibly replaced.

### Startup diagnostics (HW-S-READBACK-001)

Before the first state, `kind: startup` events report a fixed `stage`, `code` and
`Running` or `Failed` result for the current generation. Progress grants no
readiness or ownership; only a valid first `state` is readback evidence. Stages
cover configuration/runtime, authentication, explicit directory discovery,
time sync, identity, state, E-stop configuration/status and measurement validation.
The app never displays raw SDK exception messages. It preserves the first failure
through read-only close/release/exit and shows the previous failure in Hardware
settings after cleanup, so record the displayed stage/code when diagnosis fails.

SDK RPCs have an explicit maximum of three seconds and startup calls additionally
use the remaining overall twenty-second bridge budget. Directory discovery is
explicit before service-client setup; it must not fall back to the SDK's default
thirty-second lookup. The app's Spot first-state watchdog is twenty-five seconds,
including a five-second process-start/import/output allowance. Progress does not
restart either deadline. These are connection bounds, never motion limits or
measured physical STOP latency. A failure retains the session until the normal
read-only STOP/release/process-exit cleanup finishes; it does not claim live
authentication succeeded. Reachy's startup watchdog remains fifteen seconds.

Priority stdin processing lets matching Stop bypass pending reads/moves. Read
RPCs check for pending Stop between calls; one already running SDK call can still
last up to its 3-second RPC timeout. This software boundary is **not a measured
physical stop latency**. Parent EOF/bridge failure does not establish stop or
return the lease: keepalive renewal ends, and the documented lease-loss behavior
and independent emergency arrangement remain necessary.

## H1-S on-site steps

1. Use the owner's permitted operator role under actual lab rules. Record the
   Robot Hub artifact hash, runtime/SDK version, robot model/serial/software,
   operator, date and cleared test area. The 2026-10-13 reachable LAN address
   `192.168.10.103` and earlier own-Wi-Fi management address `192.168.80.3` are
   dated starting observations; verify the current SDK endpoint.
2. Keep the established independent emergency control accessible. Review its
   behavior and heartbeat when the SDK will own the body lease; tablet practice
   alone does not verify that arrangement. Do not register or replace an E-stop
   configuration from Robot Hub. Check the lab's handover and recovery procedure.
3. Start Robot Hub normally, select Spot → Exercise Trainer → Hardware. Keep the
   advanced profile unreviewed. Enter/save hardware credentials locally and
   choose the tested runtime, endpoint and logical instance. Click Connect.
   Confirm actual serial/release, measured body pitch, sample age, time sync,
   motor state and E-stop IDs in readback, with ready time sync and valid fresh
   telemetry. Connection must not acquire control,
   power on, stand or move. Record sanitized readback without credentials.
4. Disconnect this read-only session. With the operator and lab instructions,
   fill the actual serial, exact compatible release and every physical profile
   field listed above. Select one small feasible pitch change, approved bounds,
   rate/delta/timing/tolerances and the safe power-off clearance/procedure. If
   versions or limits are missing, keep motion disabled and record preparation
   only. Numeric values in automated tests are synthetic and must not be copied.
5. Reconnect with the reviewed profile. Ask the current controller to release
   ownership using the lab's handover procedure, while keeping independent
   emergency control running. Click Acquire control explicitly. If the lease is
   claimed, stop and clean up; do not force takeover. Observe fresh ownership
   readback. Check the cleared area and approved starting pose before motor
   power-on. Enable motors through the established external method if needed;
   wait for fresh ready state. Acquisition itself must not power or move.
6. Announce the trial and clear the area. Click Operator test: stand. Observe
   posture and fresh SDK/state completion. Then click the one reviewed preset;
   observe the physical small pitch change and measured target. Record both RPC
   acceptance and physical/telemetry completion separately. Do not run trainer
   sessions, routes or push-ups in this H1 test.
7. Prepare a separate controlled repeat: use the reviewed stand-to-neutral
   action and require fresh completion/neutral pitch before reissuing the small
   pitch preset. Otherwise the preset can begin at its target with no movement.
   Invoke STOP during the actual repeated movement. Confirm the established safing behavior physically,
   SDK powered-off feedback, fresh motor-off/body-state samples and no restarted
   commands. Measure accepted-stop-to-SDK and observed physical cessation with
   the actual clocks/method; do not substitute software test timings. STOP ends
   the session; later trials need verified cleanup and fresh connection/handover.
8. Confirm verified stop, then Disconnect / Complete cleanup. Observe verified
   lease return and bridge exit before another session. Any unknown stop, lost
   network, E-stop/lease change or failed return keeps the stop view and prohibits
   replacement. Use independent emergency control and the lab recovery procedure
   when software feedback cannot verify the outcome. Save the failure as a
   failure/pending gate, never as success.
9. Record H1-S separately from Reachy H1-R. A successful H1 establishes only this
   build/profile's readback, stand, bounded pitch, stop and cleanup trial. H2-S and
   per-action participant qualification remain open. Changes affecting control,
   robot release, emergency arrangement or limits require appropriate regression.

## Offline evidence and primary sources

The suite uses SDK doubles and real 5.2.0 protobuf builders, never robots. It
covers authentication/partial startup, runtime/profile errors, readonly cleanup,
exact and ambiguous lease refusal, motors-off ownership, E-stop/keepalive loss,
bounded admission, fresh command feedback, timeout, priority Stop, stale/out-of-
order state, safe-power-off verification, safing rechecks, failed lease return,
parent EOF and real subprocess release acknowledgement/exit. Generated logs and
runtime stay under ignored `test-results/`; no physical gate follows.

API/setup references verified 2026-10-03:

- [Official QuickStart](https://dev.bostondynamics.com/docs/python/quickstart):
  robot/software package matching and explicit independent emergency control.
- [Robot API](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/robot.html):
  authentication, time synchronization and session lifecycle.
- [Lease API](https://dev.bostondynamics.com/python/bosdyn-client/src/bosdyn/client/lease.html):
  non-force acquisition, keepalive failure callback and lease return.
- [SDK v5.2.0 command source](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/python/bosdyn-client/src/bosdyn/client/robot_command.py):
  stand, safe power-off and freeze distinction.
- [SDK v5.2.0 body-pose protocol](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/protos/bosdyn/api/spot/robot_command.proto):
  absolute body trajectory with StandCommand and possible saturation.
- [Command and E-stop protocol](https://dev.bostondynamics.com/protos/bosdyn/api/proto_reference.html):
  powered-off/standing feedback and independent endpoint check-in evidence.
- [SDK v5.2.0 token cache source](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/python/bosdyn-client/src/bosdyn/client/token_cache.py):
  no-op default versus optional filesystem caching, which is not used here.
- [SDK license](https://github.com/boston-dynamics/spot-sdk/blob/v5.2.0/LICENSE):
  Boston Dynamics Software Development Kit License (20191101-BDSDK-SL). The SDK
  is installed from its published wheels, not copied into Git or the Unity build.
  A future distribution of SDK software must preserve its full license/notices.
  Body-pose/stand uses ordinary command services; choreography/animation licensing
  and later trainer routine feasibility remain a separate P09 task.
