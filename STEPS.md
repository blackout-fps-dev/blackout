# Build log - FPS prototype for the Vivo V2550

Every Android APK built through Unity cloud build for branch `fps`.
Cloud builds stopped starting on 2026-12-06 00:10 EET ("Billing denied request. errorCannotStartBuild"),
so v17 is the last APK until the Unity build minutes are restored.

| Build | Version | Result | Commit | Notes |
|---|---|---|---|---|
| 36 | v9 | success | - | first playable with real metro map detail |
| 37 | v10 | failure | - | blood helper referenced from the wrong class |
| 38 | v11 | success | - | SWAT model missing, generated soldier used |
| 39 | v12 | failure | - | `Bld.Place` inaccessible from the map code |
| 40 | v13 | success | - | SWAT still missing, viewmodel work |
| 41 | v14 | failure | - | retarget: missing Spine2 bone |
| 42 | v15 | failure | - | `FpsSettings.language` referenced but never declared |
| 43 | v16 | success | - | viewmodel feel, six-tab options, Arabic/English, AI director |
| 44 | v17 | success | ae30d85 | soldier retargeted: 7 animation clips baked and present in the APK |

## v19 - the grounding build (2026-12-06, commit 6bb13ea)

Cause of "some soldiers float, some are half under the ground" (reported after v18, introduced in v18):
v18 placed each soldier by measuring his renderer bounds and lifting the lowest point of those bounds
onto the ground. Two facts make that wrong:
- Human.Create grows every skinned renderer's localBounds by 1.8x downwards, on purpose, so the
  animator can cull soldiers that are off screen. The lowest point of those bounds sits about half a
  metre below his soles.
- The held weapon is part of the same bounds, and each class carries a different gun, so the error
  was a different size on every soldier: long gun hanging low = floats, short gun = sinks.
Two smaller faults found in the same pass: the ground ray started at 1.2 m, inside the soldier's own
capsule, and it could stop on a squadmate's collider.

**Invariant for anyone touching this later: never place a character on the ground using renderer
bounds.** Grounding is measured from the foot and toe bones, after the animation has evaluated, in
LateUpdate (FpsGame.FeetAlign), against the ankle-to-sole distance measured once per character at
creation (Human.sole, logged as FEETBONES). The floor is a downward ray from 3 m above the head that
skips any collider belonging to a character (FpsGame.GroundY), so a soldier can never stand on
himself or on a squadmate. If that ray misses, the log says MISS rather than keeping an old height.

v19 also logs, for verification without a PC: GROUNDSPAWN at spawn, GROUND every 10 s (floor, root,
lowest foot, sole, the collider he is standing on), and "YARD collider audit" at level build, which
counts navigation points with no floor under them. A temporary on-screen GROUND CHECK readout shows
the same numbers for the first 15 seconds of a match so it can be screenshotted; it is removed in the
build after this one.

## v18 - the fixes build (2026-12-06 21:11 EET)

Run 47685162023, commit 5298a49, zero compile errors. Contains: the enemy spawn ring (14-18 m, floor
by downward ray) plus rim markers for hostiles outside the minimap; enemy fire made visible (fat
tracer, muzzle glow, 2.5 s minimap blip after each enemy shot); the gun material rebuilt at run time
from the base-colour map only; one fire button instead of two; the objective band and movement stick
separated; the emergency perf drop under 24 fps; and YARD (map A) as the playing map via
`Level.Yard`. Nothing in it has been played. The metro is still compiled in: `Level.Yard = false`
rebuilds on the old map.

## Delivered APKs

| Version | Link | Bytes | md5 |
|---|---|---|---|
| v18 | https://gofile.io/d/euAbtWmh | 102,886,338 | 06890f846cfc6d71bb06138c612bd37e |
| v17 | https://gofile.io/d/irtgyo5j | 72,727,196 | c5dfd308aa35d1eecd35164aabbfabfa |
| v16 | https://gofile.io/d/2dfyqaX9 | 72,086,940 | 4c04691cd8cfdc51ac07447fc3f9ad9d |
| v13 | https://gofile.io/d/meUjFbSK | 72,040,018 | 6308747b72023bbcfd5187ab7adbe282 |
| v11 | https://gofile.io/d/LG50yUxI | 72,163,714 | c757c9b567445acdf941faf1bb45a363 |
| v9 | https://gofile.io/d/UCyCRJ0X | 69,923,884 | 7eeac98d2b67bce8859197cb42438184 |
| v8 | https://gofile.io/d/SQWwuBz8 | - | - |
| v5 | https://gofile.io/d/mc3ILa0D | - | - |
| v4c | https://gofile.io/d/ItVh3Atr | - | - |
| v4a | https://gofile.io/d/ONmhwexw | - | - |
| v3c | https://gofile.io/d/mNr1WJjZ | - | - |

## After v17 (no new APK possible)

| Commit | What |
|---|---|
| 64ebf8d | retarget fallback: a manual bone-delta bake when no humanoid avatar can be built |
| 2c53025 | this build log |
| b00e777 | free CI path: CircleCI config + a GitHub Actions workflow template, activating a Unity Personal licence with Unity's licensing client (no quota, no .ulf file) |
| 36845c7 | soldier replaced: CC0 Grab3D model, 800k tris, rigged, 4K PBR maps, material built at build time |

