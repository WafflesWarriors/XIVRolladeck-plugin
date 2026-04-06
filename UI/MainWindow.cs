using Dalamud.Bindings.ImGui;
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

    private readonly RefreshController _refresh;
    private readonly FavoritesManager _favorites;
    private readonly DJCard _djCard;
    private readonly VenueCard _venueCard;
    private readonly Plugin _plugin;
    private readonly Configuration _config;
    private readonly IPCLifestream _lifestream;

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

        _djSortMode   = config.DefaultSortMode;
        _venueSortMode = config.DefaultVenueSortMode;

        _djCard = new DJCard(_config, _favorites, images, _refresh, log, lifestream, notifications);
        _venueCard = new VenueCard(_config, _favorites, log, lifestream, notifications, images);

        Size = new Vector2(530, 900);
        SizeCondition = ImGuiCond.FirstUseEver;

        TitleBarButtons.Add(new TitleBarButton
        {
            Icon        = FontAwesomeIcon.Cog,
            Click       = _ => _plugin.OpenConfigUi(),
            ShowTooltip = () => ImGui.SetTooltip("Configuration")
        });
    }

    public void Dispose()
    {
    }

    public override void Draw()
    {
        DrawHeader();
        ImGui.Separator();
        DrawStatus();
        ImGui.Spacing();
        DrawContent();
    }

    private const string LogoKey = "__rolladeck_logo__";
    private const string LogoUrl = "https://xivrolladeck.com/images/XIVRolladeckLogo.png";

    private void DrawHeader()
    {
        const float iconAreaWidth    = 70f;
        const float spacing          = 6f;
        const float clearButtonWidth = 22f;
        const float addrBookWidth    = 30f;
        const float rightPad         = 3f;

        // Logo size = title line height + item spacing + search bar (frame) height
        float logoSize = ImGui.GetTextLineHeight() * 1.15f
                       + ImGui.GetStyle().ItemSpacing.Y
                       + ImGui.GetFrameHeight();

        // ── Logo (left, spans 2 rows) ────────────────────────────────────────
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
                    ImGui.GetColorU32(new Vector4(1, 1, 1, 1)), 4f);
            }
        }
        ImGui.Dummy(new Vector2(logoSize, logoSize));
        ImGui.SameLine(0, 8f);

        // Capture layout metrics BEFORE BeginGroup — values drift inside groups
        float contentRight   = ImGui.GetContentRegionMax().X;
        float groupStartX    = ImGui.GetCursorPosX();
        float buttonAnchorX  = contentRight - iconAreaWidth - spacing - addrBookWidth - rightPad;
        float searchBarWidth = buttonAnchorX - groupStartX - clearButtonWidth - (spacing * 2);

        // ── Right group: Title (line 1) + Search row (line 2) ───────────────
        ImGui.BeginGroup();

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextColored(new Vector4(1f, 0.42f, 0.55f, 1f), "XIV ROLLADECK");
        ImGui.SetWindowFontScale(1.0f);

        ImGui.PushItemWidth(searchBarWidth);
        string search = _config.SearchTerm ?? "";
        if (ImGui.InputText("##SearchBar", ref search, 100))
        {
            _config.SearchTerm = search;
            _plugin.SaveConfig();
            _plugin.RefreshNow();
        }

        if (string.IsNullOrEmpty(search) && !ImGui.IsItemActive())
        {
            var pos = ImGui.GetItemRectMin();
            ImGui.SetCursorScreenPos(new Vector2(pos.X + 4, pos.Y + 2));
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 1f, 1f, 0.35f));
            ImGui.TextUnformatted("Search DJs or Venues…");
            ImGui.PopStyleColor();
        }

        ImGui.SameLine(0, 2f);

        if (!string.IsNullOrEmpty(_config.SearchTerm))
        {
            if (ImGui.Button("X", new Vector2(clearButtonWidth, 0)))
            {
                _config.SearchTerm = "";
                _plugin.SaveConfig();
                _plugin.RefreshNow();
            }
        }
        else
        {
            ImGui.Dummy(new Vector2(clearButtonWidth, 0));
        }

        ImGui.SameLine(buttonAnchorX);

        ImGui.PushFont(UiBuilder.IconFont);
        if (ImGui.Button($"{FontAwesomeIcon.Sync.ToIconString()}##refresh"))
            _refresh.ForceRefresh();
        ImGui.PopFont();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Refresh");

        ImGui.SameLine(0, spacing);

        ImGui.PushFont(UiBuilder.IconFont);
        if (ImGui.Button($"{FontAwesomeIcon.AddressBook.ToIconString()}##openAddressBook"))
            _lifestream.TryOpenAddressBook();
        ImGui.PopFont();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Open Address Book");

        ImGui.EndGroup();
    }

    private void DrawStatus()
    {
        if (_refresh.LastUpdated > DateTime.MinValue)
        {
            var ago = DateTime.Now - _refresh.LastUpdated;
            string text = ago.TotalMinutes < 1 ? "Updated just now" : $"Updated {(int)ago.TotalMinutes}m ago";
            ImGui.TextDisabled(text);
        }
        else
        {
            ImGui.TextDisabled("Loading…");
        }

        // Quick DC filter — right-aligned on the same line
        ImGui.SameLine();
        bool hasDcFilter = !string.IsNullOrEmpty(_config.SelectedDataCenter);
        string dcLabel = hasDcFilter ? _config.SelectedDataCenter! : "All DCs";
        float btnW = ImGui.CalcTextSize(dcLabel).X + ImGui.GetStyle().FramePadding.X * 2 + 4f;
        ImGui.SetCursorPosX(ImGui.GetContentRegionMax().X - btnW);
        if (hasDcFilter) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.85f, 0.2f, 1f));
        if (ImGui.Button($"{dcLabel}##dcquick")) ImGui.OpenPopup("QuickDCPopup");
        if (hasDcFilter) ImGui.PopStyleColor();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Filter by Data Center");

        if (ImGui.BeginPopup("QuickDCPopup"))
        {
            if (ImGui.Selectable("All DCs", !hasDcFilter))
            {
                _config.SelectedDataCenter = "";
                _config.SelectedWorld = "";
                _plugin.SaveConfig();
                _plugin.RefreshNow();
            }
            ImGui.Separator();
            foreach (var (region, dcs) in RegionData.Regions)
            {
                ImGui.TextDisabled(region);
                foreach (var dc in dcs.Keys)
                {
                    if (ImGui.Selectable($"  {dc}", _config.SelectedDataCenter == dc))
                    {
                        _config.SelectedDataCenter = dc;
                        _config.SelectedWorld = "";
                        _plugin.SaveConfig();
                        _plugin.RefreshNow();
                    }
                }
            }
            ImGui.EndPopup();
        }
    }

    private void DrawContent()
    {
        ImGui.BeginChild("TabContainer", new Vector2(0, 0), false);

        if (ImGui.BeginTabBar("RolladeckTabs"))
        {
            if (ImGui.BeginTabItem("Live DJs"))
            {
                DrawLiveDjsTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Open Venues"))
            {
                DrawLiveVenuesTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Saved DJs"))
            {
                DrawSavedDjsTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Saved Venues"))
            {
                DrawSavedVenuesTab();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        ImGui.EndChild();
    }

    private void DrawLiveDjsTab()
    {
        var djs = _refresh.CurrentDJs;

        if (djs.Count == 0)
        {
            DrawEmptyState("🌙 No DJs currently live");
            return;
        }

        // Count + right-aligned sort button on same line
        ImGui.Text($"🔴 LIVE DJs — {djs.Count}");
        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetContentRegionMax().X - 24f);
        ImGui.PushFont(UiBuilder.IconFont);
        bool sortActive = _djSortMode != DjSortMode.Random;
        if (sortActive) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.85f, 0.2f, 1f));
        if (ImGui.Button($"{FontAwesomeIcon.Filter.ToIconString()}##djsort"))
            ImGui.OpenPopup("DjSortPopup");
        if (sortActive) ImGui.PopStyleColor();
        ImGui.PopFont();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Sort");

        if (ImGui.BeginPopup("DjSortPopup"))
        {
            if (ImGui.Selectable("Random (default)", _djSortMode == DjSortMode.Random))             { _djSortMode = DjSortMode.Random;       _config.DefaultSortMode = _djSortMode; _plugin.SaveConfig(); }
            if (ImGui.Selectable("Viewers (high → low)",  _djSortMode == DjSortMode.ViewerCount))  { _djSortMode = DjSortMode.ViewerCount;  _config.DefaultSortMode = _djSortMode; _plugin.SaveConfig(); }
            if (ImGui.Selectable("Alphabetical",           _djSortMode == DjSortMode.Alphabetical)) { _djSortMode = DjSortMode.Alphabetical; _config.DefaultSortMode = _djSortMode; _plugin.SaveConfig(); }
            if (ImGui.Selectable("By Datacenter",          _djSortMode == DjSortMode.DataCenter))   { _djSortMode = DjSortMode.DataCenter;   _config.DefaultSortMode = _djSortMode; _plugin.SaveConfig(); }
            ImGui.EndPopup();
        }

        ImGui.Spacing();

        var sorted = _djSortMode switch
        {
            DjSortMode.ViewerCount  => djs.OrderByDescending(d => d.ViewerCount).ToList(),
            DjSortMode.Alphabetical => djs.OrderBy(d => d.DjName, StringComparer.OrdinalIgnoreCase).ToList(),
            DjSortMode.DataCenter   => djs.OrderBy(d => d.DataCenter, StringComparer.OrdinalIgnoreCase).ThenBy(d => d.DjName, StringComparer.OrdinalIgnoreCase).ToList(),
            _                       => djs.ToList()
        };

        ImGui.BeginChild("DJListRegion", new Vector2(0, -5), true);

        foreach (var dj in sorted)
            _djCard.Draw(dj);

        ImGui.EndChild();
    }

    private void DrawLiveVenuesTab()
    {
        var venues = _refresh.CurrentVenues;

        if (venues.Count == 0)
        {
            DrawEmptyState("🏠 No venues currently open");
            return;
        }

        ImGui.Text($"🏠 OPEN VENUES — {venues.Count}");
        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetContentRegionMax().X - 24f);
        ImGui.PushFont(UiBuilder.IconFont);
        bool sortActive = _venueSortMode != DjSortMode.Random;
        if (sortActive) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.85f, 0.2f, 1f));
        if (ImGui.Button($"{FontAwesomeIcon.Filter.ToIconString()}##venuesort"))
            ImGui.OpenPopup("VenueSortPopup");
        if (sortActive) ImGui.PopStyleColor();
        ImGui.PopFont();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Sort");

        if (ImGui.BeginPopup("VenueSortPopup"))
        {
            if (ImGui.Selectable("Random (default)", _venueSortMode == DjSortMode.Random))             { _venueSortMode = DjSortMode.Random;       _config.DefaultVenueSortMode = _venueSortMode; _plugin.SaveConfig(); }
            if (ImGui.Selectable("Viewers (high → low)",  _venueSortMode == DjSortMode.ViewerCount))  { _venueSortMode = DjSortMode.ViewerCount;  _config.DefaultVenueSortMode = _venueSortMode; _plugin.SaveConfig(); }
            if (ImGui.Selectable("Alphabetical",           _venueSortMode == DjSortMode.Alphabetical)) { _venueSortMode = DjSortMode.Alphabetical; _config.DefaultVenueSortMode = _venueSortMode; _plugin.SaveConfig(); }
            if (ImGui.Selectable("By Datacenter",          _venueSortMode == DjSortMode.DataCenter))   { _venueSortMode = DjSortMode.DataCenter;   _config.DefaultVenueSortMode = _venueSortMode; _plugin.SaveConfig(); }
            ImGui.EndPopup();
        }

        ImGui.Spacing();

        var sorted = _venueSortMode switch
        {
            DjSortMode.ViewerCount  => venues.OrderByDescending(v => v.Dj?.ViewerCount ?? 0).ToList(),
            DjSortMode.Alphabetical => venues.OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            DjSortMode.DataCenter   => venues.OrderBy(v => v.DataCenter, StringComparer.OrdinalIgnoreCase).ThenBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            _                       => venues.ToList()
        };

        ImGui.BeginChild("VenueListRegion", new Vector2(0, -5), true);

        foreach (var venue in sorted)
            _venueCard.Draw(venue);

        ImGui.EndChild();
    }

    private void DrawSavedDjsTab()
    {
        var Livedjs = _favorites.GetTrackedLiveDjs(_refresh.CurrentDJs);
        var allTracked = _favorites.SavedDjCache.Values.ToList();
        var liveKeys = Livedjs.Select(dj => _favorites.GetDjKey(dj)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var offlineDjs = allTracked.Where(t => !liveKeys.Contains(_favorites.GetDjKey(t))).ToList();

        // ~1.5 card heights (banner ~105 + body ~175 = 280 * 1.5 ≈ 420)
        const float offlineChildH  = 420f;
        // offline child + section header (~55px) reserve for negative-height live child
        const float offlineReserve = 475f;

        if (Livedjs.Count > 0)
        {
            DrawSectionHeader($"Saved Live DJs — {Livedjs.Count}", FontAwesomeIcon.Music);

            ImGui.BeginChild("SavedDJListRegion", new Vector2(0, -offlineReserve), true);
            foreach (var dj in Livedjs)
                _djCard.DrawTracked(dj, isOffline: false);
            ImGui.EndChild();
        }
        else
        {
            DrawEmptyState("No saved DJs are live right now");
        }

        DrawSectionHeader($"Offline Saved DJs — {offlineDjs.Count}", FontAwesomeIcon.Music);

        float offlineH = Livedjs.Count > 0 ? offlineChildH : 0f;
        ImGui.BeginChild("SavedDJOfflineListRegion", new Vector2(0, offlineH), true);
        foreach (var dj in offlineDjs)
            _djCard.DrawTracked(dj, isOffline: true);
        ImGui.EndChild();
    }

    private void DrawSavedVenuesTab()
    {
        var liveVenues = _favorites.GetTrackedLiveVenues(_refresh.CurrentVenues);
        var allTracked = _favorites.SavedVenueCache.Values.ToList();
        var liveKeys = liveVenues.Select(v => _favorites.GetVenueKey(v)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var offlineVenues = allTracked.Where(t => !liveKeys.Contains(_favorites.GetVenueKey(t))).ToList();

        const float offlineChildH  = 420f;
        const float offlineReserve = 475f;

        if (liveVenues.Count > 0)
        {
            DrawSectionHeader($"Saved Live Venues — {liveVenues.Count}", FontAwesomeIcon.Home);

            ImGui.BeginChild("SavedVenueListRegion", new Vector2(0, -offlineReserve), true);
            foreach (var venue in liveVenues)
                _venueCard.DrawTracked(venue, isOffline: false);
            ImGui.EndChild();
        }
        else
        {
            DrawEmptyState("No saved venues are live right now");
        }

        DrawSectionHeader($"Offline Saved Venues — {offlineVenues.Count}", FontAwesomeIcon.Clock);

        float offlineH = liveVenues.Count > 0 ? offlineChildH : 0f;
        ImGui.BeginChild("SavedVenueOfflineListRegion", new Vector2(0, offlineH), true);
        foreach (var venue in offlineVenues)
            _venueCard.DrawTracked(venue, isOffline: true);
        ImGui.EndChild();
    }

    private void DrawSectionHeader(string title, FontAwesomeIcon icon)
    {
        ImGui.Spacing();
        ImGui.SetWindowFontScale(1.25f);
        ImGui.TextColored(new Vector4(0.85f, 0.75f, 1f, 1f), $"{icon.ToIconString()}  {title}");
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