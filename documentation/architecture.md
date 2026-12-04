# Architecture Overview

## What the Plugin Does

XIVRolladeck fetches live DJ and venue data from the Rolladeck Cloud Functions API, displays it in an ImGui window, lets users track favourites, integrates with the Lifestream plugin for in-game teleportation to housing venues, detects when a player enters a housing plot where a DJ is live, syncs saved favourites with a linked xivrolladeck.com account, and docks itself beside the Party Finder window when it opens.

---

## Project Structure

```
XIVRolladeck/
├── Plugin.cs              # Entry point, DI bootstrapping, lifecycle
├── Configuration.cs       # Serializable settings model
├── API/
│   ├── RolladeckClient.cs # Raw HTTP client for the live DJ API
│   └── LiveDJService.cs   # Data fetching, enrichment, caching
├── IPC/
│   └── IPCLifestream.cs   # Inter-plugin comms with Lifestream
├── Systems/
│   ├── FavoritesManager.cs    # Track/untrack DJs and venues; account sync when linked
│   ├── HousingDetector.cs     # Housing plot detection, venue-detection notifications, proximity sort
│   ├── NotificationManager.cs # Live-state notifications
│   ├── RefreshController.cs   # Periodic refresh orchestration
│   └── ImageCacheService.cs   # Async image loading and caching
├── Types/
│   ├── LiveDJ.cs          # API response models
│   ├── Venue.cs           # Venue data model
│   ├── Enums.cs           # DataCenter, World, HousingZone, sort modes
│   ├── RegionData.cs      # Static world hierarchy (Region → DC → World)
│   ├── RegionLookup.cs    # Derived: DataCenter → Region
│   └── WorldToDcMap.cs    # Derived: World → DataCenter
└── UI/
    ├── Ui.cs              # Theme (palette + PushTheme), flat icon buttons, avatar/logo drawing, RowScope
    ├── RowActions.cs      # Every row action (copy, go, watch, save, open pages) in one place
    ├── Lists/             # Dense table views: DjList, VenueList, EventList, PartyFinderList
    ├── MainWindow.cs      # Main plugin window, tab management
    └── ConfigWindow.cs    # Settings window
```

---

## Dependency Graph

```
Plugin.cs (root)
  ├── Configuration
  ├── IPCLifestream
  ├── RolladeckClient
  │     └── LiveDJService
  ├── FavoritesManager ──── Configuration
  │                         RolladeckClient (when linked)
  ├── HousingDetector ───── LiveDJService
  │                         Configuration
  ├── NotificationManager ── FavoritesManager
  ├── RefreshController ──── LiveDJService
  │                          NotificationManager
  │                          HousingDetector
  │                          Configuration
  ├── ImageCacheService
  └── MainWindow ─────────── RefreshController
                              FavoritesManager
                              Configuration
                              IPCLifestream
                              RowActions, DjList / VenueList / EventList / PartyFinderList
```

**Types** (Enums, LiveDJ, Venue, RegionData, etc.) have no dependencies — they are pure data.

---

## Data Flow

```
IFramework.Update (every frame)
  └── RefreshController.OnFrameworkUpdate()
        └── [if interval elapsed] LiveDJService.RefreshAsync()
              └── RolladeckClient.GetLiveDJsAsync()  ← HTTP call
                    └── Enrich: fill DataCenter/Region from WorldToDcMap
                    └── Filter: drop DJs with no address
              └── NotificationManager.ProcessLiveState()  ← full unfiltered list
              └── Apply display filters (region, DC, world, search)
              └── Fire OnDataUpdated event
                    └── MainWindow re-renders from RefreshController.CurrentDJs / CurrentVenues
```

**Key separation:** Notifications always see the full unfiltered data. The UI only sees what passes the current filters. This means you can filter to "Aether" and still get notified if a tracked JP DJ goes live.

---

## Key Design Patterns

### 1. Enrich-on-Fetch
`LiveDJService` fills in missing `DataCenter` and `Region` fields from `WorldToDcMap` immediately after fetching. Every consumer downstream sees complete data — nothing needs to look up world mappings itself.

### 2. Row Scope (Table Lists)
Each list is an ImGui table. `RowScope` lays a full-row selectable under the cells so the whole row highlights, is clickable and takes a right-click menu, while the inline icon buttons on top still get their own clicks (`AllowItemOverlap`). A row click is only acted on after the row's buttons are drawn, so clicking a disabled button never falls through to the row. Banners are not drawn in the row — they appear in the hover tooltip and are only fetched on first hover.

### 3. Notification De-duplication
`NotificationManager` keeps two sets: what is currently live, and what has already been notified this session. A notification only fires on the offline→live transition, and only once per session per item. This prevents repeated toasts on every refresh.

### 4. Keyed Favourites with Fallback
`FavoritesManager` keys DJs in priority order:
1. `dj:{DjName}` — preferred
2. `djurl:{TwitchUrl}` — if name is missing
3. `djaddr:{Address}` — last resort

This makes tracking robust against partially-populated API responses.

### 5. Self-Derived World Maps
`RegionLookup` and `WorldToDcMap` derive entirely from `RegionData` via LINQ. Adding a new world or datacenter to `RegionData` automatically updates both maps — there is no manual sync step.

### 6. Reflection-Based IPC
`IPCLifestream` accesses Lifestream's internal config and address book via reflection. This avoids a direct assembly reference (which would break when Lifestream updates) at the cost of code that is harder to follow. See [ipc-lifestream.md](ipc-lifestream.md) for full details.

---

## Plugin Lifecycle

```
Plugin() constructor
  ├── Load Configuration from disk
  ├── Initialise IPCLifestream
  ├── Initialise ImageCacheService
  ├── Initialise RolladeckClient + LiveDJService
  ├── Initialise FavoritesManager (reads Configuration.TrackedDjs/Venues)
  ├── Initialise NotificationManager
  ├── Initialise HousingDetector (framework Update hook for housing + PF detection)
  ├── Startup account sync (SyncFromWebAsync if IsLinked)
  ├── Initialise RefreshController (starts framework Update hook)
  ├── Register /rolladeck command
  ├── Register Draw / OpenMainUI / OpenConfigUi handlers
  └── Trigger initial RefreshNow()

Plugin.Dispose()
  ├── Remove Draw / command handlers
  ├── Dispose RefreshController (removes framework Update hook)
  ├── Dispose LiveDJService + RolladeckClient
  ├── Dispose ImageCacheService
  └── Dispose UI windows
```
