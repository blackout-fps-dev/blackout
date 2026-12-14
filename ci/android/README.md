# Build signing key

No plaintext keystore is kept in this repository. The key every build is signed with lives in the
repository's Actions secrets, and `BuildScript.ConfigureSigning()` writes it to a temporary file for
the length of a build.

- Keystore type: PKCS12, RSA 2048, valid until 2054-04-28
- Alias: `blackout`
- Secrets: `ANDROID_KEYSTORE_B64` (the keystore, base64), `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS_PASS`
- Certificate SHA-256: `52:BE:A9:88:83:80:5C:63:0E:FA:A4:E3:88:37:BF:7C:12:A7:C5:01:41:69:FA:8C:79:41:5D:BB:6F:5F:9B:6E`
- Created 2026-12-10, after the key made on 2026-12-08 was lost with the suspended GitHub account.

Android only installs an update over an app signed with the same key, so this key must not be
replaced casually. Every build before 2026-12-10 (Unity Build Automation, CircleCI, GitLab, the
first GitHub Actions run) was signed with a different key, so a phone holding one of those has to
install a build signed with this key once, which means uninstalling the old app first. From here on
the key stays the same and updates install straight over the last build.

## Getting the key back if the secret is lost

`blackout-release.keystore.enc` next to this file is the same key encrypted with AES-256-CBC
(pbkdf2, 200000 iterations) under the keystore password. The password is kept in the agent's
credential vault as `BLACKOUT release keystore PASSWORD (alias blackout)`; the plaintext key was
never written to the vault (it does not fit the 512-byte password field), so this file is the only
recoverable copy.

```sh
# with the keystore password in a file the vault copied to /tmp/bk.pass
openssl enc -d -aes-256-cbc -pbkdf2 -iter 200000 \
  -in ci/android/blackout-release.keystore.enc -out /tmp/blackout-release.keystore -pass file:/tmp/bk.pass
base64 -w0 /tmp/blackout-release.keystore    # the value for the ANDROID_KEYSTORE_B64 secret
```

This is a test signing key for sideloaded prototype builds, not a Play Store upload key. If the game
ever ships on a store, generate a separate upload key and keep it out of the repo.

## 12 December 2026 - the key was replaced

The keystore that signed earlier builds was committed once (581ec22) and removed later (5b7eb1d). Removing a
file does not remove it from history, so it is treated as compromised: no build signs with it again, and it is
never used to sign anything that ships.

A new release key was generated on 12 December 2026: 4096-bit RSA, alias `blackout`, valid until 4 December
2056, SHA-256 fingerprint 85:93:C5:A2:F7:03:EC:AB:DD:49:A2:88:14:2D:FA:C3:59:D0:5D:D7:71:B2:2A:4C:A6:84:F8:57:3F:3D:A1:D2.
It exists in three places and nowhere else: the GitHub Actions secrets below, the agent's credential vault,
and the build that reads them. There is no keystore file in this repository, encrypted or not.

The three secrets are unchanged in name: `ANDROID_KEYSTORE_B64` (the PKCS12 keystore, base64), 
`ANDROID_KEYSTORE_PASS`, and `ANDROID_KEY_ALIAS_PASS`.
