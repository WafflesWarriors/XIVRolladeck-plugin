using Dalamud.Configuration;
using System;
using System.Collections.Generic;

namespace XIVRolladeck;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool ShowWindowOnLogin { get; set; } = false;

    public List<string> TrackedDjs { get; set; } = new();
    public List<string> TrackedVenues { get; set; } = new();

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}