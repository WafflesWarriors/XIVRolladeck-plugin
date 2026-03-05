using Dalamud.Bindings.ImGui;
using System;
using System.Diagnostics;
using System.Numerics;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class DJCard
{
    public void Draw(LiveDJ dj)
    {
        ImGui.BeginGroup();

        // First line: name + Twitch button on the right
        ImGui.TextUnformatted(dj.DjName);

        // Align Twitch button to the right edge
        float buttonWidth = 80f;
        float regionWidth = ImGui.GetContentRegionAvail().X;

        ImGui.SameLine(ImGui.GetCursorPosX() + regionWidth - buttonWidth);
        if (ImGui.Button($"Twitch##{dj.DjName}", new Vector2(buttonWidth, 0)))
            OpenUrl(dj.TwitchUrl);

        // Second line: DC | World
        if (!string.IsNullOrEmpty(dj.DataCenter) && !string.IsNullOrEmpty(dj.World))
            ImGui.TextDisabled($"DC: {dj.DataCenter} | {dj.World}");

        // Third line: venue 
        if (!string.IsNullOrEmpty(dj.VenueName))
            ImGui.TextDisabled($"Venue: {dj.VenueName}");

        // Fourth line: address
        if (!string.IsNullOrEmpty(dj.Address))
            ImGui.TextDisabled($"Address: {dj.Address}");

        ImGui.EndGroup();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
    }

    private void OpenUrl(string url)
    {
        try
        {
            Dalamud.Utility.Util.OpenLink(url);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("Could not open Twitch URL: {Message}", ex.Message);
        }
    }

    /*private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("Could not open Twitch URL: {Message}", ex.Message);
        }
    }*/
}
