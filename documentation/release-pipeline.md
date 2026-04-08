# XIVRolladeck Plugin — Release Pipeline

## Overview

The CI/CD pipeline automates building and publishing the plugin. It runs entirely on GitHub Actions inside the **private source repo** and pushes all public-facing output to the **public dist repo** — no manual file uploads needed.

Two distribution channels exist:

| Channel | Branch | Dist repo file | Who uses it |
|---|---|---|---|
| **Dev** | `dev` | `repo-dev.json` | Internal testers only |
| **Prod** | `master` | `repo.json` | All public users |

---

## Repos Involved

| Repo | Visibility | Purpose |
|------|------------|---------|
| `github.com/Yodhrin13/XIVRolladeck` | Private | Plugin source code — all development happens here |
| `github.com/XIVRolladeck/XIVRolladeckPlugin` | Public | Distribution only — releases, `repo.json`, `repo-dev.json`, `icon.png` |

Users never see the source repo. Everything they interact with comes from the public dist repo.

---

## Dev Channel

### Intent

The `dev` branch is where all active development happens. It lets contributors commit and test work in-game without shipping anything to the public. Multiple devs can push to `dev`, install the dev build in Dalamud, and verify each other's changes before anything goes out.

### How It Works

Every push to `dev` automatically:
1. Builds the plugin (Release config)
2. Overwrites the `dev-latest` pre-release on the dist repo with the new zip
3. Updates `repo-dev.json` with the current timestamp

There is always exactly one dev release — it gets overwritten on every push. No version bumping needed for dev.

### Tester Setup (one time)

In Dalamud: **Settings → Experimental → Custom Plugin Repositories**, add:

```
https://raw.githubusercontent.com/XIVRolladeck/XIVRolladeckPlugin/main/repo-dev.json
```

Install **"XIV Rolladeck (Dev)"**. Dalamud will pick up new dev builds automatically on its next update check.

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
3. Creates a versioned release on the dist repo (e.g. `v1.2.6`)
4. Updates `repo.json` — public users get the new version on their next Dalamud update check

### How to Ship from Dev to Prod

**Step 1 — Bump the version in `XIVRolladeck.json`** (as part of your PR or a dedicated commit on `dev`):
```json
{
  "AssemblyVersion": "1.2.7.0",
  "TestingAssemblyVersion": "1.2.7.0"
}
```

**Step 2 — Open a PR from `dev` → `master`** on GitHub. Have at least one other person review/test the dev build before merging.

**Step 3 — Merge the PR.** The prod CI fires automatically. Within ~3 minutes:
- A new versioned release appears on the dist repo with `latest.zip` attached
- `repo.json` is updated with the new version and timestamp
- Public users receive the update on their next Dalamud check

### Checking the Pipeline Run

Go to `github.com/Yodhrin13/XIVRolladeck` → **Actions** → click the latest **Release** workflow run. All steps should show green. The "Create release on dist repo" step prints the release URL as its final output line.

### Version Numbering

Version lives in `XIVRolladeck.json` as `AssemblyVersion` (4-part: `major.minor.patch.0`). Always bump `TestingAssemblyVersion` to match.

| Change type | Example |
|---|---|
| Bug fix / small improvement | `1.2.6.0` → `1.2.7.0` |
| New feature | `1.2.6.0` → `1.3.0.0` |
| Breaking / major rework | `1.2.6.0` → `2.0.0.0` |

---

## Dist Repo Structure (`XIVRolladeck/XIVRolladeckPlugin`)

```
repo.json          ← prod channel manifest (updated by master CI)
repo-dev.json      ← dev channel manifest  (updated by dev CI)
icon.png           ← plugin icon
releases/
  latest/          ← GitHub "latest" release — always the newest prod build
  dev-latest/      ← always the newest dev build (pre-release, overwritten each push)
```

---

## User-Facing URLs

| Channel | URL |
|---|---|
| **Prod** | `https://plugin.xivrolladeck.com/repo.json` |
| **Dev (testers only)** | `https://raw.githubusercontent.com/XIVRolladeck/XIVRolladeckPlugin/main/repo-dev.json` |

---

## CI Files (source repo)

| File | Trigger | Purpose |
|---|---|---|
| `.github/workflows/release.yml` | Push to `master` | Prod release |
| `.github/workflows/release-dev.yml` | Push to `dev` | Dev release |

---

## Secrets Required

The pipeline needs one secret configured in the source repo (`Yodhrin13/XIVRolladeck` → Settings → Secrets → Actions):

| Secret | Purpose |
|--------|---------|
| `DIST_TOKEN` | PAT from the `XIVRolladeck` GitHub account with `contents:write` access to `XIVRolladeck/XIVRolladeckPlugin` |

This token is managed by Eggoless. If it expires or needs to be rotated, Eggoless generates a new one from the `XIVRolladeck` account and Yodhrin updates the secret in the source repo settings.

---

## If Something Goes Wrong

| Symptom | Likely cause | Fix |
|---------|-------------|-----|
| Prod CI didn't fire after merge | Merge didn't land on `master`, or Actions are paused | Check the Actions tab on the source repo |
| Dev CI didn't fire after push | Push wasn't to `dev` branch | Confirm branch name and check Actions tab |
| Build step fails | Code won't compile | Fix the code, push to the relevant branch |
| "Create release on dist repo" fails | `DIST_TOKEN` expired or wrong permissions | Eggoless rotates the PAT, Yodhrin updates the secret |
| Release created but no `latest.zip` | Build artifact path mismatch | Check the Verify step output in the Actions log |
| `repo.json` not updated | GitHub API call failed | Check the final step log for curl error output |
