# Lab visit reported on 2026-10-03

Status: owner-reported external-tool tests and operator familiarization completed.
This is a record of the owner's report in this chat, not an agent-observed test run.
The visit date was not explicitly given; 2026-10-03 is the report date. The earlier
guide was prepared for a planned 2026-10-01 visit. Do not infer that exact date.

## Reachy

- The robot was the same physical Reachy used with the owner's previous project.
- The owner tested the old Reachy application/set at the lab and made a quick
  change to its default IP setting: **192.168.1.118** while connected to Reachy's
  own Wi-Fi. This is the reported working lab setup, not a universal Reachy address.
- The changed reference checkout/build, filename, revision and gRPC service port
  were not supplied or inspected. Do not attribute this run to the previously
  audited reference commit or to Robot Hub's current artifact.
- Exact model/service/SDK versions, joint readback, selected motion, numeric limits,
  motion outcome and stop behavior were not separately reported. Do not invent them.

The report establishes that the owner used the existing Reachy setup with the
observed address. It does not validate the old recovery/stop implementation for
reuse in Robot Hub. The lab profile should start from this observed IP and allow
editing; identity and current address must be checked on connection.

## Spot

- The owner successfully connected to the Wi-Fi hosted by the Spot itself.
- A management address was **192.168.80.3**. The owner described it as at least
  a management IP; authentication and robot-state access through an SDK were
  not reported and must still be verified by the future adapter.
- The owner practiced control using the Spot tablet under the guidance of an
  experienced Spot user. This supersedes the pre-visit assumption that no guidance
  or previous Spot use was available.
- The owner states that they are now ready for tests in which their own software
  moves the robots. Record this as operator readiness reported by the owner;
  no formal certification or complete SDK stop/lease training is claimed.
- Exact robot software/SDK versions, movement sequence, E-stop checks, ownership
  transfer, stop timing and terminal posture were not supplied.

## What this changes

Both robot network setups have been encountered in the lab, the Spot tablet is
confirmed to have been available during this visit, and guided Spot practice has
occurred. Do not request unchanged basic familiarization again solely because
the 2026-09-30 preparation documents said it was missing. The owner may serve as
the on-site operator for a prepared test, subject to the lab's actual rules and
the robot-specific procedure. A second instructor is not a blanket requirement.

Neither test used Robot Hub's hardware backend. Current production providers still
refuse Hardware. P02-R-ADAPTER/P02-S-ADAPTER and H1-R/H1-S/H2-R/H2-S remain open.
The owner's readiness allows preparation of those tests; it does not supply missing
software, calibrated presets or physical stop evidence.

## Information to capture during adapter connection and test preparation

| Item | Reachy | Spot |
| --- | --- | --- |
| Own Wi-Fi used | Reported | Reported |
| Observed IP | 192.168.1.118 | 192.168.80.3, management address |
| Existing control tool | Old Reachy setup tested | Tablet control practiced with guidance |
| Exact model / robot software / compatible SDK | Pending | Pending |
| SDK service endpoint / authentication | Pending; do not infer port from IP | Pending; management reachability is not SDK authentication |
| Fresh telemetry / command completion | Pending for Hub | Pending for Hub |
| Defined stop / emergency procedure / safe release | Pending for Hub | Pending for Hub |
| Selected bounded physical preset | Pending | Pending |
| Hub artifact / profile / H1 outcome | Not run | Not run |

Obtain remaining values through read-only discovery, local source inspection and
the lab's existing instructions before the motion portion of H1. They do not block
offline adapter/runtime/UI development. Never use simulator offsets/ranges as
hardware defaults or ask for passwords in chat or tracked evidence.

The authoritative work order and acceptance criteria are in
[CURRENT.md](../status/CURRENT.md), [PROJECT_PLAN.md](../../PROJECT_PLAN.md) and
[ROADMAP.md](../status/ROADMAP.md). The earlier Finnish
[visit guide](../../../Robottien_yhteys_ja_perustestit_2026-10-01.md) is preparation
history with a visible update; this record owns the reported visit facts.
