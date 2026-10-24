# P08-Z — accepted for both simulated trainer branches

Recorded 2026-10-25. The owner reports testing both robots' simulated voice
interfaces with a real microphone and confirms that they work, explicitly asking
to mark this phase complete. This is owner-reported functional acceptance, not
an agent-observed acoustic measurement or a participant study.

## Evidence and scope

- Reachy / Personal Trainer / simulated: real-microphone voice interface passes
  by owner report.
- Spot / Exercise Trainer / simulated: real-microphone voice interface passes
  by owner report.
- The latest published Desktop baseline at the time of the report was
  `52aeb6a242e79e085d50c076c1b17420c62a25531f03397372abe082c01f8ecc`,
  Unity 2022.3.62f3, 146 manifest files, source HEAD `bdddc3e…` plus the recorded
  local setup instructions/status changes. The owner supplied no separate
  per-trial hash, device identifiers, timings, recordings or task counts.
- The baseline's `test fast` passes `HUB_AUTOMATIC_VOICE_POLICY_PASS` and
  `HUB_AUTOMATIC_VOICE_SESSION_PASS`: controlled synthetic/injected startup,
  default/persisted Off, missing prerequisites, bounded turns, half-duplex rearm,
  cancellation, speech-onset pause and no automatic motion resume. These are
  software results, not additional owner-observed acoustic cases.
- Both rendered fixture simulations, shell, relocated lifecycle, isolated
  credential persistence, 22 packaged hardware doubles and the full Desktop
  promotion/launch checks also pass on that baseline. Older native audio smoke
  remains separately scoped in the 2026-10-13 preparation report.

Together with the owner's explicit acceptance, these close P08-Z for simulation.
There is no remaining requirement to repeat the same basic real-microphone trial
before starting P09. Optional further acoustic/wording testing is follow-up work.
No additional synthetic cloud request was needed for this acceptance record.

The following Spot pitch-guard change does not alter voice implementation;
its later build/regression identity is recorded separately in
[the guard report](SPOT_PITCH_GUARD_2026-10-25.md). Do not describe that later build
as having received a new owner microphone trial.

## Preserved boundaries

No quantitative recognition accuracy, echo immunity, latency, usability result,
participant observation or clinical outcome is inferred. The owner did not
provide a separate pass report for every software edge case above. Raw user
audio/transcripts were not collected for this record. Historical P06/P08 and
preparation results retain their own artifacts and scopes.

Physical automatic voice and full trainer execution remain P09. Spot/Reachy
physical qualification and study preparation/evaluation remain separate. See
[automatic voice contract](../architecture/AUTOMATIC_VOICE.md).
