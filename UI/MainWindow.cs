using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;
using XIVRolladeck.UI.Lists;

namespace XIVRolladeck.UI;

public enum MainTab
{
    LiveDjs,
    OpenVenues,
    Events,
    PartyFinder,
    FavDjs,
    FavVenues,
}

public class MainWindow : Window, IDisposable
{
    private static readonly Vector2 DefaultWindowSize = new(600f, 720f);

    private readonly RefreshController _refresh;
    private readonly FavoritesManager  _favorites;
    private readonly Plugin            _plugin;
    private readonly Configuration     _config;
    private readonly IPCLifestream     _lifestream;
    private readonly RowActions        _actions;
    private readonly DjList            _djList;
    private readonly VenueList         _venueList;
    private readonly EventList         _eventList;
    private readonly PartyFinderList   _pfList;

    private MainTab _current = MainTab.LiveDjs;
    private int     _pushedColors;

    private DjSortMode _djSortMode;
    private DjSortMode _venueSortMode;
    private DjSortMode _savedDjSortMode;
    private DjSortMode _savedVenueSortMode;

    private float _lastWindowWidth  = DefaultWindowSize.X;
    private bool  _wasPfVisible     = false;
    private bool  _resetSizePending = false;

    // Debounce search filtering so typing doesn't refilter + notify on every keystroke.
    private DateTime? _searchReprocessAt;

    // Add-favorite inputs on the Fav tabs.
    private string _addDjName      = "";
    private string _addVenueSearch = "";

    // PF venue listings (with open-venue suppression), recomputed at most every 500ms.
    private List<EnrichedPFListing> _pfListingsCache = new();
    private DateTime _pfListingsNextRefresh = DateTime.MinValue;

    // Sidebar badge counts for the Fav tabs, recomputed only when the data/favorites change.
    private int _badgeDataV = -1, _badgeFavV = -1, _favLiveDjs, _favLiveVenues;


    /// <summary>
    /// Per-tab derived-list cache. Draw() runs every frame, but the underlying data only
    /// changes when the data/favorites versions bump, the sort mode changes, or (for
    /// proximity sort) the player moves — so recompute only then.
    /// </summary>
    private sealed class CachedList<T>
    {
        private int _dataV = -1, _favV = -1;
        private DjSortMode _mode;
        private PlayerLocation? _loc;
        private List<T> _list = new();

        public List<T> Get(int dataV, int favV, DjSortMode mode, PlayerLocation? loc, Func<List<T>> compute)
        {
            if (_dataV != dataV || _favV != favV || _mode != mode || !Equals(_loc, loc))
            {
                _list  = compute();
                _dataV = dataV;
                _favV  = favV;
                _mode  = mode;
                _loc   = loc;
            }
            return _list;
        }
    }

    private readonly CachedList<LiveDJ> _sortedDjs                = new();
    private readonly CachedList<Venue>  _sortedVenues             = new();
    private readonly CachedList<LiveDJ> _sortedSavedLiveDjs       = new();
    private readonly CachedList<LiveDJ> _sortedSavedOfflineDjs    = new();
    private readonly CachedList<Venue>  _sortedSavedLiveVenues    = new();
    private readonly CachedList<Venue>  _sortedSavedOfflineVenues = new();

    // Location only invalidates proximity sorts; other modes pass null so movement
    // doesn't churn their caches.
    private static PlayerLocation? LocFor(DjSortMode mode) =>
        mode == DjSortMode.Proximity ? Plugin.HousingDetector?.CurrentPlayerLocation : null;

