# Reachy relaxed startup — 2026-09-29

Current desktop artifact: `8bc2ca59abc4297787c6139281abc8689809fbe478dfea5c4b72002e9733ff02`. Reachy now starts with arms down,
15 degrees away from the torso and 10 degrees of elbow flexion. All six catalog
motions use offsets from this app-authored relaxed pose and return to it on normal
completion. STOP continues to hold the interrupted pose. Catalog: `reachy-relaxed-motions-v3`.
Shoulder pitch uses local X in this baseline; the historical T-pose -Y binding is
superseded. Both forearms are oriented for forward elbow flexion.

Build/core contracts/all-six geometry checks, packaged Reachy and Spot simulations,
and shell smoke pass on this artifact. All six Reachy captures inspected. Complete
132-file build promoted with matching hashes; previous stable retained. Desktop
shortcut target, empty arguments, working directory and responsive launch verified.
Splash remains disabled. Original source offsets inspected; original runtime startup
and physical robot posture were not validated. See [machine-readable evidence](RELAXED_POSE_EVIDENCE.json).
Cloud/audio suites were not repeated for this visual change. P08-R then P08-S remain
next; hardware and participant gates remain open. Earlier sections below are history.

## Source interpretation

The pinned source revision 40767e74639ccbd934e29bb0639c992bd068d310 contains
shoulder target/offset pairs: left pitch 90/90, left roll 90/-90,
right pitch -90/90, right roll -90/90. ReachyController applies offsets and
isDirect signs to articulation drives; JointController initializes targets from
the drive. These serialized values alone do not prove the runtime startup pose.
The isolated Robot Hub visual retains mesh/transforms and omits those scripts and
articulations. Its bind T-pose therefore needed an explicit application baseline.

The new baseline rotates both shoulder-roll transforms 75 degrees and gives each
elbow 10 degrees of forward flexion after forearm orientation. Catalog offsets
remain bounded by the existing per-joint 45-degree/35-degree-per-second checks;
these are software preview bounds, not validated physical limits. Shoulder mobility,
side reach and celebration now lift from rest; forward reach and elbow bends move
forward. No SDK targets or original assets were modified.
