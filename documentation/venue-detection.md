# Venue Detection

## Overview

When a player enters an indoor housing instance, the plugin detects the ward/plot address, cross-references it against the live Rolladeck API, and notifies them if a DJ is streaming live there.

Detection also re-runs on every live data refresh — so if a DJ goes live while the player is already inside their house, or if data hadn't loaded yet when they first entered, the notification still fires.

All five housing districts verified in-game: Mist, Lavender Beds, Goblet, Shirogane, Empyreum.

---

## User Experience

**On entering a house (or on data refresh while inside) where a DJ is live:**

- **Toast notification** — starts expanded, clickable anywhere to open the watch page
  - Title: `{DjName} is live at {VenueName}!`
  - Content: `{viewerCount} viewers`
  - Thumbnail: DJ banner image rendered at full notification width (loads async from cache; falls back to avatar)
  - Minimized text (when collapsed): `{DjName} — {VenueName}`
- **Chat line** (Echo channel, optional):
  ```
  [XIV Rolladeck] DJ Huntress is live at Neo Eden! ► https://xivrolladeck.com/?watch=dj_huntress
  ```
- **Cooldown:** configurable, default 30 minutes per address. Prevents repeat notifications on re-entry.

---

## Config Options

Located in **Settings → General → Venue Detection**.

| Setting | Default | Description |
|---------|---------|-------------|
| `EnableHousingDetection` | `true` | Master toggle |
| `HousingChatMessage` | `true` | Also print a chat line with watch link |
| `HousingNotificationExpanded` | `true` | Toast starts expanded; uncheck to start collapsed |
| `HousingCooldownMinutes` | `30` | Minutes before re-notifying the same address |

---

## Commands

All three plugin commands support the `config` subcommand:

```
/rolladeck config
/xivrolladeck config
/rdk config
```

---

## Files

| File | Role |
|------|------|
| `Systems/HousingDetector.cs` | All detection logic — reads HousingManager, matches DJs, fires notifications, handles retry/cooldown |
| `Configuration.cs` | Four config fields (see table above) |
| `API/LiveDJService.cs` | Debug fake DJ support (`SetDebugFakeDJ`, `HasDebugFakeDJ`) |
| `Systems/RefreshController.cs` | `OnDataUpdated` event that triggers `HousingDetector.OnLiveDataRefreshed()` |
| `Plugin.cs` | Wires `_refresh.OnDataUpdated += _housingDetector.OnLiveDataRefreshed` |
| `UI/ConfigWindow.cs` | "Venue Detection" section (General tab) + debug tooling (Debug tab) |
| `UI/MainWindow.cs` | `ProximityScore()` helpers + `ZoneToDistrict()` + `Proximity` case in `ApplySort`/`ApplyVenueSort` |

---

## Implementation Details

### HousingManager Struct Access

**Namespace:** `FFXIVClientStructs.FFXIV.Client.Game`

```csharp
var hm      = HousingManager.Instance();   // null when not in a housing zone
var indoor  = hm->IndoorTerritory;         // null when not inside a house
var houseId = indoor->HouseId;

var apiWard    = houseId.WardIndex + 1;        // 0-indexed → 1-indexed
var apiPlot    = houseId.PlotIndex + 1;        // 0-indexed → 1-indexed
var territoryId = houseId.TerritoryTypeId;     // outdoor district territory type ID
```

**District mapping (all verified in-game):**

| TerritoryTypeId | District |
|-----------------|----------|
| 339 | Mist |
| 340 | Lavender Beds |
| 341 | Goblet |
| 641 | Shirogane |
| 979 | Empyreum |

**World + DC:** `IClientState.LocalPlayer?.CurrentWorld.Value` — `.Name` for world, `.DataCenter.Value.Name` for DC. `LocalPlayer` is CS0618 obsolete; suppressed with `#pragma warning disable CS0618`.

### Detection Timing

`TerritoryChanged` sets a retry flag. `OnFrameworkUpdate` polls every frame for up to 5 seconds until both `IndoorTerritory` and `LocalPlayer` are non-null, then fires the check once. This handles the delay between the territory event and the game fully loading the housing instance.

### Match Logic