    public MainWindow(RefreshController refresh, FavoritesManager favorites, Configuration config, Plugin plugin,
                      IPluginLog log, IPCLifestream lifestream, INotificationManager notifications, ImageCacheService images)
        : base("XIV Rolladeck##MainWindow",
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        _refresh    = refresh;
        _favorites  = favorites;
        _config     = config;
        _plugin     = plugin;
        _lifestream = lifestream;

        _djSortMode         = config.DefaultSortMode;
        _venueSortMode      = config.DefaultVenueSortMode;
        _savedDjSortMode    = config.DefaultSavedDjSortMode;
        _savedVenueSortMode = config.DefaultSavedVenueSortMode;

        _actions   = new RowActions(config, favorites, lifestream, notifications, log);
        _djList    = new DjList(config, favorites, images, _actions);
        _venueList = new VenueList(config, favorites, images, _actions);
        _eventList = new EventList(config, images, _actions);
        _pfList    = new PartyFinderList(images, _actions);

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(360f, 460f),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
        Size = DefaultWindowSize;
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void Dispose() { }

    public void RequestSizeReset()
    {
        Size = DefaultWindowSize;
        SizeCondition = ImGuiCond.Always;
        _resetSizePending = true;
    }

    public void RequestTabSwitch(TabTarget tab) =>
        _current = tab == TabTarget.OpenVenues ? MainTab.OpenVenues : MainTab.PartyFinder;

    // ── Window plumbing ──────────────────────────────────────────────────────

    public override unsafe void PreDraw()
    {
        _pushedColors = Ui.PushTheme();

        if (_resetSizePending)
        {
            Size = DefaultWindowSize;
            SizeCondition = ImGuiCond.Always;
        }

        if (!_config.AttachToPartyFinder) return;

        var addon      = Plugin.GameGui.GetAddonByName("LookingForGroup", 1);
        bool pfVisible = !addon.IsNull && addon.IsVisible;

        if (pfVisible)
        {
            float gap = Ui.Scale(4f);

            float pfHeight = 0f;
            var atkUnit = (AtkUnitBase*)(nint)addon;
            if (atkUnit != null && atkUnit->RootNode != null)
                pfHeight = atkUnit->RootNode->Height * atkUnit->Scale;

            ImGui.SetNextWindowPos(new Vector2(addon.X - _lastWindowWidth - gap, addon.Y));
            if (pfHeight > 0)
                ImGui.SetNextWindowSize(new Vector2(_lastWindowWidth, pfHeight));

            Flags |= ImGuiWindowFlags.NoMove;
            Flags |= ImGuiWindowFlags.NoResize;
            _wasPfVisible = true;
        }
        else
        {
            Flags &= ~ImGuiWindowFlags.NoMove;
            Flags &= ~ImGuiWindowFlags.NoResize;

            if (_wasPfVisible)
            {
                _wasPfVisible = false;
                if (_config.CloseWithPartyFinder)
                    IsOpen = false;
            }
        }
    }

    public override void PostDraw()
    {
        if (_pushedColors > 0) ImGui.PopStyleColor(_pushedColors);
        _pushedColors = 0;
    }

    public override void Draw()
    {
        if (_resetSizePending)
        {
            _resetSizePending = false;
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        _lastWindowWidth = ImGui.GetWindowSize().X;

        // Apply a debounced search-term change once typing has paused.
        if (_searchReprocessAt.HasValue && DateTime.UtcNow >= _searchReprocessAt.Value)
        {
            _searchReprocessAt = null;
            _refresh.ReprocessCurrentData();
        }

        RefreshDerived();

        DrawHeader();
        ImGui.Separator();

        var   avail     = ImGui.GetContentRegionAvail();
        float sidebarW  = Ui.Scale(40f);

        using (ImRaii.PushColor(ImGuiCol.ChildBg, Ui.SidebarBg))
        using (ImRaii.PushStyle(ImGuiStyleVar.ChildRounding, Ui.Scale(4f)))
        using (var side = ImRaii.Child("##sidebar", new Vector2(sidebarW, avail.Y), false, ImGuiWindowFlags.NoScrollbar))
        {
            if (side) DrawSidebar(sidebarW);
        }

        ImGui.SameLine();

        using var content = ImRaii.Child("##content", new Vector2(0, avail.Y), false,
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        if (!content) return;

        switch (_current)
        {
            case MainTab.LiveDjs:     DrawLiveDjs();     break;
            case MainTab.OpenVenues:  DrawOpenVenues();  break;
            case MainTab.Events:      DrawEvents();      break;
            case MainTab.PartyFinder: DrawPartyFinder(); break;
            case MainTab.FavDjs:      DrawFavDjs();      break;
            case MainTab.FavVenues:   DrawFavVenues();   break;
        }
    }

    /// <summary>Per-frame work that is cheap but shouldn't be repeated by every consumer.</summary>
    private void RefreshDerived()
    {
        if (DateTime.UtcNow >= _pfListingsNextRefresh)
        {
            _pfListingsNextRefresh = DateTime.UtcNow.AddMilliseconds(500);

            // Suppress PF listings for venues already confirmed open in Open Venues —
            // those get a [PF] badge on their venue row instead.
            var liveAddrs = _refresh.CurrentVenues
                .Where(v => v.Dj?.District != null && v.Dj.Ward.HasValue && v.Dj.Plot.HasValue)
                .Select(v => (v.Dj!.District!.ToLowerInvariant(), v.Dj.Ward, v.Dj.Plot))
                .ToHashSet();
            _pfListingsCache = Plugin.PartyFinderMonitor.VenueListings
                .Where(l => !liveAddrs.Contains(
                    (l.Address?.District?.ToLowerInvariant() ?? "", l.Address?.Ward, l.Address?.Plot)))
                .ToList();
        }

        if (_badgeDataV != _refresh.DataVersion || _badgeFavV != _favorites.Version)
        {
            _badgeDataV    = _refresh.DataVersion;
            _badgeFavV     = _favorites.Version;
            _favLiveDjs    = _favorites.GetTrackedLiveDjs(_refresh.AllDJs).Count;
            _favLiveVenues = _favorites.GetTrackedLiveVenues(_refresh.AllVenues).Count;
        }
    }

    // ── Header ───────────────────────────────────────────────────────────────

    private bool FilterActive =>
        !string.IsNullOrEmpty(_config.SelectedRegion) || !string.IsNullOrEmpty(_config.SelectedDataCenter) ||
        !string.IsNullOrEmpty(_config.SelectedWorld)  || !string.IsNullOrWhiteSpace(_config.SearchTerm);

    private static string Plural(int n, string one, string many) => n == 1 ? one : many;

    private void DrawHeader()
    {
        var dl     = ImGui.GetWindowDrawList();
        var pos    = ImGui.GetCursorScreenPos();
        var lineH  = ImGui.GetTextLineHeight();
        var r      = lineH * 0.28f;

        bool loading = _refresh.LastUpdated == DateTime.MinValue;
        bool error   = !string.IsNullOrEmpty(_refresh.LastError);
        var  age     = loading ? TimeSpan.Zero : DateTime.Now - _refresh.LastUpdated;
        bool stale   = !loading && age > TimeSpan.FromSeconds(Math.Max(_config.AutoRefreshIntervalSeconds * 2, 600));

        var dot = error ? Ui.Red : (loading || stale) ? Ui.Gold : Ui.Green;
        dl.AddCircleFilled(new Vector2(pos.X + r + 1, pos.Y + lineH / 2), r, ImGui.GetColorU32(dot));
        ImGui.SetCursorScreenPos(new Vector2(pos.X + r * 2 + ImGui.GetStyle().ItemSpacing.X, pos.Y));

        if (loading)
        {
            Ui.Dim("Loading live data…");
        }
        else
        {
            int djs = _refresh.AllDJs.Count, venues = _refresh.AllVenues.Count, events = _refresh.AllEvents.Count;
            ImGui.TextColored(Ui.Accent, $"{djs} {Plural(djs, "DJ", "DJs")} live");
            ImGui.SameLine();
            Ui.Dim($"· {venues} {Plural(venues, "venue", "venues")} open · {events} {Plural(events, "event", "events")}");
        }

        // Right-aligned freshness / error text
        string right;
        Vector4 rightColor;
        if (error)        { right = "⚠ Refresh failed"; rightColor = Ui.Red; }
        else if (loading) { right = "";                  rightColor = Ui.TextDim; }
        else
        {
            right = age.TotalMinutes < 1 ? "Updated just now" : $"Updated {(int)age.TotalMinutes}m ago";
            rightColor = stale ? Ui.Gold : Ui.TextDim;
        }
        if (right.Length > 0)
        {
            ImGui.SameLine();
            ImGui.SetCursorPosX(ImGui.GetContentRegionMax().X - ImGui.CalcTextSize(right).X);
            ImGui.TextColored(rightColor, right);
            if (error && ImGui.IsItemHovered())
                Ui.Tooltip($"{_refresh.LastError}\nShowing the last data that loaded. It will retry automatically.");
        }

        var filter = FilterSummary();
        if (filter != null) Ui.Dim(filter);
    }

    private string? FilterSummary()
    {
        if (!FilterActive) return null;
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(_config.SelectedWorld))           parts.Add(_config.SelectedWorld);
        else if (!string.IsNullOrEmpty(_config.SelectedDataCenter)) parts.Add(_config.SelectedDataCenter);
        else if (!string.IsNullOrEmpty(_config.SelectedRegion))     parts.Add($"All {_config.SelectedRegion}");
        if (!string.IsNullOrWhiteSpace(_config.SearchTerm))         parts.Add($"“{_config.SearchTerm.Trim()}”");
        return $"Filtered: {string.Join(" · ", parts)} — showing {_refresh.CurrentDJs.Count} of {_refresh.AllDJs.Count} DJs";
    }

    // ── Sidebar ──────────────────────────────────────────────────────────────

    private void DrawSidebar(float width)
    {
        float scale = ImGuiHelpers.GlobalScale;
        float gap   = 6f * scale;
        var   btn   = new Vector2(width - 8f * scale, 30f * scale);

        // Logo → website
        Plugin.Images.QueueLoad(ImageCacheService.SiteLogoUrl, ImageCacheService.SiteLogoKey);
        ImGui.SetCursorPos(new Vector2(4f * scale, 6f * scale));
        var logoPos = ImGui.GetCursorScreenPos();
        Ui.Logo(Plugin.Images.GetCached(ImageCacheService.SiteLogoKey), btn.X, false);
        ImGui.SetCursorScreenPos(logoPos);
        if (ImGui.InvisibleButton("##logolink", new Vector2(btn.X, btn.X)))
            Dalamud.Utility.Util.OpenLink("https://xivrolladeck.com");
        if (ImGui.IsItemHovered()) Ui.Tooltip("Open xivrolladeck.com");

        var linked = _config.IsLinked;
        var nav = new (MainTab Tab, FontAwesomeIcon Icon, string Label, int Badge)[]
        {
            (MainTab.LiveDjs,     FontAwesomeIcon.Headphones,    "Live DJs",                                  _refresh.CurrentDJs.Count),
            (MainTab.OpenVenues,  FontAwesomeIcon.DoorOpen,      "Open Venues",                               _refresh.CurrentVenues.Count),
            (MainTab.Events,      FontAwesomeIcon.CalendarCheck, "Events",                                    _refresh.CurrentEvents.Count),
            (MainTab.PartyFinder, FontAwesomeIcon.Users,         "Party Finder",                              _pfListingsCache.Count),
            (MainTab.FavDjs,      FontAwesomeIcon.Star,          linked ? "Fav DJs" : "Saved DJs",            _favLiveDjs),
            (MainTab.FavVenues,   FontAwesomeIcon.Heart,         linked ? "Fav Venues" : "Saved Venues",      _favLiveVenues),
        };

        ImGui.SetCursorPos(new Vector2(4f * scale, ImGui.GetCursorPosY() + gap));
        using (ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(0, gap)))
        {
            foreach (var (tab, icon, label, badge) in nav)
            {
                ImGui.SetCursorPosX(4f * scale);
                bool selected = tab == _current;
                var tip = badge > 0 ? $"{label} — {badge}" : label;
                if (Ui.SidebarButton($"nav{tab}", icon, tip, selected, btn, badge: badge))
                    _current = tab;
            }

            // Utilities pinned to the bottom: refresh, address book, settings
            float bottom = ImGui.GetWindowHeight() - 6f * scale;
            float y      = bottom - 3 * btn.Y - 2 * gap;
            ImGui.SetCursorPos(new Vector2(4f * scale, y));
            if (Ui.SidebarButton("utilRefresh", FontAwesomeIcon.Sync, "Refresh now", false, btn))
                _refresh.ForceRefresh();

            ImGui.SetCursorPosX(4f * scale);
            bool lsAvail = _lifestream.IsAvailable();
            if (Ui.SidebarButton("utilBook", FontAwesomeIcon.AddressBook,
                    lsAvail ? "Open Lifestream address book" : "Requires Lifestream plugin", false, btn, disabled: !lsAvail))
                _lifestream.TryOpenAddressBook();

            ImGui.SetCursorPosX(4f * scale);
            if (Ui.SidebarButton("utilSettings", FontAwesomeIcon.Cog, "Settings", false, btn))
                _plugin.OpenConfigUi();
        }
    }

    // ── Toolbar (search · DC filter · sort) ──────────────────────────────────

    private string DcLabel =>
        !string.IsNullOrEmpty(_config.SelectedDataCenter) ? _config.SelectedDataCenter!
      : !string.IsNullOrEmpty(_config.SelectedRegion)     ? $"All {_config.SelectedRegion}"
      : "All DCs";

    private bool HasDcFilter =>
        !string.IsNullOrEmpty(_config.SelectedDataCenter) || !string.IsNullOrEmpty(_config.SelectedRegion);

    /// <summary>
    /// One row of controls. Search and the DC filter apply to the live lists; sort applies
    /// everywhere. Every button is sized from the frame height, so the row is exact at any UI scale.
    /// </summary>
    private void DrawToolbar(string id, ref DjSortMode sortMode, Action? onSortChanged,
        bool search = true, bool dc = true, bool sort = true)
    {
        var   style = ImGui.GetStyle();
        float h     = ImGui.GetFrameHeight();
        float sp    = style.ItemSpacing.X;
        float avail = ImGui.GetContentRegionAvail().X;

        var   dcLabel = DcLabel;
        float dcW     = dc ? ImGui.CalcTextSize(dcLabel).X + style.FramePadding.X * 2f : 0f;
        float sortW   = sort ? h : 0f;
        bool  hasText = !string.IsNullOrEmpty(_config.SearchTerm);
        float clearW  = search && hasText ? h : 0f;

        int others = (clearW > 0 ? 1 : 0) + (dc ? 1 : 0) + (sort ? 1 : 0);
        float used = clearW + dcW + sortW + others * sp;
        bool first = true;

        if (search)
        {
            float searchW = MathF.Max(Ui.Scale(80f), avail - used);
            ImGui.SetNextItemWidth(searchW);
            string text = _config.SearchTerm ?? "";
            if (ImGui.InputTextWithHint($"##search_{id}", "Search DJs, venues or events…", ref text, 100))
            {
                _config.SearchTerm = text;
                _searchReprocessAt = DateTime.UtcNow.AddMilliseconds(250);
            }
            first = false;

            if (hasText)
            {
                ImGui.SameLine();
                if (Ui.FlatIconButton(FontAwesomeIcon.Times, $"clear_{id}", "Clear search", Ui.TextDim))
                {
                    _config.SearchTerm = "";
                    _searchReprocessAt = null;
                    _refresh.ReprocessCurrentData();
                }
            }
        }
        else if (dc || sort)
        {
            // No search box: right-align the remaining controls.
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, avail - (dcW + sortW + (dc && sort ? sp : 0f))));
        }

