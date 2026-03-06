using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using System;
using System.Linq;
using System.Numerics;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class MainWindow : Window, IDisposable
{
    private readonly RefreshController _refresh;
    private readonly DJCard _djCard = new();
    private readonly VenueCard _venueCard = new();

    public MainWindow(RefreshController refresh)
        : base("XIV Rolladeck##MainWindow",
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        _refresh = refresh;

        Size = new Vector2(380, 300);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void Dispose()
    {
        // nothing to dispose here
    }

    public override void Draw()
    {
        ImGui.PushFont(UiBuilder.IconFont);

        DrawHeader();
        ImGui.Separator();
        DrawStatus();
        ImGui.Spacing();
        DrawContent();

        ImGui.PopFont();
    }

    private void DrawHeader()
    {
        ImGui.Text("🎧 XIV Rolladeck");
        ImGui.SameLine();

        if (ImGui.Button("↻ Refresh"))
            _refresh.ForceRefresh();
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
