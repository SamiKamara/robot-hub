# Spot initial connection attempt — 2026-10-13

Visit closed: owner returned home and physical Spot is unavailable. Read
[lab results and next-visit preparation](SPOT_LAB_HANDOFF_2026-10-13.md) for the
current next step. Earlier snapshots/next-step notes below describe their own
attempts and are superseded by the final outcome and handoff, not current IPs.

Latest outcome: **Spot publicly identified at `192.168.10.103`, serial
`spot-BD-21510010`, robot software `5.2.0`; Robot Hub readback attempted but not
verified. H1-S/H2-S remain pending.** Two Hub attempts closed without observed
state telemetry and were cleaned up; a separate packaged-bridge startup diagnostic
returned no reply before its 45-second deadline. No lease, power or motion
command was sent. The earlier unsuccessful discovery snapshots remain below.

## Build and scope

- Working directory: `C:/Users/samin/Desktop/Gradu/robot-hub`.
- Git HEAD: `0641dadcd1bd54d9461a224f14641767d56948be`; existing uncommitted
  P08-Z/documentation work preserved. Application source was not changed.
- Tested artifact retained:
  `04b2ca36a2895ac83efb6eb009cd41c91e838535552c44ddd47a99fe33899fc1`.
- `builds/latest/windows/RobotHub.exe` SHA256 verified:
  `f5f73d8616a2500e0fb0223d83774e2d7f6a74c1bbdad772f4fefc9bf5812036`.
- Selected branch: Spot / Exercise Trainer Software / Hardware, no AI/voice;
  motion profile remains unreviewed. Reachy was not tested.

## Network observations

1. `netsh wlan show interfaces`, `Get-NetIPAddress`, `Get-NetRoute` and
   `Get-NetNeighbor` showed the computer on the owner's shared Wi-Fi, IPv4
   `10.156.242.171/24`, gateway `10.156.242.147`.
2. `ping -n 2 -w 1500 192.168.80.3` received no replies. The previously observed
   Spot access-point address is not evidence of its current client-mode address.
3. `netsh wlan show profiles` found saved `spot-BD-21510010`, but
   `netsh wlan connect name="spot-BD-21510010" interface="WiFi"` reported that
   this network was unavailable. The Wi-Fi connection remained on the shared
   network. Visible-network checks showed only that shared network.
4. After the owner's client-mode attempt, a standard-library Python TCP probe
   checked port 443 once on `10.156.242.0/24`, excluding this computer and its
   gateway: 24 workers, 0.8-second connection timeout, 8.98-second total.
   No open endpoint was found. The usable local neighbor entries showed only
   the gateway and broadcast address.
5. A standard-library UDP DNS-SD PTR query for
   `_services._dns-sd._udp.local` to `224.0.0.251:5353`, sent from this Wi-Fi
   interface, received no responses during an eight-second observation.

These observations establish that Spot was not discoverable by these checks.
They do not establish whether Spot failed to join the network, has a different
address, or is hidden by client isolation/multicast filtering. The owner was
asked for confirmed client-mode connection and the current robot IP from the
tablet. No password guessing or authentication request was performed.

Boston Dynamics documents both Wi-Fi access-point and client modes and mDNS
discovery in [Networking](https://dev.bostondynamics.com/docs/concepts/networking.html).
The concrete Spot service type was not assumed. No discovered endpoint was
identified as a robot.

## Robot Hub preparation and local launcher

The Desktop `Robot Hub - Latest Build.lnk` exists, targets the latest tested
`RobotHub.exe`, has empty arguments and uses its containing directory as working
directory. Both referenced paths exist. Launch through the shortcut produced
a responsive application; Spot/library/Hardware navigation was observed.

During discovery an app view was observed showing `Hardware bridge is
unavailable; retained session requires cleanup` and `Hardware startup failed`.
The agent had not clicked Connect. The app was no longer running before the
attempted cleanup input reached it; no Python process was observed at that check.
The app was relaunched through the shortcut. This UI observation is not a robot
connection or cleanup acceptance result.

Hardware settings initially had no saved Spot configuration or protected robot
password. The blank Python field was filled through Robot Hub with the existing
tested runtime and saved locally:

`C:/Users/samin/Desktop/Gradu/robot-hub/test-results/spot-sdk-setup/venv/Scripts/python.exe`

Saved settings were read back: runtime exists, logical instance `spot-lab`,
endpoint still the observed access-point starting value `192.168.80.3`, username
empty, no saved password, `profile.reviewed=false`. Saving does not connect.
Runtime/SDK provenance remains Python 3.12.14 / bosdyn 5.2.0 from the earlier
setup evidence; no new SDK acceptance test was claimed. The app is left at
Spot Hardware settings with no active session.

## Next executable step at the first attempt (historical)

Obtain Spot's actual reachable client-mode IP (or connect this computer to its
available own Wi-Fi), replace the endpoint in Robot Hub, and have the owner enter
the robot credentials directly into its local fields. Keep the profile unreviewed.
Run **Connect / Read state**, record actual serial/release/time sync/fresh state,
then **Disconnect / Complete cleanup**. Credentials must not enter chat or
evidence. Only after actual compatibility, physical limits and independent
emergency arrangements are reviewed can the separate prepared H1-S motion
procedure proceed. All H1/H2 and physical trainer gates remain open.