        if (dc)
        {
            if (!first) ImGui.SameLine();
            first = false;
            using (ImRaii.PushColor(ImGuiCol.Text, Ui.Accent, HasDcFilter))
            {
                if (ImGui.Button($"{dcLabel}##dc_{id}")) ImGui.OpenPopup($"QuickDC_{id}");
            }
            if (ImGui.IsItemHovered()) Ui.Tooltip("Filter by Data Center");
            DrawDcFilterPopup($"QuickDC_{id}");
        }

        if (sort)
        {
            if (!first) ImGui.SameLine();
            bool active = sortMode != DjSortMode.Random;
            if (Ui.FlatIconButton(FontAwesomeIcon.SortAmountDown, $"sort_{id}",
                    active ? $"Sorted: {SortLabel(sortMode)}" : "Sort", active ? Ui.Accent : null))
                ImGui.OpenPopup($"SortPopup_{id}");

            if (ImGui.BeginPopup($"SortPopup_{id}"))
            {
                foreach (var (mode, label) in SortModes)
                {
                    if (ImGui.Selectable(label, sortMode == mode))
                    {
                        sortMode = mode;
                        onSortChanged?.Invoke();
                    }
                    if (mode == DjSortMode.Proximity && ImGui.IsItemHovered())
                        Ui.Tooltip("Sorts by proximity to your current housing plot.\nHas no effect outside housing areas.");
                }
                ImGui.EndPopup();
            }
        }

