using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System.Numerics;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class VenueCard : BaseCard
{
    private readonly Configuration _config;

    public VenueCard(Configuration config)
    {
        _config = config;
    }
    public void Draw(Venue venue)
    {
        BeginCard();

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextColored(new Vector4(0.9f, 0.8f, 1f, 1f), venue.Name);
        ImGui.SetWindowFontScale(1.0f);
        
        if (!string.IsNullOrEmpty(venue.DataCenter) ||
            !string.IsNullOrEmpty(venue.World))
        {
            ImGui.TextDisabled($"DC: {venue.DataCenter} | {venue.World}");
        }
        ImGui.TextDisabled($"Address: {venue.RawAddress}");
        if (venue.DjName != null && venue.Dj != null)
        {
            ImGui.Text($"DJ: {venue.DjName}");
            if (_config.ShowViewerCount && venue.Dj.ViewerCount > 0)
                ImGui.TextDisabled($"{venue.Dj.ViewerCount} viewers");

        }
        //Plugin.Log.Info($"Venue {venue.Name}: Twitch='{venue.TwitchUrl}'");


        DrawActionBar(
            $"venue_{venue.DjName}_{venue.RawAddress}",
            (FontAwesomeIcon.Copy, "Copy Address", () => ImGui.SetClipboardText(venue.RawAddress)), // TODO Convert to Lifestream Command later
            (FontAwesomeIcon.ExternalLinkAlt, "Open Twitch", () =>
            {
                var username = ExtractTwitchUsername(venue.Dj.TwitchUrl);
                if (string.IsNullOrEmpty(username))
                    return;

                var url = _config.UseRolladeckWatchPage
                    ? $"https://xivrolladeck.com/?watch={username}"
                    : $"https://www.twitch.tv/{username}";

                Dalamud.Utility.Util.OpenLink(url);
            }
        ),
            (FontAwesomeIcon.Star, "Save", () => Plugin.Log.Info($"Saved venue {venue.Name}")) // TODO Convert to Lifestream Addressbook entry later
        );
        
        EndCard();
    }
}