No new build/promotion, firmware/network-setting change, control acquisition,
power command, motion, commit or push was performed.

## Second attempt — router Wi-Fi with owner-reported Spot Ethernet

The owner then reported connecting Spot by Ethernet to the network serving this
computer's new Wi-Fi. `netsh wlan show interfaces` and the IP/route checks showed
`TP-LINK_C97C`, computer `192.168.1.113/24`, gateway `192.168.1.1`. Robot Ethernet
configuration/address was not supplied and remains unverified.

- A single TCP443 scan of `192.168.1.0/24` (excluding computer/gateway), plus
  direct routed attempts to `10.0.0.3` and `192.168.80.3`, found no open endpoint.
  Settings: 24 workers, one-second connection timeout; 11.14-second total.
- ARP/neighbor entries exposed `192.168.1.100`, `.102` and `.120`. Direct
  TCP80/TCP443 checks with 1.5-second timeouts found neither port open on them.
- The SDK's public, unauthenticated `robot-id` lookup was called once per
  candidate with a three-second RPC timeout. All three returned `TimedOutError`.
  No candidate was identified as Spot. SDK robot contexts/channels were closed.
  This invokes no authenticate, time-sync, lease, E-stop, power or motion APIs.
  The service's public boundary is documented in
  [Boston Dynamics Base Services](https://dev.bostondynamics.com/docs/concepts/base_services.html).
- A multicast DNS-SD PTR query with UDP5353 multicast reception and TTL255 on
  the current interface observed packets only from `.100` during eight seconds,
  with no parsed Spot-related records or advertised IPv4 address.
- Single one-second ICMP probes received replies from `.100` and `.120`; `.102`
  timed out. Ping responses do not identify those devices or qualify control.

Outcome remains **Spot not identified/reachable; authenticated Robot Hub
readback NOT RUN**. The owner was asked for the tablet's actual Ethernet IP.
No app Connect, control acquisition or movement was invoked by the agent.
The existing app remains at the Spot Hardware settings; its endpoint is still
the previous editable AP starting value, not a claimed Ethernet address.

Boston Dynamics documents the default rear-Ethernet address as `10.0.0.3/24`
in [Spot Network Configuration](https://support.bostondynamics.com/s/article/spot-network-configuration).
If that static address remains configured, sharing the router with this computer
on `192.168.1.0/24` does not by itself provide IP reachability. This is a possible
configuration explanation, not a measurement of this robot's address. Windows
SendARP was investigated as an additional read-only option, but Microsoft
documents that it fails for destinations outside the local subnet; it was not
used to claim that the off-subnet robot is absent
([SendARP](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-sendarp)).
No IP/route, router, robot Ethernet/DHCP or security settings were changed.

Next live step: read the actual robot Ethernet IP/netmask/DHCP state or the
router's client list, then establish a matching reachable network path and run
the prepared Robot Hub read-only connection with owner-entered credentials.
Physical identity/version and H1/H2 remain open; Reachy was not tested.

## Third check — after owner-reported connection recovery

The owner reported that Spot's Ethernet, the tablet's Wi-Fi and this computer's
Wi-Fi should again share the router, and requested device visibility. The
computer remained on `TP-LINK_C97C`, `192.168.1.113/24`, gateway `192.168.1.1`.

A fresh current-/24 sweep checked one ICMP request (600 ms) and TCP443 (700 ms)
per host with 24 workers, excluding this computer. It completed in 10.95 seconds.
Only the gateway `.1` and candidate `.102` replied to ICMP; no TCP443 listener
was found. Explicit Windows SendARP checks on the three **local-subnet** previous
candidates confirmed `.102` with MAC `28-6B-35-65-01-4E` (status 0); `.100` and
`.120` returned 67/no response. Fresh usable neighbors were only `.1` and `.102`
plus broadcast. This replaces the earlier candidate list as the current snapshot.

One public SDK robot-id request to `.102` timed out at three seconds; its SDK
context/channels were closed. No authenticated readback, lease or motion call
was performed. `.102` is an unidentified reachable device: neither its MAC nor
ICMP response establishes tablet or Spot identity. The computer/router are
confirmed; the presence/addresses of **both** tablet and Spot remain unverified.
Missing ICMP/ARP/TCP responses do not prove a device is powered off or physically
disconnected. No app/network setting, application source or build changed.

Next identification can compare the tablet's current Wi-Fi IP/MAC and Spot's
actual Ethernet IP/MAC with this snapshot. Authenticated Robot Hub readback and
all physical gates remain pending.

## Fourth check — suspected Spot own Wi-Fi / 192.168.80.3

The owner suspected Spot Wi-Fi/default AP addressing was now available and asked
for another discovery check. This computer was still on `TP-LINK_C97C`,
`192.168.1.113/24`, gateway `.1`; it was not on a confirmed Spot access point.
Two one-second ICMP requests to `192.168.80.3` received no reply. TCP443 checks
at that address and current neighbor candidates `.100`, `.102`, `.104`, `.105`
all timed out/unavailable at one second. No public RobotId RPC was sent because
none of those candidates exposed the required port. Cached neighbor MAC entries
are not current robot/tablet identity evidence.

The initial `netsh wlan show networks mode=bssid` exposed only the connected
router. A connection attempt using the existing saved profile
`spot-BD-21510010` reported network unavailable and left the computer on TP-LINK.
To avoid relying on an old available-network cache, Windows native `WlanScan`
was explicitly requested on the observed Wi-Fi interface: OpenHandle and Scan
both returned 0; after 4.2 seconds, `netsh wlan show networks mode=ssid` listed
14 networks, none containing `spot` in their SSID. The router remained visible.
No surrounding unrelated SSIDs were copied into this evidence.

This scan requests radio discovery without changing saved network or robot
settings; see [Microsoft WlanScan](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanscan).
It establishes that no recognizably named Spot AP was listed in that snapshot;
it does not rule out a hidden/renamed network or a robot in Wi-Fi client mode.
The observed saved AP profile was unavailable. Actual robot network mode/IP
remains unverified, and authenticated Robot Hub readback/H1-S remain NOT RUN.
Local Spot credentials are still absent, runtime path present and motion profile
unreviewed. No app connection, robot control/power/motion or IP/route/security
setting was changed. Existing source/build retained.

## Client-mode setup review — network subnet conflict

The owner requested English instructions for the Spot Admin Console Client
configuration. Boston Dynamics' rendered primary documentation was inspected:
[Prepare Your Network for Spot](https://support.bostondynamics.com/s/article/prepare-your-network-for-spot)
and [Connect Spot to Your WiFi Network](https://support.bostondynamics.com/s/article/connect-spot-to-your-wifi-network).
Both warn against site networks overlapping Spot's internal /24 ranges:
`192.168.0.x`, `192.168.1.x`, `192.168.50.x`, `192.168.80.x`.
The observed TP-LINK LAN `192.168.1.0/24` therefore conflicts with the vendor's
network requirements. This is a plausible explanation for failed connectivity,
not a confirmed diagnosis of the robot's actual configuration.

Proposed owner configuration: choose a permitted non-overlapping router LAN
(for example `192.168.10.1/24`, provided the router WAN does not overlap), enable
router DHCP, then renew/reconnect computer and tablet. Keep the existing SSID
`TP-LINK_C97C` and its existing WPA2-Personal credentials. In Spot Admin Console:
Network Setup → WiFi → WiFi Network Type: Client; Network Name: that exact SSID;
WiFi Security Type: the matching Personal/PSK option (exact option wording not
verified for this robot firmware); enter the existing network password locally.
Use Frequency Band: All and Enable DHCP, then APPLY. Select Is Current Default
Route if that control is present in the console.
Reload to read the DHCP-assigned Spot address and verify Network Setup → General
→ Network Check. Prefer an Ethernet management connection while changing Wi-Fi.

The currently observed AP channel 12 is supported by Spot in EU/Japan regions;
it is not a universal incompatibility. Channels 1–11 are documented across all
regions. No router/robot/network settings were changed by the agent during this
review. Assigned robot IP, identity/version, authenticated Hub readback and all
physical gates remain pending.

### Default-route control clarification

The owner could not find Is Current Default Route in the Client connection UI.
The official [Spot Core I/O setup guide](https://support.bostondynamics.com/s/article/spot-core-io-setup-and-usage)
also documents the **robot** Admin Console's Network Setup → General → Default
Interface, with WiFi for an upstream Wi-Fi LAN. The official
[Spot Core internet guide](https://support.bostondynamics.com/s/article/spot-core-access-the-internet-through-spot)
uses Is Current Default Route. No exact firmware-to-label mapping was verified.
Use Default Interface → WiFi if that field exists; do not make the missing
checkbox a prerequisite for applying Client/DHCP. Same-subnet PC-to-robot
traffic normally uses the connected subnet route rather than the default route
(networking inference, not a successful robot test). Actual UI surface and robot
assigned address still require confirmation. No settings or gates changed.

## Fifth check — reachable robot after owner Client/network retry

At 2026-10-13 10:54 UTC (13:54 Europe/Helsinki), this computer had changed to
`TP-LINK_C97C_5G`, WPA2-Personal/CCMP, 5 GHz channel 40, `192.168.10.101/24`,
gateway `192.168.10.1`. The previously conflicting LAN subnet was no longer the
computer's connected network. The robot's actual Wi-Fi/Ethernet link type was
not independently read; reachability is established through the shared router LAN.

A fresh /24 ICMP/TCP443 probe (24 workers, 600 ms ICMP / 700 ms TCP, 11.05 s)
found replies from `.1`, `.100`, `.103`, `.104`; only `.103` exposed TCP443.
The previous AP address `192.168.80.3` did not respond. Neighbor `.103` had MAC
`00-30-1A-4F-43-2A`; other responders were not assigned tablet/robot identities.

One unauthenticated public RobotId call at 10:55:31 UTC succeeded using the
existing SDK `5.2.0`. It returned species `spot`, serial/nickname
`spot-BD-21510010`, software release `5.2.0`. SDK resources were shut down.
Generated local reports (ignored, no credentials):
`test-results/spot-sdk-setup/discovery-20261013-client-retry.json` and
`test-results/spot-sdk-setup/identity-20261013-client-retry.json`.

### Robot Hub readback attempts and cleanup

Opened the existing tested Robot Hub build, selected Spot / Exercise Trainer /
Hardware, and saved the verified endpoint `192.168.10.103` through the UI. The
existing tested Python runtime remains present; logical instance `spot-lab` and
the unreviewed motion profile were retained. The owner entered and saved robot
credentials locally. Only credential presence was checked, never credential
content in output. The owner later confirmed that the same credentials work in
Spot's web Admin Console; this does not prove SDK authentication succeeded.

Two explicit Connect / Read state attempts showed `Connecting read-only. No
control has been requested.` and then `Read-only connection closed; release is
permitted.` No identity/state Summary, sample age, body pitch, motor state,
time-sync or E-stop readback was observed. The second attempt was observed at
11:03:53 UTC and closed by 11:04:10 UTC, consistent with the Hub's 15-second
no-state deadline; the exact triggering error remains unknown. The agent did
not click Acquire, stand, preset, power or STOP. Both attempts were ended through
Disconnect / Complete cleanup. UI returned to `No active robot session`; no
bridge Python processes remained. Failed-state screenshot saved locally at
`test-results/spot-sdk-setup/hub-client-retry-closed.png`.

A separate diagnostic used the **unchanged packaged bridge** with the same
unreviewed settings and existing protected credential. Credential data stayed
in memory and the initial redirected stdin connect request, never command
arguments, environment variables, output or evidence. Only connect and read-only
cleanup operations were permitted. No first reply arrived within 45 seconds;
stdin was closed and subsequent process inspection confirmed no matching bridge
process remained. No successful authentication/readback or release acknowledgement
is claimed for this diagnostic. Packaged/source bridge hashes matched.

Static review found two deterministic diagnostic defects: startup rejection
results without a request GUID are ignored by HardwareSession, and read-only
close overwrites the failure reason. Directory discovery can also use the SDK's
30-second default timeout while Hub permits 15 seconds for startup. None of
these findings alone establishes the live failure's underlying cause. Tracked
as HW-S-READBACK-001 in KNOWN_ISSUES; no application source/build was changed.

Next step is a sanitized startup-stage/deadline diagnosis and corrected error
handling before claiming Hub readback. Public identity/software verification
advances device discovery only. Reviewed physical profile/E-stop/ownership,
H1-S motion/stop acceptance and H2-S remain pending. Reachy was not tested.
