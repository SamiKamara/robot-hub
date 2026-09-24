# Session lifecycle — initial P03 implementation

The shell now owns one `SessionCoordinator`. `IManagedSession` separates pending
work cancellation, verified stop and cleanup. Start/replacement first closes the
previous session; a factory is never called while closure remains unresolved.
The coordinator rejects the previous context as soon as closing begins. Even a
cancellation exception still attempts stop. Failed cancellation, stop or cleanup
retains the active object and its error; retry is explicit. Factories must be inert
and clean up partially constructed resources if they throw.

`SimulationSession` implements this contract. Local stop is synchronous and
verified by its deterministic model, with no claim about physical stop. Disposal
marks completion only after resource cleanup. The shell's restart, return to
library, change robot and ordinary application quit use the coordinator. A failed
close keeps the existing screen/STOP controls, reports the error and prevents
navigation. Forced OS termination and Unity object destruction cannot be vetoed;
no physical backend is enabled, and future hardware needs an independent watchdog.

The gate is intended for main-thread use; it is not a concurrent dispatcher.
SessionServices now selects inert factories by robot/app/backend and owns each
service before calling Start. Failed partial startup invokes cancellation and
cleanup; unresolved cleanup retains the session. Cancellation attempts every
service even if one throws. Cleanup runs in reverse registration order and keeps
only unresolved resources for retry. Concrete SDK and TTS services remain unimplemented. The local Python lifecycle
fixture is implemented (LOCAL_BRIDGE.md), and the OpenAI HTTP dialogue provider
is implemented with offline tests (TRAINER_PROVIDERS.md); live acceptance is open.
New services must implement and retest the nonblocking lifecycle contract.

SessionSettings holds validated preview pace in memory, keyed by robot/app/backend.
The shell restores Spot pace for the same branch and records successful pace
changes. New generations share preferences, not motion state. Settings reset on
application exit. No disk settings loader, credentials, hardware limits or dialogue
history are stored. The example JSON remains documentation only.

Packaged failure-screen/quit-veto and concrete Python fixture-process integration
pass, completing P03 infrastructure acceptance. This does not qualify real SDKs.

`test integration` copies the single built artifact into a temporary directory
outside the checkout and starts both real simulation sessions repeatedly. It
checks in-flight/paused/disconnected replacement, previous-adapter quiescence and
old context rejection. Lifecycle doubles additionally inject cancellation,
stop, cleanup and startup failures. This is software-only evidence.

## Packaged shutdown failure proof

The explicit --shutdown-smoke test flag registers a simulation-only cleanup-failure fixture; ordinary launches do not register it. The test starts Spot motion, requests shutdown, confirms retained stopped resources and blocked restart/navigation, calls Application.Quit and observes the actual wantsToQuit veto. It captures the fault screen, resolves the fixture, verifies cleanup and starts Reachy. The final successful exit is also required by the runner. This does not test an OS force-kill or real SDK failure.

The error and STOP / Retry shutdown button are outside the scroll area. Retry follows the same coordinator path; it does not override failed cleanup. Screenshot inspection confirms visibility and disabled motion controls.
