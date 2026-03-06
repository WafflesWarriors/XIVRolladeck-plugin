using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System;
using System.Diagnostics;
using System.Numerics;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class DJCard : BaseCard
{
    public void Draw(LiveDJ dj)
    {
        BeginCard();

        ImGui.TextUnformatted(dj.DjName);

        float buttonWidth = 80f;
        float regionWidth = ImGui.GetContentRegionAvail().X;

        ImGui.SameLine(ImGui.GetCursorPosX() + regionWidth - buttonWidth);
        if (ImGui.Button($"Twitch##{dj.DjName}", new Vector2(buttonWidth, 0)))
            Dalamud.Utility.Util.OpenLink(dj.TwitchUrl);

        if (!string.IsNullOrEmpty(dj.DataCenter) && !string.IsNullOrEmpty(dj.World))
            ImGui.TextDisabled($"DC: {dj.DataCenter} | {dj.World}");

        if (!string.IsNullOrEmpty(dj.VenueName))
            ImGui.TextDisabled($"Venue: {dj.VenueName}");

        if (!string.IsNullOrEmpty(dj.Address))
            ImGui.TextDisabled($"Address: {dj.Address}");

        DrawActionBar(
            (FontAwesomeIcon.Copy, "Copy Address", () => ImGui.SetClipboardText(dj.Address ?? "")), // TODO Convert to Lifestream Command later
            (FontAwesomeIcon.ExternalLinkAlt,"Open Twitch", () => Dalamud.Utility.Util.OpenLink(dj.TwitchUrl)),
            (FontAwesomeIcon.Star, "Save", () => Plugin.Log.Info($"Saved DJ {dj.DjName}")) // TODO Convert to Lifestream Addressbook entry later
        );

        EndCard();
    }

}
