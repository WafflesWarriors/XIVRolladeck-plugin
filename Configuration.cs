using Dalamud.Configuration;
using System;

namespace XIVRolladeck;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool ShowWindowOnLogin { get; set; } = false;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}