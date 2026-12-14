# First-person viewmodel: handoff

Written 14 December 2026 after the viewmodel work was stopped. The size and the placement are solved and
proved. The roll and the arms are not, and both are named below with the reason each one failed.

## Where the work is

- File: `Assets/Scripts/HandsRig.cs`, class `HandsRig`, method `WeldRifle` plus `ApplyHold`, `SolveHold`,
  `PlaceHands` and `SimpleHoldTick`.
- Branch: `anim-v1`, head `5372ff8` (574 commits over `8520083`).
- Commits that carry the solve, in order:
  - `2a52c6a` - the closed-form solve itself: two anchors off the mesh, two targets in camera space,
    rotation + scale + translation, no numbers tried.
  - `8f90a37` - applies the solved pose through the live camera. Without this the pose was written as a raw
    world position and the rifle landed 2.2 m away, out of frame.
  - `5372ff8` - the single scale, the magazine roll (wrong, see below), the sight-line aimed pose, and the
    hand placement (also wrong, see below).
- Branch `anim-v1` builds nothing that ships. The shipped build is 0.1093 and stays 0.1093.

## What is proved, by lab numbers rather than by eye

Do not re-derive this. The lab prints the measurement of the baked rifle in the frame:

- hip: `Object_97_baked size=(0.234, 0.348, 0.956) dist=0.743 inView=True`
- aimed: `Object_97_baked size=(0.199, 0.276, 0.940) dist=0.402 inView=True`

So the rifle is 0.94 m of geometry at both poses, it is in front of the camera, and its long axis points
away from the eye. Before the solve the same mesh measured 2.761 m and was out of frame.

## The single-scale rule - do not lose this

The weapon must be one size at the hip and down the sights. It used to be scaled from the ratio of the two
target lengths, which is what made it grow when the player aimed - the original complaint.

- The one scale is computed once, in `WeldRifle`: `float sTrue = 0.94f / L;` where `L` is the rifle's long
  axis measured in its own units off the baked mesh.
- It is stored as `innerScaleHip = innerScaleAds = sTrue;` so the two poses cannot diverge.
- It is applied in `ApplyHold`: `rifleInner.localScale = Vector3.one * cs;`
- The rig root is pinned so nothing else scales the weapon: `transform.localScale = Vector3.one;` at the top
  of `SimpleHoldTick`.

If a future change computes a scale anywhere else, or from a target length, the bug comes back.

## Open problem 1: the rifle needs an authored up vector

`SolveHold` fixes the direction of the bore with `Quaternion.FromToRotation`, which leaves the turn about
the bore free. That free turn is the roll, and it is what makes the receiver show its top instead of its
right side.

The attempt in `5372ff8` derived the rifle's down from the magazine's position relative to the bore. That is
wrong for this mesh and made it worse: the magazine's offset from the bore is dominated by its forward
component, so the part perpendicular to the bore is small and points sideways rather than down. Rolling
that onto the camera's down turned the weapon roughly a third of a turn about its own bore, and the magazine
ended up pointing out of the top of the frame (`cc_hip.png`, lab run 49233819965).

Where the up should come from instead: an authored value. Two acceptable sources, in order of preference:

1. A constant taken once, in the model's own space, from the artist or from a one-time look at the rifle in
   an editor: the axis of the mesh's local bounding box that is perpendicular to the bore and points at the
   top of the receiver. Store it as a serialized field so it is visible and editable, not recomputed.
2. The mesh's local box alone, if it can be trusted: the bounding box of the baked mesh in its own space,
   taking the axis perpendicular to the bore whose extent reaches the sights.

The magazine is not that source. It is a small offset on a long weapon, and its perpendicular residual is
noise.

## Open problem 2: the arms need a two-bone solve

The grip and the handguard points are correct and are already measured off the rifle (see the anchors
below). The failure is in how the hand is put on them.

`PlaceHands` moves `handBoneR.position` and `handBoneL.position` and nothing else. A hand bone is the end of
a chain, so moving it alone leaves the upper arm and the forearm where the clip put them and stretches the
sleeve to reach: the forearm then crosses the middle of the frame and hides the weapon (`cc_hip.png` and
`cc_ads.png`).

What it needs instead is a two-bone solve for each arm, in this order:

- right arm: `UpArm_R*` -> `Forearm_R*` -> `Hand_R*`, with the hand target at the grip point and the elbow
  placed by a pole vector, then the wrist turned to follow the weapon;
- left arm: `UpArm_L*` -> `Forearm_L*` -> `Hand_L*`, with the hand target at the handguard point.

The bone transforms are already bound in `Build` as `upArmR`, `foreArmR`, `handBoneR`, `upArmL`, `foreArmL`,
`handBoneL` (matched by name prefix, so the suffix numbers in the model do not matter). The two-bone solve
has to run in the rig's late update, after the animator has evaluated, which is where `PlaceHands` is called
from today.

## The anchors already measured

Both are points on the rifle, taken from the same two anchors the pose is solved from - the stock end and
the muzzle end of the mesh's own long axis:

- grip: 0.32 along the bore from the stock anchor (`gripLocal` in `WeldRifle`)
- handguard: 0.66 along the bore from the stock anchor (`guardLocal` in `WeldRifle`)

The sight line is also measured there: the rear sight at 0.33 m and the front post at 0.83 m along a 0.94 m
weapon, on the top of the mesh's own box. The aimed pose solves that pair onto the camera axis, so the eye
looks through the sights rather than over the receiver.

## How to see a frame without a phone

`.github/workflows/handslab.yml` (workflow id 453025918) renders `Shots/lab/rifle_hip.png` and
`rifle_ads.png` from `Assets/Editor/HandsLab.cs` and prints one `LAB` line per renderer: size, distance from
the eye, and whether it is in view. Dispatch it on the branch and read the numbers with the pictures. One
run is about ten minutes.

Pushing to `anim-v1` also triggers the `android` build workflow; cancel that run immediately unless an APK
is actually wanted.
