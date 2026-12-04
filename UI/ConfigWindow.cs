using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using XIVRolladeck.Api;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class ConfigWindow : Window
{
    private readonly Configuration       _config;
    private readonly Plugin              _plugin;
    private readonly NotificationManager _notifications;
    private readonly FavoritesManager    _favorites;
    private readonly RefreshController   _refresh;
    private readonly IPCLifestream       _lifestream;
    private readonly RolladeckClient     _client;

    // Account tab state
    private string _linkCodeInput  = "";
    private string _instanceLabel  = "";
    private bool   _labelOverridden = false;   // true once the user edits the label field
    private string _accountStatus  = "";       // feedback text shown below the button
    private bool   _accountBusy    = false;    // prevents double-clicks during async work
    private bool   _syncBusy       = false;
    private string _syncStatus     = "";

    public ConfigWindow(Plugin plugin, Configuration config, NotificationManager notifications,
                        FavoritesManager favorites, RefreshController refresh, IPCLifestream lifestream,
                        RolladeckClient client)
        : base("XIV Rolladeck Configuration")
    {
        _plugin        = plugin;
        _config        = config;
        _notifications = notifications;
        _favorites     = favorites;
        _refresh       = refresh;
        _lifestream    = lifestream;
        _client        = client;

        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 360),
            MaximumSize = new Vector2(1000, 800)
        };
        Size = new Vector2(560, 480);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    private enum ConfigTab { General, Filters, Account, Debug, About }

    private ConfigTab _tab = ConfigTab.General;
    private int _pushedColors;

    public override void PreDraw() => _pushedColors = Ui.PushTheme();

    public override void PostDraw()
    {
        if (_pushedColors > 0) ImGui.PopStyleColor(_pushedColors);
        _pushedColors = 0;
    }

    public override void Draw()
    {
        DrawPluginDependencies();
        ImGui.Separator();

        // The Account tab only exists while account linking is enabled.
        if (_tab == ConfigTab.Account && !_config.EnableAccountLinking)
            _tab = ConfigTab.General;

        var   avail    = ImGui.GetContentRegionAvail();
        float sidebarW = Ui.Scale(40f);

        using (ImRaii.PushColor(ImGuiCol.ChildBg, Ui.SidebarBg))
        using (ImRaii.PushStyle(ImGuiStyleVar.ChildRounding, Ui.Scale(4f)))
        using (var side = ImRaii.Child("##cfgSidebar", new Vector2(sidebarW, avail.Y), false, ImGuiWindowFlags.NoScrollbar))
        {
            if (side) DrawSidebar(sidebarW);
        }

        ImGui.SameLine();

        using var content = ImRaii.Child("##cfgContent", new Vector2(0, avail.Y), false);
        if (!content) return;

        switch (_tab)
        {
            case ConfigTab.General: DrawGeneralTab(); break;
            case ConfigTab.Filters: DrawFiltersTab(); break;
            case ConfigTab.Account: DrawAccountTab(); break;
            case ConfigTab.Debug:   DrawDebugTab();   break;
            case ConfigTab.About:   DrawAboutTab();   break;
        }
    }

    private void DrawSidebar(float width)
    {
        float scale = ImGuiHelpers.GlobalScale;
        var   btn   = new Vector2(width - 8f * scale, 30f * scale);

        var items = new List<(ConfigTab Tab, FontAwesomeIcon Icon, string Label)>
        {
            (ConfigTab.General, FontAwesomeIcon.SlidersH, "General"),
            (ConfigTab.Filters, FontAwesomeIcon.Filter,   "Filters"),
        };
        if (_config.EnableAccountLinking)
            items.Add((ConfigTab.Account, FontAwesomeIcon.Link, "Account"));
        items.Add((ConfigTab.Debug, FontAwesomeIcon.Bug,        "Debug"));
        items.Add((ConfigTab.About, FontAwesomeIcon.InfoCircle, "About"));

        ImGui.SetCursorPos(new Vector2(4f * scale, 6f * scale));
        using (ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(0, 6f * scale)))
        {
            foreach (var (tab, icon, label) in items)
            {
                ImGui.SetCursorPosX(4f * scale);
                if (Ui.SidebarButton($"cfg{tab}", icon, label, tab == _tab, btn))
                    _tab = tab;
            }
        }
    }

    // ── Plugin dependency header ──────────────────────────────────────────────

    private void DrawPluginDependencies()
    {
        Ui.Dim("Optional plugins:");
        ImGui.SameLine();

        bool lifestreamAvail = _lifestream.IsAvailable();
        ImGui.TextColored(lifestreamAvail ? Ui.Green : Ui.TextFaint, "Lifestream");
        if (ImGui.IsItemHovered())
            Ui.Tooltip(lifestreamAvail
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
        if (ImGui.Checkbox("Show viewer counts in lists", ref showViewerCount))
        { _config.ShowViewerCount = showViewerCount; _plugin.SaveConfig(); }

        bool showDtr = _config.ShowDtrBar;
        if (ImGui.Checkbox("Show live DJ count in server info bar", ref showDtr))
        { _config.ShowDtrBar = showDtr; _plugin.SaveConfig(); _plugin.UpdateDtrBar(); }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Adds a \"♪ N\" entry to the game's server info bar. Click it to open XIV Rolladeck.");

        bool useRolladeck = _config.UseRolladeckWatchPage;
        if (ImGui.Checkbox("Open streams via Rolladeck watch page", ref useRolladeck))
        { _config.UseRolladeckWatchPage = useRolladeck; _plugin.SaveConfig(); }

        bool notifyCopy = _config.NotifyCopyAddress;
        if (ImGui.Checkbox("Show toast when copying an address", ref notifyCopy))
        { _config.NotifyCopyAddress = notifyCopy; _plugin.SaveConfig(); }

        ImGui.Spacing();
        SectionHeader("Notifications");

        bool notifyDj = _config.NotifyDjLive;
        if (ImGui.Checkbox("Notify when a saved DJ goes live", ref notifyDj))
        { _config.NotifyDjLive = notifyDj; _plugin.SaveConfig(); }

        bool notifyVenue = _config.NotifyVenueLive;
        if (ImGui.Checkbox("Notify when a saved venue opens", ref notifyVenue))
        { _config.NotifyVenueLive = notifyVenue; _plugin.SaveConfig(); }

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

            ImGui.SetNextItemWidth(140f.Scaled());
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
            ImGui.SetNextItemWidth(140f.Scaled());
            var intervalMin = Math.Max(1, _config.AutoRefreshIntervalSeconds / 60);
            if (ImGui.SliderInt("Refresh interval (min)", ref intervalMin, 1, 10))
            { _config.AutoRefreshIntervalSeconds = intervalMin * 60; _plugin.SaveConfig(); }
        }
    }

    private static void SectionHeader(string title)
    {
        Ui.SectionHeader(title);
        ImGui.Spacing();
    }

    // ── Account tab ──────────────────────────────────────────────────────────

    private void DrawAccountTab()
    {
        ImGui.Spacing();
        SectionHeader("XIVRollaDeck.com Account");

        ImGui.TextWrapped("Link your web account to sync your saved DJs and venues across devices. " +
                          "Get a link code from the Dashboard → Settings tab on XIVRollaDeck.com.");
        ImGui.Spacing();

        if (_config.IsLinked)
        {
            DrawLinkedState();
        }
        else
        {
            DrawUnlinkedState();
        }

        if (!string.IsNullOrEmpty(_accountStatus))
        {
            ImGui.Spacing();
            ImGui.TextColored(Ui.TextDim, _accountStatus);
        }
    }

    private void DrawLinkedState()
    {
        ImGui.TextColored(Ui.Green, "✓ Linked to XIVRollaDeck.com");
        ImGui.Spacing();
        ImGui.TextDisabled("Your saved DJs and venues sync with your web account.");
        ImGui.Spacing();

        // Last synced line
        if (_favorites.LastSynced.HasValue)
            ImGui.TextDisabled($"Last synced: {SyncTimeAgo(_favorites.LastSynced.Value)}");
        else
            ImGui.TextDisabled("Not yet synced this session.");
        ImGui.Spacing();

        bool busy = _accountBusy || _syncBusy;
        if (busy) ImGui.BeginDisabled();

        if (ImGui.Button("Sync Now"))
            Plugin.Framework.RunOnTick(() => _ = DoSyncNowAsync());
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("Pull your latest favourites from XIVRollaDeck.com");

        if (!string.IsNullOrEmpty(_syncStatus))
        {
            ImGui.SameLine();
            ImGui.TextColored(Ui.Green, _syncStatus);
        }

        ImGui.Spacing();

        bool ctrlHeld = ImGui.GetIO().KeyCtrl;
        if (!ctrlHeld) ImGui.BeginDisabled();
        if (ImGui.Button("Unlink This Install"))
            Plugin.Framework.RunOnTick(() => _ = DoUnlinkAsync());
        if (!ctrlHeld) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(ctrlHeld
                ? "Click to unlink. Your web favorites are kept — only this link is removed."
                : "Hold Ctrl and click to unlink this install.");

        if (busy) ImGui.EndDisabled();
    }

    private static string SyncTimeAgo(DateTime time)
    {
        var secs = (int)(DateTime.Now - time).TotalSeconds;
        if (secs < 60)   return "just now";
        if (secs < 3600) return $"{secs / 60}m ago";
        return $"{secs / 3600}h ago";
    }

    private async System.Threading.Tasks.Task DoSyncNowAsync()
    {
        _syncBusy   = true;
        _syncStatus = "";

        try
        {
            await _favorites.SyncFromWebAsync().ConfigureAwait(false);
            _refresh.ReprocessCurrentData();
            _syncStatus = "✓ Synced";
        }
        catch (Exception ex)
        {
            _syncStatus = $"✗ Sync failed: {ex.Message}";
        }
        finally
        {
            _syncBusy = false;
        }

        await System.Threading.Tasks.Task.Delay(3000).ConfigureAwait(false);
        _syncStatus = "";
    }

    private void DrawUnlinkedState()
    {
        // Auto-fill the label from the character name unless the user has typed something
        if (!_labelOverridden)
        {
            var charName = Plugin.ObjectTable.LocalPlayer?.Name.ToString() ?? "";
            if (!string.IsNullOrEmpty(charName) && _instanceLabel != charName)
                _instanceLabel = charName;
        }

        ImGui.SetNextItemWidth(120f.Scaled());
        if (ImGui.InputText("Link Code", ref _linkCodeInput, 6))
            _linkCodeInput = _linkCodeInput.ToUpperInvariant();

        ImGui.Spacing();

        ImGui.SetNextItemWidth(220f.Scaled());
        if (ImGui.InputText("Label for this install", ref _instanceLabel, 64))
            _labelOverridden = true;
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("A name to identify this game install on the web dashboard " +
                             "(e.g. \"Main Account\" or your character name).");

        ImGui.Spacing();

        bool canLink = _linkCodeInput.Length == 6 && !_accountBusy;
        if (!canLink) ImGui.BeginDisabled();

        if (ImGui.Button("Link Account"))
            Plugin.Framework.RunOnTick(() => _ = DoLinkAsync());

        if (!canLink) ImGui.EndDisabled();

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(_linkCodeInput.Length < 6
                ? "Enter the 6-character code from XIVRollaDeck.com first."
                : "Link this plugin install to your XIVRollaDeck.com account.");
    }

    private async System.Threading.Tasks.Task DoLinkAsync()
    {
        _accountBusy   = true;
        _accountStatus = "Linking…";

        var token = await _client.ExchangeLinkCodeAsync(
            _linkCodeInput.Trim().ToUpperInvariant(),
            _instanceLabel.Trim()
        ).ConfigureAwait(false);

        if (token == null)
        {
            _accountStatus = "Failed — check the code and try again.";
        }
        else
        {
            _config.PluginToken = token;
            _config.Save();
            _linkCodeInput  = "";
            _labelOverridden = false;
            _accountStatus  = "";

            // Enriched sync at link time: fetches names + creates offline stubs
            // so the Saved tab immediately shows "here's your list".
            await _favorites.SyncFromWebWithStubsAsync().ConfigureAwait(false);
            _refresh.ReprocessCurrentData();
            Plugin.Log.Information("Plugin linked and web favorites synced with stubs.");
        }

        _accountBusy = false;
    }

    private async System.Threading.Tasks.Task DoUnlinkAsync()
    {
        _accountBusy   = true;
        _accountStatus = "Unlinking…";

        var ok = await _client.UnlinkAsync(_config.PluginToken!).ConfigureAwait(false);

        _config.PluginToken = null;
        _config.Save();
        _accountStatus = ok ? "" : "Unlinked locally (server call failed — token may already be revoked).";
        _accountBusy   = false;

        Plugin.Log.Information("Plugin unlinked.");
    }

    // ── Filters tab ──────────────────────────────────────────────────────────

    private void DrawFiltersTab()
    {
        ImGui.Spacing();
        SectionHeader("Sort");

        var sortOptions = new[] { "Random (default)", "Viewers (high → low)", "Alphabetical", "By Datacenter", "Nearest to me" };
        int sortIndex = (int)_config.DefaultSortMode;
        if (ImGui.Combo("Default Sort", ref sortIndex, sortOptions, sortOptions.Length))
        {
            _config.DefaultSortMode = (DjSortMode)sortIndex;
            _plugin.SaveConfig();
        }
        ImGui.TextDisabled("Saved as the default — takes effect on next open.");

        ImGui.Spacing();
        SectionHeader("Location Filter");
        ImGui.TextDisabled("Applied immediately.");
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
            ImGui.OpenPopup("ConfirmResetFavorites");
        ImGui.SameLine();
        ImGui.TextDisabled("Clears tracked keys + offline cache");

        ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        if (ImGui.BeginPopupModal("ConfirmResetFavorites", ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextUnformatted("This will permanently clear all saved DJs, venues,");
            ImGui.TextUnformatted("and the offline cache. This cannot be undone.");
            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();

            if (ImGui.Button("Yes, reset everything", new Vector2(160f.Scaled(), 0)))
            {
                _favorites.Config.SavedDjCache.Clear();
                _favorites.Config.SavedVenueCache.Clear();
                _favorites.Config.TrackedDjs.Clear();
                _favorites.Config.TrackedVenues.Clear();
                _favorites.Config.Save();
                _favorites.NotifyChanged();
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("Cancel", new Vector2(80f.Scaled(), 0)))
                ImGui.CloseCurrentPopup();

            ImGui.EndPopup();
        }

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
            hd.InHousing ? Ui.Green : Ui.TextFaint,
            hd.InHousing ? "IN HOUSING" : "Not in housing");

        ImGui.TextUnformatted($"DC:            {(string.IsNullOrEmpty(hd.PlayerDC) ? "(unknown)" : hd.PlayerDC)}");
        ImGui.TextUnformatted($"World:         {hd.PlayerWorld}");
        ImGui.TextUnformatted($"Raw Ward:      {hd.RawWard}  \u2192 API ward  {(hd.RawWard >= 0 ? hd.RawWard + 1 : "-")}");
        ImGui.TextUnformatted($"Raw Plot:      {hd.RawPlot}  \u2192 API plot  {(hd.RawPlot >= 0 ? hd.RawPlot + 1 : "-")}");
        ImGui.TextUnformatted($"Territory ID:  {hd.TerritoryTypeId}  \u2192 \"{hd.DistrictName}\"");
        ImGui.TextUnformatted($"Address key:   {(string.IsNullOrEmpty(hd.AddressKey) ? "(none)" : hd.AddressKey)}");

        if (hd.CooldownActive)
            ImGui.TextColored(Ui.Gold,
                $"Cooldown active until {hd.CooldownUntil:HH:mm:ss}");
        else
            ImGui.TextDisabled("No cooldown active");

        ImGui.Spacing();

        // ── Debug DJ injection ────────────────────────────────────────────

        bool djActive = _refresh.HasDebugFakeDJ;

        if (djActive)
        {
            ImGui.TextColored(Ui.Gold, "\u26a0 Debug DJ is LIVE in the app");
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

        // ── Debug event injection ─────────────────────────────────────────────

        ImGui.Spacing();

        bool evActive = _refresh.HasDebugFakeEvent;

        if (evActive)
            ImGui.TextColored(Ui.Gold, "\u26a0 Debug Event is LIVE in the app");
        else
            ImGui.TextDisabled("Debug Event: off");

        ImGui.Spacing();

        if (!evActive)
        {
            if (ImGui.Button("Inject Debug Event"))
            {
                var fakeEvent = new RolladeckEvent
                {
                    Id          = "debug-event-001",
                    Name        = "[DEBUG] Test Event",
                    StartDate   = DateTime.UtcNow.AddMinutes(-30).ToString("o"),
                    EndDate     = DateTime.UtcNow.AddHours(2).ToString("o"),
                    VenueName   = "Debug Venue",
                    VenueLogoUrl = "https://xivrolladeck.com/images/XIVRolladeckLogo.png",
                    BannerUrl   = null,
                    Description = "This is a debug event injected for testing.",
                    IsOfficial  = true,
                    IsFeatured  = true,
                    IsCharity   = true,
                    Lineup = new List<EventLineupEntry>
                    {
                        new() { DjName = "Swage", DjId = "", TimeSlot = $"{DateTime.Now.AddHours(-2):h:mm tt} – {DateTime.Now.AddHours(-1):h:mm tt}" },
                        new() { DjName = "Miki Tomoe", DjId = null, TimeSlot = $"{DateTime.Now.AddHours(1):h:mm tt} – {DateTime.Now.AddHours(2):h:mm tt}" },
                    },
                    LocationType = "housing",
                    District    = hd.InHousing ? hd.DistrictName : "Goblet",
                    Ward        = hd.InHousing ? hd.RawWard + 1  : 7,
                    PlotText    = (hd.InHousing ? hd.RawPlot + 1 : 35).ToString(),
                    Server      = hd.InHousing ? hd.PlayerWorld  : "Exodus",
                    DataCenter  = hd.InHousing ? hd.PlayerDC     : "Primal",
                    Region      = "NA",
                };
                _refresh.SetDebugFakeEvent(fakeEvent);
            }
        }
        else
        {
            if (ImGui.Button("Remove Debug Event"))
                _refresh.SetDebugFakeEvent(null);
        }

        // ── End of debug injection ────────────────────────────────────────────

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
                matched ? Ui.Violet : Ui.TextDim,
                $"{dj.DjName} → {dj.VenueName ?? "(no venue)"}{(matched ? "  ✓ MATCHED" : "")}");
        }
    }

    // ── About tab ────────────────────────────────────────────────────────────

    private void DrawAboutTab()
    {
        ImGui.Spacing();

        ImGui.TextColored(Ui.Accent, "XIV Rolladeck");

        ImGui.Spacing();
        ImGui.TextWrapped("The in-game companion for xivrolladeck.com. Browse live FFXIV DJs and open venues, track your favourites, and teleport directly to venues — without leaving the game.");

        ImGui.Spacing();

        if (ImGui.Button("XIVRollaDeck.com"))
            Dalamud.Utility.Util.OpenLink("https://xivrolladeck.com");

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        var version = Plugin.PluginInterface.Manifest.AssemblyVersion;
        ImGui.TextDisabled($"Version {version.Major}.{version.Minor}.{version.Build}");
    }
}
