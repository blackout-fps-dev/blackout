# Capture runs: what actually happens, and what has bitten us

Written from the runs on the night of 16-17 Dec 2026, on branch `assembly`. Every line here is
something that cost at least one 14-minute run, or one 90-minute timeout.

## The editor image

The workflow pulls `unityci/editor:ubuntu-6000.3.30f1-android-4`. On 16 Dec, from about 20:15, every
`docker pull` from a GitHub runner failed with:

    Error response from daemon: authentication required - incorrect username or password

That is Docker Hub refusing an anonymous pull from the runner IP range, not a rate limit: from an
ordinary connection the same tag answers an anonymous token and a 200 manifest with
`ratelimit-remaining: 97;w=3600`. The fix that works with no secret is Google's pull-through mirror:

    IMAGE: mirror.gcr.io/unityci/editor:ubuntu-6000.3.30f1-android-4

It serves the identical digest (`sha256:e466544c...d4324f`), so nothing else about the run changes.
A retry loop does not help: all attempts come from the same machine.

## batchmode=0 (xvfb) HANGS. batchmode=1 does not.

The run of 16 Dec 22:03 used `batchmode=0` (xvfb, `-force-glcore`) with `seconds=5`. It pulled, restored
the cache, ran the hands import and the cinema check, started the capture editor, got through licensing
at 22:44:24 - and then printed **not one line for 73 minutes** until the 90-minute job timeout killed
it. The redacted `walk.log` from that run contains the licensing block and nothing else, so the engine
never reached its first `SHOTS:` line.

The same tree, same branch, with `batchmode=1` (headless, no xvfb) finished in 13 minutes and produced
the still frames **and** 120 frames of the walk at 30 fps (`walkthrough.mp4`, 812 KB). The video pass
does not need xvfb.

So: use `batchmode=1` for anything on `assembly`. If a frame ever needs xvfb, that path has to be
debugged on its own, not mixed into a run that is being judged for something else.

## A frame of "nothing" is a camera problem, not a material problem

`SHOTS: env draw census renderers 304 tris 0` and `env ray hit nothing in 200 m` mean the camera has
no geometry in its frustum. Check the map's own JSON (`Assets/Resources/Story/<map>.json`) before
touching a shader: cast a ray from the eye point along the yaw and see what the first box is. The map
data answers the question in a second, offline, for free.

## The atlas sheet is one texture for the whole city

- It is imported by `Assets/Editor/AtlasImport.cs`, which must leave it **readable** (the pixel probe
  reads one texel inside a rectangle) and at **2048**.
- `Assets/Editor/LeanPrep.cs` must never touch it: halving the atlas halves every wall, road and kerb.
- `QualitySettings.globalTextureMipmapLimit` (set from `FpsSettings.texLimit`) drops mip levels for
  every texture in the game, the atlas included. The env capture sets it to 0 for the frame and logs
  the change; a 2048 sheet under a limit of 1 arrives as 1024, under 2 as 512.

## Reading a failed run

- The job console is public. Compiler errors are counted, never printed. The full log is in the run's
  `walk` artifact (`walk.log`), which is where the `error CS` lines have to be read from.
- The API serves job logs only after the job finishes; while it runs, the endpoint 404s.
- `workflow_dispatch` inputs are not exposed on the run object. The first place they show up is the
  `env:` block of the render step in the job log, so verify them there when a run looks wrong.
