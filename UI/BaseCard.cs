using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using System;
using System.Linq;
using System.Numerics;

namespace XIVRolladeck.UI;

public abstract class BaseCard
{
    private static readonly Vector4 CardBg         = new(0.11f, 0.11f, 0.15f, 1.00f);
    private static readonly Vector4 CardBgOffline  = new(0.08f, 0.08f, 0.10f, 1.00f);
    private static readonly Vector4 CardBorder     = new(0.28f, 0.24f, 0.38f, 1.00f);
    private static readonly Vector4 CardBorderLive = new(0.55f, 0.30f, 0.90f, 0.85f);

    // Fixed card width — banner and card body always use this so the right
    // border is never clipped regardless of window size. Chosen to comfortably
    // fit the default window width with a small right margin.
    private const float CardWidth   = 700f;
    public const float CardPadLeft = 8f; // left inner padding (text away from border)
    private const float CardPadBot  =  10f; // bottom inner padding

    private Vector2 _cardStart;
    private bool    _cardIsLive;
    private bool    _cardIsOffline;

    protected void BeginCard(string id, bool isLive = false, bool isOffline = false)
    {
        _cardIsLive    = isLive;
        _cardIsOffline = isOffline;

        // Split BEFORE any card content is submitted so that all content goes into
        // channel 1 (foreground). EndCard then writes the background into channel 0.
        ImGui.GetWindowDrawList().ChannelsSplit(2);
        ImGui.GetWindowDrawList().ChannelsSetCurrent(1);

        ImGui.BeginGroup();
        _cardStart = ImGui.GetCursorScreenPos();

        var cur = ImGui.GetCursorPos();
        ImGui.SetCursorPos(new Vector2(cur.X + CardPadLeft, cur.Y + 4f));
    }

    protected void EndCard()
    {
        var cur = ImGui.GetCursorPos();
        ImGui.SetCursorPos(new Vector2(cur.X, cur.Y + CardPadBot));

        ImGui.EndGroup();

        var cardEnd = ImGui.GetItemRectMax();
        var p1 = new Vector2(_cardStart.X, _cardStart.Y);
        var p2 = new Vector2(_cardStart.X + CardWidth, cardEnd.Y + 2f);

        var drawList = ImGui.GetWindowDrawList();
        drawList.ChannelsSetCurrent(0);

        const float rounding = 6f;
        var bg = _cardIsOffline ? CardBgOffline : CardBg;
        drawList.AddRectFilled(p1, p2, ImGui.GetColorU32(bg), rounding);
        var borderColor = _cardIsLive ? CardBorderLive : CardBorder;
        drawList.AddRect(p1, p2, ImGui.GetColorU32(borderColor), rounding, ImDrawFlags.None, 1f);

        drawList.ChannelsMerge();

        ImGui.Spacing();
        ImGui.Spacing();
    }

    /// <summary>
    /// Draws a banner image before BeginCard (must be called outside BeginGroup).
    /// Uses the same fixed CardWidth so the banner and card body are always aligned.
    /// Returns the banner screen rect. Advances the cursor below the banner.
    /// </summary>
    protected (Vector2 Origin, Vector2 Size)? DrawBanner(ISharedImmediateTexture? tex, bool isLive)
    {
        float bannerHeight = MathF.Floor(CardWidth / 4f); // 4:1 ratio matching 800x200px spec
        var   bannerPos    = ImGui.GetCursorScreenPos();

        if (tex != null)
        {
            var wrap = tex.GetWrapOrDefault();
            if (wrap != null)
            {
                var drawList  = ImGui.GetWindowDrawList();
                var bannerEnd = new Vector2(bannerPos.X + CardWidth, bannerPos.Y + bannerHeight);

                Vector4 tint = isLive
                    ? new Vector4(1f, 1f, 1f, 1f)
                    : new Vector4(0.33f * 0.8f, 0.33f * 0.8f, 0.33f * 0.8f, 1f);

                drawList.AddImageRounded(
                    wrap.Handle, bannerPos, bannerEnd,
                    new Vector2(0, 0), new Vector2(1, 1),
                    ImGui.GetColorU32(tint), 4f);

                // Two-layer gradient: subtle at top, heavier toward bottom for readability
                // drawList.AddRectFilled(bannerPos, bannerEnd,
                //     ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.30f)), 4f);
                // drawList.AddRectFilled(
                //     new Vector2(bannerPos.X, bannerPos.Y + bannerHeight * 0.55f), bannerEnd,
                //     ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.45f)), 0f);

                ImGui.SetCursorScreenPos(new Vector2(bannerPos.X, bannerPos.Y + bannerHeight));

                return (bannerPos, new Vector2(CardWidth, bannerHeight));
            }
        }

        return null;
    }

    protected void DrawActionBar(string idPrefix,
        params (FontAwesomeIcon Icon, string Label, Action Callback)[] actions)
    {
        if (actions.Length == 0) return;

        ImGui.Spacing();

        int index = 0;
        foreach (var (icon, label, callback) in actions)
        {
            string id = $"{idPrefix}_{label}_{index}";

            ImGui.PushFont(UiBuilder.IconFont);
            ImGui.TextUnformatted(icon.ToIconString());
            ImGui.PopFont();

            ImGui.SameLine(0, 2f);

            if (ImGui.Button($"{label}##{id}"))
                callback();

            ImGui.SameLine();
            index++;
        }

        ImGui.NewLine();
    }

    protected static string? ExtractTwitchUsername(string? twitchUrl)
    {
        if (string.IsNullOrWhiteSpace(twitchUrl)) return null;
        try
        {
            var uri      = new Uri(twitchUrl);
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return segments.LastOrDefault();
        }
        catch
        {
            return twitchUrl.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        }
    }
}