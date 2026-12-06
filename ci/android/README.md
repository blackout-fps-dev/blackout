# Build signing key

`blackout.keystore` is the one key every build is signed with. It must never be replaced: Android
only installs an update over an app signed with the same key.

- Keystore type: PKCS12, RSA 2048, valid 30 years
- Alias: `blackout`
- Store and key password: see `KeyStorePass` in `Assets/Editor/BuildScript.cs`
- Certificate SHA-256: `7C:4A:2B:35:50:87:D4:23:96:78:70:1C:71:1B:B4:04:CA:C1:BA:26:E1:4D:46:BB:2D:F5:0B:C6:6E:22:EF:65`

This is a test signing key for sideloaded prototype builds, not a Play Store upload key. If the game
ever ships on a store, generate a separate upload key and keep it out of the repo.
