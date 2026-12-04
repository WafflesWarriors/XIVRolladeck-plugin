# XIVRolladeck Plugin — Release Pipeline

## Overview

The CI/CD pipeline automates building and publishing the plugin. It runs entirely on GitHub Actions inside a single repo, **`WafflesWarriors/XIVRolladeck-plugin`**, which holds the source, the releases and the plugin manifests — no separate distribution repo, no personal access token, and no manual file uploads.

> **History:** this used to be two repos — a private source repo (`Yodhrin13/XIVRolladeck`) and a public distribution repo (`XIVRolladeck/XIVRolladeckPlugin`). The source repo was transferred to `WafflesWarriors/XIVRolladeck-plugin` and the old distribution repo is archived (read-only), so everything now lives in one place. Old `Yodhrin13/XIVRolladeck` URLs redirect to the new repo.

Two distribution channels exist:

| Channel | Branch | Manifest file | Who uses it |
|---|---|---|---|
| **Dev** | `dev` | `repo-dev.json` | Internal testers only |
| **Prod** | `master` | `repo.json` | All public users |

---

## Repo

| Repo | Visibility | Purpose |
|------|------------|---------|
| `github.com/WafflesWarriors/XIVRolladeck-plugin` | Public | Source code, GitHub Releases (`latest.zip`), `repo.json`, `repo-dev.json`, `icon.png` |

Default branch is `master`. Because the repo is public, never commit secrets, local settings or personal paths.

---

## Dev Channel

### Intent

The `dev` branch is where all active development happens. It lets contributors commit and test work in-game without shipping anything to the public. Multiple devs can push to `dev`, install the dev build in Dalamud, and verify each other's changes before anything goes out.

### How It Works

