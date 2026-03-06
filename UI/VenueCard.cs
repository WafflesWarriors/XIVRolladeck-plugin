using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System.Numerics;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class VenueCard : BaseCard
{
    public void Draw(Venue venue)
    {
        BeginCard();

        ImGui.TextColored(new Vector4(0.9f, 0.8f, 1f, 1f), venue.Name);
        
        if (!string.IsNullOrEmpty(venue.DataCenter) &&
            !string.IsNullOrEmpty(venue.World))
        {
            ImGui.TextDisabled($"DC: {venue.DataCenter} | {venue.World}");
        }
        ImGui.TextDisabled($"Address: {venue.RawAddress}");
        if (venue.DjName != null)
        {
            ImGui.Text($"DJ: {venue.DjName}");
            ImGui.SameLine();

            if (!string.IsNullOrEmpty(venue.TwitchUrl))
            {
                if (ImGui.Button($"Twitch##{venue.DjName}"))
                    Dalamud.Utility.Util.OpenLink(venue.TwitchUrl);
            }

        }

        DrawActionBar(
            (FontAwesomeIcon.Copy, "Copy Address", () => ImGui.SetClipboardText(venue.RawAddress)), // TODO Convert to Lifestream Command later
            (FontAwesomeIcon.ExternalLinkAlt, "Open Twitch", () => Dalamud.Utility.Util.OpenLink(venue.Dj.TwitchUrl)),
            (FontAwesomeIcon.Star, "Save", () => Plugin.Log.Info($"Saved venue {venue.Name}")) // TODO Convert to Lifestream Addressbook entry later
        );

        EndCard();
    }
}
