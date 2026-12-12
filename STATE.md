# Where the first-person viewmodel work stands (12 December 2026)

Written because the agent doing this work was at the end of its context. Read this before the logs.

## The pipeline, in order

`.github/workflows/viewmodel.yml`, branch `viewmodel-standalone`, one job called `apk` (the name is historical):

1. `the keystore opens with the secrets we have` — decodes `ANDROID_KEYSTORE_B64` and runs `keytool -list` with
   `ANDROID_KEYSTORE_PASS`. Fails in the first minute if the key and the password disagree.
2. `smoke test the viewmodel in play mode` — runs `FPArmsSmokeTest.Run`: builds assets, builds the scene, calls
   `FPArmsRig.Start()` by reflection, measures, prints `SMOKE ...` lines, exits non-zero if any check fails.
3. `capture frames from the game camera` — `if: always()`, runs `FPArmsShots.Run`: three PNGs (idle, ads,
   threequarter) into `Builds/shots`.
4. `the viewmodel apk` — `if: always()`, runs `FPArmsBuild.BuildAndroid` in the Unity image with the keystore.
   Prints `FPARMS BUILD RESULT: ...`.

Artifacts: `viewmodel-shots` (the PNGs) and `viewmodel-test-apk` (the APK when one is produced, plus
`unity.log`, `smoke.log`, `shots.log`).

## Who owns what

- `Assets/FPArmsTest/FPArmsRig.cs` — the whole viewmodel: which mesh, bone lookup, weapon scale, weapon
  placement, arm posing, the sway, and the numbers the gate reads.
- `Assets/FPArmsTest/Editor/FPArmsSmokeTest.cs` — the gate. Its thresholds are the contract.
- `Assets/FPArmsTest/Editor/FPArmsShots.cs` — the three frames.
- `Assets/Editor/ArmMeshSplit.cs` — cuts the character's arms out of his own mesh by dominant bone weight and
  writes `Assets/Resources/FPArms/GasMaskArms.prefab`. Called from `FPArmsBuild.MakeAssets()`.
- `Assets/Editor/TextureReadable.cs` — makes every texture under `Resources/Models` readable, because the prep
  calls `GetPixels32`.
- `Assets/Editor/CivilianImport.cs` — humanoid import for the character FBX files.

## What is true now (each line was measured, not assumed)

- The weapon's own scale is applied at instantiation: `weapon longest axis after scaling 0.880 m`.
- The forearm is measured from the vertices skinned to the forearm bone: `forearm 0.080 m` (human 0.08-0.10).
- The sway runs after the root exists: `SWAY: look lag ..., walking bob ... after 0.80 m walked, recoil ...`.
- The signing key is proven from inside a built APK: SHA-256 `82:A0:37:25:75:1D:EE:43:7A:CF:1E:41:75:E7:C7:A2:47:C5:48:21:34:92:1C:14:00:64:C3:54:F0:CD:74:59`,
  APK 177,489,112 bytes, md5 `4724c12d61eec95d5ed49133a20d298f`, run 48961426647 on `c739816`.
- The frame is still wrong: the weapon covers **49.6%** of the frame width (gate limit 40%).

## Why the distance change did nothing

`FPArmsRig` clamps the hand's forward distance to the arm's reach (`HandForward > reach * 0.9`). The weapon
cannot be further from the eye than the arm reaches - about 0.6 m - and it needs about 1.4 m to read at 35%.
Multiplying the distance by 1.42 was therefore discarded every time. **The distance is not the lever; the
viewmodel camera's field of view is.** Coverage goes as `1 / (tan(fov/2) * distance)`; 50 -> 66.5 degrees is
the same change with the distance left alone.

## Four failures, their causes, and what fixed them

1. Weapon measured 79.56 m — the scale code refused to shrink below a fifth of the size. Guard removed.
2. Forearm measured 0.607 m then 0.283 m — the band along the forearm passes through the thigh and the chest
   rig. Fixed by measuring the vertices whose dominant bone weight is the forearm bone.
3. `Avatar is not of type humanoid` — a cut arms mesh has bones but no avatar, and `GetBoneTransform` throws.
   Fixed by checking `avatar.isHuman` and looking bones up by name otherwise.
4. `KeytoolException: Given final block not properly padded` after a 748 MB build — a PKCS12 store keeps one
   password for the store and the key; two different ones are accepted at generation and rejected at signing.

## Next three steps

1. Set the viewmodel fov to about 66.5 degrees, keep the distance, print the fov and the resulting coverage on
   the same line, and let the gate (40% width) judge it. Check the frame for edge warping at that fov.
2. Find out why a run reports failure after `FPARMS BUILD RESULT: Succeeded` — the status is lying and it costs
   a run every time it is believed.
3. The arms in the frame are still the stock `ArmsTpl` arms, not the character's: `ArmMeshSplit` has not been
   seen to run (no `ARMS:` line in any log yet). Once it runs, the frame should show the gas-mask operator's
   own olive sleeves.
