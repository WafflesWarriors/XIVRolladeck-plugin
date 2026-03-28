using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using System;
using System.Linq;
using System.Numerics;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class MainWindow : Window, IDisposable
{
    private readonly RefreshController _refresh;
    private readonly FavoritesManager _favorites;
    private readonly DJCard _djCard;
    private readonly VenueCard _venueCard;
    private readonly Plugin _plugin;
    private readonly Configuration _config;
    



    public MainWindow(RefreshController refresh, FavoritesManager favorites, Configuration config, Plugin plugin)
        : base("XIV Rolladeck##MainWindow",
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        _refresh = refresh;
        _favorites = favorites;
        _config = config;
        _plugin = plugin;
        

        _djCard = new DJCard(_config, _favorites, Plugin.Avatars, _refresh);
        _venueCard = new VenueCard(_config, _favorites);

        Size = new Vector2(380, 300);
        SizeCondition = ImGuiCond.FirstUseEver;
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

    private void DrawHeader()
    {
        ImGui.Text("XIV Rolladeck");
        ImGui.SameLine();

        // Calculate layout
        float buttonWidth = 70f;            // width of Refresh and Config buttons
        float spacing = 6f;                 // spacing between elements
        float clearButtonWidth = 22f;       // width of the "X" clear button
        float iconWidth = 20f;              // width of the magnifying glass icon
        float totalRightWidth = (buttonWidth * 3) + (spacing * 2);

        // Compute search bar width
        float searchBarWidth =
            ImGui.GetWindowWidth()
            - totalRightWidth
            - iconWidth
            - clearButtonWidth
            - (spacing * 6)
            - 10f; // extra padding to prevent layout issues


        // Search bar
        ImGui.PushItemWidth(searchBarWidth);

        string search = _config.SearchTerm ?? "";
        bool changed = ImGui.InputText("##SearchBar", ref search, 100);
        if (changed)
        {
            _config.SearchTerm = search;
            _plugin.SaveConfig();
            _plugin.RefreshNow();
        }

        // Draw placeholder text when empty and not focused
        if (string.IsNullOrEmpty(search) && !ImGui.IsItemActive())
        {
            var pos = ImGui.GetItemRectMin();
            ImGui.SetCursorScreenPos(new System.Numerics.Vector2(pos.X + 4, pos.Y + 2));
            ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(1f, 1f, 1f, 0.35f));
            ImGui.TextUnformatted("Search DJs or Venues…");
            ImGui.PopStyleColor();
        }

        //ImGui.PopItemWidth();
        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() - 2f);

        // Clear search button (only visible when text exists)
        if (!string.IsNullOrEmpty(_config.SearchTerm))
        {
            if (ImGui.Button("X", new System.Numerics.Vector2(clearButtonWidth, 0)))
            {
                _config.SearchTerm = "";
                _plugin.SaveConfig();
                _plugin.RefreshNow();
            }
        }
        else
        {
            // Keep layout aligned even when clear button is hidden
            ImGui.Dummy(new System.Numerics.Vector2(clearButtonWidth, 0));
        }

        ImGui.SameLine(ImGui.GetWindowWidth() - (buttonWidth * 2) - spacing);

        if (ImGui.Button("Refresh"))
            _refresh.ForceRefresh();

        ImGui.SameLine();

        if (ImGui.Button("Config"))
            _plugin.OpenConfigUi();
    }

    private void DrawStatus()
    {
        if (_refresh.LastUpdated > DateTime.MinValue)
        {
            var ago = DateTime.Now - _refresh.LastUpdated;
            string text = ago.TotalMinutes < 1
                ? "Updated just now"
                : $"Updated {(int)ago.TotalMinutes}m ago";

            ImGui.TextDisabled(text);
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

            if (ImGui.BeginTabItem("Live Venues"))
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

            if (ImGui.BeginTabItem("Debug"))
            {
                DrawDebugTab();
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

        ImGui.Text($"🔴 LIVE DJs — {djs.Count}");
        ImGui.Spacing();

        ImGui.BeginChild("DJListRegion", new Vector2(0, -5), true);

        foreach (var dj in djs)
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

        ImGui.Text($"🏠 LIVE VENUES — {venues.Count}");
        ImGui.Spacing();

        ImGui.BeginChild("VenueListRegion", new Vector2(0, -5), true);

        foreach (var venue in venues)
            _venueCard.Draw(venue);

        ImGui.EndChild();
    }

    private void DrawSavedDjsTab()
    {
        var Livedjs = _favorites.GetTrackedLiveDjs(_refresh.CurrentDJs);
        var allTracked = _favorites.SavedDjCache.Values.ToList();
        var liveKeys = Livedjs.Select(dj => _favorites.GetDjKey(dj)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var offlineDjs = allTracked.Where(t => !liveKeys.Contains(_favorites.GetDjKey(t))).ToList();
        
        //--- DEBUG ---
        ImGui.Text($"[DEBUG] LiveTracked: {Livedjs.Count}, Cached: {allTracked.Count}, Offline: {offlineDjs.Count}");
        ImGui.Spacing();
        //--- END DEBUG ---

        if (Livedjs.Count == 0)
        {
            DrawEmptyState("No saved DJs are live right now");
        }

        if (Livedjs.Count > 0)
        {
            DrawSectionHeader($"Saved Live DJs — {Livedjs.Count}", FontAwesomeIcon.Music);

            ImGui.BeginChild("SavedDJListRegion", new Vector2(0, 350), true);

            foreach (var dj in Livedjs)
                _djCard.DrawTracked(dj, isOffline: false);

            ImGui.EndChild();
        }

        DrawSectionHeader($"Offline Saved DJs — {offlineDjs.Count}", FontAwesomeIcon.Music);

        ImGui.BeginChild("SavedDJOfflineListRegion", new Vector2(0, 0), true);

        foreach (var dj in offlineDjs)
        {
            
            _djCard.DrawTracked(dj, isOffline: true);
            
        }
        ImGui.EndChild();

    }

    private void DrawSavedVenuesTab()
    {
        var liveVenues = _favorites.GetTrackedLiveVenues(_refresh.CurrentVenues);
        var allTracked = _favorites.SavedVenueCache.Values.ToList();
        var liveKeys = liveVenues.Select(v => _favorites.GetVenueKey(v)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var offlineVenues = allTracked.Where(t => !liveKeys.Contains(_favorites.GetVenueKey(t))).ToList();

        //--- DEBUG ---
        ImGui.Text($"[DEBUG] LiveTracked: {liveVenues.Count}, Cached: {allTracked.Count}, Offline: {offlineVenues.Count}");
        ImGui.Spacing();
        //--- END DEBUG ---

        if (liveVenues.Count == 0)
        {
            DrawEmptyState("No saved venues are live right now");
        }

        if (liveVenues.Count > 0)
        {
            DrawSectionHeader($"Saved Live Venues — {liveVenues.Count}", FontAwesomeIcon.Home);
            
            ImGui.BeginChild("SavedVenueListRegion", new Vector2(0, 350), true);

            foreach (var venue in liveVenues)
                _venueCard.DrawTracked(venue, isOffline: false);

            ImGui.EndChild();
        }

        DrawSectionHeader($"Offline Saved Venues — {offlineVenues.Count}", FontAwesomeIcon.Clock);

        ImGui.BeginChild("SavedVenueOfflineListRegion", new Vector2(0, 0), true);

        foreach (var venue in offlineVenues)
        {
            
            _venueCard.DrawTracked(venue, isOffline: true);
            
        }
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

    private string GetDjVenueKey(LiveDJ dj)
    {
        var v = new Venue
        {
            Name = dj.VenueName ?? "(Unnamed Venue)",
            RawAddress = dj.Address ?? "",
            Dj = dj
        };

        if (int.TryParse(dj.Ward, out var ward))
            v.Ward = ward;

        if (int.TryParse(dj.Plot, out var plot))
            v.Plot = plot;

        if (Enum.TryParse<HousingZone>(dj.District ?? "", true, out var zone))
            v.Zone = zone;

        return _favorites.GetVenueKey(v);
    }


    private void DrawDebugTab()
    {
        ImGui.Text($"SavedDjCache Count: {_favorites.SavedDjCache.Count}");
        ImGui.Text($"SavedVenueCache Count: {_favorites.SavedVenueCache.Count}");
        
        if (ImGui.Button("RESET ALL FAVORITES (Keys + Cache)"))
        {
            _favorites.Config.SavedDjCache.Clear();
            _favorites.Config.SavedVenueCache.Clear();

            _favorites.Config.TrackedDjs.Clear();
            _favorites.Config.TrackedVenues.Clear();

            _favorites.Config.Save();
        }

        ImGui.SameLine();
        ImGui.TextDisabled("This clears EVERYTHING — tracked keys + offline cache");
        //
        // TRACKED DJ KEYS
        //
        ImGui.Text("Tracked DJ Keys");
        ImGui.Separator();

        var djKeys = _favorites.GetTrackedDjKeys();
        if (djKeys.Count == 0)
        {
            ImGui.TextDisabled("No tracked DJs");
        }
        else
        {
            foreach (var key in djKeys)
                ImGui.TextUnformatted(key);
        }

        ImGui.Spacing();
        ImGui.Spacing();

        //
        // TRACKED VENUE KEYS
        //
        ImGui.Text("Tracked Venue Keys");
        ImGui.Separator();

        var venueKeys = _favorites.GetTrackedVenueKeys();
        if (venueKeys.Count == 0)
        {
            ImGui.TextDisabled("No tracked venues");
        }
        else
        {
            foreach (var key in venueKeys)
                ImGui.TextUnformatted(key);
        }

        ImGui.Spacing();
        ImGui.Spacing();

        //
        // RESOLVED TRACKED DJs
        //
        ImGui.Text("Resolved Tracked DJs (from CurrentDJs)");
        ImGui.Separator();

        var resolvedDjs = _favorites.GetTrackedDjs(_refresh.CurrentDJs);
        if (resolvedDjs.Count == 0)
        {
            ImGui.TextDisabled("No matches in current DJ list");
        }
        else
        {
            foreach (var dj in resolvedDjs)
                ImGui.TextUnformatted($"{dj.DjName} — {dj.TwitchUrl}");
        }

        ImGui.Spacing();
        ImGui.Spacing();

        //
        // RESOLVED TRACKED VENUES
        //
        ImGui.Text("Resolved Tracked Venues (from CurrentVenues)");
        ImGui.Separator();

        var resolvedVenues = _favorites.GetTrackedVenues(_refresh.CurrentVenues);
        if (resolvedVenues.Count == 0)
        {
            ImGui.TextDisabled("No matches in current venue list");
        }
        else
        {
            foreach (var venue in resolvedVenues)
                ImGui.TextUnformatted($"{venue.Name} — {venue.RawAddress}");
        }

        ImGui.Separator();
        ImGui.Text("=== Venue Matching Test ===");
        ImGui.Spacing();

        foreach (var dj in _refresh.CurrentDJs)
        {
            var djKey = GetDjVenueKey(dj);

            bool isSavedVenue = _favorites.SavedVenueCache.Values
                .Any(saved => _favorites.GetVenueKey(saved) == djKey);

            ImGui.TextColored(
                isSavedVenue ? new Vector4(0.7f, 0.4f, 1f, 1f) : new Vector4(1f, 1f, 1f, 1f),
                $"{dj.DjName} → {djKey}"
            );

            if (isSavedVenue)
            {
                ImGui.SameLine();
                ImGui.TextColored(new Vector4(0.7f, 0.4f, 1f, 1f), " (MATCHED)");
            }
        }

    }

}
