using Dalamud.Bindings.ImGui;
using System.Numerics;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class VenueCard
{
    public void Draw(Venue venue)
    {
        ImGui.BeginGroup();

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

            if (ImGui.Button($"Twitch##{venue.DjName}"))
                Dalamud.Utility.Util.OpenLink(venue.TwitchUrl);
        }

        ImGui.EndGroup();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
    }
}
