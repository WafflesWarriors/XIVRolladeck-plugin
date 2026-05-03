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

    public const float CardPadLeft   = 8f;   // left inner padding
    private const float CardPadRight  = 16f;  // right inner padding
    private const float CardPadBot    = 10f;  // bottom inner padding
    private const float MinCardWidth  = 390f; // never narrower than this (e.g. saved cards with few buttons)

    private Vector2 _cardStart;
    private static float _cardWidth = 0f;
    private string  _currentChild = "";
    private static readonly System.Collections.Generic.Dictionary<string, float> _childWidths = new();

    /// <summary>
    /// Call before each BeginChild that renders cards. Switches the width context
    /// so DrawBanner uses the stored width from that child's previous frame,
    /// preventing cross-child contamination when scroll regions have different widths.
    /// </summary>
    public void SetChildContext(string childId)
    {
        _currentChild = childId;
        float ownWidth = _childWidths.TryGetValue(childId, out var w) ? w : 0f;
        float maxKnown = _childWidths.Count > 0 ? System.Linq.Enumerable.Max(_childWidths.Values) : 0f;
        _cardWidth = Math.Max(ownWidth, maxKnown);
    }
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

        // Measure content width — keep whichever is larger: measured, inherited, or minimum.
        // This ensures offline cards (fewer buttons) match the width of live cards (more buttons).
        float measured = cardEnd.X - _cardStart.X + CardPadRight;
        _cardWidth = Math.Max(Math.Max(measured, _cardWidth), MinCardWidth);
        if (_currentChild != "") _childWidths[_currentChild] = _cardWidth;

        var p1 = new Vector2(_cardStart.X, _cardStart.Y);
        var p2 = new Vector2(_cardStart.X + _cardWidth, cardEnd.Y + 2f);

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
        float bannerWidth = _cardWidth > 0f ? _cardWidth : MinCardWidth;
        float bannerHeight = MathF.Floor(bannerWidth / 3f); // 3:1 display height, bottom-crop of 2:1 image
        var   bannerPos    = ImGui.GetCursorScreenPos();

        if (tex != null)
        {
            var wrap = tex.GetWrapOrDefault();
            if (wrap != null)
            {
                var drawList  = ImGui.GetWindowDrawList();
                var bannerEnd = new Vector2(bannerPos.X + bannerWidth, bannerPos.Y + bannerHeight);

                Vector4 tint = isLive
                    ? new Vector4(1f, 1f, 1f, 1f)
                    : new Vector4(0.33f * 0.8f, 0.33f * 0.8f, 0.33f * 0.8f, 1f);

                drawList.AddImageRounded(
                    wrap.Handle, bannerPos, bannerEnd,
                    new Vector2(0, 1f / 3f), new Vector2(1, 1),
                    ImGui.GetColorU32(tint), 4f);

                // Two-layer gradient: subtle at top, heavier toward bottom for readability
                // drawList.AddRectFilled(bannerPos, bannerEnd,
                //     ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.30f)), 4f);
                // drawList.AddRectFilled(
                //     new Vector2(bannerPos.X, bannerPos.Y + bannerHeight * 0.55f), bannerEnd,
                //     ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.45f)), 0f);

                ImGui.SetCursorScreenPos(new Vector2(bannerPos.X, bannerPos.Y + bannerHeight));

                return (bannerPos, new Vector2(bannerWidth, bannerHeight));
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

    protected void DrawActionBar(string idPrefix,
        params (FontAwesomeIcon Icon, string Label, Action Callback, string? DisabledReason)[] actions)
    {
        if (actions.Length == 0) return;

        ImGui.Spacing();

        int index = 0;
        foreach (var (icon, label, callback, disabledReason) in actions)
        {
            string id       = $"{idPrefix}_{label}_{index}";
            bool   disabled = !string.IsNullOrEmpty(disabledReason);

            ImGui.PushFont(UiBuilder.IconFont);
            ImGui.TextUnformatted(icon.ToIconString());
            ImGui.PopFont();

            ImGui.SameLine(0, 2f);

            if (disabled) ImGui.BeginDisabled();
            if (ImGui.Button($"{label}##{id}"))
                callback();
            if (disabled) ImGui.EndDisabled();

            if (disabled && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip(disabledReason);

            ImGui.SameLine();
            index++;
        }

        ImGui.NewLine();
    }

    protected static string TruncateWithEllipsis(string text, float maxWidth)
    {
        if (ImGui.CalcTextSize(text).X <= maxWidth) return text;
        const string ellipsis = "...";
        float ellipsisWidth = ImGui.CalcTextSize(ellipsis).X;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (ImGui.CalcTextSize(text[..mid]).X + ellipsisWidth <= maxWidth) lo = mid;
            else hi = mid - 1;
        }
        return text[..lo] + ellipsis;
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