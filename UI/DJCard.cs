using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System;
using System.Diagnostics;
using System.Numerics;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class DJCard : BaseCard
{
    private readonly Configuration _config;

    public DJCard(Configuration config)
    {
        _config = config;
    }
    public void Draw(LiveDJ dj)
    {
        BeginCard();

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextUnformatted(dj.DjName);
        ImGui.SetWindowFontScale(1.0f);
        if (_config.ShowViewerCount && dj.ViewerCount > 0)
            ImGui.TextDisabled($"{dj.ViewerCount} viewers");

        if (!string.IsNullOrEmpty(dj.DataCenter) && !string.IsNullOrEmpty(dj.World))
            ImGui.TextDisabled($"DC: {dj.DataCenter} | {dj.World}");

        if (!string.IsNullOrEmpty(dj.VenueName))
            ImGui.TextDisabled($"Venue: {dj.VenueName}");

        if (!string.IsNullOrEmpty(dj.Address))
            ImGui.TextDisabled($"Address: {dj.Address}");

        DrawActionBar(
            $"dj_{dj.DjName}_{dj.Address}",
            (FontAwesomeIcon.Copy, "Copy Address", () => ImGui.SetClipboardText(dj.Address ?? "")), // TODO Convert to Lifestream Command later
            (FontAwesomeIcon.ExternalLinkAlt, "Open Twitch", () =>
            {
                var username = ExtractTwitchUsername(dj.TwitchUrl);
                if (string.IsNullOrEmpty(username))
                    return;

                var url = _config.UseRolladeckWatchPage
                    ? $"https://xivrolladeck.com/?watch={username}"
                    : $"https://www.twitch.tv/{username}";

                Dalamud.Utility.Util.OpenLink(url);
            }
        ),
            (FontAwesomeIcon.Star, "Save", () => Plugin.Log.Info($"Saved DJ {dj.DjName}")) // TODO Convert to Lifestream Addressbook entry later
        );

        EndCard();
    }

}
