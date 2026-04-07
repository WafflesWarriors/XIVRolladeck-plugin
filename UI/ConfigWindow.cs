using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class ConfigWindow : Window
{
    private readonly Configuration     _config;
    private readonly Plugin            _plugin;
    private readonly NotificationManager _notifications;
    private readonly FavoritesManager  _favorites;
    private readonly RefreshController _refresh;
    private readonly IPCLifestream     _lifestream;

    public ConfigWindow(Plugin plugin, Configuration config, NotificationManager notifications,
                        FavoritesManager favorites, RefreshController refresh, IPCLifestream lifestream)
        : base("XIV Rolladeck Configuration", ImGuiWindowFlags.NoCollapse)
    {
        _plugin        = plugin;
        _config        = config;
        _notifications = notifications;
        _favorites     = favorites;
        _refresh       = refresh;
        _lifestream    = lifestream;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(400, 320),
            MaximumSize = new Vector2(1000, 800)
        };
    }

    public override void Draw()
    {
        DrawPluginDependencies();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        if (ImGui.BeginTabBar("ConfigTabs"))
        {
            if (ImGui.BeginTabItem("General")) { DrawGeneralTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Filters")) { DrawFiltersTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Debug"))   { DrawDebugTab();   ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("About"))   { DrawAboutTab();   ImGui.EndTabItem(); }
            ImGui.EndTabBar();
        }
    }

    // ── Plugin dependency header ──────────────────────────────────────────────

    private void DrawPluginDependencies()
    {
        ImGui.TextUnformatted("Optional Plugins:");
        ImGui.SameLine();

        bool lifestreamAvail = _lifestream.IsAvailable();
        ImGui.TextColored(
            lifestreamAvail ? new Vector4(0.2f, 0.9f, 0.4f, 1f) : new Vector4(1f, 1f, 1f, 0.3f),
            "Lifestream");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(lifestreamAvail
                ? "Lifestream is available — Go to Venue and Save Address are enabled."
                : "Lifestream not found. Install it to enable Go to Venue and Save Address.");
    }

    // ── General tab ──────────────────────────────────────────────────────────

    private void DrawGeneralTab()
    {
        ImGui.Spacing();
        SectionHeader("Display");

        bool showOnLogin = _config.ShowWindowOnLogin;
        if (ImGui.Checkbox("Show window on login", ref showOnLogin))
        { _config.ShowWindowOnLogin = showOnLogin; _plugin.SaveConfig(); }

        bool showViewerCount = _config.ShowViewerCount;
        if (ImGui.Checkbox("Show viewer count on cards", ref showViewerCount))
        { _config.ShowViewerCount = showViewerCount; _plugin.SaveConfig(); }

        bool useRolladeck = _config.UseRolladeckWatchPage;
        if (ImGui.Checkbox("Open streams via Rolladeck watch page", ref useRolladeck))
        { _config.UseRolladeckWatchPage = useRolladeck; _plugin.SaveConfig(); }

        ImGui.Spacing();
        SectionHeader("Notifications");

        bool notifyDj = _config.NotifyDjLive;
        if (ImGui.Checkbox("Notify when a saved DJ goes live", ref notifyDj))
        { _config.NotifyDjLive = notifyDj; _plugin.SaveConfig(); }

        bool notifyVenue = _config.NotifyVenueLive;
        if (ImGui.Checkbox("Notify when a saved venue opens", ref notifyVenue))
        { _config.NotifyVenueLive = notifyVenue; _plugin.SaveConfig(); }

        bool notifyCopy = _config.NotifyCopyAddress;
        if (ImGui.Checkbox("Show toast when copying an address", ref notifyCopy))
        { _config.NotifyCopyAddress = notifyCopy; _plugin.SaveConfig(); }

        ImGui.Spacing();
        SectionHeader("Venue Detection");

        bool housingOn = _config.EnableHousingDetection;
        if (ImGui.Checkbox("Notify when entering a venue with a live DJ", ref housingOn))
        { _config.EnableHousingDetection = housingOn; _plugin.SaveConfig(); }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Shows a toast and chat message when you enter a housing plot where a Rolladeck DJ is streaming live.");

        if (_config.EnableHousingDetection)
        {
            ImGui.Indent();

            bool housingChat = _config.HousingChatMessage;
            if (ImGui.Checkbox("Also show chat message with watch link", ref housingChat))
            { _config.HousingChatMessage = housingChat; _plugin.SaveConfig(); }

            bool housingExpanded = _config.HousingNotificationExpanded;
            if (ImGui.Checkbox("Show notification expanded", ref housingExpanded))
            { _config.HousingNotificationExpanded = housingExpanded; _plugin.SaveConfig(); }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("When unchecked the toast appears collapsed — click it to expand the thumbnail.");

            ImGui.SetNextItemWidth(140f);
            var cooldown = _config.HousingCooldownMinutes;
            if (ImGui.SliderInt("Re-notify cooldown (min)", ref cooldown, 5, 120))
            { _config.HousingCooldownMinutes = cooldown; _plugin.SaveConfig(); }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("How long to wait before notifying again for the same address.");

            ImGui.Unindent();
        }

        ImGui.Spacing();
        SectionHeader("Party Finder");

        bool attachToPf = _config.AttachToPartyFinder;
        if (ImGui.Checkbox("Attach to Party Finder window", ref attachToPf))
        { _config.AttachToPartyFinder = attachToPf; _plugin.SaveConfig(); }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Automatically opens XIV Rolladeck beside the Party Finder window and follows it when it moves.");

        if (_config.AttachToPartyFinder)
        {
            bool closePf = _config.CloseWithPartyFinder;
            if (ImGui.Checkbox("Close when Party Finder closes", ref closePf))
            { _config.CloseWithPartyFinder = closePf; _plugin.SaveConfig(); }
        }

        ImGui.Spacing();
        SectionHeader("Auto-Refresh");

        bool autoRefresh = _config.EnableAutoRefresh;
        if (ImGui.Checkbox("Enable auto-refresh", ref autoRefresh))
        { _config.EnableAutoRefresh = autoRefresh; _plugin.SaveConfig(); }

        if (_config.EnableAutoRefresh)
        {
            ImGui.SetNextItemWidth(140f);
            var interval = _config.AutoRefreshIntervalSeconds;
            if (ImGui.SliderInt("Refresh interval (sec)", ref interval, 30, 600))
            { _config.AutoRefreshIntervalSeconds = interval; _plugin.SaveConfig(); }
        }
    }

    private static void SectionHeader(string title)
    {
        ImGui.TextColored(new Vector4(1f, 0.42f, 0.55f, 1f), title);
        ImGui.Separator();
        ImGui.Spacing();
    }

    // ── Filters tab ──────────────────────────────────────────────────────────

    private void DrawFiltersTab()
    {
        ImGui.Spacing();
        ImGui.TextDisabled("These are applied as defaults when the plugin opens.");
        ImGui.Spacing();

        // Default sort
        var sortOptions = new[] { "Random (default)", "Viewers (high → low)", "Alphabetical", "By Datacenter", "Nearest to me" };
        int sortIndex = (int)_config.DefaultSortMode;
        if (ImGui.Combo("Default Sort", ref sortIndex, sortOptions, sortOptions.Length))
        {
            _config.DefaultSortMode = (DjSortMode)sortIndex;
            _plugin.SaveConfig();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextUnformatted("Location Filter");
        ImGui.Spacing();

        // Region
        var regions = new List<string> { "(Any)" };
        regions.AddRange(RegionData.Regions.Keys);
        int regionIndex = regions.IndexOf(string.IsNullOrEmpty(_config.SelectedRegion) ? "(Any)" : _config.SelectedRegion);
        if (regionIndex < 0) regionIndex = 0;
        if (ImGui.Combo("Region", ref regionIndex, regions.ToArray(), regions.Count))
        {
            _config.SelectedRegion = regionIndex == 0 ? "" : regions[regionIndex];
            _config.SelectedDataCenter = "";
            _config.SelectedWorld = "";
            _plugin.SaveConfig();
            _plugin.RefreshNow();
        }

        // Data Center
        var dcs = new List<string> { "(Any)" };
        if (!string.IsNullOrEmpty(_config.SelectedRegion) &&
            RegionData.Regions.TryGetValue(_config.SelectedRegion, out var dcMap))
            dcs.AddRange(dcMap.Keys);
        else
            dcs.AddRange(RegionData.Regions.SelectMany(r => r.Value.Keys).Distinct());
        int dcIndex = dcs.IndexOf(string.IsNullOrEmpty(_config.SelectedDataCenter) ? "(Any)" : _config.SelectedDataCenter);
        if (dcIndex < 0) dcIndex = 0;
        if (ImGui.Combo("Data Center", ref dcIndex, dcs.ToArray(), dcs.Count))
        {
            _config.SelectedDataCenter = dcIndex == 0 ? "" : dcs[dcIndex];
            _config.SelectedWorld = "";
            _plugin.SaveConfig();
            _plugin.RefreshNow();
        }

        // World
        var worlds = new List<string> { "(Any)" };
        bool hasDC = !string.IsNullOrEmpty(_config.SelectedDataCenter);
        bool hasRegion = !string.IsNullOrEmpty(_config.SelectedRegion);
        if (hasDC)
        {
            foreach (var r in RegionData.Regions)
                if (r.Value.TryGetValue(_config.SelectedDataCenter, out var wl)) { worlds.AddRange(wl); break; }
        }
        else if (hasRegion && RegionData.Regions.TryGetValue(_config.SelectedRegion, out var rMap))
            worlds.AddRange(rMap.Values.SelectMany(w => w).Distinct());
        else
            worlds.AddRange(RegionData.Regions.Values.SelectMany(d => d.Values).SelectMany(w => w).Distinct());
        int worldIndex = worlds.IndexOf(string.IsNullOrEmpty(_config.SelectedWorld) ? "(Any)" : _config.SelectedWorld);
        if (worldIndex < 0) worldIndex = 0;
        if (ImGui.Combo("World", ref worldIndex, worlds.ToArray(), worlds.Count))
        {
            _config.SelectedWorld = worldIndex == 0 ? "" : worlds[worldIndex];
            _plugin.SaveConfig();
            _plugin.RefreshNow();
        }
    }

    // ── Debug tab ────────────────────────────────────────────────────────────

    private void DrawDebugTab()
    {
        ImGui.Spacing();

        bool debugNotifications = _config.DebugNotifications;
        if (ImGui.Checkbox("Enable notification debug logging", ref debugNotifications))
        {
            _config.DebugNotifications = debugNotifications;
            _plugin.SaveConfig();
        }

        ImGui.Spacing();

        if (ImGui.Button("Test DJ Notification"))   _notifications.DebugSimulateDjLive();
        ImGui.SameLine();
        if (ImGui.Button("Test Venue Notification")) _notifications.DebugSimulateVenueLive();
        ImGui.SameLine();
        if (ImGui.Button("Reset Window Size")) _plugin.ResetMainWindowSize();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.Text($"SavedDjCache: {_favorites.SavedDjCache.Count}  |  SavedVenueCache: {_favorites.SavedVenueCache.Count}");
        ImGui.Spacing();

        if (ImGui.Button("RESET ALL FAVORITES (Keys + Cache)"))
        {
            _favorites.Config.SavedDjCache.Clear();
            _favorites.Config.SavedVenueCache.Clear();
            _favorites.Config.TrackedDjs.Clear();
            _favorites.Config.TrackedVenues.Clear();
            _favorites.Config.Save();
        }
        ImGui.SameLine();
        ImGui.TextDisabled("Clears tracked keys + offline cache");

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.Text("Tracked DJ Keys");
        var djKeys = _favorites.GetTrackedDjKeys();
        if (djKeys.Count == 0) ImGui.TextDisabled("None");
        else foreach (var key in djKeys) ImGui.TextUnformatted(key);

        ImGui.Spacing();
        ImGui.Text("Tracked Venue Keys");
        var venueKeys = _favorites.GetTrackedVenueKeys();
        if (venueKeys.Count == 0) ImGui.TextDisabled("None");
        else foreach (var key in venueKeys) ImGui.TextUnformatted(key);

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.Text("Venue Detection");
        ImGui.Spacing();

        var hd = Plugin.HousingDetector.GetDebugState();

        ImGui.TextColored(
            hd.InHousing ? new Vector4(0.2f, 0.9f, 0.4f, 1f) : new Vector4(1f, 1f, 1f, 0.4f),
            hd.InHousing ? "IN HOUSING" : "Not in housing");

        ImGui.TextUnformatted($"DC:            {(string.IsNullOrEmpty(hd.PlayerDC) ? "(unknown)" : hd.PlayerDC)}");
        ImGui.TextUnformatted($"World:         {hd.PlayerWorld}");
        ImGui.TextUnformatted($"Raw Ward:      {hd.RawWard}  \u2192 API ward  {(hd.RawWard >= 0 ? hd.RawWard + 1 : "-")}");
        ImGui.TextUnformatted($"Raw Plot:      {hd.RawPlot}  \u2192 API plot  {(hd.RawPlot >= 0 ? hd.RawPlot + 1 : "-")}");
        ImGui.TextUnformatted($"Territory ID:  {hd.TerritoryTypeId}  \u2192 \"{hd.DistrictName}\"");
        ImGui.TextUnformatted($"Address key:   {(string.IsNullOrEmpty(hd.AddressKey) ? "(none)" : hd.AddressKey)}");

        if (hd.CooldownActive)
            ImGui.TextColored(new Vector4(1f, 0.8f, 0.2f, 1f),
                $"Cooldown active until {hd.CooldownUntil:HH:mm:ss}");
        else
            ImGui.TextDisabled("No cooldown active");

        ImGui.Spacing();

        // ── Debug DJ injection ────────────────────────────────────────────

        bool djActive = _refresh.HasDebugFakeDJ;

        if (djActive)
        {
            ImGui.TextColored(new Vector4(1f, 0.6f, 0.1f, 1f), "\u26a0 Debug DJ is LIVE in the app");
        }
        else
        {
            ImGui.TextDisabled("Debug DJ: off");
        }

        ImGui.Spacing();

        bool canInject = hd.InHousing && !string.IsNullOrEmpty(hd.AddressKey);

        if (!canInject) ImGui.BeginDisabled();

        if (!djActive)
        {
            if (ImGui.Button("Inject Debug DJ Here"))
            {
                var fakeDJ = new LiveDJ
                {
                    DjName       = "[DEBUG] Test DJ",
                    TwitchUrl    = "https://twitch.tv/xivrolladeck",
                    VenueName    = "Debug Venue",
                    DataCenter   = hd.PlayerDC,
                    World        = hd.PlayerWorld,
                    District     = hd.DistrictName,
                    Ward         = hd.RawWard + 1,
                    Plot         = hd.RawPlot + 1,
                    Address      = $"{hd.DistrictName}, Ward {hd.RawWard + 1}, Plot {hd.RawPlot + 1}",
                    LocationType = "housing",
                    ViewerCount  = 42,
                    StreamTitle  = "Debug stream — Venue Detection test",
                    DjBannerUrl  = "https://xivrolladeck.com/images/XIVRolladeckLogo.png",
                };
                _refresh.SetDebugFakeDJ(fakeDJ);
            }
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip(canInject
                    ? $"Injects a fake live DJ at {hd.AddressKey}"
                    : "Enter a housing plot first");
        }
        else
        {
            if (ImGui.Button("Remove Debug DJ"))
                _refresh.SetDebugFakeDJ(null);
        }

        if (!canInject) ImGui.EndDisabled();

        ImGui.Spacing();

        ImGui.Spacing();

        if (ImGui.Button("Force Venue Check"))
            Plugin.HousingDetector.ForceCheck();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Runs the venue detection check immediately without waiting for a territory change.");

        ImGui.SameLine();

        if (ImGui.Button("Reset Venue Detection Cooldown"))
            Plugin.HousingDetector.ClearCooldowns();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Clears all venue detection cooldowns so the next check will notify again.");

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.Text("Venue Matching (vs live DJs)");
        foreach (var dj in _refresh.CurrentDJs)
        {
            bool matched = _favorites.IsVenueTrackedForDj(dj);
            ImGui.TextColored(
                matched ? new Vector4(0.7f, 0.4f, 1f, 1f) : new Vector4(1f, 1f, 1f, 0.6f),
                $"{dj.DjName} → {dj.VenueName ?? "(no venue)"}{(matched ? "  ✓ MATCHED" : "")}");
        }
    }

    // ── About tab ────────────────────────────────────────────────────────────

    private void DrawAboutTab()
    {
        ImGui.Spacing();

        ImGui.SetWindowFontScale(1.3f);
        ImGui.TextColored(new Vector4(1f, 0.42f, 0.55f, 1f), "XIV Rolladeck");
        ImGui.SetWindowFontScale(1.0f);

        ImGui.Spacing();
        ImGui.TextWrapped("The in-game companion for xivrolladeck.com. Browse live FFXIV DJs and open venues, track your favourites, and teleport directly to venues — without leaving the game.");

        ImGui.Spacing();

        if (ImGui.Button("xivrolladeck.com"))
            Dalamud.Utility.Util.OpenLink("https://xivrolladeck.com");

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        var version = Plugin.PluginInterface.Manifest.AssemblyVersion;
        ImGui.TextDisabled($"Version {version.Major}.{version.Minor}.{version.Build}");
    }
}
