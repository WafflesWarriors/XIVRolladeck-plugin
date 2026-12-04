using Dalamud.Configuration;
using System;
using System.Collections.Generic;
using XIVRolladeck.Types;

namespace XIVRolladeck;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool ShowWindowOnLogin { get; set; } = false;
    public bool ShowViewerCount { get; set; } = true;
    public bool EnableAutoRefresh { get; set; } = true;
    public int AutoRefreshIntervalSeconds { get; set; } = 360;
    public string SearchTerm { get; set; } = "";
    public bool UseRolladeckWatchPage { get; set; } = true;
    public bool NotifyDjLive { get; set; } = true;
    public bool NotifyVenueLive { get; set; } = true;
    public bool NotifyCopyAddress { get; set; } = true;

    public string SelectedRegion { get; set; } = "";
    public string SelectedDataCenter { get; set; } = "";
    public string SelectedWorld { get; set; } = "";
    public DjSortMode DefaultSortMode { get; set; } = DjSortMode.Random;
    public DjSortMode DefaultVenueSortMode { get; set; } = DjSortMode.Random;
    public DjSortMode DefaultSavedDjSortMode { get; set; } = DjSortMode.Random;
    public DjSortMode DefaultSavedVenueSortMode { get; set; } = DjSortMode.Random;
    // Legacy: the card/compact toggle was removed in the table UI rewrite. Kept only so existing
    // config files keep loading cleanly; nothing reads it any more.
    public ViewMode CardViewMode { get; set; } = ViewMode.Card;

    public bool AttachToPartyFinder { get; set; } = true;
    public bool CloseWithPartyFinder { get; set; } = true;

    // Server info bar (DTR) entry showing the live DJ count
    public bool ShowDtrBar { get; set; } = true;

    // Event IDs the user asked to be reminded about (~15 min before start).
    // Entries are removed once the reminder fires or the event leaves the feed.
    public List<string> EventReminderIds { get; set; } = new();

    public List<string> TrackedDjs { get; set; } = new();
    public List<string> TrackedVenues { get; set; } = new();
    public bool DebugNotifications { get; set; } = false;

    // Housing detection
    public bool EnableHousingDetection      { get; set; } = true;
    public bool HousingChatMessage          { get; set; } = true;
    public bool HousingNotificationExpanded { get; set; } = true;
    public int  HousingCooldownMinutes      { get; set; } = 30;

    public Dictionary<string, LiveDJ> SavedDjCache { get; set; } = new();
    public Dictionary<string, Venue> SavedVenueCache { get; set; } = new();

    // Parsing rules cache (refreshed from apiParsingRules, 24h TTL)
    public Dictionary<string, string> CachedServerAbbreviations     { get; set; } = new();
    public Dictionary<string, string> CachedDatacenterAbbreviations { get; set; } = new();
    public Dictionary<string, string> CachedDistrictAbbreviations   { get; set; } = new();
    public Dictionary<string, string> CachedCityStateAbbreviations  { get; set; } = new();
    public Dictionary<string, string> CachedZoneAbbreviations       { get; set; } = new();
    public DateTime ParsingRulesLastFetched { get; set; } = DateTime.MinValue;

    // Plugin account sync
    public string? PluginToken { get; set; } = null;
    public bool IsLinked => !string.IsNullOrEmpty(PluginToken);
    public bool EnableAccountLinking { get; set; } = false;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}