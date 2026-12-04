# Instinct Unity slice

A minimal playable slice to compare against the three.js game and the Godot slice:
one player, a ball, a striped pitch, a chase camera, and eFootball-style touch controls
(joystick bottom-left; shoot, pass, through, sprint and switch on the right).

Everything is generated at runtime from code, so there are no imported models, no prefabs
and no scene assets to merge. The build script creates the scene if it is missing.

## Files

- `Assets/Scripts/SliceGame.cs` - the whole slice: pitch texture, player, ball, physics,
  touch and keyboard input, and the HUD drawn with IMGUI.
- `Assets/Editor/BuildScript.cs` - `BuildScript.BuildAndroid()` sets the Android player
  settings and builds `Builds/UnitySlice.apk`. Exits non-zero on failure so CI shows it.
- `ProjectSettings/ProjectVersion.txt` - Unity 6000.3.30f1 (current LTS at the time of
  writing). Any Unity 6 version will open it; the project holds no version-specific assets.

## Controls (on the phone)

- Left half of the screen: drag to move. Sprint button makes him faster.
- Shoot: kicks the ball with power and lift if it is within about 2 metres.
- Pass: flat ball. Through: lofted ball. Switch: puts the ball back in front of him.

## Building it in Unity Build Automation (no PC needed)

1. Sign in at https://cloud.unity.com with your own Unity ID.
2. Put this project in a repository Build Automation can read: Unity Version Control
   (free with a Unity ID, unlimited seats since March 2026), GitHub, GitLab, Bitbucket,
   Azure, SVN or Perforce.
3. In the dashboard open Development > Build Automation > Configurations and choose
   Get started to connect that repository.
4. Create a target: platform Android, Unity version 6000.3.x, builder OS Linux, machine
   Micro, Android SDK 34 or 35. In Credentials, either upload a keystore or use a debug
   keystore for a private test build.
5. If the target asks for a build method, use `BuildScript.BuildAndroid`. It creates the
   scene if it is missing, sets the Android player settings, and builds the APK.
6. Start the build, then download the APK artifact when it finishes.

Free tier, renewable each month: 200 Windows minutes, 100 Linux minutes, 100 Mac minutes,
25 GB storage, 100 GB egress, 2 concurrent builds. Beyond that it is metered and blocked
without a card on file.
