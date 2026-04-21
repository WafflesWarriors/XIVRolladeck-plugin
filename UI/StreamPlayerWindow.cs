using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using System;
using System.Numerics;

namespace XIVRolladeck.UI;

public sealed class StreamPlayerWindow : Window
{
    private const float ControlBarH = 30f;

    private int   _lastCaptureW;
    private int   _lastCaptureH;
    private bool  _muted  = false;
    private float _volume = 0.5f;

    public StreamPlayerWindow()
        : base("XIV Rolladeck Player##StreamPlayer",
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        Size          = new Vector2(700, 420);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(320, 220),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue)
        };
    }

    public override void PreDraw()
    {
        var djName = Plugin.StreamCapture.DjName;
        WindowName = string.IsNullOrEmpty(djName)
            ? "XIV Rolladeck Player##StreamPlayer"
            : $"{djName} — XIV Rolladeck##StreamPlayer";
    }

    public override void Draw()
    {
        var capture = Plugin.StreamCapture;

        if (!capture.IsReady)
        {
            ImGui.TextDisabled("Starting player...");
            return;
        }

        var tex   = capture.CurrentTexture;
        var avail = ImGui.GetContentRegionAvail();

        // Reserve the bottom strip for controls.
        var videoAvail = new Vector2(avail.X, MathF.Max(0, avail.Y - ControlBarH - ImGui.GetStyle().ItemSpacing.Y));

        if (tex == null)
        {
            ImGui.TextDisabled("Loading stream...");
        }
        else
        {
            // Fit 16:9 inside the video area, centred.
            float targetW = videoAvail.X;
            float targetH = videoAvail.X * 9f / 16f;
            if (targetH > videoAvail.Y)
            {
                targetH = videoAvail.Y;
                targetW = videoAvail.Y * 16f / 9f;
            }

            float padX = MathF.Max(0, (videoAvail.X - targetW) * 0.5f);
            float padY = MathF.Max(0, (videoAvail.Y - targetH) * 0.5f);
            if (padX > 0) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + padX);
            if (padY > 0) ImGui.SetCursorPosY(ImGui.GetCursorPosY() + padY);

            ImGui.Image(tex.Handle, new Vector2(targetW, targetH));
        }

        DrawControlBar(capture);

        // Keep the hidden browser size matched to the video area.
        var newW = Math.Max(320, (int)videoAvail.X);
        var newH = Math.Max(180, (int)(videoAvail.X * 9f / 16f));
        if (newW != _lastCaptureW || newH != _lastCaptureH)
        {
            _lastCaptureW = newW;
            _lastCaptureH = newH;
            capture.UpdateSize(newW, newH);
        }
    }

    private void DrawControlBar(Systems.StreamCapture capture)
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        // Mute/unmute button
        ImGui.PushFont(UiBuilder.IconFont);
        var muteIcon = _muted
            ? FontAwesomeIcon.VolumeOff.ToIconString()
            : FontAwesomeIcon.VolumeUp.ToIconString();
        ImGui.PushStyleColor(ImGuiCol.Button,        Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 1f, 1f, 0.08f));
        if (ImGui.Button($"{muteIcon}##mutebtn"))
        {
            _muted = !_muted;
            capture.SetMuted(_muted);
        }
        ImGui.PopStyleColor(2);
        ImGui.PopFont();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(_muted ? "Unmute" : "Mute");

        ImGui.SameLine();

        // Volume slider
        ImGui.SetNextItemWidth(MathF.Min(160f, ImGui.GetContentRegionAvail().X - 4f));
        if (ImGui.SliderFloat("##volume", ref _volume, 0f, 1f, ""))
        {
            _muted = _volume <= 0f;
            capture.SetVolume(_volume);
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"Volume: {(int)(_volume * 100)}%%");

        ImGui.SameLine();

        // Open on Rolladeck link
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.PushStyleColor(ImGuiCol.Button,        Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 1f, 1f, 0.08f));
        ImGui.PushStyleColor(ImGuiCol.Text,          new Vector4(0.6f, 0.4f, 1f, 1f));
        if (ImGui.Button($"{FontAwesomeIcon.ExternalLinkAlt.ToIconString()}##openrolladeck"))
        {
            var u = capture.TwitchUsername;
            if (!string.IsNullOrEmpty(u))
                Dalamud.Utility.Util.OpenLink($"https://xivrolladeck.com/?watch={u}");
        }
        ImGui.PopStyleColor(3);
        ImGui.PopFont();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Open on xivrolladeck.com");

        // Connect Twitch — log in once, stay logged in (session persists across sessions)
        ImGui.SameLine();
        ImGui.PushFont(UiBuilder.IconFont);
        var twitchColor = capture.IsInLoginMode
            ? new Vector4(1f, 0.6f, 0.1f, 1f)   // amber while login window is open
            : new Vector4(0.57f, 0.27f, 1f, 1f); // purple idle
        ImGui.PushStyleColor(ImGuiCol.Button,        Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 1f, 1f, 0.08f));
        ImGui.PushStyleColor(ImGuiCol.Text,          twitchColor);
        if (ImGui.Button($"{FontAwesomeIcon.Link.ToIconString()}##twitchlogin"))
        {
            if (!capture.IsInLoginMode)
                capture.BeginTwitchLogin();
        }
        ImGui.PopStyleColor(3);
        ImGui.PopFont();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(capture.IsInLoginMode
                ? "Waiting for Twitch login..."
                : "Connect Twitch — log in once to remove ads for subscribers");
    }
}
