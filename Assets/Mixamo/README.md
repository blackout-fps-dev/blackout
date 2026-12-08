# Mixamo characters and clips

Fifteen files, 13 MB, all Kaydara FBX Binary, dropped here from the Mixamo account on 2026-12-08.
Nothing in the game uses them yet. This folder and `Assets/Editor/MixamoImport.cs` are the whole of
the preparation: the files, the rig settings they need, and the reason they need them.

## What is here

`Characters/` - three rigged meshes with UVs, no textures baked in:

- `swat_guy_clean.fbx`
- `gas_mask_clean.fbx`
- `morak_clean.fbx`

`Clips/` - twelve 30 fps clips:

- `rifle_idle`, `rifle_walk` (in place), `rifle_run` (in place), `firing_rifle`
- `reload`, `hit_reaction`, `death_front`, `knife_stab`, `grenade_throw`
- `crouch_idle`, `crouch_walk` (in place), `jump_inplace`

There is no aim or ADS clip and no headshot flinch. An aim pose is an IK problem on the same
skeleton, not another download.

## The one fact that decides everything

All fifteen files carry 66 `mixamorig:` bones, but not the same 66. The three characters have
`mixamorig:Hips_skin` where the twelve clips have `mixamorig:Hipsf`, and `rifle_walk` has
`mixamorig:Hipsd`. The other 65 bones match name for name.

That is harmless under Humanoid, where the avatar is built from bone names and the human
description. It breaks Generic import, which binds by transform path: the hips would bind to nothing
and the clips would play with a dead root.

## How to import

`FPS > Mixamo > Import as humanoid` in the editor runs `Assets/Editor/MixamoImport.cs`. It sets:

- characters: Animation Type **Humanoid**, Avatar Definition **Create From This Model**
- clips: Animation Type **Humanoid**, Avatar Definition **Copy From Other Avatar**, source = the
  first character's avatar
- the four in-place clips: root transform rotation, height and XZ locked (**Bake Into Pose**)

Run it once after the files are imported. It is idempotent: running it again rewrites the same
settings and says so in the log.

`Assets/Editor/Retarget.cs` already strips the `mixamorig:` prefix when it retargets, so bone names
need no manual cleanup.

## Licence

Mixamo, from an Adobe account: free for commercial use, no attribution required, per
https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html

The earlier ban on Mixamo existed because this repository was public. It is private now, and the
decision to allow the assets is the account owner's, recorded 2026-12-08. **The repository has to
stay private while these files are in it.**
