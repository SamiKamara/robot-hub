# Reachy direct-cable diagnosis — 2026-11-17

The later 17 November trainer traces and the successful 19 November wired trial
are recorded in [Reachy Real Robot continuation](REACHY_REAL_ROBOT_2026-11-19.md).

## Outcome

The owner connected Reachy directly by Ethernet and requested a working hardware
trainer with physical movement. This attempt did **not** reach SDK readback,
stiffness preparation or movement. Robot-side boot, network/services and motor
readiness remain unconfirmed. The owner reported pressing all power buttons;
actual power state and startup order were unknown. H1-R/H2-R remain open.

## Network observations, approximately 12:30–12:43 EET

Host `samin_asus`, checkout `C:/Users/samin/Desktop/Gradu`.

- `Ethernet 2` (Realtek USB GbE) was Up at 1 Gbit/s. PC IPv4:
  `169.254.240.95/16`; IPv6: `fe80::d41b:f4b2:163b:f262%4`.
- Initially zero received bytes. Later discovered peer IPv6
  `fe80::f66b:8cff:fe90:955a%4`, MAC `F4-6B-8C-90-95-5A`, matching the MAC
  previously observed on Reachy's cable. Two IPv6 pings succeeded at 3 ms and
  419 ms. This is network evidence, not fresh SDK identity/controller readiness.
- Source-bound TCP to the previously working `169.254.42.1` on SDK 50055,
  dashboard 3972 and SSH 22 timed out. ARP did not resolve that IPv4.
- TCP to the discovered IPv6 on 50055, 3972 and 22 timed out, including a
  repeat after successful ping. HTTP/HTTPS and embedded-management probes
  also found no service.
- IPv4/IPv6 mDNS `reachy.local`, IPv6 unicast/multicast mDNS and LLMNR yielded
  no address. No /16 sweep was run.
- Wi-Fi was `TP-Link_473B`, PC `192.168.1.110/24`. Saved Reachy
  `192.168.1.118` did not answer on 22/3972/50055. Wi-Fi mDNS found no Reachy.
  The available-network inventory listed no Reachy hotspot at that observation.

No PC/robot network settings, service restarts, power, compliance or position
commands were issued. These observations do not distinguish boot, service,
filtering or incompatible/unannounced IPv4 configuration faults. Link-up and
IPv6 ping alone cannot resolve that uncertainty.

## Normal Hub trial and cleanup

Existing Desktop artifact:
`3721f670b9278012b7910e7012ed4fdc40345292583c8c3b7addd9d12bee232d`.
The inspected Desktop shortcut targets this checkout's
`robot-hub/builds/latest/windows/RobotHub.exe`, uses its containing directory
as working directory and has empty arguments. Referenced paths exist; normal
shortcut launch opened a responsive window.

Computer Use selected Reachy → Personal Trainer Software → Hardware →
**Connect / Read state**. The diagnostic profile remained unreviewed and
movement disabled. Trace: CheckingEthernet at 12:40:57.286 EET,
WaitingForReachyEthernet at 12:41:01.805, then failed two-minute discovery and
saved-endpoint fallback without robot identity or joint samples.
**Disconnect / Complete cleanup** returned `Released Completed` at
12:43:28.214. This is local read-only cleanup, not physical STOP verification.
The bridge exited. Hub remains open on Reachy Hardware setup with no session
and the prior connection failure visible.

Ignored local trace:
`%LOCALAPPDATA%/RobotHub/H1/d06aed1b9d1443839c13dfa471958600.jsonl`.

## Software verification

All commands ran from `robot-hub/`, without contacting physical robots:

| Command | Result |
| --- | --- |
| `python tools/task.py test fast` | Unity 2022.3.62f3 contracts passed. |
| Bundled Reachy Python, `-B builds/latest/windows/HardwareBridges/reachy_tests.py --sdk -q` | 35 bridge/protobuf/gRPC loopback tests passed. |
| Bundled Reachy Python, `-B -m unittest discover -s builds/latest/windows/HardwareBridges -p test_reachy_trainer_sdk.py -q` | 3 trainer SDK tests passed. |
| Local Spot runtime, `-B -m unittest discover -s bridges -p test_trainers.py -q` | 70 trainer tests passed. |
| Local Spot runtime, `-B -m unittest discover -s bridges -p test_wired_discovery.py -q` | 28 discovery tests passed. |

Bundled Python: `builds/latest/windows/HardwareBridges/ReachyPython/python.exe`.
Local Spot runtime: `%LOCALAPPDATA%/RobotHub/Runtimes/spot/Scripts/python.exe`.
No runtime source changed; no artifact was rebuilt or promoted. Existing
manuscript changes were preserved.

## Continuation

The owner subsequently confirmed that the power and Ethernet lights are on and
the cable was reseated. A repeat around 12:51–12:53 EET still found no mDNS,
IPv4 SDK/SSH/dashboard or IPv6 TCP service. IPv6 ping returned one reply at
212 ms and one timeout. Adapter packet-error counters were zero. No second
Hub session or actuation was started. An optional RFC 4620 hostname/IPv4 query
could create an ICMPv6 socket, but Windows refused the sends (10013); this is
a local diagnostic limitation, not evidence about robot protocol support.

When asked about the robot's HDMI display, the owner replied that no desktop
was visible. Whether the display reports no signal, shows a black image or
shows a console/boot error is still being clarified. A missing desktop alone
does not establish that the operating system has failed to boot. The
[manufacturer's display troubleshooting](https://pollen-robotics.github.io/reachy-2023-docs/help/system/computer-not-running/)
notes HDMI connection issues and recommends connecting the display before boot.

If services remain unavailable, inspect the actual computer's boot screen and
network/service state locally using the lab procedure. Do not blindly restart
or re-energize the robot based on link-up. Once connected, read actual identity
and joint/controller state, then resolve the separate `HW-R-PREP-017` stiffness
failure before exercise/STOP trials. Spot qualification is unchanged.

Manufacturer references checked:
[startup and separate switches](https://pollen-robotics.github.io/reachy-2023-docs/docs/getting-started/turn-on/),
[computer power light and troubleshooting](https://pollen-robotics.github.io/reachy-2023-docs/help/debug/),
[local console/SSH and ROS checks](https://pollen-robotics.github.io/reachy-2023-docs/docs/getting-started/connect/).
