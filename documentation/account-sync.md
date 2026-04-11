# Account Sync

## Overview

Players can optionally link their xivrolladeck.com account to the plugin. When linked, the plugin reads the user's web favorites instead of (or in addition to) the local config. When not linked, the plugin continues to work exactly as it does today — local saves only.

> **Beta status:** The Account tab is hidden by default. Type `/rolladeck beta` in any chat channel to enable it. See `documentation/beta-flags.md` for the full pattern.

Multiple game installs on the same web account are fully supported. Each install gets its own token; all point to the same favorites list and stay in sync automatically.

---

## User Experience

### Linking

1. On the website, go to **Dashboard → Settings** and click **Link Plugin**.
   - A 6-character alphanumeric code is generated with a 15-minute countdown.
2. In the plugin, open **Settings → Account**.
   - Enter the 6-char code.
   - Optionally edit the **Label** for this install (auto-filled from your character name if logged in).
   - Click **Link Account**.
3. On success, the Account tab shows **✓ Linked to XIVRollaDeck.com** and pulls your web favorites immediately (with offline stubs so the Saved tab populates right away).

### While Linked

- **Saved DJs** and **Saved Venues** tabs are relabelled **Fav DJs** and **Fav Venues**.
- Starring or unstarring any DJ or venue updates your web account in real time (fire-and-forget call to `syncPluginFavorite`).
- Favorites also sync from the web on every background refresh.
- **Sync Now** button pulls the latest favorites immediately.
- **Last synced** shows how long ago the last sync completed.

### Unlinking

- **Unlink This Install** in the Account tab removes the token from your web account and clears it from local config. Your web favorites are untouched — only this plugin install is de-registered. The button requires holding **Ctrl** to click — this prevents accidental unlinking.
- From the web dashboard: **Settings → Linked Installs → Unlink** removes any listed install.

---

## Config Fields

In `Configuration.cs`:

```csharp
public string? PluginToken { get; set; } = null;
public bool IsLinked => !string.IsNullOrEmpty(PluginToken);
```

`PluginToken` is a UUID v4 stored in the `plugin-tokens` Firestore collection server-side, and persisted in Dalamud's plugin config JSON locally. Sent as the `X-Plugin-Token` HTTP header on all sync requests.

---

## Sync Behavior (FavoritesManager)

**Startup sync (`SyncFromWebAsync`):**
1. Calls `getPluginFavorites` — returns list of Firestore doc IDs (`dj-{id}`, `venue-{id}`).
2. Matches against `DjId`/`VenueId` fields on live DJ data to populate `SavedDjCache`/`SavedVenueCache`.
3. `IsTracked()` checks `dj.DjId` against the synced list (falls back to name key for locally-saved items without a Firestore ID).

**Enriched sync at link time (`SyncFromWebWithStubsAsync`):**
- Uses `getPluginFavorites?enriched=true` — returns full DJ/venue name and image data.
- Creates offline `SavedDjCache`/`SavedVenueCache` stubs so the Saved tab immediately shows "here's your list" even before a live refresh.

**On star toggle (when linked):**
- Calls `SyncFavoriteAsync(token, id, add)` — fire-and-forget (no await on the call site).
- Continues updating local cache as an offline snapshot.

**Periodic sync:**
- On every background refresh, if linked and more than 5 minutes since last sync (`FavoritesSyncCooldown = TimeSpan.FromMinutes(5)` in `Plugin.cs`), `SyncFromWebAsync` runs automatically.

---

## Cloud Functions

| Function | Type | Auth | Purpose |
|---|---|---|---|
| `generatePluginLinkCode` | onCall | Firebase user (required) | Generate 6-char link code, write to user doc with 15-min expiry |
| `exchangePluginLinkCode` | onRequest (POST) | None — code is the credential | Validate code → create `plugin-tokens` doc → return token |
| `getPluginFavorites` | onRequest (GET) | `X-Plugin-Token` header | Return `{ djs: ["dj-id",...], venues: ["venue-id",...] }` (enriched version includes name+image) |
| `syncPluginFavorite` | onRequest (POST) | `X-Plugin-Token` header | Add or remove one favorite by Firestore doc ID |
| `unlinkPlugin` | onCall | Firebase user (required) | Web dashboard: delete specific `plugin-tokens` doc |
| `unlinkPluginByToken` | onRequest (POST) | `X-Plugin-Token` header | Plugin-side unlink: delete the calling token's own doc |

All plugin HTTP endpoints validate via `X-Plugin-Token` → query `plugin-tokens` → get `userId` before any data access.

---

## Firestore Schema

### `users/{userId}` — two transient link-handshake fields

```
linkCode:        string | null   (6-char alphanumeric, cleared after exchange)
linkCodeExpires: timestamp | null
```

### `plugin-tokens/{tokenId}`

```
token:         "uuid-v4"
userId:        "firebase-uid"
instanceLabel: "Main Account"   (auto-filled from LocalPlayer.Name, or user-typed)
linkedAt:      timestamp
lastUsed:      timestamp        (updated on each sync call)
```

### Firestore security rules

```js
match /plugin-tokens/{tokenId} {
  allow read: if request.auth != null && resource.data.userId == request.auth.uid;
  allow write: if false;  // CF only
}
```

---

## ID Mapping

The plugin and website use different identity schemes locally. The API bridges them:

| Side | DJ key | Venue key |
|---|---|---|
| Plugin (local, unlinked) | `dj:dj huntress` (normalized name) | `venue:faerie\|neo eden\|...` |
| Web / account sync | `dj-1769141951305` (Firestore doc ID) | `venue-1769732219724` |

`apiLiveDjs` Cloud Function returns `djId` (`"dj-" + data.djId`) and `venueId` on every DJ in the live response. `LiveDJ.cs` holds both as `DjId` and `VenueId`. This is what `FavoritesManager` uses to match the web favorites list against the live DJ data.

---

## Key Files

| File | Role |
|------|------|
| `Configuration.cs` | `PluginToken`, `IsLinked` |
| `API/RolladeckClient.cs` | `ExchangeLinkCodeAsync`, `GetFavoritesAsync`, `SyncFavoriteAsync`, `UnlinkAsync` |
| `Systems/FavoritesManager.cs` | `SyncFromWebAsync`, `SyncFromWebWithStubsAsync`, sync-aware `ToggleDj`/`ToggleVenue`/`IsTracked` |
| `UI/ConfigWindow.cs` | Account tab — `DrawAccountTab`, `DrawLinkedState`, `DrawUnlinkedState`, `DoLinkAsync`, `DoUnlinkAsync`, `DoSyncNowAsync` |
| `Plugin.cs` | Startup `SyncFromWebAsync` call; periodic sync gate (`FavoritesSyncCooldown`) |
| `Types/LiveDJ.cs` | `DjId`, `VenueId` fields |

---

## Security Notes

- Link codes are 6-char alphanumeric, expire in 15 minutes, single-use (cleared after exchange).
- Plugin tokens are UUID v4, revocable per-install from the web dashboard.
- All sync endpoints validate `X-Plugin-Token` before any data access.
- DJ and venue IDs are already fully public — no additional exposure risk.
