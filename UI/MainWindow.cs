using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using System;
using System.Linq;
using System.Numerics;
using XIVRolladeck.Api;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class MainWindow : Window, IDisposable
{
    private readonly LiveDJService _service;
    private readonly DJCard _card;

    public MainWindow()
        : base("XIV Rolladeck##MainWindow",
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        _service = new LiveDJService();
        _card = new DJCard();

        Size = new Vector2(380, 300);
        SizeCondition = ImGuiCond.FirstUseEver;

        _ = _service.RefreshAsync();
    }

    public void Dispose()
    {
        _service.Dispose();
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
        ImGui.Text("🎧 XIV Rolladeck");
        ImGui.SameLine();

        var canRefresh = _service.CanManualRefresh;

        if (!canRefresh)
            ImGui.BeginDisabled();

        if (ImGui.Button(_service.IsRefreshing ? "Loading..." : "↻ Refresh"))
            _ = _service.RefreshAsync(isManual: true);

        if (!canRefresh)
            ImGui.EndDisabled();
    }

    private void DrawStatus()
    {
        if (!string.IsNullOrEmpty(_service.LastError))
        {
            ImGui.TextColored(new Vector4(1, 0.4f, 0.4f, 1), _service.LastError);
            return;
        }

        if (_service.LastUpdated > DateTime.MinValue)
        {
            var ago = DateTime.Now - _service.LastUpdated;
            string text = ago.TotalMinutes < 1
                ? "Updated just now"
                : $"Updated {(int)ago.TotalMinutes}m ago";

            ImGui.TextDisabled(text);

            if (_service.CacheExpiresAt > DateTime.Now)
            {
                var until = _service.TimeUntilCacheExpiry;
                ImGui.SameLine();
                ImGui.TextDisabled($"• Next auto-refresh in {until.Minutes}m {until.Seconds}s");
            }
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

            ImGui.EndTabBar();
        }

        ImGui.EndChild();
    }

    private void DrawLiveDjsTab()
    {
        var djs = _service.CurrentDJs;

        if (_service.IsRefreshing && djs.Count == 0)
        {
            ImGui.Text("Loading DJs...");
            return;
        }

        if (djs.Count == 0)
        {
            DrawEmptyState("🌙 No DJs currently live");
            return;
        }


        ImGui.Text($"🔴 LIVE DJs — {djs.Count} DJ{(djs.Count != 1 ? "s" : "")}");
        ImGui.Spacing();

        ImGui.BeginChild("DJListRegion", new Vector2(0, -5), true);

        foreach (var dj in djs)
            _card.Draw(dj);

        ImGui.EndChild();
    }

    private void DrawLiveVenuesTab()
    {
        var djs = _service.CurrentDJs;

        if (_service.IsRefreshing && djs.Count == 0)
        {
            ImGui.Text("Loading venues...");
            return;
        }

        if (djs.Count == 0)
        {
            DrawEmptyState("🏠 No venues currently open");
            return;
        }


        var venues = _service.GetLiveVenues();


        ImGui.Text($"🏠 LIVE VENUES — {venues.Count()}");
        ImGui.Spacing();

        ImGui.BeginChild("VenueListRegion", new Vector2(0, -5), true);

        foreach (var venue in venues)
        {
            DrawVenueCard(venue);
        }

        ImGui.EndChild();
    }


    private void DrawVenueCard(Venue venue)
    {
        ImGui.TextColored(new Vector4(0.9f, 0.8f, 1f, 1f), venue.Name);

        if (venue.Dj != null)
        {
            if (!string.IsNullOrEmpty(venue.Dj.DataCenter) ||
                !string.IsNullOrEmpty(venue.Dj.World))
            {
                ImGui.TextDisabled($"DC: {venue.Dj.DataCenter} | {venue.Dj.World}");
            }
            ImGui.TextDisabled($"Address: {venue.RawAddress}");
            ImGui.Text($"DJ: {venue.Dj.DjName}");
            ImGui.SameLine();
            if (ImGui.Button($"Twitch##{venue.Dj.DjName}"))
                Dalamud.Utility.Util.OpenLink(venue.Dj.TwitchUrl);
            
            
            // Future actions:
            // ImGui.SameLine();
            // if (ImGui.Button($"Teleport##{venueName}")) { ... }
        }

        ImGui.Spacing();
        ImGui.Separator(); 
        ImGui.Spacing();
    }


        
    



    private void DrawEmptyState(string message)
    {
        var windowWidth = ImGui.GetWindowWidth();

        var size = ImGui.CalcTextSize(message);
        ImGui.SetCursorPosX((windowWidth - size.X) * 0.5f);
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 50);
        ImGui.TextDisabled(message);

        ImGui.Spacing();

        const string sub = "The night is young. Check back soon.";
        var subSize = ImGui.CalcTextSize(sub);
        ImGui.SetCursorPosX((windowWidth - subSize.X) * 0.5f);
        ImGui.TextDisabled(sub);
    }

}
