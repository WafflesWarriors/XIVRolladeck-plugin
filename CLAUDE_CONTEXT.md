# XIVRolladeck Plugin — Dev Session Context

## What We're Working On
UI tweaks on the **Yodhrin13/XIVRolladeck** Dalamud plugin (FFXIV in-game plugin, C#).
Working branch: `ui-tweaks` in local folder `F:/rolladeck/pluginyod/`

## Dev Setup
- Build: `dotnet build -c Debug --nologo` from `F:/rolladeck/pluginyod/`
- DLL output: `F:\rolladeck\pluginyod\bin\x64\Debug\XIVRolladeck.dll`
- Load in-game via Dalamud Dev Plugins tab, reload after each build

---

## Changes Made This Session

### Star Toggle (Track/Untrack)
- Replaced "Track DJ" / "Untrack DJ" buttons with a **clickable inline star** next to every DJ and venue name
- Gold star (★) = tracked, dim star = untracked; clicking toggles
- Tooltip: "Track this DJ/Venue in your Favourites" / "Untrack this DJ/Venue from your Favourites"
- Applied to both `DJCard.cs` and `VenueCard.cs`
- Tooltip fix: must call `ImGui.SetTooltip` AFTER `ImGui.PopFont()` — icon font being active garbles tooltip text

### Layout: Name + Viewers Header
- Avatar/logo is now 2 lines tall: **Line 1 = Name ★**, **Line 2 = viewer count (or ● Offline)**
- Used `ImGui.BeginGroup()` / `EndGroup()` to the right of the avatar/logo
- `DrawSquareImage` changed from `SetCursorScreenPos` to `Dummy + SameLine` to match avatar layout pattern
- Info order below avatar: **DC | World → Address → Venue** (venue row always rendered; `ImGui.Spacing()` if no venue, for button alignment in 2-col)

### Card Width
- Cards are now **content-sized** (not window-width): `EndCard` measures `cardEnd.X - _cardStart.X + 16f` and stores as `_cardWidth`
- `DrawBanner` uses `_cardWidth` from previous frame (one-frame lag, imperceptible)
- Minimum card width: **390px** (prevents saved cards with fewer buttons from being too narrow)
- Default initial `_cardWidth = 420f`

### Button Rename
- "Save" → **"Save Address"** on both DJ and venue cards

### 2-Column Layout
- Live DJs, Live Venues, Saved DJs (live + offline), Saved Venues (live + offline) all use `ImGui.Columns(2, ..., false)`

### Saved = Live (Same Cards)
- `DrawTracked` now calls `DrawInternal` with `showFullActions: true` for both DJ and venue
- Saved cards are **identical** to live cards (same action bar, same size, same info layout)
- `isSavedTab = true` passed through to control avatar/logo border colour

### Saved Tab Layout
- **Live section**: fills top using `new Vector2(0, -475f)` (negative height = fill all minus reserve)
- **Offline section**: fixed `420px` height (~1.5 card heights) at bottom — shows one full card + hint of next
- When no live saved: empty state message + offline fills remaining (height 0)
- Same proportions for both Saved DJs and Saved Venues tabs

### Avatar/Logo Border Colours (pulsing when live)
**DJ Card** (`DrawCircularImage`):
- 🔴 Red = viewing from Saved DJs tab (`isSavedTab`)
- 🟡 Gold = DJ is in your tracked favourites (`isSaved`)
- 🟣 Purple = DJ is playing at a venue you have saved (`isSavedVenue`)
- Priority: Red → Gold → Purple

**Venue Card** (`DrawSquareImage`) — updated this session:
- 🔴 Red = viewing from Saved Venues tab (`isSavedTab`) — live open venues in saved tab
- 🟡 Gold = venue is in your tracked favourites (`isSaved`) — live venues tab, saved venue
- ⚪ Static white = live but not saved (no pulse)
- Dim static = offline

---

## Key Files
| File | Notes |
|------|-------|
| `UI/DJCard.cs` | DJ card rendering, star toggle, border logic |
| `UI/VenueCard.cs` | Venue card rendering, star toggle, border logic |
| `UI/BaseCard.cs` | Shared: card border, banner, action bar, content-sized width logic |
| `UI/MainWindow.cs` | Tab layout, 2-col columns, saved tab height split |
| `Systems/FavoritesManager.cs` | Track/untrack logic, SavedDjCache, SavedVenueCache |
| `Configuration.cs` | TrackedDjs, TrackedVenues, SavedDjCache, SavedVenueCache |

---

## Things Still To Do / Next Steps
- Debug lines still present in `DrawSavedDjsTab` — can remove when done testing
- May want to commit `ui-tweaks` branch and push to Yodhrin13/XIVRolladeck when satisfied
- Offline saved DJ cards still use the old "Open Stream" only action bar — user may want to revisit
