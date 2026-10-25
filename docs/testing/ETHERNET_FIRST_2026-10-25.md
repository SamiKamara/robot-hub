# Ethernet-first connection software acceptance — 2026-10-25

Implementation: [ETHERNET_FIRST.md](../architecture/ETHERNET_FIRST.md). Owner
requested the newer Reachy direct-cable detection for both robots, as the primary
connection check rather than a late fallback. No robot, credential or machine
network configuration was changed in this development session.

One explicit Connect/Start captures physical wired IPv4 links. Same-subnet robot
API verification precedes selecting Ethernet and normal connection/control.
No cable/no match falls back to the retained saved host. Ambiguity/deadline blocks;
route loss during a session never switches to Wi-Fi or replays movement. Persisted
priority/override is robot-scoped; old profiles migrate to priority On in memory.

Working directory for all commands: `C:/Users/Sami/Desktop/gradu/robot-hub`.
Source base: `c34924f1d4157bb83443b4f87bf9b93ac3affe37` with the existing uncommitted
P09 implementation/owner plan changes preserved. No commit/push is implied.

| Verification | Outcome |
| --- | --- |
| Spot venv -B bridges/test_wired_discovery.py -q | 21 pass: priority, private/link-local scope, source route, bound TCP/API distinction, no-cable/fallback, multiple robots, deadline/STOP, override, route loss, public Spot ID before authentication, real bridge endpoint selection |
| Existing Spot bridge / trainer suites | 68 + 39 pass |
| Reachy venv -B bridges/reachy_tests.py --sdk | 35 pass, including actual SDK loopback/stdio |
| Reachy venv -B bridges/test_reachy_trainer_sdk.py -q | 3 pass |
| python tools/task.py test fast | Pass; physical-vs-Wi-Fi/virtual/down adapter selection, settings migration/persistence/isolation and all shared contracts |
| python tools/task.py build windows | Pass, including embedded common and both simulation contract suites |
| python tools/task.py test ethernet | 10/10 real managed/bridge cases; sockets disabled |

Total Python/SDK checks: 166. Actual OS network readback/probes are replaced by
doubles in ordinary/packaged tests. The direct cable, actual addresses and
wire-loss behavior require separate Reachy/Spot operator trials. Existing H1/H2
results and per-action participant acceptance are unchanged.

The first packaged candidate `b9bc6637…` passed all ten cases. The final candidate
also restricts discovery to private/link-local Ethernet subnets; no public adapter
subnet is swept. Final regression and publication are recorded below.

Next physical check for each robot: prepare compatible IPv4 endpoints once,
connect direct cable with Wi-Fi still available, verify the matching robot/route
is chosen before saved Wi-Fi, read state without acquisition, then exercise the
prepared control/stop path separately. Remove/reinsert the cable in a prepared
operator trial and confirm visible fault, no Wi-Fi takeover, no automatic resume
and verified cleanup/new startup. Record exact build, identity, NIC/addresses,
route and failure/stop observations separately for Reachy and Spot.

## Final package

Artifact `0aeca832d1e4c403d6ca12693f9b4eb5ea9b6819f69b058c460be6cdfb1e8259`
passes all eight packaged commands: `test ethernet` (10/10), `test trainer`
(10/10), `test hardware` (22/22), `test integration`, explicit Reachy and Spot
`test simulation`, four-process `test credentials` and `smoke`. Final SDK/source
regressions are in `test-results/ethernet-sdk-regression.json` plus logs; the last
private-subnet restriction additionally passed the unchanged 21-case wired suite.
Full packaged results are in `test-results/ethernet-full-regression.json`.

The complete 163-file build was promoted to `builds/latest/windows/`; both copies
match every manifest entry. Desktop shortcut target/working directory/empty
arguments were verified and normal startup launched. Prior 429448c4... is kept
at `builds/latest/windows-before-ethernet-20261025/`. Promotion/UI result is in
`test-results/ethernet-promotion-20261025.json`. No real robot, subnet sweep or
authentication was attempted by development tests.
