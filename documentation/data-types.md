# Data Types Reference

---

## LiveDJ

**File:** `Types/LiveDJ.cs`

The primary data model, populated by JSON deserialization from the Rolladeck API.

| Property | Type | Description |
|----------|------|-------------|
| `DjName` | `string` | Display name |
| `TwitchUrl` | `string` | Full Twitch URL |
| `Slug` | `string` | URL-safe identifier |
| `World` | `string` | FFXIV world (e.g. "Balmung") |
| `DataCenter` | `string` | Set by API or enriched from `WorldToDcMap` |
| `Region` | `string` | Derived from DataCenter ("NA", "EU", "JP", "OCE") |
| `District` | `string` | Housing district name (e.g. "Goblet") |
| `Ward` | `int` | Ward number |
| `Plot` | `int` | Plot number |
| `Address` | `string` | Pre-formatted address string |
| `VenueName` | `string` | Venue display name |
| `Lifestream` | `string` | Pre-formatted Lifestream command argument |
| `AvatarSmall` | `string` | DJ avatar image URL |
| `DjBannerUrl` | `string` | DJ banner image URL |
| `VenueBannerUrl` | `string` | Venue banner image URL |
| `VenueLogoUrl` | `string` | Venue logo image URL |
| `LocationType` | `string` | "housing", "city-state", or "open-world" |
| `CityState` | `string` | City-state name if `LocationType` is not housing |
| `Zone` | `string` | Zone name for non-housing locations |
| `Coordinates` | `string` | Coordinate string for non-housing locations |
| `ViewerCount` | `int` | Current Twitch viewer count |
| `StreamTitle` | `string` | Current Twitch stream title |
| `DjId` | `string?` | Firestore DJ doc ID (`"dj-{numericId}"`) — used by account sync to match web favorites |
| `VenueId` | `string?` | Firestore venue doc ID (`"venue-{numericId}"`) — used by account sync |

### LiveDJsResponse

Wrapper returned by the API:

| Property | Type | Description |
|----------|------|-------------|
| `GeneratedAt` | `DateTime` | When the response was generated |
| `CacheExpiresAt` | `DateTime` | When the server-side cache expires |
| `Count` | `int` | Number of live DJs |
| `Message` | `string?` | Optional server message |
| `LiveDjs` | `List<LiveDJ>` | The DJ list |

---

## Venue

**File:** `Types/Venue.cs`

Derived from `LiveDJ` data by `LiveDJService.GetLiveVenues()`. Represents a venue independently of any specific DJ.

| Property | Type | Description |
|----------|------|-------------|
| `Name` | `string` | Venue display name |
| `RawAddress` | `string` | Pre-formatted address string |
| `Zone` | `HousingZone?` | Parsed housing zone enum |
| `Ward` | `int` | Ward number |
| `Plot` | `int` | Plot number |
| `Subdivision` | `Subdivision` | Main or Sub |
| `Dj` | `LiveDJ?` | Current performer (null if offline) |

**Derived properties** (proxy to `Dj` when present):
- `IsLive` → `Dj != null`
- `DjName`, `TwitchUrl`, `DataCenter`, `World`
- `VenueLogoUrl`, `VenueBannerUrl`

---

## Enums

**File:** `Types/Enums.cs`

### DjSortMode
```
Random | ViewerCount | Alphabetical | DataCenter | Proximity
```
Used in `Configuration` and `MainWindow` to control card ordering. `Proximity` sorts by distance from the player's current housing plot — falls back to alphabetical when the player is not in a housing area.

### DataCenter
All 11 FFXIV datacenters:
- **NA:** Aether, Primal, Crystal, Dynamis
- **EU:** Chaos, Light
- **JP:** Elemental, Gaia, Mana, Meteor
- **OCE:** Materia

### World
All ~80 FFXIV worlds. Grouped by datacenter in the enum definition for readability.

