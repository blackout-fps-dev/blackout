# Building the APK without Unity Cloud

Unity Cloud Build is locked: the DevOps free allowance (200 compute minutes) is used up and
Unity locks the service until the plan is upgraded. These are the free ways around it.

Unity no longer activates **Personal** licences from an `.alf`/`.ulf` file (the manual page says
"Unity no longer supports manual activation of Personal licenses"), so the old GameCI route is
dead. What works in 2026 is Unity's own licensing client, straight from the command line:

```
Unity.Licensing.Client --activate-all --include-personal --username <email> --password <password>
```

It only needs the Unity account email and password. No PC, no licence file.

## Option A - GitHub Actions (2,000 free private-repo minutes a month)

Needs: a repository secret pair, and the workflow file. GitHub only accepts a workflow file from
a token with the `workflow` scope, which is why this repo cannot push it directly.

From a phone browser, signed in as the repo owner:
1. github.com/Sostawy/football3d -> Add file -> Create new file
2. Name it `.github/workflows/android.yml`, paste `ci/github-actions-android.yml`, commit.
3. Settings -> Secrets and variables -> Actions -> New repository secret, twice:
   `UNITY_EMAIL` = the Unity account email, `UNITY_PASSWORD` = its password.
4. Any push to `fps` (or the Run workflow button) builds the APK and keeps it as an artifact.

## Option B - CircleCI (no workflow scope needed)

`.circleci/config.yml` is already in the repo and can be pushed by a normal token.
1. circleci.com -> sign in with GitHub -> Set up project -> choose `football3d`.
2. Project Settings -> Environment Variables: `UNITY_EMAIL`, `UNITY_PASSWORD`.
3. Start a pipeline. The APK lands in the job's Artifacts tab.

Both use the same image, `unityci/editor:ubuntu-6000.3.30f1-android-4`, which matches
`ProjectSettings/ProjectVersion.txt`, and the same entry point: `BuildScript.BuildAndroid`.
