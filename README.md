# FPS prototype (Unity)
First-person shooter skeleton: touch controls, grey-box arena, hitscan rifle, chasing enemies.
Built by `BuildScript.BuildAndroid` (scene and materials are generated in the editor).
Models: a CC0 rigged soldier and seven CC0 weapons - see ASSETS.md for every asset and its licence.
Restoring the project from a fresh clone, and building it, is described in RESTORE.md.

## Build signing
Every build is signed with `ci/android/blackout.keystore` through `ConfigureSigning()` in
`Assets/Editor/BuildScript.cs`, so a new APK installs over the previous one instead of failing with
"App not installed as package conflicts with an existing package". The package name is fixed at
`com.sostawy.fps` and the visible app name at `FPS Prototype`; neither may change.

This key is for development builds only. It sits in the repo with its password because the CI has to
sign with it and the repo is private. Before any Google Play release, generate a separate upload key,
keep it out of the repo (Play App Signing or CI secrets), and never reuse this one.
