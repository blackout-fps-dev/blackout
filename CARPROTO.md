# CAR TEST - the driving feel prototype

One car, one street, a camera behind it. This branch exists to answer one question before any bigger
driving game gets built: how does the car feel in his hands. It is not a game and it is not a demo of
one; there is no traffic, no score, no mission.

## What is on the branch

| Path | What it is |
|---|---|
| `Assets/CarPrototype/CarGame.cs` | The whole prototype. Builds the street, the car and the camera at start-up, runs the driving model, the touch controls, the speed readout and the engine sound. |
| `Assets/CarPrototype/Editor/CarPrototypeBuild.cs` | The build side: generates the window textures, the materials in `Resources`, the scene and the player settings, then verifies them. |
| `Assets/Editor/UbaPreExport.cs` | Three lines added at the top of `Apply`: when `CarPrototypeBuild.Enabled` is true, the FPS pre-export is bypassed. |
| `Assets/Editor/BuildScript.cs` | The same guard in `OnLoad` and `OnPreprocessBuild`, so no route can prepare the FPS project on this branch. |

Nothing else on the branch touches the FPS. `main` still builds BLACKOUT exactly as before: the guard
is a `const bool` in one file, and it is only true here.

## How it builds

Unity Build Automation has no custom build method. It opens the project, runs the Pre-Export Method
(`UbaPreExport.Apply`) and exports. On this branch that hook makes everything the prototype needs:

1. three generated facade textures (`Assets/Resources/CarTex/`) - a grid of windows, some lit
2. the materials (`Assets/Resources/CarMats/`), including the night sky the FPS already uses
3. the scene `Assets/Scenes/CarTest.unity`, which contains one GameObject with `CarGame` on it
4. the player settings, then `Verify()`, which throws if anything is missing

The build target needs nothing new: point a build at branch `car-prototype` and the same target
produces the car app. **The package id is `com.sostawy.cartest` and the name is `CAR TEST` on purpose**
- it installs beside BLACKOUT instead of over it, so the FPS build on the phone is never replaced by a
feel test.

A good build log carries, in this order:

```
CARTEST: pre-export start, unity 6000.3.30f1
CARTEST: wrote Assets/Resources/CarTex/facadeA.png      (and B, C)
CARTEST: scene written to Assets/Scenes/CarTest.unity, <bytes> bytes
CARTEST: verified com.sostawy.cartest / CAR TEST, ARM64, sdk 26-33, landscape, scene <bytes> bytes, 16 materials
CARTEST: pre-export done
UBA: car prototype branch, the FPS pre-export is bypassed on purpose
```

A build that says `CARTEST: pre-export left the project wrong: ...` failed on purpose, with the reason.

## Controls

- **Steer**: drag anywhere on the left half of the screen, left or right. The bar at the bottom left
  shows where the wheels are.
- **Gas**: hold the big round button bottom right. **Brake**, and reverse once stopped: the smaller one
  beside it.
- **AUTO**: the car drives itself down the centre line at about 75 km/h, so the pace and the camera can
  be watched without touching anything. Any thumb on the controls hands it straight back.
- **RESET**: back to the start, upright.
- Keyboard, for whoever opens the scene on a PC: arrows or WASD, `R` reset, `F` auto.

## The feel knobs

Every number that changes how it drives is a public field at the top of `CarGame.cs`, in metres and
seconds. The defaults give: 0-100 km/h in about 5.8 s, a top speed of about 110 km/h, 25 m to stop
from 100, a 44 m radius at 72 km/h, and the tyres capping the yaw rate (`maxLatAccel`) so a full lock
at speed leans the car instead of pivoting it.

| Field | Default | What it changes |
|---|---|---|
| `maxSpeed` | 34 m/s | the ceiling, about 122 km/h |
| `engineAccel` | 9 m/s^2 | pull off the line; it falls off with speed |
| `brakeAccel` | 15 m/s^2 | how hard it stops |
| `dragCoast` / `dragAir` | 0.55 / 0.010 | how it rolls down and how it drags at speed |
| `gripLow` / `gripHigh` | 15 / 4.5 | sideways grip, slow and fast; lower at speed means it leans on the tyres |
| `steerRateLow` / `steerRateHigh` | 2.5 / 0.95 rad/s | how fast the nose comes round |
| `maxLatAccel` | 9 m/s^2 | the sideways limit the tyres impose on the yaw |
| `steerSmooth` | 5.5 | how quickly the wheel follows the thumb |

The street itself is laid out by `RoadHalf` (7 m), `WalkHalf` (11 m), `PathStart`/`PathEnd`
(-60 to 560 m), and the sweep: `CurveAmp` 12 m over `CurveLen` 250 m, which is a 132 m radius at the
tightest point - a lift off the gas at top speed, not a corner to brake for.

## Deliberately not here

No traffic, no pedestrians, no collisions to speak of, no missions, no garage, no tuning menu, no
saving. The car cannot roll over: the physics body is locked upright and only the visible shell leans,
which is a choice for a first feel test and not a limitation of the model.

## If it needs to change after he drives it

The two things most likely to be wrong are the steering weight (`steerRateHigh`, `steerSmooth`) and
the speed it reaches on a street this size (`maxSpeed`, `dragAir`). Both are one number each, and a
rebuild of this branch is the whole loop.
