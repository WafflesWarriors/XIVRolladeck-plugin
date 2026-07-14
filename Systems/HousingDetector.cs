using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

public sealed class HousingDetector : IDisposable
{
    // Maps the outdoor housing district TerritoryTypeId (from HouseId) to the API district string.
    // These are the well-known outdoor housing district territory type IDs.
    // The debug tab shows the raw TerritoryTypeId if you need to verify these in-game.
    private static string? GetDistrictFromTerritoryTypeId(ushort id) => id switch
    {
        339 => "Mist",
        340 => "Lavender Beds",
        341 => "Goblet",
        641 => "Shirogane",
        979 => "Empyreum",
        _   => null
    };

    private readonly IClientState         _clientState;
    private readonly IFramework           _framework;
    private readonly IChatGui             _chatGui;
    private readonly INotificationManager _notifications;
    private readonly LiveDJService        _service;
    private readonly Configuration        _config;
    private readonly IPluginLog           _log;

    // Rotating pool of chat-link handlers. A single shared handler + URL field means
    // that when two DJs are detected in one check, both chat links open the URL of
    // whichever notification was dispatched last. Each slot keeps its own URL instead.
    private const uint ChatLinkBaseId = 1001;
    private const int  ChatLinkSlots  = 8;
    private readonly DalamudLinkPayload[] _chatLinkPayloads = new DalamudLinkPayload[ChatLinkSlots];
    private readonly string[] _chatLinkUrls = new string[ChatLinkSlots];
    private int _nextChatLinkSlot;

    public PlayerLocation? CurrentPlayerLocation { get; private set; }
    private DateTime _locationRefreshAt = DateTime.MinValue;

    // Cooldown: keyed by "world|district|ward|plot"
    private readonly Dictionary<string, DateTime> _cooldowns = new(StringComparer.OrdinalIgnoreCase);

    // Deferred check — HousingManager may not be updated the same frame TerritoryChanged fires.
    // We retry for up to 5 seconds so IndoorTerritory has time to populate.
    private bool     _pendingCheck         = false;
    private DateTime _pendingCheckDeadline = DateTime.MinValue;

    public HousingDetector(
        IClientState clientState,
        IFramework framework,
        IChatGui chatGui,
        INotificationManager notifications,
        LiveDJService service,
        Configuration config,
        IPluginLog log)
    {
        _clientState   = clientState;
        _framework     = framework;
        _chatGui       = chatGui;
        _notifications = notifications;
        _service       = service;
        _config        = config;
        _log           = log;

        for (var i = 0; i < ChatLinkSlots; i++)
        {
            var slot = i;
            _chatLinkUrls[i]     = "";
            _chatLinkPayloads[i] = chatGui.AddChatLinkHandler(ChatLinkBaseId + (uint)i,
                (_, _) => Dalamud.Utility.Util.OpenLink(_chatLinkUrls[slot]));
        }

        _clientState.TerritoryChanged += OnTerritoryChanged;
        _framework.Update             += OnFrameworkUpdate;
    }

    public void Dispose()
    {
        _clientState.TerritoryChanged -= OnTerritoryChanged;
        _framework.Update             -= OnFrameworkUpdate;
        for (var i = 0; i < ChatLinkSlots; i++)
            _chatGui.RemoveChatLinkHandler(ChatLinkBaseId + (uint)i);
    }

    // ── Territory change ─────────────────────────────────────────────────────

    private void OnTerritoryChanged(uint territoryId)
    {
        if (!_config.EnableHousingDetection) return;
        _pendingCheck         = true;
        _pendingCheckDeadline = DateTime.UtcNow.AddSeconds(5);
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        RefreshPlayerLocation();

        if (!_pendingCheck) return;

        if (DateTime.UtcNow > _pendingCheckDeadline)
        {
            _pendingCheck = false;
            _log.Debug("[HousingDetector] Territory check timed out — not a housing zone");
            return;
        }

        // IndoorTerritory and LocalPlayer can take several frames to populate after TerritoryChanged.
        // Keep retrying until both are ready (or the deadline passes).
        if (!IsReadyToCheck()) return;

        _pendingCheck = false;
        CheckCurrentHousing();
    }

    private unsafe bool IsReadyToCheck()
    {
        // LocalPlayer can also be null for a few frames after a territory change

        if (Plugin.ObjectTable.LocalPlayer == null) return false;

        var hm = HousingManager.Instance();
        return hm != null && hm->IndoorTerritory != null;
    }

    // ── Player location (for proximity sort) ─────────────────────────────────

    private unsafe void RefreshPlayerLocation()
    {
        if (DateTime.UtcNow < _locationRefreshAt) return;
        _locationRefreshAt = DateTime.UtcNow.AddSeconds(1);


        var player = Plugin.ObjectTable.LocalPlayer;
        if (player == null) { CurrentPlayerLocation = null; return; }
        var world     = player.CurrentWorld.Value;
        var worldName = world.Name.ToString();
        var dcName    = world.DataCenter.Value.Name.ToString();

        var region = GetRegionFromDC(dcName);

        var hm = HousingManager.Instance();
        string? district = null; int? ward = null; int? plot = null;
        if (hm != null && hm->IndoorTerritory != null)
        {
            var houseId = hm->IndoorTerritory->HouseId;
            district = GetDistrictFromTerritoryTypeId(houseId.TerritoryTypeId);
            ward     = houseId.WardIndex + 1;
            plot     = houseId.PlotIndex + 1;
        }

        CurrentPlayerLocation = new PlayerLocation(worldName, dcName, region, district, ward, plot);
    }

