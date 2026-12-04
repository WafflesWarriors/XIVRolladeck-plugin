# UI Components

All UI uses Dalamud's ImGui bindings. Windows inherit from `Dalamud.Interface.Windowing.Window`.

The look is flat and near-black with Rolladeck pink as the single accent colour. Everything that draws pixels sizes itself through `Ui.Scale(...)` or ImGui metrics (`GetFrameHeight()`, `CalcTextSize()`), so the layout holds at any Dalamud UI scale. Buttons are always sized from the frame height instead of guessed pixel widths.

---

## Ui

**File:** `UI/Ui.cs`

Shared theme and small widgets.

| Member | Purpose |
|--------|---------|
| Palette (`Accent`, `Text`, `TextDim`, `Green`, `Red`, `Gold`, …) | The only place colours are defined |
| `PushTheme()` | Pushes ~40 `ImGuiCol` colours; called from `PreDraw`, popped in `PostDraw` by both windows |
| `SectionHeader(title, dimSuffix)` | Accent title + thin separator |
| `FlatIconButton(...)` | Square, transparent icon button with tooltip and optional disabled reason |
| `SidebarButton(...)` | Icon sidebar button: selected tint, accent bar, optional count badge |
| `Avatar` / `Logo` / `TooltipImage` | Circular avatar, rounded logo, banner inside a tooltip (keeps its aspect ratio) |
| `TextCell`, `TextCellRight`, `CenterInRow` | Vertically centred, truncating table-cell text |
| `GroupRow`, `NoteRow`, `EmptyState` | Group headers inside tables and empty/loading states |

### RowScope

Per-row interaction state for the table lists. `Begin()` lays a full-row `Selectable` (`SpanAllColumns | AllowItemOverlap`) under the cells so the whole row highlights, is clickable, and takes a right-click menu, while the icon buttons drawn on top still get their own clicks.

- `RowScope.Button(...)` records that a button is hovered, so the row tooltip stays quiet and a click on a *disabled* button doesn't fall through to the row.
- `RowScope.Claim()` does the same for inline badges that show their own tooltip.
- A row click is acted on **after** the row's buttons are drawn: `if (row.Clicked && !row.ButtonHovered)`.

---

## RowActions

**File:** `UI/RowActions.cs`

Every row action in one place — copy address, go to venue, watch, save address, open profile/venue pages, event reminders, and the Party Finder copy/go/save/submit actions. The table buttons and the right-click menus call the same methods, so they cannot drift apart.

---

## Lists

**Folder:** `UI/Lists/`

Each list is an ImGui table (`RowBg | BordersInnerH | ScrollY | SizingStretchProp | NoSavedSettings`) with a frozen header row.

| List | Columns | Notes |
|------|---------|-------|
| `DjList` | ★, DJ (avatar + name), Venue, World, Viewers, actions | Optional second "Offline" group (used by Fav DJs) |
| `VenueList` | ★, Venue (logo + name + `PF` badge), DJ, World, Viewers, actions | Optional second "Closed" group (used by Fav Venues) |
| `EventList` | When, Event (logo + name + badges), Venue, Address, World, actions | "Happening now" / "Coming up" groups; reminder bell |
| `PartyFinderList` | Status, Venue, Address, World, Description, actions | "Likely open now" / "Upcoming / unconfirmed" groups; matched venues first |

Behaviour shared by all four:
- **Responsive columns** — narrower columns (venue/DJ, world, description) are hidden below width thresholds via `TableSetColumnEnabled`, so the table stays readable when docked beside Party Finder.
- **Hover tooltip** — banner, details and the full text. Banners are only requested on first hover, not for every row.
- **Click** opens the profile/venue page; **right-click** opens a context menu.
- Rows get a unique ID from `PushID`, so identical labels in different rows never collide.

---

## MainWindow

**File:** `UI/MainWindow.cs`

```
┌──┬─────────────────────────────────────────────┐
│▣ │ ● 54 DJs live · 31 venues open · 1 event     │  ← status header (dot = fresh / stale / error)
│  │                              Updated 2m ago  │
│  ├─────────────────────────────────────────────┤
│▶ │ Live DJs — 54                                │  ← section header
│⌂ │ [Search…________________] [All DCs] [⇅]      │  ← toolbar
│▦ │ ★ DJ            Venue       Viewers  ⧉➜▶💾   │
│☰ │ ★ ◉ Zapper      Celestial     101    ⧉➜▶💾   │  ← table
│★ │ …                                            │
│♥ │                                              │
│  │                                              │
│⟳ │                                              │  ← refresh / address book / settings
│▤ │                                              │
│⚙ │                                              │
└──┴─────────────────────────────────────────────┘
```

The 40px sidebar holds the logo (opens xivrolladeck.com), the six tabs with count badges, and Refresh, Lifestream address book and Settings pinned to the bottom.

### Tabs

| Tab | Source data | Toolbar |
|-----|-------------|---------|
| Live DJs | `RefreshController.CurrentDJs` | search, DC filter, sort |
| Open Venues | `RefreshController.CurrentVenues` | search, DC filter, sort |
| Events | `RefreshController.CurrentEvents` | search, DC filter |
| Party Finder | `PartyFinderMonitor.VenueListings` (minus venues already open) | — |
| Fav DJs / Saved DJs | `FavoritesManager` + cache | add-by-name box, sort |
| Fav Venues / Saved Venues | `FavoritesManager` + cache | add-from-directory box, sort |

The Fav tabs ignore the search box and DC filter on purpose: a favourite streaming on a filtered-out DC is still live. They use the unfiltered `RefreshController.AllDJs` / `AllVenues`.

### Header

- Dot: green when fresh, gold while loading or when the data is more than twice the refresh interval old, red when the last fetch failed.
- "Refresh failed" appears when `RefreshController.LastError` is set; `LastUpdated` is only advanced on a successful fetch, so "Updated just now" is never shown after a failure.
- A dim line appears when a search or DC filter is active, with how many DJs are shown.

### Search & Filter
- Search is global (`Configuration.SearchTerm`) and debounced by 250ms before re-filtering.
- The DC filter button opens a Region/DC popup; both call `RefreshController.ReprocessCurrentData()`.
- Sorted lists are cached per data/favourites version, sort mode (and player location for Nearest to me), so nothing is re-sorted every frame.

### Party Finder docking
When `AttachToPartyFinder` is on, the window positions itself beside the Party Finder window and matches its height (`PreDraw`). Unchanged by the UI rewrite.

---

## ConfigWindow

**File:** `UI/ConfigWindow.cs`

Settings window, opened from the sidebar cog in the main window or the Dalamud plugin settings. It uses the same theme and a left icon sidebar.

### Tabs

**General**
- Show window on login, show viewer counts, server info bar entry, Rolladeck watch page vs direct Twitch
- Notification toggles (DJ live, venue live, copy-address toast)
- Venue detection, Party Finder attach, auto-refresh interval

**Filters**
- Default sort mode
- Location filter cascade: Region → DataCenter → World

**Account** *(only while account linking is enabled via `/rolladeck beta`)*
- Link code, instance label, sync now, unlink

**Debug**
- Notification debug logging, test notifications, cache reset
- Tracked keys dump, venue-detection state, debug DJ and event injection

**About**
- Plugin name + description, link to xivrolladeck.com, version from the plugin manifest

All changes save via `Plugin.SaveConfig()` immediately.