        ImGui.Spacing();
    }

    private static readonly (DjSortMode Mode, string Label)[] SortModes =
    {
        (DjSortMode.Random,       "Random (default)"),
        (DjSortMode.ViewerCount,  "Viewers (high → low)"),
        (DjSortMode.Alphabetical, "Alphabetical"),
        (DjSortMode.DataCenter,   "By Datacenter"),
        (DjSortMode.Proximity,    "Nearest to me"),
    };

    private static string SortLabel(DjSortMode mode) =>
        SortModes.FirstOrDefault(s => s.Mode == mode).Label ?? mode.ToString();

    /// <summary>Region/DC filter popup body, opened by the DC button in the toolbar.</summary>
    private void DrawDcFilterPopup(string popupId)
    {
        if (!ImGui.BeginPopup(popupId)) return;

        if (ImGui.Selectable("All DCs", !HasDcFilter))
            ApplyDcFilter("", "");
        ImGui.Separator();
        foreach (var (region, dcs) in RegionData.Regions)
        {
            ImGui.TextColored(Ui.TextFaint, region);
            if (ImGui.Selectable($"  All {region}", _config.SelectedRegion == region && string.IsNullOrEmpty(_config.SelectedDataCenter)))
                ApplyDcFilter(region, "");
            foreach (var dc in dcs.Keys)
            {
                if (ImGui.Selectable($"    {dc}", _config.SelectedDataCenter == dc))
                    ApplyDcFilter("", dc);
            }
        }
        ImGui.EndPopup();
    }

    private void ApplyDcFilter(string region, string dataCenter)
    {
        _config.SelectedRegion     = region;
        _config.SelectedDataCenter = dataCenter;
        _config.SelectedWorld      = "";
        _plugin.SaveConfig();
        _refresh.ReprocessCurrentData();
    }

    // ── Tabs ─────────────────────────────────────────────────────────────────

    private void EmptyListState(string noneMessage)
    {
        if (_refresh.LastUpdated == DateTime.MinValue)
            Ui.EmptyState("Loading live data…");
        else if (FilterActive)
            Ui.EmptyState("Nothing matches your filters", "Clear the search or pick \"All DCs\" to see everything.");
        else
            Ui.EmptyState(noneMessage, "The night is young. Check back soon.");
    }

    private void DrawLiveDjs()
    {
        var djs = _refresh.CurrentDJs;
        Ui.SectionHeader("Live DJs", $"— {djs.Count}");
        DrawToolbar("dj", ref _djSortMode, () =>
        {
            _config.DefaultSortMode = _djSortMode;
            _plugin.SaveConfig();
        });

        if (djs.Count == 0) { EmptyListState("No DJs currently live"); return; }

        var sorted = _sortedDjs.Get(_refresh.DataVersion, _favorites.Version, _djSortMode, LocFor(_djSortMode),
            () => ApplySort(_refresh.CurrentDJs, _djSortMode));
        _djList.Draw("live", sorted);
    }

    private void DrawOpenVenues()
    {
        var venues = _refresh.CurrentVenues;
        Ui.SectionHeader("Open Venues", $"— {venues.Count}");
        DrawToolbar("venue", ref _venueSortMode, () =>
        {
            _config.DefaultVenueSortMode = _venueSortMode;
            _plugin.SaveConfig();
        });

        if (venues.Count == 0) { EmptyListState("No venues currently open"); return; }

        var sorted = _sortedVenues.Get(_refresh.DataVersion, _favorites.Version, _venueSortMode, LocFor(_venueSortMode),
            () => ApplyVenueSort(_refresh.CurrentVenues, _venueSortMode));
        _venueList.Draw("open", sorted);
    }

    private void DrawEvents()
    {
        var events = _refresh.CurrentEvents;
        Ui.SectionHeader("Events", $"— {events.Count}");
        var unusedSort = DjSortMode.Random;
        DrawToolbar("events", ref unusedSort, null, sort: false);

        if (events.Count == 0)
        {
            EmptyListState("No events right now");
            if (!FilterActive && _refresh.LastUpdated != DateTime.MinValue)
            {
                ImGui.Spacing();
                const string label = "Visit xivrolladeck.com for upcoming events";
                float w = ImGui.CalcTextSize(label).X;
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (ImGui.GetContentRegionAvail().X - w) * 0.5f));
                ImGui.TextColored(Ui.Blue, label);
                if (ImGui.IsItemHovered()) { ImGui.SetMouseCursor(ImGuiMouseCursor.Hand); Ui.Tooltip("Open xivrolladeck.com"); }
                if (ImGui.IsItemClicked()) Dalamud.Utility.Util.OpenLink("https://xivrolladeck.com");
            }
            return;
        }

        _eventList.Draw(events, _refresh.AllDJs);
    }

    private void DrawPartyFinder()
    {
        var listings  = _pfListingsCache;
        int matched   = listings.Count(l => l.HasRolladeckMatch);
        int unmatched = listings.Count - matched;

        Ui.SectionHeader("Party Finder", listings.Count == 0
            ? "— none detected"
            : $"— {listings.Count} venue{(listings.Count == 1 ? "" : "s")} · {matched} matched · {unmatched} unknown");
        ImGui.Spacing();

        if (listings.Count == 0)
        {
            Ui.EmptyState("No venue listings detected in Party Finder.", "Open Party Finder to see enriched venue listings here.");
            return;
        }

        _pfList.Draw(listings);
    }

    private void DrawFavDjs()
    {
        // Unfiltered live list — a saved DJ streaming on a filtered-out DC is still live.
        var live = _sortedSavedLiveDjs.Get(
            _refresh.DataVersion, _favorites.Version, _savedDjSortMode, LocFor(_savedDjSortMode),
            () => ApplySort(_favorites.GetTrackedLiveDjs(_refresh.AllDJs), _savedDjSortMode));

        var offline = _sortedSavedOfflineDjs.Get(
            _refresh.DataVersion, _favorites.Version, _savedDjSortMode, LocFor(_savedDjSortMode),
            () =>
            {
                var liveKeys = _favorites.GetTrackedLiveDjs(_refresh.AllDJs)
                    .Select(dj => _favorites.GetDjKey(dj))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                return ApplySort(
                    _favorites.SavedDjCache.Values.Where(t => !liveKeys.Contains(_favorites.GetDjKey(t))),
                    _savedDjSortMode);
            });

        Ui.SectionHeader(_config.IsLinked ? "Favorite DJs" : "Saved DJs", $"— {live.Count} live · {offline.Count} offline");
        DrawAddDjRow();

        _djList.Draw("fav", live, offline);
    }

    private void DrawFavVenues()
    {
        // Unfiltered live list — a saved venue open on a filtered-out DC is still live.
        var open = _sortedSavedLiveVenues.Get(
            _refresh.DataVersion, _favorites.Version, _savedVenueSortMode, LocFor(_savedVenueSortMode),
            () => ApplyVenueSort(_favorites.GetTrackedLiveVenues(_refresh.AllVenues), _savedVenueSortMode));

        var closed = _sortedSavedOfflineVenues.Get(
            _refresh.DataVersion, _favorites.Version, _savedVenueSortMode, LocFor(_savedVenueSortMode),
            () =>
            {
                var liveKeys = _favorites.GetTrackedLiveVenues(_refresh.AllVenues)
                    .Select(v => _favorites.GetVenueKey(v))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                return ApplyVenueSort(
                    _favorites.SavedVenueCache.Values.Where(t => !liveKeys.Contains(_favorites.GetVenueKey(t))),
                    _savedVenueSortMode);
            });

        Ui.SectionHeader(_config.IsLinked ? "Favorite Venues" : "Saved Venues", $"— {open.Count} open · {closed.Count} closed");
        DrawAddVenueRow();

        _venueList.Draw("fav", open, closed);
    }

    // ── Add favorites (Fav tabs) ─────────────────────────────────────────────

    /// <summary>
    /// "Add DJ by name" so DJs can be favorited while offline, with the sort button at the
    /// right. Name-keyed (local); in linked mode it syncs once the DJ is seen live.
    /// </summary>
    private void DrawAddDjRow()
    {
        var   style = ImGui.GetStyle();
        float h     = ImGui.GetFrameHeight();
        float sp    = style.ItemSpacing.X;

        ImGui.SetNextItemWidth(MathF.Max(Ui.Scale(80f), ImGui.GetContentRegionAvail().X - 2 * h - 2 * sp));
        bool submitted = ImGui.InputTextWithHint("##addDjByName", "Add DJ by name…", ref _addDjName, 64,
            ImGuiInputTextFlags.EnterReturnsTrue);

        ImGui.SameLine();
        bool clicked = Ui.FlatIconButton(FontAwesomeIcon.Plus, "addDjBtn",
            "Track this DJ so you're notified when they go live.\nThe name must match their Rolladeck DJ name.", Ui.Accent);

        ImGui.SameLine();
        DrawSortButton("favdj", ref _savedDjSortMode, () =>
        {
            _config.DefaultSavedDjSortMode = _savedDjSortMode;
            _plugin.SaveConfig();
        });

        if ((submitted || clicked) && !string.IsNullOrWhiteSpace(_addDjName))
        {
            AddDjByName(_addDjName);
            _addDjName = "";
        }

        // There's no "all DJs" directory API (unlike venues) — only currently-live
        // DJs are exposed. Suggestions are drawn instead from every DJ name the
        // plugin has actually seen: live, previously saved, or in an event lineup.
        if (_addDjName.Length >= 2)
        {
            var matches = GetKnownDjCandidates()
                .Where(dj => dj.DjName.Contains(_addDjName, StringComparison.OrdinalIgnoreCase))
                .DistinctBy(dj => dj.DjName, StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();

            if (matches.Count == 0)
            {
                Ui.Dim("  No known matches — press Enter or + to add anyway");
            }
            else
            {
                foreach (var dj in matches)
                {
                    var label = string.IsNullOrEmpty(dj.VenueName) ? dj.DjName : $"{dj.DjName}  ({dj.VenueName})";
                    if (ImGui.Selectable($"  {label}##addDj_{dj.DjName}"))
                    {
                        if (!_favorites.IsTracked(dj))
                            _favorites.ToggleDj(dj);
                        _addDjName = "";
                    }
                }
            }
        }
        ImGui.Spacing();
    }

    /// <summary>"Add venue" search on the Fav Venues tab — matches the full venue directory.</summary>
    private void DrawAddVenueRow()
    {
        var   style = ImGui.GetStyle();
        float h     = ImGui.GetFrameHeight();
        float sp    = style.ItemSpacing.X;

        ImGui.SetNextItemWidth(MathF.Max(Ui.Scale(80f), ImGui.GetContentRegionAvail().X - h - sp));
        ImGui.InputTextWithHint("##addVenueSearch", "Add venue from directory…", ref _addVenueSearch, 64);
        if (ImGui.IsItemHovered())
            Ui.Tooltip("Search the Rolladeck venue directory and click a result to save it.");

        ImGui.SameLine();
        DrawSortButton("favvenue", ref _savedVenueSortMode, () =>
        {
            _config.DefaultSavedVenueSortMode = _savedVenueSortMode;
            _plugin.SaveConfig();
        });

        if (_addVenueSearch.Length >= 2)
        {
            var matches = Plugin.VenueDirectory.Venues
                .Where(v => v.Name.Contains(_addVenueSearch, StringComparison.OrdinalIgnoreCase))
                .Take(8)
                .ToList();

            if (matches.Count == 0)
            {
                Ui.Dim(Plugin.VenueDirectory.IsLoaded
                    ? "  No matching venues in the directory"
                    : "  Venue directory not loaded yet…");
            }
            else
            {
                foreach (var m in matches)
                {
                    var label = string.IsNullOrWhiteSpace(m.Server) ? m.Name : $"{m.Name}  ({m.Server})";
                    if (ImGui.Selectable($"  {label}##addVenue_{m.Id}"))
                    {
                        var stub = MakeVenueStub(m);
                        if (!_favorites.IsTracked(stub))
                            _favorites.ToggleVenue(stub);
                        _addVenueSearch = "";
                    }
                }
            }
        }
        ImGui.Spacing();
    }

    /// <summary>Sort-only button (+ popup) for the Fav tabs, where search and DC filter don't apply.</summary>
    private void DrawSortButton(string id, ref DjSortMode sortMode, Action onSortChanged)
    {
        bool active = sortMode != DjSortMode.Random;
        if (Ui.FlatIconButton(FontAwesomeIcon.SortAmountDown, $"sort_{id}",
                active ? $"Sorted: {SortLabel(sortMode)}" : "Sort", active ? Ui.Accent : null))
            ImGui.OpenPopup($"SortPopup_{id}");

        if (!ImGui.BeginPopup($"SortPopup_{id}")) return;
        foreach (var (mode, label) in SortModes)
        {
            if (ImGui.Selectable(label, sortMode == mode))
            {
                sortMode = mode;
                onSortChanged();
            }
            if (mode == DjSortMode.Proximity && ImGui.IsItemHovered())
                Ui.Tooltip("Sorts by proximity to your current housing plot.\nHas no effect outside housing areas.");
        }
        ImGui.EndPopup();
    }

    private void AddDjByName(string name)
    {
        // Prefer a known DJ object (avatar, twitch URL, etc.) over a bare stub
        // when the typed name exactly matches one we've already seen.
        var known = GetKnownDjCandidates()
            .FirstOrDefault(dj => string.Equals(dj.DjName, name.Trim(), StringComparison.OrdinalIgnoreCase));
        var dj = known ?? new LiveDJ { DjName = name.Trim() };
        if (!_favorites.IsTracked(dj))
            _favorites.ToggleDj(dj);
    }

    private IEnumerable<LiveDJ> GetKnownDjCandidates()
    {
        foreach (var dj in _refresh.AllDJs) yield return dj;
        foreach (var dj in _favorites.SavedDjCache.Values) yield return dj;
        foreach (var ev in _refresh.AllEvents)
            foreach (var entry in ev.Lineup)
                if (!string.IsNullOrWhiteSpace(entry.DjName))
                    yield return new LiveDJ { DjName = entry.DjName, DjId = entry.DjId };
    }

    private static Venue MakeVenueStub(VenueInfo info)
    {
        var addr = info.District != null && info.Ward != null && info.Plot != null
            ? $"{info.District}, Ward {info.Ward}, Plot {info.Plot}"
            : "";
        var dj = new LiveDJ
        {
            VenueName      = info.Name,
            VenueId        = info.Id,
            World          = info.Server,
            DataCenter     = info.Datacenter,
            District       = info.District,
            Ward           = info.Ward,
            Plot           = info.Plot,
            Lifestream     = info.Lifestream,
            VenueLogoUrl   = info.LogoUrl,
            VenueBannerUrl = info.BannerUrl,
        };
        var venue = new Venue(info.Name, addr, dj) { Ward = info.Ward, Plot = info.Plot };
        if (Enum.TryParse<HousingZone>(info.District?.Replace(" ", "") ?? "", true, out var zone))
            venue.Zone = zone;
        return venue;
    }

    // ── Sorting ──────────────────────────────────────────────────────────────

    private List<LiveDJ> ApplySort(IEnumerable<LiveDJ> source, DjSortMode mode) => mode switch
    {
        DjSortMode.ViewerCount  => source.OrderByDescending(d => d.ViewerCount).ToList(),
        DjSortMode.Alphabetical => source.OrderBy(d => d.DjName, StringComparer.OrdinalIgnoreCase).ToList(),
        DjSortMode.DataCenter   => source.OrderBy(d => d.DataCenter, StringComparer.OrdinalIgnoreCase)
                                         .ThenBy(d => d.DjName, StringComparer.OrdinalIgnoreCase).ToList(),
        DjSortMode.Proximity    => source.OrderBy(d => ProximityScore(d, Plugin.HousingDetector?.CurrentPlayerLocation))
                                         .ThenBy(d => d.DjName, StringComparer.OrdinalIgnoreCase).ToList(),
        _                       => source.ToList()
    };

    private List<Venue> ApplyVenueSort(IEnumerable<Venue> source, DjSortMode mode) => mode switch
    {
        DjSortMode.ViewerCount  => source.OrderByDescending(v => v.Dj?.ViewerCount ?? 0).ToList(),
        DjSortMode.Alphabetical => source.OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToList(),
        DjSortMode.DataCenter   => source.OrderBy(v => v.DataCenter, StringComparer.OrdinalIgnoreCase)
                                         .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToList(),
        DjSortMode.Proximity    => source.OrderBy(v => ProximityScore(v, Plugin.HousingDetector?.CurrentPlayerLocation))
                                         .ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToList(),
        _                       => source.ToList()
    };

    private static int ProximityScore(LiveDJ dj, PlayerLocation? loc)
    {
        if (loc == null) return 6;
        if (!Match(dj.Region,     loc.Region))     return 6;
        if (!Match(dj.DataCenter, loc.DataCenter)) return 5;
        if (!Match(dj.World,      loc.World))      return 4;
        if (loc.District == null || !Match(dj.District, loc.District)) return 3;
        if (loc.Ward == null || dj.Ward == null || dj.Ward != loc.Ward) return 2;
        if (loc.Plot == null || dj.Plot == null || dj.Plot != loc.Plot) return 1;
        return 0;
    }

    private static int ProximityScore(Venue venue, PlayerLocation? loc)
    {
        if (loc == null) return 6;
        if (!Match(venue.Dj?.Region, loc.Region))     return 6;
        if (!Match(venue.DataCenter, loc.DataCenter)) return 5;
        if (!Match(venue.World,      loc.World))      return 4;
        var dist = ZoneToDistrict(venue.Zone);
        if (loc.District == null || !Match(dist, loc.District)) return 3;
        if (loc.Ward == null || venue.Ward == null || venue.Ward != loc.Ward) return 2;
        if (loc.Plot == null || venue.Plot == null || venue.Plot != loc.Plot) return 1;
        return 0;
    }

    private static bool Match(string? a, string? b) =>
        !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string? ZoneToDistrict(HousingZone? zone) => zone switch
    {
        HousingZone.Mist         => "Mist",
        HousingZone.LavenderBeds => "Lavender Beds",
        HousingZone.Goblet       => "Goblet",
        HousingZone.Shirogane    => "Shirogane",
        HousingZone.Empyreum     => "Empyreum",
        _                        => null
    };
}