Every push to `dev` automatically:
1. Builds the plugin (Release config)
2. Replaces the `dev-latest` pre-release with the new zip (the old tag is deleted too, so the new tag points at the commit that was just built)
3. Commits an updated `LastUpdate` timestamp to `repo-dev.json` **on the `dev` branch** (message ends in `[skip ci]`, so it doesn't re-trigger the workflow)

There is always exactly one dev release — it gets overwritten on every push. No version bumping needed for dev.

Dev builds never touch `master`; the dev manifest is read from the `dev` branch.

### Tester Setup (one time)

In Dalamud: **Settings → Experimental → Custom Plugin Repositories**, add:

```
https://raw.githubusercontent.com/WafflesWarriors/XIVRolladeck-plugin/dev/repo-dev.json
```

Install **"XIV Rolladeck (Dev)"**. Dalamud will pick up new dev builds automatically on its next update check.

> Testers who added the old URL (`.../XIVRolladeck/XIVRolladeckPlugin/main/repo-dev.json`) need to replace it with the one above — the old repo is archived and no longer updated.

### Day-to-Day Dev Workflow

```bash
# Start new work
git checkout dev
git pull origin dev
git checkout -b feature/my-feature

# Do your work, then merge back to dev
git checkout dev
git merge feature/my-feature
git push origin dev
# ↑ CI triggers automatically — testers get the build within ~3 minutes
```

---

## Prod Release

### How It Works

Every push to `master` automatically:
1. Reads `AssemblyVersion` from `XIVRolladeck.json` (e.g. `1.2.6.0`)
2. Builds the plugin (Release config)
3. Creates a versioned GitHub Release in this repo (e.g. `v1.2.6`) with `latest.zip` attached. If the release already exists and has `latest.zip`, it is left alone; if it exists without the zip, the zip is attached
4. Updates `repo.json` (`AssemblyVersion` and `LastUpdate`) and commits it back to `master` (message ends in `[skip ci]`)

`plugin.xivrolladeck.com` is served from this repo via GitHub Pages (see the `CNAME` file at the repo root), so step 4 is what publishes the new version: public users get it on their next Dalamud update check. GitHub Pages must be configured to deploy from the `master` branch, repo root.

### How to Ship from Dev to Prod

**Step 1 — Bump the version** in **both** `XIVRolladeck.json` and `XIVRolladeck.csproj` (as part of your PR or a dedicated commit on `dev`):
```json
{
  "AssemblyVersion": "1.2.7.0",
  "TestingAssemblyVersion": "1.2.7.0"
}
```
```xml
<Version>1.2.7</Version>
```
Do **not** edit `repo.json` by hand — CI rewrites its version and timestamp.

**Step 2 — Open a PR from `dev` → `master`** on GitHub. Have at least one other person review/test the dev build before merging.

**Step 3 — Merge the PR.** The prod CI fires automatically. Within ~3 minutes:
- A new versioned release appears on the Releases page with `latest.zip` attached
- `repo.json` is updated on `master` with the new version and timestamp
- Public users receive the update on their next Dalamud check

### Checking the Pipeline Run

Go to `github.com/WafflesWarriors/XIVRolladeck-plugin` → **Actions** → click the latest **Release** workflow run. All steps should show green. Then confirm the live manifest picked it up:

```bash
curl -s https://plugin.xivrolladeck.com/repo.json | grep AssemblyVersion
```

### Version Numbering

Version lives in `XIVRolladeck.json` as `AssemblyVersion` (4-part: `major.minor.patch.0`) and in `XIVRolladeck.csproj` as `<Version>` (3-part). Always bump `TestingAssemblyVersion` to match.

| Change type | Example |
|---|---|
| Bug fix / small improvement | `1.2.6.0` → `1.2.7.0` |
| New feature | `1.2.6.0` → `1.3.0.0` |
| Breaking / major rework | `1.2.6.0` → `2.0.0.0` |

---

## Repo Structure (release-related files)

```
.github/workflows/
  release.yml      ← prod pipeline (push to master)
  release-dev.yml  ← dev pipeline  (push to dev)
repo.json          ← prod channel manifest (version + timestamp updated by master CI)
repo-dev.json      ← dev channel manifest  (timestamp updated by dev CI, on the dev branch)
XIVRolladeck.json  ← plugin manifest; AssemblyVersion here drives the release tag
icon.png           ← plugin icon
CNAME              ← maps plugin.xivrolladeck.com to GitHub Pages
```

GitHub Releases hold the build artifacts:
- `vX.Y.Z` — one per prod release; the "latest" release is always the newest prod build
- `dev-latest` — pre-release, replaced on every push to `dev`

---

## User-Facing URLs

| Channel | URL |
|---|---|
| **Prod** | `https://plugin.xivrolladeck.com/repo.json` |
| **Dev (testers only)** | `https://raw.githubusercontent.com/WafflesWarriors/XIVRolladeck-plugin/dev/repo-dev.json` |

---

## CI Files

| File | Trigger | Purpose |
|---|---|---|
| `.github/workflows/release.yml` | Push to `master` | Prod release |
| `.github/workflows/release-dev.yml` | Push to `dev` | Dev release |

---

## Secrets and Permissions

No secrets are required. Both workflows use the built-in `GITHUB_TOKEN`, which needs:

- **`contents: write`** — already declared in each workflow's `permissions` block. It covers creating releases and committing the manifest back.
- **Direct pushes allowed on `master` and `dev`** for `github-actions[bot]`. If branch protection requires pull requests on `master`, the "Update repo.json" step can't push; allow the bot to bypass, or the manifest will not update.
- **Settings → Actions → General → Workflow permissions** set to *Read and write permissions* (otherwise the `permissions` block in the workflow can be capped by the repo default).

The former `DIST_TOKEN` secret (a PAT for the old distribution repo) is no longer used and can be deleted.

---

## If Something Goes Wrong

| Symptom | Likely cause | Fix |
|---------|-------------|-----|
| Prod CI didn't fire after merge | Merge didn't land on `master`, or Actions are paused | Check the Actions tab |
| Dev CI didn't fire after push | Push wasn't to `dev` branch | Confirm branch name and check Actions tab |
| Build step fails | Code won't compile | Fix the code, push to the relevant branch |
| "Create release" fails with a permissions error | Workflow token is read-only | Set Workflow permissions to *Read and write* in repo Settings → Actions |
| Release created but no `latest.zip` | Build artifact path mismatch | Check the Verify step output in the Actions log |
| `releases/latest/download/latest.zip` returns 404 | The latest release has no `latest.zip` asset (e.g. a release made without an artifact) | Push to `master` — the Release workflow attaches the zip to an existing release that lacks it — or attach the zip by hand on the Releases page |
| "Update repo.json" fails on `git push` | Branch protection blocks the bot, or `master` moved during the run | Allow the Actions bot to bypass protection; re-run the job |
| Release exists but `plugin.xivrolladeck.com/repo.json` shows the old version | The `repo.json` commit didn't land, or Pages hasn't redeployed | Check the "Update repo.json" step and the Pages deployment in the Actions tab |
| Users see the new version but get an old build | `latest.zip` on the latest release is stale | Check the `latest` release assets on the Releases page |
