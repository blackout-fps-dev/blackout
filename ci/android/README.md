# Build signing key

No plaintext keystore is kept in this repository. The key every build is signed with lives in the
repository's Actions secrets, and `BuildScript.ConfigureSigning()` writes it to a temporary file for
the length of a build.

- Keystore type: PKCS12, RSA 2048, valid until 2054-04-28
- Alias: `blackout`
- Secrets: `ANDROID_KEYSTORE_B64` (the keystore, base64), `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS_PASS`
- Certificate SHA-256: `CC:42:61:1E:5B:F6:30:30:8E:FF:8D:FF:6F:77:8F:D3:5F:69:19:1C:45:A2:A5:F6:B7:6E:80:6C:52:2B:04:33`
- Created 2026-12-15 (PKCS12, RSA 2048, valid until 2056-12-07). It replaces the 2026-12-12 key
  (`9A:35:FB:10...`), whose recoverable copy could not be decrypted, so the key was regenerated on
  Mohamed's decision rather than recovered. A phone holding any older build needs the old app
  uninstalled once before installing a build signed with this one.
- The password is in the agent's vault as `BLACKOUT release keystore 2026-12-15 (alias blackout, store=key)`.

Android only installs an update over an app signed with the same key, so this key must not be
replaced casually. Every build before 2026-12-10 (Unity Build Automation, CircleCI, GitLab, the
first GitHub Actions run) was signed with a different key, so a phone holding one of those has to
install a build signed with this key once, which means uninstalling the old app first. From here on
the key stays the same and updates install straight over the last build.

## Getting the key back if the secret is lost

`blackout-release.keystore.enc` next to this file is the same key encrypted with AES-256-CBC
(pbkdf2, 200000 iterations) under the keystore password. The password is kept in the agent's
credential vault as `BLACKOUT release keystore 2026-12-15 (alias blackout, store=key)`; the plaintext key was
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

## 12 December 2026 - this key signs everything from here on

**`9A:35:FB:10:95:4F:F7:A0:BA:F4:D0:EF:97:76:5E:C0:BC:0C:78:D2:EE:A8:41:F1:2C:09:5A:24:07:28:51:E6`
signs every build from `blackout-apk-21` onward. Every future update installs over the last one, with no
uninstall and no lost progress.**

That is the point of the rotation, and it is the rule: nobody swaps this keystore again without a leak that can
be pointed at - a key value that reached a stored artifact, a log, a public file or anyone outside the account.
"I would rather start from a fresh key" is not a reason. A rotation costs the player everything the app keeps
in its own storage: XP, kills, the open campaign chapter and its checkpoint, the loadout and attachment flags,
and every setting. One uninstall is a bad evening; a key that changes per build is a game nobody can keep
playing.

The chain, so the next person does not have to reconstruct it:

| key | when | why it is not current |
| --- | --- | --- |
| `7C:4A:2B:35...` | 2026-12-06 | committed to the repo at 581ec22 with its password beside it; removed at 5b7eb1d, still in history |
| `52:BE:A9:88...` | 2026-12-10 | retired 2026-12-12 as a precaution. Never leaked. Its encrypted copy is still in history at 016a8a3 and the password is in the credential vault; it cannot be restored without that password, which no agent can read |
| `82:A0:37:25...` | 2026-12-12 | **leaked**: Gradle echoed the signing configuration into a build log that was stored as a run artifact. Retired immediately |
| `9A:35:FB:10...` | 2026-12-12 | current, and stays current |

If this key ever has to be replaced, replace the secrets and this table in the same change, and say in the
commit message which leak caused it.