```csharp
_service.GetLiveDJs().Where(dj =>
    dj.LocationType == "housing" &&
    string.Equals(dj.World,    playerWorld,   StringComparison.OrdinalIgnoreCase) &&
    string.Equals(dj.District, districtName,  StringComparison.OrdinalIgnoreCase) &&
    dj.Ward == apiWard &&
    dj.Plot == apiPlot)
```

`LiveDJ.Ward` and `LiveDJ.Plot` are `int?` — direct integer comparison.

### Re-check on Data Refresh

`Plugin.cs` subscribes `_refresh.OnDataUpdated += _housingDetector.OnLiveDataRefreshed`. On every API refresh, if the player is currently in housing and both `IndoorTerritory` and `LocalPlayer` are ready, `CheckCurrentHousing()` runs again. The cooldown prevents duplicate notifications.

### Notification API Notes

- `Notification.OnClick` does not exist. Use the `IActiveNotification.Click` event on the return value of `AddNotification()`.
- `Notification.Minimized = false` starts the toast expanded. `true` starts it collapsed.
- `Notification.MinimizedText` is the separate string shown when the notification is collapsed.
- Banner thumbnail is rendered via `IActiveNotification.DrawActions` (fires every frame while the notification is open — async image loading works naturally).

---

## Debug Tools

Located in **Settings → Debug → Venue Detection**.

| Tool | Description |
|------|-------------|
| **IN HOUSING / Not in housing** | Live readout of HousingManager state — DC, world, ward, plot, territory ID, district name, address key, cooldown status |
| **Inject Debug DJ Here** | Creates a fake `LiveDJ` at the current address. Enabled only when standing in a housing plot. Flows through `GetLiveDJs()` / `GetLiveVenues()` — appears in the main window immediately. |
| **Remove Debug DJ** | Removes the fake DJ and updates the display |
| **Force Venue Check** | Runs detection immediately without waiting for a territory change |
| **Reset Venue Detection Cooldown** | Clears all cooldowns so the next check notifies again |

The fake DJ uses the Rolladeck logo as its banner thumbnail.

---

---

## Proximity Sort

`HousingDetector` also exposes a `CurrentPlayerLocation` property that powers the **"Nearest to me"** sort mode in the main window.

### Property

```csharp
public PlayerLocation? CurrentPlayerLocation { get; private set; }

public record PlayerLocation(
    string  World,
    string  DataCenter,
    string  Region,
    string? District,   // null when not inside a house
    int?    Ward,
    int?    Plot);
```

Updated every ~1 second in `OnFrameworkUpdate` via `RefreshPlayerLocation()`. World/DC/Region are always populated when a player is logged in. District/Ward/Plot are only non-null when `HousingManager.IndoorTerritory` is active (player is inside a house).

### Scoring

`MainWindow.cs` scores each DJ/Venue against `CurrentPlayerLocation` using `ProximityScore()`:

| Score | Condition |
|-------|-----------|
| 0 | Same world + district + ward + plot (exact — you're there) |
| 1 | Same world + district + ward (different plot) |
| 2 | Same world + district (different ward) |
| 3 | Same world/server |
| 4 | Same datacenter |
| 5 | Same region |
| 6 | Different region, or location unknown |

Lists are sorted ascending by score, then alphabetically as a tiebreaker. Works without housing — even from a non-housing zone the list ranks by server → DC → region. The option appears in all four sort dropdowns (Live DJs, Open Venues, Saved DJs, Saved Venues) and as a default sort option in Settings → Filters.

### Region Mapping

```csharp
private static string GetRegionFromDC(string dc) => dc switch
{
    "Aether" or "Primal" or "Crystal" or "Dynamis" => "NA",
    "Chaos"  or "Light"                             => "EU",
    "Elemental" or "Gaia" or "Mana" or "Meteor"    => "JP",
    "Materia"                                       => "OC",
    _                                               => ""
};
```

---

## API

Uses the existing `/api/live` endpoint — no new endpoint. Fields consumed per DJ:

`locationType`, `world`, `district`, `ward` (int), `plot` (int), `djName`, `twitchUrl`, `venueName`, `djBannerUrl`, `avatarSmall`, `viewerCount`

Watch link: `https://xivrolladeck.com/?watch={twitchUsername}`
