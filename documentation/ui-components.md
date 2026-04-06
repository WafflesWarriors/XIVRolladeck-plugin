# UI Components

All UI uses Dalamud's ImGui bindings. Windows inherit from `Dalamud.Interface.Windowing.Window`.

---

## BaseCard

**File:** `UI/BaseCard.cs`

Abstract base class for DJ and venue cards. Handles the card frame, banner image, action button bar, and text utilities. Never instantiated directly.

### Card Rendering Model

Cards use **ImGui draw channel splitting** to layer backgrounds behind content:

```
Channel 0 (drawn last, appears first visually): card background rect + border
Channel 1 (drawn first, appears on top):        all content (text, buttons, images)
```

This works because the card's height isn't known until the content is laid out. The background rect is drawn after measurement but appears behind everything.

### Key Methods

**`BeginCard(id, isLive, isOffline)`**
Opens the card group. Call this before drawing any card content.
- Splits draw channels
- Stores cursor position as `_cardStart`
- Returns false if the card should be skipped

**`EndCard()`**
Closes the card group. Call after all content is drawn.
- Measures final card width and stores as `_cardWidth` (used by next frame's banner)
- Draws background rect on channel 0
- Merges channels

**`DrawBanner(tex, isLive)`**
Draws a 3:1 aspect-ratio banner. Call **before** `BeginCard()` — banners sit above the card frame.
- Crops the bottom third of a 2:1 source image to get a letterbox effect
- Applies a desaturation tint if `isLive = false`
- Returns the banner's screen rect (used to position the avatar/logo over it)

**`DrawActionBar(idPrefix, actions)`**
Draws a row of icon + label buttons.
```csharp
DrawActionBar("dj_123", new[] {
    (FontAwesomeIcon.MapMarker, "Save Address", () => DoSave()),
    (FontAwesomeIcon.Video,     "Watch DJ",     () => OpenStream()),
});
```
Buttons are left-aligned with FontAwesome icons. Each button calls its callback on click.

**`TruncateWithEllipsis(text, maxWidth)`**
Binary-searches the string to find the longest prefix that fits within `maxWidth` pixels, appending "…". Used for DJ/venue names that may overflow card width.

### Constants
| Constant | Value | Purpose |
|----------|-------|---------|
| `CardPadLeft` | `8f` | Left padding inside card |
| `MinCardWidth` | `390f` | Minimum card width |
| `CardBg` | `(0.11, 0.11, 0.15, 1.0)` | Background colour |
| `CardBgOffline` | `(0.08, 0.08, 0.10, 1.0)` | Offline background |
| `CardBorderLive` | purple `(0.55, 0.30, 0.90)` | Default live border |

---

## DJCard

**File:** `UI/DJCard.cs` — extends `BaseCard`

Renders individual DJ cards. Two entry points:

| Method | Context | Action Buttons |
|--------|---------|----------------|
| `Draw(dj)` | Live DJs tab | Full set |
| `DrawTracked(dj, isOffline)` | Saved DJs tab | Reduced set |

Both delegate to `DrawInternal()` with context flags.

### Border Colour Priority (live DJs)
Evaluated in order — first match wins:

1. 🔴 **Red** — DJ is in the Saved DJs tab (`isSavedTab`)
2. 🟡 **Gold** — DJ is in user's tracked favourites (`isSaved`)
3. 🟣 **Purple** — DJ is performing at a venue the user has tracked (`isSavedVenue`)
4. ⚪ **White static** — live, not saved in any way
5. **Dim static** — offline

Live borders **pulse** using `ImGui.GetTime()` to animate opacity.

### Action Button Sets

**Full (live, from Live DJs tab):**
- Save Address *(requires Lifestream)*
- Go to Venue *(requires Lifestream)*
- Watch DJ
- Open Address Book *(requires Lifestream)*

**Tracked (from Saved DJs tab, live):**
- Save Address *(requires Lifestream)*
- Go to Venue *(requires Lifestream)*

**Offline (from Saved DJs tab, offline):**
- Open Stream

---

## VenueCard

**File:** `UI/VenueCard.cs` — extends `BaseCard`

Mirrors DJCard in structure. Key differences:

- **Logo shape:** square with rounded corners (vs. DJ's circular avatar)
- **Banner fallback:** uses `ImageCacheService.GetFallbackBanner()` if the venue has no banner
- **Offline action:** "Open Venue" links to the Rolladeck website profile rather than a stream

### Border Colour Priority (live venues)

1. 🔴 **Red** — venue is in the Saved Venues tab (`isSavedTab`)
2. 🟡 **Gold** — venue is in tracked favourites (`isSaved`)
3. ⚪ **White static** — live but not saved
4. **Dim static** — offline

---

## MainWindow

**File:** `UI/MainWindow.cs`

The main plugin window. Manages the header, status bar, tab bar, and delegates all card rendering to `DJCard` and `VenueCard`.

### Layout Structure

```
┌─────────────────────────────────┐
│  [Logo]  XIV ROLLADECK          │
│  [Search________________] [⟳]  │  ← DrawHeader()
├─────────────────────────────────┤
│  Updated 2m ago        [Aether▾]│  ← DrawStatus()
├─────────────────────────────────┤
│  Live DJs | Live Venues | Saved │  ← Tab bar
│  ┌────────┐ ┌────────┐          │
│  │ Card   │ │ Card   │          │  ← 2-column layout
│  └────────┘ └────────┘          │
└─────────────────────────────────┘
```

### Tabs

| Tab | Source data | Sort options |
|-----|-------------|--------------|
| Live DJs | `RefreshController.CurrentDJs` | Random, Viewers, A–Z, DataCenter |
| Open Venues | `RefreshController.CurrentVenues` | Random, A–Z, DataCenter |
| Saved DJs | `FavoritesManager.GetTrackedLiveDjs()` + cache | Same |
| Saved Venues | `FavoritesManager.GetTrackedLiveVenues()` + cache | Same |

### Saved Tab Layout

Saved tabs split vertically:
- **Top section** (`height: -475f`): live saved items — fills all space minus reserve
- **Bottom section** (`height: 420px`): offline items — fixed ~1.5 card heights, shows one full card + peek at next

When no saved items are live, the offline section expands to fill the full height.

### Search & Filter
- Search term is applied in `RefreshController.PerformRefresh()` — not in the UI
- Changing the search box value calls `ForceRefresh()` to immediately apply it
- DataCenter quick filter lives in the status bar and also calls `ForceRefresh()` on change

---

## ConfigWindow

**File:** `UI/ConfigWindow.cs`

Settings window, opened via `/xlsettings` or the Config button in the main window header.

### Tabs

**General**
- Show window on login
- Show viewer count on cards
- Use Rolladeck watch page vs direct Twitch URL
- Notification toggles (DJ live, Venue live, Copy Address toast)
- Auto-refresh toggle and interval slider (30–600 seconds)

**Filters**
- Default sort mode (Random / Viewers / A–Z / DataCenter)
- Location filter cascade: Region → DataCenter → World
- Each selection resets dependent dropdowns and triggers `ForceRefresh()`

**Debug**
- Enable debug notification logging
- Send test notification button
- Simulate DJ/Venue live buttons
- Cache statistics (count, memory usage estimate)
- Full cache reset
- Tracked keys dump (shows all tracked DJ and venue key strings)
- Venue matching debug (shows which DJs mapped to which venues on last refresh)

**About**
- Plugin name + description
- Link to xivrolladeck.com
- Version from plugin manifest

All changes auto-save via `Plugin.SaveConfig()` on the next frame.
