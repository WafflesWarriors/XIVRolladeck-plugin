using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using System;
using System.Linq;
using System.Numerics;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class MainWindow : Window, IDisposable
{
    private DjSortMode _djSortMode;
    private DjSortMode _venueSortMode;
    private DjSortMode _savedDjSortMode;
    private DjSortMode _savedVenueSortMode;
    private TabTarget? _pendingTab;

    private static readonly Vector2 DefaultWindowSize = new(530f, 800f);

    private float _lastWindowWidth  = 530f;
    private bool  _wasPfVisible     = false;
    private bool  _resetSizePending = false;

    // Actual rendered widths of right-aligned button blocks, measured after drawing
    // and reused as the anchor next frame. Estimates from CalcTextSize drift from the
    // true rendered width at non-100% UI scales; GetItemRectSize is always exact.
    private float _headerIconsW = 0f;
    private readonly System.Collections.Generic.Dictionary<string, float> _rightBlockWidths = new();

    // Debounce search filtering so typing doesn't refilter + notify on every keystroke.
    private DateTime? _searchReprocessAt;

    // Add-favorite inputs on the Saved tabs.
    private string _addDjName      = "";
    private string _addVenueSearch = "";

    // PF venue listings (with open-venue suppression) recomputed at most every 500ms
    // instead of every frame.
    private System.Collections.Generic.List<EnrichedPFListing> _pfListingsCache = new();
    private DateTime _pfListingsNextRefresh = DateTime.MinValue;

    /// <summary>
    /// Per-tab derived-list cache. Draw() runs every frame, but the underlying data
    /// only changes when the data/favorites versions bump, the sort mode changes, or
    /// (for proximity sort) the player moves — so recompute only then.
    /// </summary>
    private sealed class CachedList<T>
    {
        private int _dataV = -1, _favV = -1;
        private DjSortMode _mode;
        private PlayerLocation? _loc;
        private System.Collections.Generic.List<T> _list = new();

        public System.Collections.Generic.List<T> Get(int dataV, int favV, DjSortMode mode, PlayerLocation? loc,
            Func<System.Collections.Generic.List<T>> compute)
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

    public void RequestSizeReset()
    {
        Size = DefaultWindowSize;
        SizeCondition = ImGuiCond.Always;
        _resetSizePending = true;
    }

    private readonly RefreshController _refresh;
    private readonly FavoritesManager  _favorites;
    private readonly DJCard            _djCard;
    private readonly VenueCard         _venueCard;
    private readonly EventCard         _eventCard;
    private readonly PartyFinderCard _pfCard;
    private readonly Plugin            _plugin;
    private readonly Configuration     _config;
    private readonly IPCLifestream     _lifestream;

    public MainWindow(RefreshController refresh, FavoritesManager favorites, Configuration config, Plugin plugin,
                      IPluginLog log, IPCLifestream lifestream, INotificationManager notifications, ImageCacheService images)
        : base("XIV Rolladeck##MainWindow",
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        _refresh = refresh;
        _favorites = favorites;
        _config = config;
        _plugin = plugin;
        _lifestream = lifestream;

        _djSortMode         = config.DefaultSortMode;
        _venueSortMode      = config.DefaultVenueSortMode;
        _savedDjSortMode    = config.DefaultSavedDjSortMode;
        _savedVenueSortMode = config.DefaultSavedVenueSortMode;

        _djCard    = new DJCard(_config, _favorites, images, _refresh, log, lifestream, notifications);
        _venueCard = new VenueCard(_config, _favorites, log, lifestream, notifications, images);
        _pfCard    = new PartyFinderCard(lifestream, notifications, images);
        _eventCard = new EventCard(_config, images, lifestream, notifications, log);

        Size = DefaultWindowSize;
        SizeCondition = ImGuiCond.FirstUseEver;

        TitleBarButtons.Add(new TitleBarButton
        {
            Icon        = FontAwesomeIcon.Cog,
            Click       = _ => _plugin.OpenConfigUi(),
            ShowTooltip = () => ImGui.SetTooltip("Configuration")
        });
    }

    public void Dispose() { }

    public void RequestTabSwitch(TabTarget tab)
    {
        _pendingTab = tab;
    }

    public override unsafe void PreDraw()
    {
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
            float gap = 4f.Scaled();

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

        DrawHeader();
        ImGui.Separator();
        DrawContent();
    }

    private const string LogoKey = "__rolladeck_logo__";
    private const string LogoUrl = "https://xivrolladeck.com/images/XIVRolladeckLogo.png";

    private void DrawHeader()
    {
        var style = ImGui.GetStyle();
        float spacing          = 6f.Scaled();
        float rightPad         = 3f.Scaled();
        float clearButtonWidth = ImGui.GetFrameHeight();

        // Estimate for the first frame only; afterwards _headerIconsW holds the
        // actual rendered width of the sync + address book block from last frame,
        // which is exact at any UI scale.
        ImGui.PushFont(UiBuilder.IconFont);
        float estIconsW = ImGui.CalcTextSize(FontAwesomeIcon.Sync.ToIconString()).X
                        + ImGui.CalcTextSize(FontAwesomeIcon.AddressBook.ToIconString()).X
                        + style.FramePadding.X * 4f + spacing;
        ImGui.PopFont();
        float iconsW = _headerIconsW > 0f ? _headerIconsW : estIconsW;

        float logoSize = ImGui.GetTextLineHeight() * 1.15f
                       + style.ItemSpacing.Y
                       + ImGui.GetFrameHeight();

        // ── Logo ────────────────────────────────────────────────────────────
        Plugin.Images.QueueLoad(LogoUrl, LogoKey);
        var logoTex = Plugin.Images.GetCached(LogoKey);
        if (logoTex is ISharedImmediateTexture shared)
        {
            var wrap = shared.GetWrapOrEmpty();
            if (wrap != null)
            {
                var pos      = ImGui.GetCursorScreenPos();
                var drawList = ImGui.GetWindowDrawList();
                drawList.AddImageRounded(
                    wrap.Handle, pos, new Vector2(pos.X + logoSize, pos.Y + logoSize),
                    new Vector2(0, 0), new Vector2(1, 1),
                    ImGui.GetColorU32(new Vector4(1, 1, 1, 1)), 4f.Scaled());
            }
        }
        var logoScreenPos = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(logoSize, logoSize));
        ImGui.SetCursorScreenPos(logoScreenPos);
        if (ImGui.InvisibleButton("##logolink", new Vector2(logoSize, logoSize)))
            Dalamud.Utility.Util.OpenLink("https://xivrolladeck.com");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Open xivrolladeck.com");
        ImGui.SameLine(0, 8f.Scaled());

        float contentRight   = ImGui.GetContentRegionMax().X;
        float groupStartX    = ImGui.GetCursorPosX();
        float buttonAnchorX  = contentRight - iconsW - rightPad;
        float searchBarWidth = buttonAnchorX - groupStartX - clearButtonWidth - (spacing * 2);

        // ── Right group: Title row (line 1) + Search row (line 2) ───────────
        ImGui.BeginGroup();

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextColored(new Vector4(1f, 0.42f, 0.55f, 1f), "XIV ROLLADECK");
        ImGui.SetWindowFontScale(1.0f);

        ImGui.SameLine();
        string statusText = _refresh.LastUpdated > DateTime.MinValue
            ? (DateTime.Now - _refresh.LastUpdated).TotalMinutes < 1
                ? "Updated just now"
                : $"Updated {(int)(DateTime.Now - _refresh.LastUpdated).TotalMinutes}m ago"
            : "Loading…";
        float statusWidth = ImGui.CalcTextSize(statusText).X;
        ImGui.SetCursorPosX(contentRight - statusWidth);
        ImGui.TextDisabled(statusText);

        ImGui.PushItemWidth(searchBarWidth);
        string search = _config.SearchTerm ?? "";
        if (ImGui.InputText("##SearchBar", ref search, 100))
        {
            _config.SearchTerm = search;
            _searchReprocessAt = DateTime.UtcNow.AddMilliseconds(250);
        }

        if (string.IsNullOrEmpty(search) && !ImGui.IsItemActive())
        {
            var pos = ImGui.GetItemRectMin();
            ImGui.SetCursorScreenPos(new Vector2(pos.X + style.FramePadding.X, pos.Y + style.FramePadding.Y));
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 1f, 0.35f));
            ImGui.TextUnformatted("Search DJs, Venues or Events…");
            ImGui.PopStyleColor();
        }

        ImGui.SameLine(0, 2f.Scaled());

        if (!string.IsNullOrEmpty(_config.SearchTerm))
        {
            if (ImGui.Button("X", new Vector2(clearButtonWidth, 0)))
            {
                _config.SearchTerm = "";
                _searchReprocessAt = null;
                _refresh.ReprocessCurrentData();
            }
        }
        else
        {
            ImGui.Dummy(new Vector2(clearButtonWidth, 0));
        }

        // SetCursorPosX (not SameLine's absolute offset) — SameLine offsets are
        // shifted by the enclosing group's origin, which grows with UI scale.
        ImGui.SameLine();
        ImGui.SetCursorPosX(buttonAnchorX);

        ImGui.BeginGroup();

        ImGui.PushFont(UiBuilder.IconFont);
        if (ImGui.Button($"{FontAwesomeIcon.Sync.ToIconString()}##refresh"))
            _refresh.ForceRefresh();
        ImGui.PopFont();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Refresh");

        ImGui.SameLine(0, spacing);

        bool lifestreamAvail = _lifestream.IsAvailable();
        if (!lifestreamAvail) ImGui.BeginDisabled();
        ImGui.PushFont(UiBuilder.IconFont);
        if (ImGui.Button($"{FontAwesomeIcon.AddressBook.ToIconString()}##openAddressBook"))
            _lifestream.TryOpenAddressBook();
        ImGui.PopFont();
        if (!lifestreamAvail) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(lifestreamAvail ? "Open Address Book" : "Requires Lifestream plugin");

        ImGui.EndGroup();
        _headerIconsW = ImGui.GetItemRectSize().X; // actual width → exact anchor next frame

        ImGui.EndGroup();
    }

    private void DrawContent()
    {
        ImGui.BeginChild("TabContainer", new Vector2(0, 0), false);

        if (ImGui.BeginTabBar("RolladeckTabs"))
        {
            var pending = _pendingTab;
            _pendingTab = null;

            var venueFlags = pending == TabTarget.OpenVenues  ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
            var pfFlags    = pending == TabTarget.PartyFinder ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;

            if (ImGui.BeginTabItem("Live DJs"))
            {
                DrawLiveDjsTab();
                ImGui.EndTabItem();
            }

            
            if (ImGui.BeginTabItem("Open Venues", venueFlags))
            {
                DrawLiveVenuesTab();
                ImGui.EndTabItem();
            }

            // Events tab — shown when there are events, always present but with count badge
            var evCount = _refresh.CurrentEvents.Count;
            var evLabel = evCount > 0 ? $"Events ({evCount})###EventsTab" : "Events###EventsTab";
            if (ImGui.BeginTabItem(evLabel))
            {
                DrawEventsTab();
                ImGui.EndTabItem();
            }

            // Suppress PF listings for venues already confirmed open in Open Venues —
            // those get a [PF] badge on their Open Venues card instead.
            // Recomputed on a short interval rather than every frame.
            if (DateTime.UtcNow >= _pfListingsNextRefresh)
            {
                _pfListingsNextRefresh = DateTime.UtcNow.AddMilliseconds(500);
                var liveAddrs = _refresh.CurrentVenues
                    .Where(v => v.Dj?.District != null && v.Dj.Ward.HasValue && v.Dj.Plot.HasValue)
                    .Select(v => (v.Dj!.District!.ToLowerInvariant(), v.Dj.Ward, v.Dj.Plot))
                    .ToHashSet();
                _pfListingsCache = Plugin.PartyFinderMonitor.VenueListings
                    .Where(l => !liveAddrs.Contains(
                        (l.Address?.District?.ToLowerInvariant() ?? "", l.Address?.Ward, l.Address?.Plot)))
                    .ToList();
            }
            var pfListings = _pfListingsCache;
            string pfLabel = pfListings.Count > 0
                ? $"Party Finder ({pfListings.Count})##pfinder"
                : "Party Finder##pfinder";
            //bool pfOpen = true;
            if (ImGui.BeginTabItem(pfLabel, pfFlags))
            {
                DrawPartyFinderTab(pfListings);
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem(_config.IsLinked ? "Fav DJs" : "Saved DJs"))
            {
                DrawSavedDjsTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem(_config.IsLinked ? "Fav Venues" : "Saved Venues"))
            {
                DrawSavedVenuesTab();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        ImGui.EndChild();
    }

    /// <summary>
    /// Draws the unified tab header: purple title+count on the left,
    /// [All DCs] [Card/Compact toggle] [Sort] right-aligned.
    /// </summary>
    private void DrawTabHeader(string title, int count, string sortPopupId,
        ref DjSortMode sortMode, Action onSortChanged)
    {
        var contentRight = ImGui.GetContentRegionMax().X;
        var style        = ImGui.GetStyle();

        float btnSpacing = 4f.Scaled();

        bool isCompact  = _config.CardViewMode == ViewMode.Compact;
        var  toggleIcon = isCompact ? FontAwesomeIcon.Th : FontAwesomeIcon.List;

        bool hasDcFilter = !string.IsNullOrEmpty(_config.SelectedDataCenter) || !string.IsNullOrEmpty(_config.SelectedRegion);
        string dcLabel   = !string.IsNullOrEmpty(_config.SelectedDataCenter) ? _config.SelectedDataCenter!
                         : !string.IsNullOrEmpty(_config.SelectedRegion)     ? $"All {_config.SelectedRegion}"
                         : "All DCs";

        // First-frame estimate only; afterwards use the actual rendered block width
        // measured below, which is exact at any UI scale.
        ImGui.PushFont(UiBuilder.IconFont);
        float estBlockW = ImGui.CalcTextSize(toggleIcon.ToIconString()).X
                        + ImGui.CalcTextSize(FontAwesomeIcon.Filter.ToIconString()).X
                        + style.FramePadding.X * 4f + btnSpacing * 2f;
        ImGui.PopFont();
        estBlockW += ImGui.CalcTextSize(dcLabel).X + style.FramePadding.X * 2f;

        float rightBlockW = _rightBlockWidths.TryGetValue(sortPopupId, out var storedW) && storedW > 0f
            ? storedW
            : estBlockW;

        // ── Title ───────────────────────────────────────────────────────────
        ImGui.SetWindowFontScale(1.25f);
        ImGui.TextColored(new Vector4(0.85f, 0.75f, 1f, 1f), $"{title} — {count}");
        ImGui.SetWindowFontScale(1.0f);

        // ── DC filter button ─────────────────────────────────────────────────
        ImGui.SameLine();
        ImGui.SetCursorPosX(contentRight - rightBlockW);
        ImGui.BeginGroup();
        if (hasDcFilter) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.85f, 0.2f, 1f));
        if (ImGui.Button($"{dcLabel}##dchdr_{sortPopupId}")) ImGui.OpenPopup($"QuickDC_{sortPopupId}");
        if (hasDcFilter) ImGui.PopStyleColor();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Filter by Data Center");

        DrawDcFilterPopup($"QuickDC_{sortPopupId}");

        // ── Card/Compact toggle ──────────────────────────────────────────────
        ImGui.SameLine(0, btnSpacing);
        if (isCompact) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.85f, 0.2f, 1f));
        ImGui.PushFont(UiBuilder.IconFont);
        if (ImGui.Button($"{toggleIcon.ToIconString()}##viewtoggle_{sortPopupId}"))
        {
            _config.CardViewMode = isCompact ? ViewMode.Card : ViewMode.Compact;
            _plugin.SaveConfig();
        }
        ImGui.PopFont();
        if (isCompact) ImGui.PopStyleColor();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(isCompact ? "Switch to Card view" : "Switch to Compact view");

        // ── Sort button ──────────────────────────────────────────────────────
        ImGui.SameLine(0, btnSpacing);
        bool sortActive = sortMode != DjSortMode.Random;
        if (sortActive) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.85f, 0.2f, 1f));
        ImGui.PushFont(UiBuilder.IconFont);
        if (ImGui.Button($"{FontAwesomeIcon.Filter.ToIconString()}##sort_{sortPopupId}"))
            ImGui.OpenPopup(sortPopupId);
        ImGui.PopFont();
        if (sortActive) ImGui.PopStyleColor();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Sort");

        if (ImGui.BeginPopup(sortPopupId))
        {
            if (ImGui.Selectable("Random (default)",    sortMode == DjSortMode.Random))       { sortMode = DjSortMode.Random;       onSortChanged(); }
            if (ImGui.Selectable("Viewers (high → low)", sortMode == DjSortMode.ViewerCount)) { sortMode = DjSortMode.ViewerCount;  onSortChanged(); }
            if (ImGui.Selectable("Alphabetical",         sortMode == DjSortMode.Alphabetical)) { sortMode = DjSortMode.Alphabetical; onSortChanged(); }
            if (ImGui.Selectable("By Datacenter",        sortMode == DjSortMode.DataCenter))   { sortMode = DjSortMode.DataCenter;   onSortChanged(); }
            if (ImGui.Selectable("Nearest to me",        sortMode == DjSortMode.Proximity))    { sortMode = DjSortMode.Proximity;    onSortChanged(); }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Sorts by proximity to your current housing plot.\nHas no effect outside housing areas.");
            ImGui.EndPopup();
        }

        ImGui.EndGroup();
        _rightBlockWidths[sortPopupId] = ImGui.GetItemRectSize().X; // actual width → exact anchor next frame

        ImGui.Spacing();
    }

    private void DrawLiveDjsTab()
    {
        var djs = _refresh.CurrentDJs;

        DrawTabHeader("Live DJs", djs.Count, "DjSortPopup", ref _djSortMode, () =>
        {
            _config.DefaultSortMode = _djSortMode;
            _plugin.SaveConfig();
        });

        if (djs.Count == 0)
        {
            DrawEmptyState("No DJs currently live");
            return;
        }

        var sorted = _sortedDjs.Get(_refresh.DataVersion, _favorites.Version, _djSortMode, LocFor(_djSortMode),
            () => ApplySort(_refresh.CurrentDJs, _djSortMode));

        ImGui.BeginChild("DJListRegion", new Vector2(0, -5f.Scaled()), true);
        foreach (var dj in sorted)
            _djCard.Draw(dj, _config.CardViewMode);
        ImGui.EndChild();
    }

    private void DrawLiveVenuesTab()
    {
        var venues = _refresh.CurrentVenues;

        DrawTabHeader("Open Venues", venues.Count, "VenueSortPopup", ref _venueSortMode, () =>
        {
            _config.DefaultVenueSortMode = _venueSortMode;
            _plugin.SaveConfig();
        });

        if (venues.Count == 0)
        {
            DrawEmptyState("No venues currently open");
            return;
        }

        var sorted = _sortedVenues.Get(_refresh.DataVersion, _favorites.Version, _venueSortMode, LocFor(_venueSortMode),
            () => ApplyVenueSort(_refresh.CurrentVenues, _venueSortMode));

        ImGui.BeginChild("VenueListRegion", new Vector2(0, -5f.Scaled()), true);
        foreach (var venue in sorted)
            _venueCard.Draw(venue, _config.CardViewMode);
        ImGui.EndChild();
    }

    private void DrawEventsTab()
    {
        var events = _refresh.CurrentEvents;

        // Simple header: title + DC filter. Events don't sort by viewer count so we use a
        // minimal header rather than the full DrawTabHeader (no sort popup needed).
        var contentRight = ImGui.GetContentRegionMax().X;
        float btnSpacing = 4f.Scaled();

        bool hasDcFilter = !string.IsNullOrEmpty(_config.SelectedDataCenter) || !string.IsNullOrEmpty(_config.SelectedRegion);
        string dcLabel   = !string.IsNullOrEmpty(_config.SelectedDataCenter) ? _config.SelectedDataCenter!
                         : !string.IsNullOrEmpty(_config.SelectedRegion)     ? $"All {_config.SelectedRegion}"
                         : "All DCs";
        float estDcBtnW = ImGui.CalcTextSize(dcLabel).X + ImGui.GetStyle().FramePadding.X * 2 + btnSpacing;
        float dcBtnW    = _rightBlockWidths.TryGetValue("EventsDc", out var storedDcW) && storedDcW > 0f
            ? storedDcW
            : estDcBtnW;

        ImGui.SetWindowFontScale(1.25f);
        ImGui.TextColored(new Vector4(0.85f, 0.75f, 1f, 1f), $"Events — {events.Count}");
        ImGui.SetWindowFontScale(1.0f);

        ImGui.SameLine();
        ImGui.SetCursorPosX(contentRight - dcBtnW);
        if (hasDcFilter) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.85f, 0.2f, 1f));
        if (ImGui.Button($"{dcLabel}##dchdr_events")) ImGui.OpenPopup("QuickDC_events");
        if (hasDcFilter) ImGui.PopStyleColor();
        _rightBlockWidths["EventsDc"] = ImGui.GetItemRectSize().X + btnSpacing; // actual width → exact anchor next frame
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Filter by Data Center");

        DrawDcFilterPopup("QuickDC_events");

        ImGui.Spacing();

        if (events.Count == 0)
        {
            var windowWidth = ImGui.GetWindowWidth();

            ImGui.Spacing();
            ImGui.Spacing();

            const string msg = "No events right now";
            ImGui.SetWindowFontScale(1.15f);
            var msgSize = ImGui.CalcTextSize(msg);
            ImGui.SetCursorPosX((windowWidth - msgSize.X) * 0.5f);
            ImGui.TextColored(new Vector4(1f, 1f, 1f, 0.55f), msg);
            ImGui.SetWindowFontScale(1.0f);

            ImGui.Spacing();

            const string sub = "Visit ";
            const string link = "xivrolladeck.com";
            const string subEnd = " for upcoming events";
            float totalW = ImGui.CalcTextSize(sub).X
                        + ImGui.CalcTextSize(link).X
                        + ImGui.CalcTextSize(subEnd).X;
            ImGui.SetCursorPosX((windowWidth - totalW) * 0.5f);
            ImGui.TextColored(new Vector4(1f, 1f, 1f, 0.35f), sub);
            ImGui.SameLine(0, 0);
            ImGui.TextColored(new Vector4(0.4f, 0.7f, 1f, 0.8f), link);
            if (ImGui.IsItemHovered()) { ImGui.SetMouseCursor(ImGuiMouseCursor.Hand); ImGui.SetTooltip("Open xivrolladeck.com"); }
            if (ImGui.IsItemClicked()) Dalamud.Utility.Util.OpenLink("https://xivrolladeck.com");
            ImGui.SameLine(0, 0);
            ImGui.TextColored(new Vector4(1f, 1f, 1f, 0.35f), subEnd);

            ImGui.Spacing();
            ImGui.Spacing();
            return;
        }

        // Sort: happening now first, then by start time
        var sorted = events
            .OrderByDescending(e => e.IsActiveNow)
            .ThenBy(e => e.StartDate, StringComparer.Ordinal)
            .ToList();

        var liveDjs = _refresh.CurrentDJs;

        // Split into happening now vs later today for a section header
        var nowEvents   = sorted.Where(e => e.IsActiveNow).ToList();
        var laterEvents = sorted.Where(e => !e.IsActiveNow).ToList();

        ImGui.BeginChild("EventListRegion", new Vector2(0, -5f.Scaled()), true);

        if (nowEvents.Count > 0)
        {
            if (laterEvents.Count > 0)
            {
                // Only show section header if we have both buckets
                ImGui.TextColored(new Vector4(0.4f, 1f, 0.5f, 0.8f), "  Happening Now");
                ImGui.Separator();
                ImGui.Spacing();
            }

            foreach (var ev in nowEvents)
                _eventCard.Draw(ev, liveDjs, _config.CardViewMode);
        }

        if (laterEvents.Count > 0)
        {
            if (nowEvents.Count > 0)
            {
                ImGui.Spacing();
                ImGui.TextColored(new Vector4(0.6f, 0.6f, 0.8f, 0.8f), "  Coming Up");
                ImGui.Separator();
                ImGui.Spacing();
            }

            foreach (var ev in laterEvents)
                _eventCard.Draw(ev, liveDjs, _config.CardViewMode);
        }

        ImGui.EndChild();
    }

    private void DrawPartyFinderTab(System.Collections.Generic.List<EnrichedPFListing> listings)
    {
        int matched   = listings.Count(l => l.HasRolladeckMatch);
        int unmatched = listings.Count - matched;

        // Header
        ImGui.SetWindowFontScale(1.25f);
        ImGui.TextColored(new Vector4(0.85f, 0.75f, 1f, 1f),
            $"Party Finder — {listings.Count} venue{(listings.Count == 1 ? "" : "s")}");
        ImGui.SetWindowFontScale(1.0f);

        if (matched > 0 || unmatched > 0)
        {
            ImGui.SameLine(0, 12f.Scaled());
            if (matched > 0)
            {
                ImGui.PushFont(UiBuilder.IconFont);
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.5f, 1f, 0.6f, 1f));
                ImGui.TextUnformatted(FontAwesomeIcon.CheckCircle.ToIconString());
                ImGui.PopStyleColor();
                ImGui.PopFont();
                ImGui.SameLine(0, 3f.Scaled());
                ImGui.TextDisabled($"{matched} matched");
            }
            if (unmatched > 0)
            {
                if (matched > 0) ImGui.SameLine(0, 10f.Scaled());
                ImGui.TextDisabled($"{unmatched} unknown");
            }
        }

        ImGui.Spacing();

        if (listings.Count == 0)
        {
            ImGui.Spacing();
            ImGui.TextDisabled("No venue listings detected in Party Finder.");
            ImGui.Spacing();
            ImGui.TextDisabled("Open Party Finder to see enriched venue listings here.");
            return;
        }

        var openNow   = listings.Where(l => l.IsOpenNow).ToList();
        var uncertain = listings.Where(l => !l.IsOpenNow).ToList();

        ImGui.BeginChild("PFListings", new Vector2(0, 0), false);

        int i = 0;

        if (openNow.Count > 0)
        {
            ImGui.PushFont(UiBuilder.IconFont);
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.4f, 1f, 0.5f, 1f));
            ImGui.TextUnformatted(FontAwesomeIcon.DoorOpen.ToIconString());
            ImGui.PopStyleColor();
            ImGui.PopFont();
            ImGui.SameLine(0, 5f.Scaled());
            ImGui.TextColored(new Vector4(0.9f, 1f, 0.85f, 1f), $"Likely Open Now — {openNow.Count}");
            ImGui.Spacing();

            // Matched first within Open Now
            foreach (var l in openNow)
            {
                if (!l.HasRolladeckMatch) continue;
                _pfCard.Draw(l, $"{l.ListingId}_{i++}");
            }
            foreach (var l in openNow)
            {
                if (l.HasRolladeckMatch) continue;
                _pfCard.Draw(l, $"{l.ListingId}_{i++}");
            }
        }

        if (uncertain.Count > 0)
        {
            if (openNow.Count > 0)
            {
                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();
            }

            ImGui.PushFont(UiBuilder.IconFont);
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.75f, 0.55f, 1f, 0.9f));
            ImGui.TextUnformatted(FontAwesomeIcon.Clock.ToIconString());
            ImGui.PopStyleColor();
            ImGui.PopFont();
            ImGui.SameLine(0, 5f.Scaled());
            ImGui.TextColored(new Vector4(0.75f, 0.55f, 1f, 0.9f), $"Upcoming / Unconfirmed — {uncertain.Count}");
            ImGui.Spacing();

            foreach (var l in uncertain)
            {
                if (!l.HasRolladeckMatch) continue;
                _pfCard.Draw(l, $"{l.ListingId}_{i++}");
            }
            foreach (var l in uncertain)
            {
                if (l.HasRolladeckMatch) continue;
                _pfCard.Draw(l, $"{l.ListingId}_{i++}");
            }
        }

        ImGui.EndChild();
    }

    private void DrawSavedDjsTab()
    {
        // Unfiltered live list — a saved DJ streaming on a filtered-out DC is still live.
        var sortedLive = _sortedSavedLiveDjs.Get(
            _refresh.DataVersion, _favorites.Version, _savedDjSortMode, LocFor(_savedDjSortMode),
            () => ApplySort(_favorites.GetTrackedLiveDjs(_refresh.AllDJs), _savedDjSortMode));

        var sortedOffline = _sortedSavedOfflineDjs.Get(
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

        DrawTabHeader("Saved Live DJs", sortedLive.Count, "SavedDjSortPopup", ref _savedDjSortMode, () =>
        {
            _config.DefaultSavedDjSortMode = _savedDjSortMode;
            _plugin.SaveConfig();
        });

        // Live section gets a proportional share of the tab; offline fills the rest.
        // Proportional (not fixed pixels) so the split holds at any window size and UI scale.
        float liveSectionH = ImGui.GetContentRegionAvail().Y * 0.35f;

        if (sortedLive.Count > 0)
        {
            ImGui.BeginChild("SavedDJListRegion", new Vector2(0, liveSectionH), true);
            foreach (var dj in sortedLive)
                _djCard.DrawTracked(dj, _config.CardViewMode, isOffline: false);
            ImGui.EndChild();
        }
        else
        {
            ImGui.TextDisabled("  None live right now");
            ImGui.Spacing();
        }

        DrawSectionHeader($"Offline Saved DJs — {sortedOffline.Count}");

        DrawAddDjRow();

        ImGui.BeginChild("SavedDJOfflineListRegion", new Vector2(0, -5f.Scaled()), true);
        foreach (var dj in sortedOffline)
            _djCard.DrawTracked(dj, _config.CardViewMode, isOffline: true);
        ImGui.EndChild();
    }

    private void DrawSavedVenuesTab()
    {
        // Unfiltered live list — a saved venue open on a filtered-out DC is still live.
        var sortedLive = _sortedSavedLiveVenues.Get(
            _refresh.DataVersion, _favorites.Version, _savedVenueSortMode, LocFor(_savedVenueSortMode),
            () => ApplyVenueSort(_favorites.GetTrackedLiveVenues(_refresh.AllVenues), _savedVenueSortMode));

        var sortedOffline = _sortedSavedOfflineVenues.Get(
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

        DrawTabHeader("Saved Live Venues", sortedLive.Count, "SavedVenueSortPopup", ref _savedVenueSortMode, () =>
        {
            _config.DefaultSavedVenueSortMode = _savedVenueSortMode;
            _plugin.SaveConfig();
        });

        // Live section gets a proportional share of the tab; offline fills the rest.
        // Proportional (not fixed pixels) so the split holds at any window size and UI scale.
        float liveSectionH = ImGui.GetContentRegionAvail().Y * 0.35f;

        if (sortedLive.Count > 0)
        {
            ImGui.BeginChild("SavedVenueListRegion", new Vector2(0, liveSectionH), true);
            foreach (var venue in sortedLive)
                _venueCard.DrawTracked(venue, _config.CardViewMode, isOffline: false);
            ImGui.EndChild();
        }
        else
        {
            ImGui.TextDisabled("  None live right now");
            ImGui.Spacing();
        }

        DrawSectionHeader($"Offline Saved Venues — {sortedOffline.Count}");

        DrawAddVenueRow();

        ImGui.BeginChild("SavedVenueOfflineListRegion", new Vector2(0, -5f.Scaled()), true);
        foreach (var venue in sortedOffline)
            _venueCard.DrawTracked(venue, _config.CardViewMode, isOffline: true);
        ImGui.EndChild();
    }

    private System.Collections.Generic.List<LiveDJ> ApplySort(
        System.Collections.Generic.IEnumerable<LiveDJ> source, DjSortMode mode) => mode switch
    {
        DjSortMode.ViewerCount  => source.OrderByDescending(d => d.ViewerCount).ToList(),
        DjSortMode.Alphabetical => source.OrderBy(d => d.DjName, StringComparer.OrdinalIgnoreCase).ToList(),
        DjSortMode.DataCenter   => source.OrderBy(d => d.DataCenter, StringComparer.OrdinalIgnoreCase)
                                         .ThenBy(d => d.DjName, StringComparer.OrdinalIgnoreCase).ToList(),
        DjSortMode.Proximity    => source.OrderBy(d => ProximityScore(d, Plugin.HousingDetector?.CurrentPlayerLocation))
                                         .ThenBy(d => d.DjName, StringComparer.OrdinalIgnoreCase).ToList(),
        _                       => source.ToList()
    };

    private System.Collections.Generic.List<Venue> ApplyVenueSort(
        System.Collections.Generic.IEnumerable<Venue> source, DjSortMode mode) => mode switch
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

    /// <summary>
    /// "Add DJ by name" input on the Saved DJs tab, so DJs can be favorited while
    /// offline. Name-keyed (local); in linked mode it syncs once the DJ is seen live.
    /// </summary>
    private void DrawAddDjRow()
    {
        ImGui.SetNextItemWidth(220f.Scaled());
        bool submitted = ImGui.InputTextWithHint("##addDjByName", "Add DJ by name…", ref _addDjName, 64,
            ImGuiInputTextFlags.EnterReturnsTrue);

        ImGui.SameLine(0, 4f.Scaled());
        ImGui.PushFont(UiBuilder.IconFont);
        bool clicked = ImGui.Button($"{FontAwesomeIcon.Plus.ToIconString()}##addDjBtn");
        ImGui.PopFont();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Track this DJ so you're notified when they go live.\nThe name must match their Rolladeck DJ name.");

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
                ImGui.TextDisabled("  No known matches — press Enter or + to add anyway");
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

    private System.Collections.Generic.IEnumerable<LiveDJ> GetKnownDjCandidates()
    {
        foreach (var dj in _refresh.AllDJs) yield return dj;
        foreach (var dj in _favorites.SavedDjCache.Values) yield return dj;
        foreach (var ev in _refresh.AllEvents)
            foreach (var entry in ev.Lineup)
                if (!string.IsNullOrWhiteSpace(entry.DjName))
                    yield return new LiveDJ { DjName = entry.DjName, DjId = entry.DjId };
    }

    /// <summary>
    /// "Add venue" search on the Saved Venues tab — matches against the full venue
    /// directory so venues can be favorited while closed.
    /// </summary>
    private void DrawAddVenueRow()
    {
        ImGui.SetNextItemWidth(220f.Scaled());
        ImGui.InputTextWithHint("##addVenueSearch", "Add venue from directory…", ref _addVenueSearch, 64);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Search the Rolladeck venue directory and click a result to save it.");

        if (_addVenueSearch.Length < 2) { ImGui.Spacing(); return; }

        var matches = Plugin.VenueDirectory.Venues
            .Where(v => v.Name.Contains(_addVenueSearch, StringComparison.OrdinalIgnoreCase))
            .Take(8)
            .ToList();

        if (matches.Count == 0)
        {
            ImGui.TextDisabled(Plugin.VenueDirectory.IsLoaded
                ? "  No matching venues in the directory"
                : "  Venue directory not loaded yet…");
            ImGui.Spacing();
            return;
        }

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
        ImGui.Spacing();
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

    /// <summary>
    /// Shared region/DC filter popup body, opened by the DC button in each tab header.
    /// </summary>
    private void DrawDcFilterPopup(string popupId)
    {
        if (!ImGui.BeginPopup(popupId)) return;

        bool hasDcFilter = !string.IsNullOrEmpty(_config.SelectedDataCenter) || !string.IsNullOrEmpty(_config.SelectedRegion);

        if (ImGui.Selectable("All DCs", !hasDcFilter))
            ApplyDcFilter("", "");
        ImGui.Separator();
        foreach (var (region, dcs) in RegionData.Regions)
        {
            ImGui.TextDisabled(region);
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

    private void DrawSectionHeader(string title)
    {
        ImGui.Spacing();
        ImGui.SetWindowFontScale(1.25f);
        ImGui.TextColored(new Vector4(0.85f, 0.75f, 1f, 1f), title);
        ImGui.SetWindowFontScale(1.0f);
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
    }

    private void DrawEmptyState(string message)
    {
        var windowWidth = ImGui.GetWindowWidth();

        ImGui.Spacing();
        ImGui.Spacing();

        ImGui.SetWindowFontScale(1.15f);
        var size = ImGui.CalcTextSize(message);
        ImGui.SetCursorPosX((windowWidth - size.X) * 0.5f);
        ImGui.TextColored(new Vector4(1f, 1f, 1f, 0.55f), message);
        ImGui.SetWindowFontScale(1.0f);

        ImGui.Spacing();

        const string sub = "The night is young. Check back soon.";
        var subSize = ImGui.CalcTextSize(sub);
        ImGui.SetCursorPosX((windowWidth - subSize.X) * 0.5f);
        ImGui.TextColored(new Vector4(1f, 1f, 1f, 0.35f), sub);

        ImGui.Spacing();
        ImGui.Spacing();
    }
}