### HousingZone
| Value | Zone | Territory ID |
|-------|------|-------------|
| `Mist` | Mist | 339 |
| `LavenderBeds` | Lavender Beds | 340 |
| `Goblet` | Goblet | 341 |
| `Shirogane` | Shirogane | 641 |
| `Empyreum` | Empyreum | 979 |

### Subdivision
```
Main (0) | Sub (1)
```

### ResidenceType
```
House | Apartment
```

---

## World Hierarchy (RegionData, RegionLookup, WorldToDcMap)

**Files:** `Types/RegionData.cs`, `Types/RegionLookup.cs`, `Types/WorldToDcMap.cs`

`RegionData` is the single source of truth. It's a nested dictionary:
```
Region (string) → DataCenter (string) → Worlds (List<string>)
```

`RegionLookup` and `WorldToDcMap` derive from it automatically via LINQ:

```csharp
// RegionLookup: DataCenter → Region
// e.g. "Aether" → "NA"

// WorldToDcMap: World → DataCenter
// e.g. "Balmung" → "Crystal"
```

**Adding a new world or datacenter:** Edit `RegionData.cs` only. Both derived maps update automatically.

---

## Configuration

**File:** `Configuration.cs`

Persisted by Dalamud to the plugin config directory. All properties are serialized.

| Property | Type | Default | Description |
|----------|------|---------|-------------|
| `ShowWindowOnLogin` | `bool` | `false` | Auto-open on game launch |
| `ShowViewerCount` | `bool` | `true` | Show Twitch viewer count |
| `UseRolladeckWatchPage` | `bool` | `true` | Open xivrolladeck.com/watch instead of Twitch |
| `NotifyDjLive` | `bool` | `true` | Toast when tracked DJ goes live |
| `NotifyVenueLive` | `bool` | `true` | Toast when tracked venue opens |
| `NotifyCopyAddress` | `bool` | `true` | Toast on address copy |
| `DebugNotifications` | `bool` | `false` | Verbose notification debug logging |
| `EnableAutoRefresh` | `bool` | `true` | Periodic background refresh |
| `AutoRefreshIntervalSeconds` | `int` | `360` | Refresh interval in seconds (60–600); displayed as minutes (1–10) in the UI |
| `SearchTerm` | `string` | `""` | Current search filter — cleared to `""` on every plugin startup, never persisted across sessions |
| `DefaultSortMode` | `DjSortMode` | `Random` | Default sort for DJ tabs |
| `DefaultVenueSortMode` | `DjSortMode` | `Random` | Default sort for venue tabs |
| `SelectedRegion` | `string` | `""` | Active region filter |
| `SelectedDataCenter` | `string` | `""` | Active datacenter filter |
| `SelectedWorld` | `string` | `""` | Active world filter |
| `TrackedDjs` | `List<string>` | `[]` | Tracked DJ keys |
| `TrackedVenues` | `List<string>` | `[]` | Tracked venue keys |
| `SavedDjCache` | `List<LiveDJ>` | `[]` | Offline snapshot of tracked DJs |
| `SavedVenueCache` | `List<Venue>` | `[]` | Offline snapshot of tracked venues |
| `EnableHousingDetection` | `bool` | `true` | Venue detection master toggle |
| `HousingChatMessage` | `bool` | `true` | Print Echo chat line on detection |
| `HousingNotificationExpanded` | `bool` | `true` | Toast starts expanded with banner |
| `HousingCooldownMinutes` | `int` | `30` | Re-notify cooldown per address |
| `AttachToPartyFinder` | `bool` | `true` | Dock plugin beside Party Finder window |
| `CloseWithPartyFinder` | `bool` | `false` | Close when Party Finder closes |
| `PluginToken` | `string?` | `null` | Account sync token (UUID v4); `null` = unlinked |
| `IsLinked` | `bool` | — | Computed: `!string.IsNullOrEmpty(PluginToken)` |
| `EnableAccountLinking` | `bool` | `false` | Beta flag — shows the Account tab in ConfigWindow; toggled via `/rolladeck beta` |
