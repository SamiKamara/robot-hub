# H1-S operator procedure

Originally prepared offline 2026-10-03. On 2026-10-13 public SDK discovery
verified Spot `spot-BD-21510010` / software `5.2.0` with SDK `5.2.0` at the
visit's LAN address `192.168.10.103`. Hub authenticated readback was attempted
but not verified; no lease/power/motion. H1-S/H2-S remain pending.

Owner has left the lab. Read the [lab results and next-visit checklist](SPOT_LAB_HANDOFF_2026-10-13.md)
before returning. [HW-S-READBACK-001 software preparation](SPOT_READBACK_PREPARATION_2026-10-13.md)
is complete in the latest tested build. Verify live readback at the next visit,
then the actual profile/emergency arrangement before movement.

The full executable preparation/trial/stop/cleanup procedure and configuration
blanks are maintained in [bridges/SPOT.md](../../bridges/SPOT.md#h1-s-on-site-steps).
That document is copied alongside the bridge into the single Windows build's
`HardwareBridges/` directory, so the procedure also works outside this checkout.
Use the actual artifact hash and reviewed physical profile in the H1 evidence.
Never use synthetic automated-test numeric values as hardware limits.
