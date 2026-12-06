# Restore this project from scratch

This repository **is** the whole project. Nothing you need to open or rebuild it lives outside git:
no scene file, no material, no generated asset is stored anywhere else.

## What you need

- Unity **6000.3.30f1** (see `ProjectSettings/ProjectVersion.txt`) with **Android Build Support**
  (Android SDK, NDK and OpenJDK, installed from Unity Hub).
- Git.
- About 8 GB free disk for the Unity Library cache and the build output.

## Open it

```
git clone https://github.com/Sostawy/football3d.git
cd football3d
git checkout fps
```

Then: Unity Hub > Add > Add project from disk > pick the `football3d` folder.

The first open takes a few minutes. `Assets/Editor/BuildScript.cs` runs automatically when the
editor loads (`[InitializeOnLoadMethod]`) and generates `Assets/Scenes/Fps.unity`, the materials in
`Assets/Resources/FpsMats`, the PBR materials for the soldier and the weapons, and the player
settings. That is why there is no `.unity` file in git: the scene is rebuilt from code on every
fresh checkout, so it can never drift out of date.

## Build an APK

From the editor command line:

```
Unity -batchmode -quit -projectPath . -executeMethod BuildScript.BuildAndroid -buildTarget Android -logFile build.log
```

The APK lands in `Builds/FpsPrototype.apk`. `BuildScript.BuildAndroid` calls `Prepare()` first, so a
clean checkout builds in one step.

On Unity Build Automation the target is **Default Android**, Unity version `latest6000`, branch
`fps`, build method `BuildScript.BuildAndroid`.

## Where things live

| Path | What it is |
| --- | --- |
| `Assets/Scripts/FpsGame.cs` | Gameplay: player, weapons, enemies, HUD, minimap, decals, blood |
| `Assets/Scripts/MetroMap.cs` | The metro level (this layout is a reference prototype, not for distribution) |
| `Assets/Scripts/Models.cs` | Loading the soldier and gun models, fitting them to the player and enemies |
| `Assets/Scripts/FpsSettings.cs`, `Loc.cs` | Quality/frame-rate presets, strings |
| `Assets/Editor/BuildScript.cs` | Build entry point, generated scene and materials, player settings |
| `Assets/Editor/Retarget.cs` | Bakes the animation clips onto the soldier skeleton |
| `Assets/Editor/SoldierMat.cs`, `GunsMat.cs` | Build the PBR materials from the texture maps |
| `Assets/Resources/Models/Soldier` | The rigged soldier model and its 4K maps |
| `Assets/Resources/Models/Guns` | The seven weapon models (FBX) and their 2K maps |
| `Assets/Resources/Models/BldTex`, `Assets/Resources/Tex` | Building and ground textures |
| `ASSETS.md` | Every third-party asset with its licence and source |
| `STEPS.md` | Build log: what was tried, what changed, what is still open |

## Licences

All third-party assets are CC0 / public domain, except where `ASSETS.md` says otherwise. Read
`ASSETS.md` before publishing anything.
