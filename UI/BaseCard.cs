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

    protected void DrawActionBar(params (FontAwesomeIcon Icon, string Label, Action Callback)[] actions)
    {
        if (actions.Length == 0)
            return;

        ImGui.Spacing();

        int index = 0;
        foreach (var (icon, label, callback) in actions)
        {
            string buttonText = $"{icon.ToIconString()} {label}##{index}";
            if (ImGui.Button(buttonText))
                callback();

            ImGui.SameLine();
            index++;    
        }

        ImGui.NewLine();
    }
}
