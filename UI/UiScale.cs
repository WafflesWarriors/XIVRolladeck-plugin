using Dalamud.Interface.Utility;

namespace XIVRolladeck.UI;

/// <summary>
/// Scales design-time pixel values by the Dalamud global UI scale so layout
/// holds together at any HUD/font scale setting. All literal pixel sizes in
/// UI code should go through <see cref="Scaled"/>.
/// Note: Window.Size and Window.SizeConstraints are scaled by Dalamud itself
/// and must NOT be multiplied again.
/// </summary>
internal static class UiScale
{
    public static float Scaled(this float px) => px * ImGuiHelpers.GlobalScale;
}
