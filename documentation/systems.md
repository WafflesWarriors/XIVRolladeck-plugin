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

Manages the user's tracked DJs and venues, with offline caching so saved items remain visible even when not live. When the user has linked a xivrolladeck.com account, operates in **sync-aware mode**: favorites are authoritative on the web and kept in sync via the account sync API.

### Keying Strategy (local/unlinked mode)

DJ keys (tried in order):
1. `dj:{DjName}` — most stable
2. `djurl:{TwitchUrl}` — fallback if name missing
3. `djaddr:{Address}` — last resort

Venue key: `venue:{World}|{Name}|{RawAddress}`

All comparisons are **case-insensitive**. Keys are stored in their original case.

When linked, `IsTracked(dj)` also checks `dj.DjId` against the synced Firestore ID list — more reliable than name matching.

### Offline Cache
When a DJ or venue is tracked, a snapshot is written into `SavedDjCache` / `SavedVenueCache` in `Configuration`. On the next launch, these snapshots populate the Saved tabs even before a live refresh completes. On each save, the cache is pruned.

### Key Methods
| Method | Description |
|--------|-------------|
| `ToggleDj(dj)` | Add or remove DJ from tracking; updates cache; calls `syncPluginFavorite` if linked |
| `ToggleVenue(venue)` | Add or remove venue from tracking; updates cache; calls `syncPluginFavorite` if linked |
| `IsTracked(dj)` | Returns true if DJ is tracked (checks Firestore ID when linked, falls back to name key) |
| `IsTracked(venue)` | Returns true if venue is in tracked list |
| `GetTrackedLiveDjs()` | Intersect tracked keys with current live DJ list |
| `GetTrackedLiveVenues()` | Intersect tracked keys with current live venue list |
| `IsVenueTrackedForDj(dj)` | True if the DJ's current venue is in tracked venues |
| `SyncFromWebAsync()` | Fetch web favorites and reconcile with local cache (linked mode only) |
| `SyncFromWebWithStubsAsync()` | Like above but uses enriched response to create offline stubs immediately on first link |

---

## VenueDirectoryService

**File:** `Systems/VenueDirectoryService.cs`

Caches the full Rolladeck venue list and the Firestore parsing rules, and provides address-based venue lookup for `PartyFinderMonitor`.

### Caches

| Cache | TTL | Storage |
|---|---|---|
| Venue list (`_venues`) | 1 hour | In-memory only |
| Parsing rules | 24 hours | `Configuration` (persisted to disk) |

Both are refreshed in `RefreshAsync()`, called once at plugin startup via `Plugin.cs`. The venue TTL is in-memory, so it resets on game restart. The parsing rules TTL is stored in `Configuration.ParsingRulesLastFetched`, so a fresh game session won't re-fetch rules that were loaded less than 24 hours ago.

### Parsing Rules Refresh

`RefreshParsingRulesAsync()` calls `RolladeckClient.GetParsingRulesAsync()` (the `apiParsingRules` Cloud Function) and writes all five rule dictionaries into `Configuration`, then saves. On failure the method returns silently — the plugin falls back to the hardcoded abbreviations in `PartyFinderParser`.

### Exposed Properties

| Property | Type | Description |
|---|---|---|
| `Venues` | `IReadOnlyList<VenueInfo>` | Full venue list |
| `KnownServers` | `IReadOnlyCollection<string>` | Distinct server names from venue list |
| `ServerAbbreviations` | `IReadOnlyDictionary<string, string>` | From `Configuration.CachedServerAbbreviations` |
| `DistrictAbbreviations` | `IReadOnlyDictionary<string, string>` | From `Configuration.CachedDistrictAbbreviations` |
| `DatacenterAbbreviations` | `IReadOnlyDictionary<string, string>` | From `Configuration.CachedDatacenterAbbreviations` |
| `IsLoaded` | `bool` | True once venue list is populated |

### TryMatch

`TryMatch(ParsedPFAddress)` requires all four fields (server + district + ward + plot) to be non-null. Returns the first `VenueInfo` that matches all four, or `null`.

---

## PartyFinderMonitor

**File:** `Systems/PartyFinderMonitor.cs`

Subscribes to `IPartyFinderGui.ReceiveListing`, parses each listing's description for a housing address, and enriches matching listings with Rolladeck venue data.

### Storage

Listings are stored in a `ConcurrentDictionary<ulong, EnrichedPFListing>` keyed by listing ID. The dictionary is updated on every `ReceiveListing` event — existing entries are overwritten, non-venue listings are removed.

### Key Views

| Property | Description |
|---|---|
| `EnrichedListings` | All stored listings |
| `VenueListings` | Deduplicated by `(District, Ward, Plot)` — one card per address; prefers Rolladeck-matched entry |
| `MatchedListings` | Only listings with a Rolladeck venue match |
| `UnknownVenueListings` | Parsed address but no Rolladeck match — candidates for venue submission |

### Reprocess

`Reprocess()` re-runs `TryParse` **and** `TryMatch` on every cached listing's raw description using the current state of `VenueDirectoryService`. Call this after `VenueDirectoryService.RefreshAsync()` completes — it corrects listings received before the parsing rules HTTP response arrived (race condition on startup).

---

## HousingDetector

**File:** `Systems/HousingDetector.cs`

Detects when the player enters a player housing plot and notifies them if a Rolladeck DJ is streaming live there. Also exposes `CurrentPlayerLocation` for proximity sorting in the main window.

### Detection Flow

1. `TerritoryChanged` event sets a retry flag.
2. `OnFrameworkUpdate` polls every frame for up to 5 seconds until `HousingManager.IndoorTerritory` and `LocalPlayer` are both non-null, then fires `CheckCurrentHousing()` once.
3. `CheckCurrentHousing()` reads ward/plot from `HouseId.WardIndex + 1` / `PlotIndex + 1` and district from `TerritoryTypeId`, matches against `LiveDJService.GetLiveDJs()` (housing + world + district + ward + plot), fires toast + optional chat line per match.
4. A per-address cooldown (default 30 min) prevents repeat notifications on re-entry.
5. Re-check also fires on every live data refresh via `OnLiveDataRefreshed` — catches the case where data loads after the player has already entered.

### Proximity Sort

Exposes `CurrentPlayerLocation` (updated every ~1 second):

```csharp
public record PlayerLocation(string World, string DataCenter, string Region, string? District, int? Ward, int? Plot);
```

`MainWindow` uses `ProximityScore()` to rank DJs/venues by how close they are to the player's current position (same plot → same ward → same world → same DC → same region).

See [venue-detection.md](venue-detection.md) for full implementation details.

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
