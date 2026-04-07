# Venue Detection Feature — As Built (2026-04-07)

## Overview

When a player enters an indoor housing instance, the plugin detects the ward/plot address, cross-references it against the live Rolladeck API data, and notifies the player if any DJ is streaming live there.

**Status: Built and verified working in-game.**

---

## User Experience

**On entering a house where a DJ is live:**

- **Toast (Dalamud notification):** Clickable. Opens `https://xivrolladeck.com/?watch={twitchUsername}`.
  - Title: `{DjName} is live at {VenueName}!`
  - Content: `{viewerCount} viewers`
  - DrawActions: DJ banner thumbnail (full-width, loads async from cache)
  - Entire notification is clickable → opens watch page

- **Chat line (one per matching DJ, Echo channel):**
  ```
  [XIV Rolladeck] DJ Huntress is live at Neo Eden! ► https://xivrolladeck.com/?watch=dj_huntress
  ```

- **Cooldown:** 30 minutes per unique address key (configurable). Prevents spam on re-entry.

---

## Files Changed

| File | Change |
|------|--------|
| `Configuration.cs` | Added `EnableHousingDetection`, `HousingChatMessage`, `HousingCooldownMinutes` |
| `Systems/HousingDetector.cs` | **New** — all venue detection logic |
| `API/LiveDJService.cs` | Added debug fake DJ support (`SetDebugFakeDJ`, `HasDebugFakeDJ`) |
| `Systems/RefreshController.cs` | Added `SetDebugFakeDJ()`, `HasDebugFakeDJ`, `ReprocessCurrentData()` |
| `Plugin.cs` | Injected `IChatGui`, `IClientState`; instantiated `HousingDetector` |
| `UI/ConfigWindow.cs` | Added "Venue Detection" section in General tab; full debug UI in Debug tab |

---

## Key Implementation Details

### HousingManager Access (Corrected During Build)

**Namespace:** `FFXIVClientStructs.FFXIV.Client.Game` (NOT `.Housing` — that namespace doesn't exist)

**Struct layout:**
```csharp
var hm     = HousingManager.Instance();       // nullable pointer
var indoor = hm->IndoorTerritory;             // null when not inside a house
var houseId = indoor->HouseId;               // HouseId struct at offset 0x96A0
```

**Reading address from HouseId:**
```csharp
var apiWard = houseId.WardIndex + 1;         // 0-indexed → 1-indexed
var apiPlot = houseId.PlotIndex + 1;         // 0-indexed → 1-indexed
var districtTerritoryId = houseId.TerritoryTypeId;  // outdoor district territory ID
```

**District mapping (TerritoryTypeId → API string):**
```csharp
339 → "Mist"
340 → "Lavender Beds"
341 → "Goblet"
641 → "Shirogane"
979 → "Empyreum"
```

**World name:** `IClientState.LocalPlayer?.CurrentWorld.Value.Name.ToString()`
(CS0618 obsolete warning — suppressed with `#pragma warning disable CS0618`)

### Match Logic

```csharp
_service.GetLiveDJs().Where(dj =>
    dj.LocationType == "housing" &&
    dj.World == playerWorld (case-insensitive) &&
    dj.District == districtName (case-insensitive) &&
    dj.Ward == apiWard &&
    dj.Plot == apiPlot)
```

`LiveDJ.Ward` and `LiveDJ.Plot` are already `int?` — direct integer comparison.

### Territory Change + Deferred Check

```csharp
// TerritoryChanged sets a flag; OnFrameworkUpdate fires the check next tick
// so HousingManager is guaranteed populated before we read it
```

### Notification API Corrections (Found During Build)

- `Notification.OnClick` does NOT exist. Use `IActiveNotification.Click` event:
  ```csharp
  var active = _notifications.AddNotification(new Notification { ... });
  active.Click += _ => Dalamud.Utility.Util.OpenLink(url);
  ```
- Banner thumbnail rendered via `active.DrawActions` event (fires every frame):
  ```csharp
  active.DrawActions += args => {
      if (tex is ISharedImmediateTexture shared) {
          var wrap = shared.GetWrapOrEmpty();
          ImGui.Image(wrap.Handle, new Vector2(availWidth, imgHeight));
      }
  };
  ```

### Debug DJ Injection

For testing without a real live DJ:
- **Inject Debug DJ Here** (enabled only when IN HOUSING) — creates a fake `LiveDJ` at the current address, flows through `GetLiveDJs()` / `GetLiveVenues()`, appears in main window immediately via `ReprocessCurrentData()` (no network call)
- **Remove Debug DJ** — removes it and re-processes
- **Force Venue Check** — runs detection immediately, bypasses territory change trigger
- **Reset Venue Detection Cooldown** — clears all cooldowns

---

## Config Options (General Tab → "Venue Detection")

| Setting | Default | Description |
|---------|---------|-------------|
| `EnableHousingDetection` | `true` | Master toggle |
| `HousingChatMessage` | `true` | Also print chat line |
| `HousingCooldownMinutes` | `30` | Minutes before re-notifying same address |

---

## API Used

The existing `/api/live` endpoint (no new endpoint needed). Fields used per DJ:
`locationType`, `world`, `district`, `ward` (int), `plot` (int), `djName`, `twitchUrl`, `venueName`, `djBannerUrl`, `avatarSmall`, `viewerCount`

Watch link format: `https://xivrolladeck.com/?watch={twitchUsername}` (full site, no popout)
