# Core Systems

## LiveDJService

**File:** `API/LiveDJService.cs`

The primary data layer. Wraps `RolladeckClient`, enriches API responses, and exposes filtered data to the rest of the plugin.

### State
| Property | Type | Description |
|----------|------|-------------|
| `CurrentDJs` | `List<LiveDJ>` | Enriched, filtered live DJ list |
| `LastUpdated` | `DateTime` | When the last successful fetch completed |
| `CacheExpiresAt` | `DateTime` | Server-reported cache expiry |
| `IsRefreshing` | `bool` | True during an in-flight HTTP request |
| `LastError` | `string?` | Last error message, if any |
| `CanManualRefresh` | `bool` | False within 180s of last manual refresh |

### Key Methods

**`RefreshAsync(isManual)`**
The main fetch method. Steps:
1. Calls `RolladeckClient.GetLiveDJsAsync()`
2. For each DJ, fills `DataCenter` if missing (via `WorldToDcMap`) and derives `Region`
3. Filters out entries with a blank `Address`
4. Updates `CurrentDJs`, `LastUpdated`, `CacheExpiresAt`

**`GetLiveVenues()`**
Derives a `List<Venue>` from the current DJ list by grouping DJs by `VenueName + RawAddress`. Used by the Live Venues tab and `NotificationManager`.

### Notes
- No retry logic — failures are logged and surface as `LastError`
- `RolladeckClient` is a thin wrapper; all caching and state lives here

---

## RefreshController

**File:** `Systems/RefreshController.cs`

Owns the periodic refresh cycle. Hooks into Dalamud's framework Update event (called every frame) and triggers `LiveDJService.RefreshAsync()` on a configurable interval.

### Flow per frame
```
OnFrameworkUpdate()
  └── if DateTime.Now >= _nextRefresh && !_isRefreshing
        └── PerformRefresh()
              ├── LiveDJService.RefreshAsync()
              ├── NotificationManager.ProcessLiveState(allDjs, allVenues)
              ├── Apply filters → CurrentDJs, CurrentVenues
              └── Fire OnDataUpdated
```

### Key Points
- `NotificationManager` receives the **unfiltered** list — display filters should not affect who gets notified
- `ForceRefresh()` sets `_nextRefresh = DateTime.Now` to trigger on the next frame
- The refresh interval comes from `Configuration.AutoRefreshIntervalSeconds`
- Exceptions are caught via `ContinueWith(OnlyOnFaulted)` — they log but never propagate to the game

---

## FavoritesManager

**File:** `Systems/FavoritesManager.cs`

Manages the user's tracked DJs and venues, with offline caching so saved items remain visible even when not live.

### Keying Strategy

DJ keys (tried in order):
1. `dj:{DjName}` — most stable
2. `djurl:{TwitchUrl}` — fallback if name missing
3. `djaddr:{Address}` — last resort

Venue key: `venue:{World}|{Name}|{RawAddress}`

All comparisons are **case-insensitive**. Keys are stored in their original case.

### Offline Cache
When a DJ or venue is tracked, a snapshot is written into `SavedDjCache` / `SavedVenueCache` in `Configuration`. On the next launch, these snapshots populate the Saved tabs even before a live refresh completes.

On each save, the cache is pruned — entries whose keys are no longer tracked are removed.

### Key Methods
| Method | Description |
|--------|-------------|
| `ToggleDj(dj)` | Add or remove DJ from tracking; updates cache |
| `ToggleVenue(venue)` | Add or remove venue from tracking; updates cache |
| `IsTracked(dj)` | Returns true if DJ is in tracked list |
| `IsTracked(venue)` | Returns true if venue is in tracked list |
| `GetTrackedLiveDjs()` | Intersect tracked keys with current live DJ list |
| `GetTrackedLiveVenues()` | Intersect tracked keys with current live venue list |
| `IsVenueTrackedForDj(dj)` | True if the DJ's current venue is in tracked venues |

---

## NotificationManager

**File:** `Systems/NotificationManager.cs`

Emits Dalamud info notifications when tracked DJs or venues transition from offline to live.

### De-duplication
Two sets prevent spam:
- `_liveTrackedDjKeys` / `_liveTrackedVenueKeys` — what is **currently** live
- `_liveNotificationKeys` — what has **already been notified** this session

A notification fires only when:
1. An item is in the new live set but **was not** in the previous live set (offline→live transition)
2. The item has **not** been notified yet this session

### Key Methods
| Method | Description |
|--------|-------------|
| `ProcessLiveState(liveDjs, liveVenues)` | Call on every refresh with the full unfiltered lists |
| `SendTestNotification()` | Debug: sends a test toast |
| `DebugSimulateDjLive(dj)` | Debug: simulates a DJ going live |
| `DebugSimulateVenueLive(venue)` | Debug: simulates a venue going live |

---

## ImageCacheService

**File:** `Systems/ImageCacheService.cs`

Async image loader with two-tier caching: in-memory and on-disk.

### Cache Tiers
1. **In-memory:** `ConcurrentDictionary<string, ISharedImmediateTexture?>` — fast path for already-loaded images
2. **On-disk:** `ConfigDirectory/images/{sha256_of_url}.png` — avoids re-downloading on restart

A `.url` sidecar file stores the original URL. If the URL changes (e.g. avatar update), the cached file is re-downloaded.

### Key Methods

**`QueueLoad(url, key)`**
Fire-and-forget. Call this during a render frame; the texture will be available in a subsequent frame.
- Skips if already in memory
- Skips if a load is already pending for this key
- Downloads to disk if file is missing or URL has changed
- Caches `null` on failure (prevents endless retry within a session)

**`GetCached(key)`**
Returns the cached texture or `null`. Always call `QueueLoad` first.

**`GetFallbackBanner()`**
Returns the hardcoded Rolladeck banner PNG from the config directory. Used when a venue has no banner image.

### Key Design Choice
URLs are SHA256-hashed to generate filenames. This avoids Windows `MAX_PATH` issues with long CDN URLs and removes the need to sanitize special characters.
