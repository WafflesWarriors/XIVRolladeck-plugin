using Dalamud.Interface;
using Dalamud.Bindings.ImGui;
using System;
using System.Numerics;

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



}
