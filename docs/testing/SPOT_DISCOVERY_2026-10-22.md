# Spot discovery on the phone hotspot - 2026-10-22

Later same-day update: [authenticated Hub readback recovered](SPOT_READBACK_RECOVERY_2026-10-22.md)
and the [explicit motor operator software](SPOT_MOTOR_OPERATOR_2026-10-22.md)
was implemented/tested. The discovery-only observations and initial version
boundary below describe the earlier stage, not the current software limit.

Owner reported that the TP-Link had no internet and tried joining Spot to the
phone hotspot already used by this computer. The requested check confirms that
the expected robot is now reachable from that network. No authenticated Hub
readback or physical acceptance follows.

## Observed network and public identity

- Computer Wi-Fi: `Samin netti`, WPA2-Personal, 2.4 GHz/channel 11.
- Computer IPv4: `10.156.242.171/24`; gateway `10.156.242.147`.
- One bounded local `/24` pass excluded the computer/gateway: 252 hosts,
  24 workers, TCP443 timeout 0.7 s and one ICMP request with 600 ms wait.
  Completed in 11.09 s. Only `10.156.242.6` answered these checks; it answered
  ICMP and TCP443. Responses alone were not treated as robot identity.
- One public, unauthenticated RobotId call to `10.156.242.6` at
  **2026-10-22 09:35:46 Europe/Helsinki** (06:35:46 UTC) succeeded in 0.047 s.
  Species `spot`, serial **`spot-BD-21510010`**, software **`5.2.1`**.
  The expected serial matches the earlier robot.
- Runtime inspected locally: CPython 3.12.14, bosdyn-api/client/core 5.2.0.
  RPC timeout was explicitly 3 s. SDK context threads and channels were closed.

This proves reachability of the expected robot from the computer's phone-hotspot
network. Spot's own Wi-Fi mode/SSID, link type and DHCP source were not separately
read from authenticated state. The earlier `192.168.10.103` applies only to the
13 October TP-Link observation.

## Version boundary and next step

The robot now reports **5.2.1**, whereas it reported **5.2.0** on 13 October.
The current tested bridge pins SDK 5.2.0 and permits reviewed movement profiles
only for an exact robot release 5.2.0. No incompatibility of public RobotId was
observed, but movement must await reviewed SDK/bridge alignment and affected
software tests. Do not bypass the version guard or relabel a profile as 5.2.0.
Authenticated read-only Hub diagnosis remains a separate step using the current
address; public identity alone does not prove authentication/time sync/state.

No credentials were accessed and no authenticate, time-sync, lease, E-stop,
motor-power or motion operation was sent. No network setting, app setting,
runtime/source/build, firmware, manuscript, commit or push changed. H1-S/H2-S
remain open; Reachy was not tested.

Ignored local evidence:

- `test-results/spot-sdk-setup/discovery-20261022-phone.json`
- `test-results/spot-sdk-setup/identity-20261022-phone.json`
