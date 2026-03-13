using Dalamud.Configuration;
using System;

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


    public string SelectedRegion { get; set; } = "";
    public string SelectedDataCenter { get; set; } = "";
    public string SelectedWorld { get; set; } = "";
}