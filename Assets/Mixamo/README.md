# Mixamo characters and clips

Fifteen files, 13 MB, all Kaydara FBX Binary, from the Mixamo account on 2026-12-08. Nothing in the
game uses them yet. This folder and `Assets/Editor/MixamoImport.cs` are the preparation: the files,
the rig settings they need, and the reason they need them.

## What is here

`Characters/` - three rigged meshes with UVs, no textures baked in:

- `swat_guy_clean.fbx`
- `gas_mask_clean.fbx`
- `morak_clean.fbx`

`Clips/` - twelve 30 fps clips:

- `rifle_idle`, `rifle_walk` (in place), `rifle_run` (in place), `firing_rifle`
- `reload`, `hit_reaction`, `death_front`, `knife_stab`, `grenade_throw`
- `crouch_idle`, `crouch_walk` (in place), `jump_inplace`

No aim or ADS clip and no headshot flinch. An aim pose is an IK problem on the same skeleton, not
another download.

## The two skeletons, counted from the files

| | Mixamo characters and clips | The game's soldier |
|---|---|---|
| bones | 66 | 22 |
| prefix | `mixamorig:` on every bone | none |
| hips | `Hips_skin` on characters, `Hipsf` on clips, `Hipsd` on rifle_walk | `Hips` |
| spine | `Spine`, `Spine1`, `Spine2` | `Spine`, `Spine01`, `Spine02` |
| neck | `Neck` | `neck` |
| fingers | 40 bones (four per finger, eight fingers and two thumbs) | none |
| ends | `HeadTop_End`, `LeftToe_End`, `RightToe_End` | none |

So 19 of the 66 Mixamo bone names exist in the soldier's rig once the prefix is stripped, and the
other 47 do not. **Hand-mapping transform names is not the way through this**, and that is not a
matter of taste: it would bind 19 bones and leave the hips, both hands and the whole spine chain
unbound, which is the same as no animation at all.

The way through is the humanoid avatar, which is Unity's own bone mapping. The avatar is built from
the bone names it recognises plus the human description, not from the transform path, so a 22-bone rig
and a 66-bone rig both end up as the same humanoid skeleton and animation moves between them. That is
also how the game already works: `Assets/Editor/Retarget.cs` imports `soldier.fbx` as Humanoid and
bakes the UAL1 clips onto it, so the humanoid path is the established one here, not a new one.

## How to import

`FPS > Mixamo > Import as humanoid` in the editor runs `Assets/Editor/MixamoImport.cs`. It sets:

- characters: Animation Type **Humanoid**, Avatar Definition **Create From This Model**
- clips: Animation Type **Humanoid**, Avatar Definition **Copy From Other Avatar**, source = the
  first character's avatar
- the four in-place clips: root transform rotation, height and XZ locked (**Bake Into Pose**)

`FPS > Mixamo > Verify` then reads back what the importer actually produced: for each character it
says whether an Avatar exists and how many humanoid bones it resolved, and it logs an error, not a
warning, when a character has no avatar, because a character without one cannot carry a humanoid clip
and would stand still in the game with no other symptom.

Run the import once after the files are imported. It is idempotent: running it again rewrites the
same settings and says so in the log.

`Assets/Editor/Retarget.cs` strips the `mixamorig:` prefix when it retargets, so bone names need no
manual cleanup there.

## Licence

Mixamo, from an Adobe account: free for commercial use, no attribution required, per
https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html

The earlier ban on Mixamo existed because this repository was public. It is private now, and the
decision to allow the assets is the account owner's, recorded 2026-12-08. **The repository has to
stay private while these files are in it.**
