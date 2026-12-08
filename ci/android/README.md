# Build signing key

No keystore is kept in this repository. The key every build is signed with lives in the repository's
Actions secrets, and `BuildScript.ConfigureSigning()` writes it to a temporary file for the length of
a build.

- Keystore type: JKS, RSA 2048, valid 10000 days
- Alias: `blackout`
- Secrets: `ANDROID_KEYSTORE_B64` (the keystore, base64), `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS_PASS`
- Certificate SHA-256: `F2:9C:5B:0B:19:B6:7C:BD:E2:3A:59:8D:A2:18:60:33:22:F0:09:A2:0F:45:C0:5B:40:16:97:19:0D:B8:50:1B`

Android only installs an update over an app signed with the same key, so this key must not be replaced
casually. The previous key was public in this repository and was replaced on 2026-12-08; a phone still
holding an APK signed with it has to install a build signed with the new key once, which means
uninstalling the old app first.

This is a test signing key for sideloaded prototype builds, not a Play Store upload key. If the game
ever ships on a store, generate a separate upload key and keep it out of the repo.
