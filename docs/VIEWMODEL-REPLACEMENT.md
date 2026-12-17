# Replacing the first-person hands and weapon (17 Dec 2026, evening)

Mohamed's decision, relayed at 7:14 PM: delete the old weapon and hands code and models, install
the new Sketchfab arms and AKM, and rig them with his `WeaponGrip` and `HandWeaponLinker` as written.
This file records what goes, why, and what stays, before anything is deleted. Everything listed is in
git history on `assembly`, so any single item can be recovered.

## What is being removed

**Models and their folders under `Assets/Resources/Hands/`** (39.6 MB in total today):

- `Hands/AkmRig/` - `akm.glb` and `CREDITS_AKM.txt`. The pair every frame this week was fought
  against. It is one skinned mesh holding the rifle and both arms together, its IK control bones
  (`IK_Hand_Cntrl_L/R`) did not survive import, and its barrel axis does not match its own skeleton,
  which is the reason for the whole mount-maths detour. Replaced by `Sketchfab/AkmViewmodel`.
- `Hands/AK74M/`, `Hands/TT33/`, `Hands/GlockRig/`, `Hands/WradArms/` - the earlier attempt at the
  same problem: unrigged or differently-rigged weapons and arm shells that the game posed with its own
  code. They are the "models we were faking a mount with" in his words. Their licences and credit files
  go with them; the new credits are recorded in `CREDITS.md`.
- `Assets/Resources/Viewmodel/`, `Assets/Resources/ViewmodelTest/`, `Assets/ViewmodelTest/` - the
  scratch scenes and textures used to test the old mount.

**Code that exists only to make an unrigged weapon sit in frame:**

- `Assets/Scripts/AcrViewmodel.cs` in full: the mount Euler (`capAkmEuler`, `UseAkmViewmodel`), the
  axis diagnostic, `FitAkmScale`, the sight-anchor maths, `TrimAkmArms`, the two-bone hand solve,
  `UseWeaponOnly`, and the pose offsets. Every one of these exists because the ACR pair could not be
  held by a rig. A weapon held by real grips does not need any of them.
- `Assets/Scripts/HandsRig.cs` and the AK74M animator/controller path it drives.
- The editor scripts that only build or inspect the old hands: `Assets/Editor/BlackoutHandsSetup.cs`,
  `Assets/Editor/HandsTextureImport.cs`, `Assets/Editor/AcrLab.cs`, and the old-hands branch of
  `Assets/Editor/ShotCapture.cs` (it loads `Hands/AkmRig/akm.glb` and calls `UseAkmViewmodel`).
- `Assets/Scripts/FeelTest.cs`'s model-path constants, which point at `Hands/AK74M`.

## What stays

Game logic, movement, weapon ballistics and fire control, HUD, audio and the voice bank, maps, story,
the camera, the settings, and his two scripts (`WeaponGrip.cs`, `HandWeaponLinker.cs`) untouched.
The gameplay-facing calls `FpsGame.cs` makes into the viewmodel (recoil, aim, sway, reload, fire
animation) are behaviour, not mount maths, so they move onto the new viewmodel class rather than
disappearing with it.

## Order of work

Deletion and replacement land in the same commit, because the game calls into the viewmodel from 38
places in `FpsGame.cs`. Removing the old class first would leave the tree uncompilable, and an
uncompilable tree cannot produce the frame Mohamed judges. The replacement is a new viewmodel class
that:

1. loads `Sketchfab/AkmViewmodel/arms` and `Sketchfab/AkmViewmodel/akm_rifle`,
2. puts the weapon under the camera and the arms under the camera beside it,
3. adds his `WeaponGrip` to the weapon with `gripRight` / `gripLeft`, and his `HandWeaponLinker` to the
   arms' animator object, with the two `TwoBoneIKConstraint`s driven from `Arm_1.*` / `Arm_2.*` /
   `Hand_1.*`,
4. keeps the gameplay-facing API the rest of the game already calls.

## Credits

- "FREE [FPS Arms] GameReady - RIGGED" by BAMEN (@bamenwo05) - CC Attribution.
- "AKM Realistic 3D Model" by olegolegperepelica - CC Attribution.
- "M9 - army bayonet knife" by Maxim Lukyanov (@Kakobychno) - CC Attribution (held back until the
  rifle pair is right, as instructed).
