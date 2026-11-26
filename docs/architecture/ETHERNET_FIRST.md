# Ethernet-first robot connection

Owner request 2026-10-25: support a direct PC-to-robot Ethernet cable for both
Reachy and Spot, trying that connection before the saved network endpoint.
This extends the prepared P09 startup and read-only diagnostic Connect, not
catalog browsing or a simulator. It does not change motion/lease acceptance.

## Workflow

1. Select robot/application and Hardware. Leave **Check Ethernet first when
   connecting** enabled (default, including migrated older profiles). An optional
   Ethernet endpoint override can identify one particular peer; blank discovers
   automatically. A Reachy override requires verification at that wired
   endpoint throughout the startup attempt. Saving does not connect or scan.
2. Explicit **Connect / Read state** or **Start hardware trainer** captures active
   physical Ethernet IPv4 adapters and reads their existing neighbour entries.
   Wi-Fi, virtual/VPN adapters and down links do not count as an Ethernet cable.
3. The selected bridge checks same-subnet private/link-local peers on an actual
   Ethernet route. Source-bound TCP preflight plus the robot's read-only API
   verifies the candidate. A responding TCP port alone never establishes a robot.
   Spot uses unauthenticated public RobotId before credentials, matching the
   reviewed serial when present. Reachy verifies known joint names and the
   reviewed generation/joint fingerprint when available, then reads a complete
   set of finite positions. The selected Reachy passes both checks again on the
   actual session channel. Reachy's local robot gRPC connections bypass HTTP proxies.
