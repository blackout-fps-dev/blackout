# FPS prototype (Unity)
First-person shooter skeleton: touch controls, grey-box arena, hitscan rifle, chasing enemies.
Built by `BuildScript.BuildAndroid` (scene and materials are generated in the editor).
Models: a CC0 rigged soldier and seven CC0 weapons - see ASSETS.md for every asset and its licence.
Restoring the project from a fresh clone, and building it, is described in RESTORE.md.

## Build signing
Every build is signed with one key, through `ConfigureSigning()` in `Assets/Editor/BuildScript.cs`,
so a new APK installs over the previous one instead of failing with "App not installed as package
conflicts with an existing package". The package name is fixed at `com.sostawy.fps` and the visible
app name at `FPS Prototype`; neither may change.

The key is not in this repository. It lives in the repository's Actions secrets
(`ANDROID_KEYSTORE_B64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS_PASS`) and the build writes it to
a temporary file for the length of the build. If those secrets are missing the build fails on purpose
rather than falling back to a debug key, because a debug-signed APK installs beside the game instead of
over it. The key was replaced on 2026-12-08 after the previous one was found to be public in this
repository, so an APK built before that date cannot be installed over one built after it.

This key is for development builds only. Before any Google Play release, generate a separate upload
key, keep it in Play App Signing, and never reuse this one.