Unity Cloud stopped starting builds on 2026-12-06 00:02 EET with "Billing denied request. errorCannotStartBuild".
Unity's DevOps free allowance is 200 compute minutes and exceeding it locks the service until the plan is
upgraded, so this is not something that comes back by waiting. Until a CI path is live, v17 is the newest APK.

## How the pipeline works

- POST `.../buildtargets/default-android/builds` with `{"clean":false,"branch":"fps","label":"..."}`.
- Poll `GET .../builds/<n>` until `buildStatus` leaves `started`.
- `GET .../builds/<n>/log` for the Unity log: watch for `error CS`, `RETARGET`, `SOLDIER loaded`.
- Download: `GET .../builds/<n>/download/Default%20Android.apk` returns a bare JSON string; fetch that URL without the auth header.
- The cloud target has no build method: everything happens in `Assets/Editor/BuildScript.cs` and
  `Assets/Editor/Retarget.cs`, which run on editor load and before the player build.

## Soldier model

`soldier.fbx` (Mixamo skeleton, no textures) is imported as a Humanoid rig at build time; `Retarget.cs`
bakes seven UAL1 clips onto its bones (idle, walk, jog, aim, shoot, hit, death) into
`Assets/Resources/Models/Soldier/Retargeted`. `Models.cs` loads them and blends them with an
`AnimationMixerPlayable`. Uniform camo, helmet and gear are generated in code (`SoldierMat`, `Pack`).

## Player controller: what it is, and the two rules not to break

The controller is a Unity `CharacterController` moved by hand in `FpsGame.Update()`. It already does
the four things a tutorial controller does, so nothing here is a rewrite:

- **Move.** `cc.Move(vel * dt)` once a frame. Horizontal velocity is accelerated toward the stick
  direction (`MoveTowards`, 20 m/s2 grounded, a quarter of that in the air, 26 m/s2 braking) rather
  than set directly, so starts and stops have weight. Walk tops out at 3.2, run 5.4, sprint 6.9;
  crouch and aiming multiply by 0.55, walking backwards by 0.75.
- **Yaw on the body, pitch on the camera.** `cc.transform.rotation = Euler(0, yaw, 0)` - Y only, the
  body never leans. The camera rig under it carries pitch, clamped to +/-85 degrees.
- **Gravity with a grounded clamp.** Airborne, `velY` falls at `Gravity`. While grounded, `velY` is
  held at -2 m/s: the small downward push that keeps the capsule stuck to steps and slopes so
  `cc.isGrounded` does not flicker on and off as it crosses a seam.
- **Jump.** A derived launch speed, `sqrt(2 * JumpHeight * Gravity)`, not a hardcoded number. Height
  and gravity each live in one constant (`JumpHeight = 1.07f`, `Gravity = 18f`) at the top of the
  class, so the jump can be made to feel heavier or floatier without changing how high it goes.
  At 18 m/s2 the arc is a 1.07 m apex and 0.69 s in the air.

**Update, not FixedUpdate, and it stays that way.** A `CharacterController` is not a rigidbody;
`Move()` is not tied to the physics step, so a fixed step buys nothing. What it would cost: camera
bob, landing dip, breathing sway, strafe roll, weapon sway, recoil and footstep timing are all driven
from the same frame as the movement, and at a 50 Hz fixed step they judder against the display and
drift out of sync with the camera. `dt` is clamped to 0.05 s so one long frame after a hitch cannot
step the capsule through a wall. `LateUpdate` is used for exactly one thing - the foot-ground
alignment, which has to run after the animation pose has been evaluated.

Do not "refactor the controller" as a unit. The same `Update()` block also does crouch (capsule
resized 1.8 to 1.15 every frame), sprint stamina, and the whole weapon pose (hip, aim, sprint,
reload, recoil). All of it shares the same state, and none of it can be checked anywhere except on
the phone.

## Two feel variants from one commit

He wants to compare the tutorial's movement feel against ours by playing both, not by reading
numbers. So one commit can produce two APKs that differ only in `Assets/Scripts/FeelConfig.cs`:

- **ours** - gravity 18, the snappy feel every build so far has had.
- **video** - gravity 9.8, the tutorial's gravity, nothing else overridden.

The workflow writes `FeelConfig.cs` before Unity starts, so both APKs come from the same commit and
the same code; the only difference is one float. The jump launch speed is derived from `JumpHeight`
in both, so the jump goes the same 1.07 m either way - what changes is how long he hangs in the air
(0.69 s at gravity 18, 0.94 s at 9.8) and how heavy the fall feels.

The two variants get different package ids (`com.sostawy.fps` and `com.sostawy.fps.video`) so both
can be installed at once and he can flip between them without reinstalling. That is the only
difference outside the float.

The second variant only builds when the head commit message carries `[feel-pair]`, so an ordinary
push still produces one APK in one run.

## 2026-12-11 23:42 — first green build of the night
- run 48867781791 attempt 2, head a55feec, compile success + apk success.
- ViewmodelTest.apk 175,111,521 B, md5 716f3c55bafc1e5867c67251e5cc58b5, https://gofile.io/d/aPrlxpmQ
- apk step took 59 min (normal spread on green runs: 34 / 52 / 13 / 50 min). No timeout-minutes on the job yet.
- attempt 1 died on `docker pull` 500 from auth.docker.io, not code.