4. A unique verified wired endpoint wins over the saved host. Reachy with an
   active physical Ethernet link gets up to two minutes to obtain IPv4 and publish
   joint positions, with fresh adapter inventory and repeated read-only probes.
  Without an endpoint override the Reachy bridge queries `reachy.local` over
  each eligible wired IPv4 source. An on-link responder adds an address hint.
  Each TCP attempt at `169.254.42.1` allows up to four seconds for address
  resolution and connection. See [mDNS legacy unicast responses](https://www.rfc-editor.org/rfc/rfc6762.html#section-6.7).
   STOP cancels the wait. With a Reachy override, Hub also waits when the
   Ethernet adapter is initially absent. If the configured peer cannot be
   verified in the window, the attempt shows an Ethernet failure and ends
   before preparation. With automatic discovery, no cable uses the saved
   endpoint immediately. Unplugging the cable during the wait or exhausting
   the window with no verified robot also uses the saved endpoint. Spot falls
   back after its first completed search with no match. Multiple matching robots or
   incomplete/timed-out discovery stops with an endpoint-selection reason.
   The saved host is not overwritten by a transient discovery result.
5. The connection uses normal identity/readiness/control checks after selection.
   Discovery itself acquires no lease, changes no compliance and sends no power
   or motion. Trainer start retains its already reviewed preparation policy.
   The UI displays selected Ethernet or fallback status.

The selected wired route is checked again before robot operations. Losing that
route faults the session; it does not silently change to Wi-Fi, reacquire control
or replay a command. End/verified stop/release and a new explicit startup remain
the recovery path. Local channel disposal is still possible after route loss;
unknown physical stop/control cannot be declared safe merely from process exit.
Matching STOP cancels startup/discovery, including a STOP queued before Reachy's
connection generation has been bound.

## One-time IPv4 preparation

A cable does not allocate compatible addresses by itself. No host adapter IP,
DHCP, DNS, gateway, metric, firewall, robot network or service setting is changed.

- Reachy's newer reference checks **169.254.42.1** as an optional prepared robot
  secondary address. An automatic PC link-local IPv4 address in that subnet can
  reach it when that address is actually configured on the robot. The usual
  service-port candidates are the configured port plus 50055 and 3972; each must
  pass robot API verification. They are discovery candidates, not assumptions
  about every device. An explicit verified Ethernet `host:port` can override them.
  The 2026-11-13 Reachy 1 reference describes an already configured robot-side
  DHCP/link-local fallback and a NetworkManager dispatcher for the SDK service.
  Those provisions apply independently of which client connects. Hub requires a
  working SDK and uses its public gRPC readback. Service maintenance and direct
  inspection of ROS `/joint_states` belong to the robot/operator setup.
- Spot's documented factory Ethernet candidate is **10.0.0.3/24**. A separately
  prepared free PC Ethernet address such as **10.0.0.2/24** is an example of a
  compatible setup, subject to the lab's actual network configuration/address
  conflicts. Leave its gateway/DNS unset for a dedicated robot link. A changed
  robot Ethernet address is entered as an override. Wi-Fi/internet can remain on
  a separate interface for the speech provider.

The UI gives cable/power/subnet guidance if no robot is found. Software can prove
the selected robot service and Ethernet route; it cannot prove that the cable has
no intervening switch merely from link-up or IP readback. Direct cable operation
is supported without a router/modem once the two endpoints share a usable subnet.

## Boundaries and tests

Candidate collection uses hints, up to 64 existing neighbours per interface, and
at most a /24 through /30 same-subnet sweep. No /16/link-local sweep, ordinary DNS
queries, public Internet scan or gateway hop occurs. Discovery checks at most 512
candidate endpoints with 32 workers. TCP preflight is normally 0.2 s. Reachy's
9 s per-search budget includes up to 0.5 s for its fixed IPv4 mDNS question and
up to four seconds for TCP at the prepared address. Spot uses its 6 s budget.
Public robot RPCs also have deadlines. A timed-out search cannot choose whichever
robot happened to finish first. STOP prevents further selection/control and
pending public probes finish/cancel without actuation or credential access.

Ordinary tests/simulations never capture a real interface inventory or activate
discovery. Only the UI's explicit hardware-start paths attach a fresh transient
network plan; that inventory is not persisted in user settings. The packaged
Ethernet suite injects physical NIC, route, TCP and SDK doubles with all sockets
disabled, while using the real bridge selection and managed JSON transport.
Actual cable/identity/route-loss operation on each robot remains a separate H1/H2
observation. Software tests do not close either physical gate.

## Source audit and attribution

Inspected the owner's current Reachy repository at
`ed40f91d66374473166bd27fdca67583314d19b8` (2026-10-22), including the Ethernet
feature added in `a159c86ee5887cfd63f45fca97cd6209dd4c43d7`:

- [ReachyEthernetDiscovery.cs](https://github.com/SamiKamara/reachy1-unityproject/blob/ed40f91d66374473166bd27fdca67583314d19b8/Assets/ReachyControlApp/Scripts/ReachyEthernetDiscovery.cs),
  SHA-256 `6892146e7d2d86c64602e718c67c60ee08aec239763a53d25856b4a2c62295f2`.
- [ReachyRuntimeControlUI.Ethernet.cs](https://github.com/SamiKamara/reachy1-unityproject/blob/ed40f91d66374473166bd27fdca67583314d19b8/Assets/ReachyControlApp/Scripts/ReachyRuntimeControlUI.Ethernet.cs),
  SHA-256 `8a7ff6c450136561e769279283686d4948b6528a9891af1579381f88b52a5aac`.

The reference's read-only adapter/subnet/neighbour/route/service checks informed
this new adapter-neutral implementation. Its Unity gRPC code and background
auto-connect/reconnect behavior were not imported. The existing reference author
and CC-BY-NC-SA attribution stays in the source/license audit; no old project,
native DLL, general restart path or second Unity application was added.

The [2026-11-13 reference change](https://github.com/SamiKamara/reachy1-unityproject/commit/35bab2783c40ab704f93d99aac09914401ee7516)
informed complete position verification and the cancellable cold-boot window.
Hub implements both in its existing session-owned SDK bridge. Finite SDK
positions verify API readiness. A fresh gRPC response timestamp alone cannot
establish that the underlying ROS controller published a new sample.

Spot's [official network configuration](https://support.bostondynamics.com/s/article/spot-network-configuration)
and [official 5.2.0 payload network documentation](https://dev.bostondynamics.com/docs/payload/configuring_payload_software.html)
identify the Ethernet candidate. The existing pinned SDK public RobotId and
read-only Reachy API are used rather than invented detection endpoints. Actual
robot addresses and physical operation remain to be recorded at suitable access.
