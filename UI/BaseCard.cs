using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using System;
using System.Numerics;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public abstract class BaseCard
{
    protected void BeginCard()
    {
        ImGui.BeginGroup();
    }

    protected void EndCard()
    {
        ImGui.EndGroup();
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
    }

    protected void DrawActionBar(string idPrefix, params (FontAwesomeIcon Icon, string Label, Action Callback)[] actions)
    {
        if (actions.Length == 0)
            return;
        

        ImGui.Spacing();

        int index = 0;
        foreach (var (icon, label, callback) in actions)
        {
            string id = $"{idPrefix}_{label}_{index}";

            // Icon (decorative, not clickable)
            ImGui.PushFont(UiBuilder.IconFont);
            ImGui.TextUnformatted(icon.ToIconString());
            ImGui.PopFont();

            // Put text button right next to icon, no extra spacing
            ImGui.SameLine(0,2f);


            // Real clickable button with normal font, full background + hover
            if (ImGui.Button($"{label}##{id}"))
                callback();

            ImGui.SameLine();
            index++;
        }

        ImGui.NewLine();
    }

    public bool CheckEntryData(Venue venue)
    {
        if (venue.Dj == null)
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{venue.Name}': DJ data missing");
            return false;
        }

        if (string.IsNullOrWhiteSpace(venue.World))
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{venue.Name}': World missing");
            return false;
        }

        if (string.IsNullOrWhiteSpace(venue.Dj.District))
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{venue.Name}': District missing");
            return false;
        }

        if (string.IsNullOrWhiteSpace(venue.Dj.Ward))
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{venue.Name}': Ward missing");
            return false;
        }

        if (string.IsNullOrWhiteSpace(venue.Dj.Plot))
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{venue.Name}': Plot missing");
            return false;
        }

        return true;
    }

    public bool CheckEntryData(LiveDJ dj)
    {
        if (dj.DjName == null)
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{dj.DjName}': DJ name missing");
            return false;
        }

        if (string.IsNullOrWhiteSpace(dj.World))
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{dj.DjName}': World missing");
            return false;
        }

        if (string.IsNullOrWhiteSpace(dj.District))
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{dj.DjName}': District missing");
            return false;
        }

        if (string.IsNullOrWhiteSpace(dj.Ward))
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{dj.DjName}': Ward missing");
            return false;
        }

        if (string.IsNullOrWhiteSpace(dj.Plot))
        {
            Plugin.Log.Warning($"Cannot save Lifestream entry for '{dj.DjName}': Plot missing");
            return false;
        }

        return true;
    }

}
