using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;



namespace XIVRolladeck.UI
{
    public class ConfigWindow : Window
    {
        private readonly Configuration _config;
        private readonly Plugin _plugin;
        private readonly NotificationManager _notifications;
        private readonly FavoritesManager _favorites;
        private readonly RefreshController _refresh;

        public ConfigWindow(Plugin plugin, Configuration config, NotificationManager notifications,
                            FavoritesManager favorites, RefreshController refresh)
            : base("XIV Rolladeck Configuration", ImGuiWindowFlags.NoCollapse)
        {
            _plugin = plugin;
            _config = config;
            _notifications = notifications;
            _favorites = favorites;
            _refresh = refresh;

            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(350, 200),
                MaximumSize = new Vector2(1000, 800)
            };
        }

        public override void Draw()
        {

            // Show viewer count
            var showViewerCount = _config.ShowViewerCount;
            if (ImGui.Checkbox("Show viewer count", ref showViewerCount))
            {
                _config.ShowViewerCount = showViewerCount;
                _plugin.SaveConfig();
            }

            // Use Rolladeck watch page
            bool useRolladeck = _config.UseRolladeckWatchPage;
            if (ImGui.Checkbox("Open streams using Rolladeck watch page", ref useRolladeck))
            {
                _config.UseRolladeckWatchPage = useRolladeck;
                _plugin.SaveConfig();
            }


            // Enable auto-refresh
            var enableAutoRefresh = _config.EnableAutoRefresh;
            if (ImGui.Checkbox("Enable auto-refresh", ref enableAutoRefresh))
            {
                _config.EnableAutoRefresh = enableAutoRefresh;
                _plugin.SaveConfig();
            }

            if (_config.EnableAutoRefresh)
            {
                var interval = _config.AutoRefreshIntervalSeconds;
                if (ImGui.SliderInt("Auto-refresh interval (seconds)", ref interval, 30, 600))
                {
                    _config.AutoRefreshIntervalSeconds = interval;
                    _plugin.SaveConfig();
                }
            }
            // ----------------------
            // REGION / DC / WORLD FILTERS
            // ----------------------

            ImGui.Separator();
            ImGui.Text("Default Filters");

            // ----------------------
            // REGION DROPDOWN
            // ----------------------
            var regions = new List<string> { "(Any)" };
            regions.AddRange(RegionData.Regions.Keys);

            int regionIndex = regions.IndexOf(
                string.IsNullOrEmpty(_config.SelectedRegion) ? "(Any)" : _config.SelectedRegion
            );
            if (regionIndex < 0) regionIndex = 0;

            if (ImGui.Combo("Region", ref regionIndex, regions.ToArray(), regions.Count))
            {
                _config.SelectedRegion = regionIndex == 0 ? "" : regions[regionIndex];
                _plugin.SaveConfig();
                _plugin.RefreshNow();
            }

            // ----------------------
            // DATA CENTER DROPDOWN
            // ----------------------
            List<string> dcs = new() { "(Any)" };

            if (!string.IsNullOrEmpty(_config.SelectedRegion) &&
                RegionData.Regions.TryGetValue(_config.SelectedRegion, out var dcMap))
            {
                // Region selected → only DCs in that region
                dcs.AddRange(dcMap.Keys);
            }
            else
            {
                // Region = Any → all DCs
                dcs.AddRange(
                    RegionData.Regions
                        .SelectMany(r => r.Value.Keys)
                        .Distinct()
                );
            }

            int dcIndex = dcs.IndexOf(
                string.IsNullOrEmpty(_config.SelectedDataCenter) ? "(Any)" : _config.SelectedDataCenter
            );
            if (dcIndex < 0) dcIndex = 0;

            if (ImGui.Combo("Data Center", ref dcIndex, dcs.ToArray(), dcs.Count))
            {
                _config.SelectedDataCenter = dcIndex == 0 ? "" : dcs[dcIndex];
                _plugin.SaveConfig();
                _plugin.RefreshNow();
            }


            // ----------------------
            // WORLD DROPDOWN
            // ----------------------

            List<string> worlds = new() { "(Any)" };

            bool hasRegion = !string.IsNullOrEmpty(_config.SelectedRegion);
            bool hasDC = !string.IsNullOrEmpty(_config.SelectedDataCenter);

            // 1. If a Data Center is selected, it ALWAYS determines the world list
            if (hasDC)
            {
                // Find the region that contains this DC
                foreach (var regionEntry in RegionData.Regions)
                {
                    if (regionEntry.Value.TryGetValue(_config.SelectedDataCenter, out var worldList))
                    {
                        worlds.AddRange(worldList);
                        break;
                    }
                }
            }
            // 2. Region selected, DC = Any → all worlds in that region
            else if (hasRegion && RegionData.Regions.TryGetValue(_config.SelectedRegion, out var regionDcMap))
            {
                worlds.AddRange(
                    regionDcMap.Values
                        .SelectMany(w => w)
                        .Distinct()
                );
            }
            // 3. Region = Any, DC = Any → all worlds
            else
            {
                worlds.AddRange(
                    RegionData.Regions.Values
                        .SelectMany(dc => dc.Values)
                        .SelectMany(w => w)
                        .Distinct()
                );
            }

            int worldIndex = worlds.IndexOf(
                string.IsNullOrEmpty(_config.SelectedWorld) ? "(Any)" : _config.SelectedWorld
            );
            if (worldIndex < 0) worldIndex = 0;

            if (ImGui.Combo("World", ref worldIndex, worlds.ToArray(), worlds.Count))
            {
                _config.SelectedWorld = worldIndex == 0 ? "" : worlds[worldIndex];
                _plugin.SaveConfig();
                _plugin.RefreshNow();
            }

            ImGui.Separator();
            ImGui.Text("Debug Tools");

            bool debugNotifications = _config.DebugNotifications;
            if (ImGui.Checkbox("Enable notification debug logging", ref debugNotifications))
            {
                _config.DebugNotifications = debugNotifications;
                _plugin.SaveConfig();
            }

            if (ImGui.Button("Test DJ Notification"))
            {
                _notifications.DebugSimulateDjLive();
            }

            if (ImGui.Button("Test Venue Notification"))
            {
                _notifications.DebugSimulateVenueLive();
            }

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

            ImGui.Separator();
            ImGui.Text("Tracked DJ Keys");
            var djKeys = _favorites.GetTrackedDjKeys();
            if (djKeys.Count == 0) ImGui.TextDisabled("None");
            else foreach (var key in djKeys) ImGui.TextUnformatted(key);

            ImGui.Spacing();
            ImGui.Text("Tracked Venue Keys");
            var venueKeys = _favorites.GetTrackedVenueKeys();
            if (venueKeys.Count == 0) ImGui.TextDisabled("None");
            else foreach (var key in venueKeys) ImGui.TextUnformatted(key);

            ImGui.Separator();
            ImGui.Text("Venue Matching (vs live DJs)");
            foreach (var dj in _refresh.CurrentDJs)
            {
                bool matched = _favorites.IsVenueTrackedForDj(dj);
                ImGui.TextColored(
                    matched ? new Vector4(0.7f, 0.4f, 1f, 1f) : new Vector4(1f, 1f, 1f, 0.6f),
                    $"{dj.DjName} → {dj.VenueName ?? "(no venue)"}{(matched ? "  (MATCHED)" : "")}");
            }
        }
    }
}