# Party Finder Integration

## Overview

When the FFXIV Party Finder window (`LookingForGroup`) is open, XIV Rolladeck automatically opens beside it and locks to its position and height. This lets you browse live DJs and venues side by side while recruiting a group, without juggling windows or switching focus.

---

## Behavior

### When Party Finder opens

- XIV Rolladeck's main window is made visible (`IsOpen = true`).
- On every frame while Party Finder is visible:
  - The plugin window is positioned to the **left** of Party Finder with a 4-pixel gap.
  - The plugin window height is set to match the rendered screen height of Party Finder (`RootNode->Height * Scale`).
  - The window becomes **non-moveable** and **non-resizable** (NoMove + NoResize flags are added).

### When Party Finder closes

- NoMove and NoResize flags are removed — the window becomes freely moveable and resizable again.
- If **Close when Party Finder closes** is enabled, the plugin window closes automatically.

### Opening the plugin manually

The plugin opens normally via `/rolladeck` regardless of Party Finder state. The attachment behavior only triggers when Party Finder opens while the plugin was not already open.

---

## Config Options

Located in **Settings → General → Party Finder**.

| Setting | Default | Description |
|---------|---------|-------------|
| `AttachToPartyFinder` | `true` | Master toggle. When on, auto-opens and docks the plugin window to the Party Finder window. |
| `CloseWithPartyFinder` | `false` | When on, closes the plugin window when Party Finder closes. |

---

## Implementation Details

**Detection:** `Plugin.cs` hooks `IFramework.Update` and checks `GameGui.GetAddonByName("LookingForGroup", 1)` each frame. A rising-edge flag (`_wasPfOpen`) triggers `IsOpen = true` on the first frame the addon becomes visible.

**Positioning and sizing:** Handled in `MainWindow.PreDraw()` (called before ImGui renders the window each frame):

```csharp
// Position: directly left of Party Finder with a 4px gap
ImGui.SetNextWindowPos(new Vector2(addon.X - _lastWindowWidth - gap, addon.Y));

// Height: match Party Finder's rendered screen height
float pfHeight = atkUnit->RootNode->Height * atkUnit->Scale;
ImGui.SetNextWindowSize(new Vector2(_lastWindowWidth, pfHeight));
```

`_lastWindowWidth` is captured at the end of each Draw call so the position calculation uses the actual rendered width from the previous frame (one-frame lag, imperceptible).

**Lock/unlock:** `ImGuiWindowFlags.NoMove` and `ImGuiWindowFlags.NoResize` are added to `Flags` while Party Finder is visible, then removed when it closes. The Dalamud `Size` and `SizeCondition` are also temporarily managed to avoid fighting with the explicit `SetNextWindowSize` call.

---

## Files

| File | Role |
|------|------|
| `Configuration.cs` | `AttachToPartyFinder`, `CloseWithPartyFinder` |
| `Plugin.cs` | `OnFrameworkUpdate` — rising-edge detection, `IsOpen = true` |
| `UI/MainWindow.cs` | `PreDraw` — position/size lock, flag management, close-on-PF-close logic |
| `UI/ConfigWindow.cs` | "Party Finder" section in General tab |

---

## Address Parsing

When a PF listing is received, XIV Rolladeck attempts to parse a housing venue address out of the description text. Listings that yield a valid address appear in the plugin's Party Finder tab; those that also match a known Rolladeck venue are highlighted with venue info.

### Pipeline

```
IPartyFinderGui.ReceiveListing
  └── PartyFinderMonitor.OnReceiveListing()
        ├── PartyFinderParser.TryParse(description, knownServers,
        │       externalServerAbbreviations, externalDistrictAbbreviations)
        │       → ParsedPFAddress { Server, District, Ward, Plot, Datacenter }
        └── VenueDirectoryService.TryMatch(address)
              → VenueInfo? (null if unrecognised venue)
```

After `VenueDirectoryService.RefreshAsync()` completes (plugin startup), `PartyFinderMonitor.Reprocess()` re-parses every cached listing from its raw description so listings received before the rules HTTP response arrived get a second pass with the loaded abbreviations.

### What TryParse Does

1. **Apartment filter** — descriptions containing `APT` (case-insensitive) are dropped immediately.
   - Compact: `[Ww](d{1,2})[^p{L}p{N}]{0,6}[Pp]s*(d{1,3})` — `W#` and `P#` may be joined by any short run (up to 6) of spaces, punctuation or symbols, but no letters or digits. Matches `W8P32`, `W8 P32`, `W8-P32`, `W8|P32`, `W8, P32`, `W8 ★ P32`, `W8・P32`.
   - Prose: `bWards+(d{1,2})[^p{L}p{N}]{1,6}Plots+(d{1,3})b` — matches `Ward 8 Plot 32`, `Ward 8, Plot 32`, `Ward 8 | Plot 32`
   - If neither matches, the listing is dropped (no address).
   - If neither matches, the listing is dropped (no address).
3. **District** — scanned against Firestore `district-abbreviations` first, then the hardcoded fallback table. Uses letter-only lookahead/lookbehind so hyphens and bullets act as separators.
4. **Server** — three passes in order:
   - Firestore `server-abbreviations` (e.g. `Levi` → `Leviathan`, `Cuchu` → `Cuchulainn`)
   - Hardcoded abbreviations (e.g. `Sagi` → `Sagittarius`)
   - Full server name scan against `knownServers` (derived from the venue directory)
5. **Return condition** — `District + Ward + Plot` must all be present. Server is optional for detection but required for venue matching via `TryMatch`.

### Hardcoded Abbreviation Fallbacks

The following are baked into `PartyFinderParser.cs` as a last resort if Firestore rules haven't loaded yet:

**Server:** `Sagi`, `Louis`, `Cerb`, `Twint`, `Behe`, `Gils`

**District:** `LB` → Lavender Beds, `Gob` → Goblet, `Empy`/`EM` → Empyreum, `Shiro` → Shirogane, `Mist`, `Goblet`, `Shirogane`, `Empyreum`, `Lavender Beds`, `The Goblet`

### Parsing Rules — Firestore Sync

The full abbreviation tables live in Firestore (`parsing-rules/` collection) and are fetched via the `apiParsingRules` Cloud Function. The plugin caches all five rule sets in `Configuration` with a **24-hour TTL**:

| Config field | Firestore doc | Used in parser |
|---|---|---|
| `CachedServerAbbreviations` | `server-abbreviations` | ✅ Yes |
| `CachedDistrictAbbreviations` | `district-abbreviations` | ✅ Yes |
| `CachedDatacenterAbbreviations` | `datacenter-abbreviations` | Stored, not yet used |
| `CachedCityStateAbbreviations` | `city-state-abbreviations` | Stored, not yet used |
| `CachedZoneAbbreviations` | `zone-abbreviations` | Stored, not yet used |

The fetch runs once at plugin startup via `VenueDirectoryService.RefreshAsync()`. If the rules are fresh (< 24h old per `ParsingRulesLastFetched`), the fetch is skipped entirely — at most one API call per day.

### Known Limitations

- **Unicode separators** — Some PF titles use non-ASCII separator characters (e.g. negative squared letters, special dashes) between address components. The parser operates on the raw `TextValue` string and does not normalise Unicode. Titles that use only ASCII separators (`-`, space, `•`) parse reliably.
- **4-digit concat format** (`Gob-1330` → W13 P30) — not supported. The compact format `W#P#` or prose `Ward # Plot #` is required.
- **Apartments** — filtered out by design; housing plots only.
