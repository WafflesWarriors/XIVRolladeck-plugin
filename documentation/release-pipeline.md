# XIVRolladeck Plugin — Release Pipeline

## Overview

The CI/CD pipeline automates building and publishing the plugin whenever a new version is ready. It runs entirely on GitHub Actions inside the **private source repo** and pushes all public-facing output to the **public dist repo** — no manual file uploads needed.

---

## Repos Involved

| Repo | Visibility | Purpose |
|------|------------|---------|
| `github.com/Yodhrin13/XIVRolladeck` | Private | Plugin source code, where you do all development |
| `github.com/XIVRolladeck/XIVRolladeckPlugin` | Public | Distribution only — releases, `repo.json`, `icon.png` |

Users never see the source repo. Everything they interact with comes from the public dist repo.

---

## How It Works

The pipeline is defined in `.github/workflows/release.yml` in the source repo. It triggers automatically when a version tag is pushed to `master`.

### Steps (in order):

1. **Checkout** — pulls the source code
2. **Set up .NET 10** — installs the required SDK
3. **Cache NuGet packages** — speeds up subsequent builds
4. **Extract version** — parses the tag (e.g. `v1.2.0`) into both short (`1.2.0`) and 4-part assembly format (`1.2.0.0`)
5. **Download & install Dalamud** — fetches the latest Dalamud distrib so the build can resolve Dalamud dependencies
6. **Build** — runs `dotnet build --configuration Release`, which produces `bin/x64/Release/XIVRolladeck/latest.zip`
7. **Verify artifact** — confirms the zip actually exists before proceeding
8. **Create release on dist repo** — uses `gh release create` to publish a new GitHub Release on `XIVRolladeck/XIVRolladeckPlugin` with `latest.zip` attached
9. **Update repo.json in dist repo** — bumps `AssemblyVersion` and `LastUpdate` timestamp in `repo.json` on the dist repo via GitHub API, so Dalamud sees the new version immediately

---

## How to Trigger a Release

Make sure all changes are committed and merged to `master` on `Yodhrin13/XIVRolladeck`. Then run:

```bash
git tag v1.2.0
git push origin v1.2.0
```

Replace `v1.2.0` with the actual version. The tag **must** start with `v` or the workflow will not fire.

> **Version format:** Use semantic versioning — `v1.2.0`, `v1.2.1`, `v2.0.0` etc. The pipeline pads it to 4 parts internally (`1.2.0.0`) for the Dalamud assembly version field.

---

## Expected Results

After the tag is pushed, the pipeline runs in roughly 45–60 seconds. When complete:

- A new release appears at `github.com/XIVRolladeck/XIVRolladeckPlugin/releases/tag/v1.2.0` with `latest.zip` attached
- `repo.json` at the root of `XIVRolladeck/XIVRolladeckPlugin` is updated with the new version and timestamp
- Dalamud users who have the custom repo URL added will be notified of the update automatically

### Checking the pipeline run

Go to `github.com/Yodhrin13/XIVRolladeck` → **Actions** → click the latest **Release** workflow run. All steps should show green. The "Create release on dist repo" step will print the release URL as its final output line.

---

## Secrets Required

The pipeline needs one secret configured in the source repo (`Yodhrin13/XIVRolladeck` → Settings → Secrets → Actions):

| Secret | Purpose |
|--------|---------|
| `DIST_TOKEN` | PAT from the `XIVRolladeck` GitHub account with `contents:write` access to `XIVRolladeck/XIVRolladeckPlugin` |

This token is managed by Eggoless. If it expires or needs to be rotated, Eggoless generates a new one from the `XIVRolladeck` account and Yodhrin updates the secret in the source repo settings.

---

## In-Game URL

Users add this address in **Dalamud → Settings → Experimental → Custom Plugin Repositories**:

```
https://plugin.xivrolladeck.com/repo.json
```

---

## If Something Goes Wrong

| Symptom | Likely cause | Fix |
|---------|-------------|-----|
| Workflow doesn't fire | Tag doesn't start with `v`, or pushed to wrong branch | Delete tag, fix, re-tag from master |
| Build step fails | Code won't compile | Fix the code, push a new tag |
| "Create release on dist repo" fails | `DIST_TOKEN` expired or wrong permissions | Eggoless rotates the PAT, Yodhrin updates the secret |
| Release created but no `latest.zip` | Build artifact path mismatch | Check the Verify step output in the Actions log |
| `repo.json` not updated | GitHub API call failed | Check the final step log for curl error output |
