# Windows network permission prompts

Current release: accepted and promoted. Earlier candidate/pending sections below
are retained history; final evidence is AUDIO_REQUEST_INVESTIGATION_EVIDENCE.json.

Investigation and fix, 2026-09-28. Standard Windows builds now use
`BuildOptions.None`. Runtime test entry points remain available. Build validation
rejects a packaged `player-connection-mode=Listen` configuration.

The former Development player enabled Unity's player/profiler connection listener
(observed port 55000). Credential and integration tests deliberately relocate the
complete application into fresh temporary directories. Windows program rules are
path-specific: this machine already contained 122 RobotHub inbound rules for 61
different executable paths. The repeated prompts therefore had a concrete source;
reusing a saved decision for one path did not cover each new test copy.

The replacement player was launched normally: responsive window, zero TCP listeners,
zero UDP endpoints, and no development-listener boot configuration. Relocated
credential and integration suites pass. Firewall rules remained at 122 across 61
paths after the relocated launches. No firewall rules, profiles, notifications or
machine security settings were changed. No inbound permission is needed for this
simulation preview's outbound cloud requests.

This does not establish that earlier speech timeouts were caused by permission
prompts. All observed RobotHub rules were inbound; the machine's outbound default
was allow. Cloud speech and text acceptance are recorded separately, including any
remaining failures. Future physical robot bridges may have their own explicitly
documented network requirements.

Local raw checks: `test-results/network-permissions/` (ignored). Release evidence
and outcome: `NETWORK_PERMISSIONS_EVIDENCE.json` and `../status/CURRENT.md`.

References: [Unity Development option](https://docs.unity3d.com/2022.3/Documentation/ScriptReference/BuildOptions.Development.html),
[Windows Firewall rules](https://learn.microsoft.com/en-us/windows/security/operating-system-security/network-security/windows-firewall/rules).

## Release follow-up

The fix is now included in the verified desktop build. See AUDIO_REQUEST_INVESTIGATION.md
and its final evidence. No new firewall rules; no weakening of firewall protections.