    // Uses the same DC→region table that enriches DJ data (RegionLookup), so the
    // strings always match in proximity comparisons. A hardcoded switch here once
    // returned "OC" while DJ data said "OCE", silently breaking proximity sort on Materia.
    private static string GetRegionFromDC(string dc) =>
        RegionLookup.DataCenterToRegion.TryGetValue(dc, out var region) ? region : "";

    // ── Core detection ───────────────────────────────────────────────────────

    private unsafe void CheckCurrentHousing()
    {
        try
        {
            var hm = HousingManager.Instance();
            if (hm == null) return;

            // IndoorTerritory is non-null only when inside a house
            var indoor = hm->IndoorTerritory;
            if (indoor == null) return;

            var houseId = indoor->HouseId;

            // WardIndex and PlotIndex are 0-indexed; API uses 1-indexed
            var apiWard = houseId.WardIndex + 1;
            var apiPlot = houseId.PlotIndex + 1;

            // TerritoryTypeId on HouseId is the outdoor housing district territory type
            var districtName = GetDistrictFromTerritoryTypeId(houseId.TerritoryTypeId);
            if (districtName == null)
            {
                _log.Debug($"[HousingDetector] Unknown district (TerritoryTypeId={houseId.TerritoryTypeId})");
                return;
            }


            var playerWorld = Plugin.ObjectTable.LocalPlayer?.CurrentWorld.Value.Name.ToString();

            if (string.IsNullOrWhiteSpace(playerWorld)) return;

            var addressKey = $"{playerWorld}|{districtName}|{apiWard}|{apiPlot}".ToLowerInvariant();

            // Cooldown check
            if (_cooldowns.TryGetValue(addressKey, out var suppressUntil) && DateTime.UtcNow < suppressUntil)
            {
                _log.Debug($"[HousingDetector] Suppressed (cooldown) for {addressKey}");
                return;
            }

            // Match against live DJs
            var matches = _service.GetLiveDJs()
                .Where(dj =>
                    string.Equals(dj.LocationType, "housing", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(dj.World, playerWorld, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(dj.District, districtName, StringComparison.OrdinalIgnoreCase) &&
                    dj.Ward == apiWard &&
                    dj.Plot == apiPlot)
                .ToList();

            if (matches.Count == 0)
            {
                _log.Debug($"[HousingDetector] No live DJs at {addressKey}");
                return;
            }

            _log.Info($"[HousingDetector] {matches.Count} live DJ(s) at {addressKey}");

            // Set cooldown before dispatching
            _cooldowns[addressKey] = DateTime.UtcNow.AddMinutes(_config.HousingCooldownMinutes);

            foreach (var dj in matches)
                Notify(dj);
        }
        catch (Exception ex)
        {
            _log.Error($"[HousingDetector] Exception during housing check: {ex.Message}");
        }
    }

    // ── Notification dispatch ────────────────────────────────────────────────

    private void Notify(LiveDJ dj)
    {
        var username = ExtractTwitchUsername(dj.TwitchUrl);
        if (string.IsNullOrWhiteSpace(username)) return;

        var where   = string.IsNullOrWhiteSpace(dj.VenueName) ? "live here!" : $"live at {dj.VenueName.Trim()}!";
        var url     = $"https://xivrolladeck.com/{username}?utm_source=plugin&utm_medium=dalamud";

        // Queue images — DrawActions fires every frame so they'll appear as soon as loaded
        var bannerKey = string.IsNullOrWhiteSpace(dj.DjBannerUrl) ? null : $"vd_banner_{username}";
        var avatarKey = string.IsNullOrWhiteSpace(dj.AvatarSmall) ? null : $"vd_avatar_{username}";
        if (bannerKey != null) Plugin.Images.QueueLoad(dj.DjBannerUrl!, bannerKey);
        if (avatarKey != null) Plugin.Images.QueueLoad(dj.AvatarSmall!, avatarKey);
        var imageKey = bannerKey ?? avatarKey;

        //var viewerLine = dj.ViewerCount > 0 ? $"{dj.ViewerCount} viewers" : "";

        // Toast — card-style with thumbnail, starts expanded, clickable to open watch page.
        // MinimizedText is what shows when the user collapses the notification.
        var venueSuffix    = string.IsNullOrWhiteSpace(dj.VenueName) ? "" : $" \u2014 {dj.VenueName.Trim()}";
        var minimizedText  = $"{dj.DjName}{venueSuffix}";
        var contentText    = "Click to watch";
        var active = _notifications.AddNotification(new Notification
        {
            Title         = $"{dj.DjName} is {where}",
            Content       = contentText,
            MinimizedText = minimizedText,
            Type          = NotificationType.Success,
            InitialDuration = TimeSpan.FromSeconds(10),
            Minimized     = !_config.HousingNotificationExpanded,
        });

        active.Click += _ => Dalamud.Utility.Util.OpenLink(url);

        if (imageKey != null)
        {
            active.DrawActions += args =>
            {
                var tex = Plugin.Images.GetCached(imageKey);
                if (tex is not ISharedImmediateTexture shared) return;
                var wrap = shared.GetWrapOrEmpty();
                if (wrap == null || wrap.Width == 0) return;

                var availWidth = args.MaxCoord.X - args.MinCoord.X;
                var aspect     = wrap.Height > 0 ? (float)wrap.Width / wrap.Height : 16f / 9f;
                var imgHeight  = availWidth / aspect;

                ImGui.Image(wrap.Handle, new Vector2(availWidth, imgHeight));
            };
        }

        // Chat line
        if (_config.HousingChatMessage)
        {
            var slot = _nextChatLinkSlot;
            _nextChatLinkSlot = (_nextChatLinkSlot + 1) % ChatLinkSlots;
            _chatLinkUrls[slot] = url;

            var msg = new SeStringBuilder()
                .AddUiForeground("[XIV Rolladeck] ", 62)
                .AddText($"{dj.DjName} is {where} ")
                .Add(_chatLinkPayloads[slot])
                .AddUiForeground(url, 37)
                .Add(RawPayload.LinkTerminator)
                .Build();

            _chatGui.Print(new XivChatEntry
            {
                Type    = XivChatType.Echo,
                Message = msg,
            });
        }
    }

    // ── Debug helpers ────────────────────────────────────────────────────────

    /// <summary>Returns the raw HousingManager values for display in the debug tab.</summary>
    public unsafe HousingDebugState GetDebugState()
    {
#pragma warning disable CS0618
        var world        = Plugin.ObjectTable.LocalPlayer?.CurrentWorld.Value;
        var playerWorld  = world?.Name.ToString() ?? "(no player)";
        var playerDC     = world?.DataCenter.Value.Name.ToString() ?? "";
#pragma warning restore CS0618

        var hm = HousingManager.Instance();
        if (hm == null)
            return new HousingDebugState(false, -1, -1, 0, "(HousingManager null)", playerWorld, playerDC, "", false, DateTime.MinValue);

        var indoor = hm->IndoorTerritory;
        if (indoor == null)
            return new HousingDebugState(false, -1, -1, 0, "(not indoors)", playerWorld, playerDC, "", false, DateTime.MinValue);

        var houseId      = indoor->HouseId;
        var rawWard      = (int)houseId.WardIndex;
        var rawPlot      = (int)houseId.PlotIndex;
        var territoryId  = houseId.TerritoryTypeId;
        var districtName = GetDistrictFromTerritoryTypeId(territoryId) ?? $"(unknown: {territoryId})";

        var addressKey = $"{playerWorld}|{districtName}|{rawWard + 1}|{rawPlot + 1}".ToLowerInvariant();

        bool cooldownActive = _cooldowns.TryGetValue(addressKey, out var suppressUntil) && DateTime.UtcNow < suppressUntil;
        var  cooldownUntil  = cooldownActive ? suppressUntil : DateTime.MinValue;

        return new HousingDebugState(true, rawWard, rawPlot, territoryId, districtName, playerWorld, playerDC, addressKey, cooldownActive, cooldownUntil);
    }

    /// <summary>Clears all address cooldowns — useful when testing in the same house repeatedly.</summary>
    public void ClearCooldowns() => _cooldowns.Clear();

    /// <summary>Bypasses the territory-change trigger and runs the check immediately.</summary>
    public void ForceCheck()
    {
        _pendingCheck = false;
        CheckCurrentHousing();
    }

    /// <summary>
    /// Called whenever live DJ data refreshes. Re-checks venue detection if the player
    /// is currently inside a housing instance — catches the case where a DJ went live
    /// while the player was already standing in their house, or where data wasn't loaded
    /// yet when the player first entered.
    /// </summary>
    public void OnLiveDataRefreshed()
    {
        if (!_config.EnableHousingDetection) return;
        // PerformRefresh runs on a background thread; LocalPlayer and HousingManager
        // both require the main thread — schedule on the next framework tick.
        _framework.RunOnFrameworkThread(() =>
        {
            if (!IsReadyToCheck()) return;
            CheckCurrentHousing();
        });
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static string ExtractTwitchUsername(string twitchUrl)
    {
        if (string.IsNullOrWhiteSpace(twitchUrl)) return "";
        try { return new Uri(twitchUrl).AbsolutePath.TrimStart('/'); }
        catch { return ""; }
    }
}

public record PlayerLocation(
    string  World,
    string  DataCenter,
    string  Region,
    string? District,
    int?    Ward,
    int?    Plot);

public record HousingDebugState(
    bool     InHousing,
    int      RawWard,
    int      RawPlot,
    ushort   TerritoryTypeId,
    string   DistrictName,
    string   PlayerWorld,
    string   PlayerDC,
    string   AddressKey,
    bool     CooldownActive,
    DateTime CooldownUntil
);
