using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using System;
using System.Numerics;
using XIVRolladeck.API;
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

        _ = _service.RefreshAsync(); // initial load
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
        var djs = _service.CurrentDJs;

        if (_service.IsRefreshing && djs.Count == 0)
        {
            ImGui.Text("Loading DJs...");
            return;
        }

        if (djs.Count == 0)
        {
            DrawEmptyState();
            return;
        }

        ImGui.Text($"🔴 LIVE NOW — {djs.Count} DJ{(djs.Count != 1 ? "s" : "")}");
        ImGui.Spacing();

        ImGui.BeginChild("DJListRegion", new Vector2(0, -10), false, ImGuiWindowFlags.AlwaysVerticalScrollbar);
        foreach (var dj in djs) 
        { 
            _card.Draw(dj);
        }

        ImGui.EndChild();

    }

    private void DrawEmptyState()
    {
        var windowWidth = ImGui.GetWindowWidth();

        string text = "🌙 No DJs currently live";
        var size = ImGui.CalcTextSize(text);
        ImGui.SetCursorPosX((windowWidth - size.X) * 0.5f);
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 50);
        ImGui.TextDisabled(text);

        ImGui.Spacing();

        string sub = "The night is young. Check back soon.";
        var subSize = ImGui.CalcTextSize(sub);
        ImGui.SetCursorPosX((windowWidth - subSize.X) * 0.5f);
        ImGui.TextDisabled(sub);

        if (_service.CacheExpiresAt > DateTime.Now)
        {
            var until = _service.TimeUntilCacheExpiry;
            string next = $"Next auto-refresh: {until.Minutes}m {until.Seconds}s";

            var nextSize = ImGui.CalcTextSize(next);
            ImGui.SetCursorPosX((windowWidth - nextSize.X) * 0.5f);
            ImGui.Spacing();
            ImGui.TextDisabled(next);
        }
    }
}
