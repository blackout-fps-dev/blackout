# Where the first-person viewmodel work stands (12 December 2026)

Written because the agent doing this work was at the end of its context. Read this before the logs.

## The pipeline, in order

`.github/workflows/viewmodel.yml`, branch `viewmodel-standalone`, one job called `apk` (the name is historical):

1. `the keystore opens with the secrets we have` — decodes `ANDROID_KEYSTORE_B64` and runs `keytool -list` with
   `ANDROID_KEYSTORE_PASS`. Fails in the first minute if the key and the password disagree.
2. `smoke test the viewmodel in play mode` — runs `FPArmsSmokeTest.Run`: builds assets, builds the scene, calls
   `FPArmsRig.Start()` by reflection, measures, prints `SMOKE ...` lines, exits non-zero if any check fails.
3. `capture frames from the game camera` — `if: always()`, runs `FPArmsShots.Run`: three PNGs (idle, ads,
   threequarter) into `Builds/shots`, and measures the weapon's own pixels in each.
4. `the viewmodel apk` — `if: always()`, runs `FPArmsBuild.BuildAndroid` in the Unity image with the keystore.
   Prints `FPARMS BUILD RESULT: ...`.

Artifacts: `viewmodel-shots` (the PNGs plus `shots.log`) and `viewmodel-test-apk` (the APK when one is produced,
plus `unity.log`, `smoke.log`, `shots.log`).

**Before every push:** `Tools/compile-check.sh` compiles these scripts with the .NET SDK's Roslyn against the
Unity 6000.3.30f1 reference assemblies. It has already caught one `error CS` that would have cost a run. It is a
compile check and nothing more: it does not open the scene and does not replace the smoke test or the frames.

## Who owns what

- `Assets/FPArmsTest/FPArmsRig.cs` — the whole viewmodel: which mesh, bone lookup, weapon scale and placement,
  arm posing, the aim pose, the sway, and the numbers the gates read.
- `Assets/FPArmsTest/Editor/FPArmsSmokeTest.cs` — the numeric gate. Its thresholds are the contract.
- `Assets/FPArmsTest/Editor/FPArmsShots.cs` — the three frames and the pixel measurement of the weapon.
- `Assets/Editor/ArmMeshSplit.cs` — cuts the character's arms out of his own mesh by dominant bone weight and
  writes `Assets/Resources/FPArms/GasMaskArms.prefab` plus `Cloth.mat`. Called from `FPArmsBuild.MakeAssets()`.
- `Assets/Editor/CivilianImport.cs` — humanoid import for the character FBX files.
- `Assets/Editor/TextureReadable.cs` — makes every texture under `Resources/Models` readable.

## What is true now (each line was measured, not assumed)

- **The hero's file could not be imported by Unity at all.** `Assets/Mixamo/Characters/gas_mask_clean.fbx`
  arrived as FBX 7700 and Unity answered `Couldn't import file ... File is corrupted`; the imported asset was a
  GameObject with a Transform and an ImportLog and no mesh. The file itself was sound (11 top-level nodes, clean
  footer, all 752 zlib arrays decompressed), so it was re-exported with Blender 4.2.9 as FBX 7.4 and committed in
  its place: 65 `mixamorig` bones, 21,100 vertices, 21,100 of them weighted, 1.78 m tall.
- **It carries no textures at all.** No image is embedded and none sits beside it, so the arms get one matte
  cloth material: `Assets/Resources/FPArms/Cloth.mat`, colour `(0.23, 0.24, 0.19)`, glossiness 0.06, metallic 0.
- **The arms prefab carries its own skeleton and an Animator.** `ARMS: cut 5404 of 24609 vertices onto 48 arm
  bones ... prefab carries the skeleton (48 bone transforms) and an Animator (True)`.
- **The rig does not stamp the skin sheet on the character's arms.** It did for every arms mesh, which is why the
  frame showed bare skin whatever character was loaded. `FPARMS: character arms keep the cloth material ...`
- **Coverage is counted on pixels, in the frame that is written to disk.** The smoke gate no longer judges it: it
  projected a box in a session with no renderer and in a pose the picture never shows, and failed builds at 49.2%
  while the frame beside it showed 29.6%. The capture step renders the frame twice, once with the weapon's
  renderers off, and the pixels that change are the weapon's: 8% floor, 40% ceiling, and a hip rifle should read
  20-33% of the width.
- **Aiming centres the bore.** At ADS: `barrel-vs-view 0.0 deg, bore midpoint at 0.50,0.45 of the frame`. The
  viewmodel camera does not zoom when aiming (only the world camera does) and the forward part of the viewmodel
  offset no longer collapses, which is what used to pull the rig 0.22 m into the lens.
- The signing key in the current APKs is SHA-256
  `9A:35:FB:10:95:4F:F7:A0:BA:F4:D0:EF:97:76:5E:C0:BC:0C:78:D2:EE:A8:41:F1:2C:09:5A:24:07:28:51:E6`, read out of
  the APK's own signing block, not assumed. The earlier key `82:A0:37:25...` leaked into a stored build log and
  is retired; an APK signed with it is not ours.

## The failures found today, and what fixed each

1. `File is corrupted` on the hero's FBX — Unity's importer, not the file. Fixed by re-exporting at FBX 7.4.
2. The arms prefab had no skeleton and no Animator — it was a bare renderer whose bone list pointed outside the
   prefab. Fixed by making the prefab an instance of the model with the cut mesh in place of the body mesh.
3. `the avatar resolved no Head bone` — the cut arms were treated as a whole body. The flag meant "a prefab from
   the character", not "a whole body".
4. Mixamo bone names never resolved: `mixamorig:RightHand` never equals `Hand.R`. `Norm` now drops the namespace
   and a Mixamo spelling table is tried last.
5. The viewmodel scale was applied in `Start`, after the arm was posed and the shoulder anchored: the shoulder
   fell from 0.06 m to 1.06 m below the eye and the frame was empty. It is applied inside `BuildArms` now.
6. The weapon was seated on the palm and then the arm was re-posed, which carried it away. It is seated after.
7. The arm stopped short of its target: the reach is shoulder-to-wrist but the target is measured from the
   camera, so 0.9 of the reach is outside the sphere the arm covers. The target is 0.75 of the reach.
8. The weapon's length was set as a world length against whatever the parent chain was at that moment, and the
   chain changed afterwards: the muzzle ended 1.00 m from the eye and the weapon covered 53% of the aiming frame.
   The world length is set explicitly and the grip re-seated after the scale.

## Next three steps

1. Get the hip frame into the 20-33% band. At the last measurement it was 0.1% (the weapon at the right edge);
   the reach and world-length fixes are the ones that move it.
2. Verify the clips actually drive this character: the smoke gate samples `idle`, `shoot` and `reload` and prints
   how far the right hand moved. Anything near 0.0000 m means the avatar is not humanoid or the mask is wrong.
3. Judge the aiming frame on the picture, not only on the number: 17.6% of the width with the bore centred is
   below the hip band on purpose, and whether it reads as aiming down the sights is a look question.
