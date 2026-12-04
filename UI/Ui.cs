using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace XIVRolladeck.UI;

/// <summary>
/// Shared theme and small widgets for the flat, near-black look. Everything that draws
/// pixels sizes itself through <see cref="Scale"/> / ImGui metrics so it holds at any
/// Dalamud UI scale.
/// </summary>
internal static class Ui
{
    // Black base with Rolladeck-pink highlights
    public static readonly Vector4 WindowBg    = Rgb(9, 8, 11);
    public static readonly Vector4 SidebarBg   = Rgb(0, 0, 0);
    public static readonly Vector4 FrameBg     = Rgb(24, 22, 27);
    public static readonly Vector4 FrameHover  = Rgb(70, 28, 46);
    public static readonly Vector4 FrameActive = Rgb(110, 40, 68);
    public static readonly Vector4 HeaderBg    = Rgb(44, 20, 32);
    public static readonly Vector4 Border      = Rgb(42, 38, 48);

    public static readonly Vector4 Accent      = Rgb(255, 107, 140);
    public static readonly Vector4 AccentDim   = Rgb(176, 66, 96);

    public static readonly Vector4 Text        = Rgb(236, 236, 242);
    public static readonly Vector4 TextDim     = Rgb(152, 152, 166);
    public static readonly Vector4 TextFaint   = Rgb(100, 98, 112);

    public static readonly Vector4 Green       = Rgb(46, 204, 113);
    public static readonly Vector4 Red         = Rgb(240, 82, 82);
    public static readonly Vector4 Gold        = Rgb(255, 196, 64);
    public static readonly Vector4 Teal        = Rgb(64, 214, 190);
    public static readonly Vector4 Blue        = Rgb(88, 170, 255);
    public static readonly Vector4 Violet      = Rgb(176, 140, 255);

    private static Vector4 Rgb(int r, int g, int b, int a = 255) => new(r / 255f, g / 255f, b / 255f, a / 255f);

    /// <summary>Pushes the theme; returns the number of colours pushed for PopStyleColor.</summary>
    public static int PushTheme()
    {
        var cols = new (ImGuiCol, Vector4)[]
        {
            (ImGuiCol.WindowBg, WindowBg),
            (ImGuiCol.ChildBg, new Vector4(0, 0, 0, 0)),
            (ImGuiCol.PopupBg, WindowBg),
            (ImGuiCol.Border, Border),
            (ImGuiCol.FrameBg, FrameBg),
            (ImGuiCol.FrameBgHovered, FrameHover),
            (ImGuiCol.FrameBgActive, FrameActive),
            (ImGuiCol.Button, FrameBg),
            (ImGuiCol.ButtonHovered, FrameHover),
            (ImGuiCol.ButtonActive, FrameActive),
            (ImGuiCol.Header, HeaderBg),
            (ImGuiCol.HeaderHovered, FrameHover),
            (ImGuiCol.HeaderActive, FrameActive),
            (ImGuiCol.TableHeaderBg, HeaderBg),
            (ImGuiCol.TableRowBg, new Vector4(0, 0, 0, 0)),
            (ImGuiCol.TableRowBgAlt, new Vector4(1, 1, 1, 0.03f)),
            (ImGuiCol.TableBorderLight, Border),
            (ImGuiCol.TableBorderStrong, Border),
            (ImGuiCol.Separator, Border),
            (ImGuiCol.SeparatorHovered, AccentDim),
            (ImGuiCol.SeparatorActive, Accent),
            (ImGuiCol.CheckMark, Accent),
            (ImGuiCol.SliderGrab, AccentDim),
            (ImGuiCol.SliderGrabActive, Accent),
            (ImGuiCol.ScrollbarBg, WindowBg),
            (ImGuiCol.ScrollbarGrab, FrameBg),
            (ImGuiCol.ScrollbarGrabHovered, AccentDim),
            (ImGuiCol.ScrollbarGrabActive, Accent),
            (ImGuiCol.ResizeGrip, FrameBg),
            (ImGuiCol.ResizeGripHovered, AccentDim),
            (ImGuiCol.ResizeGripActive, Accent),
            (ImGuiCol.TextSelectedBg, AccentDim with { W = 0.6f }),
            (ImGuiCol.NavHighlight, Accent),
            (ImGuiCol.Text, Text),
            (ImGuiCol.TextDisabled, TextFaint),
            (ImGuiCol.TitleBg, SidebarBg),
            (ImGuiCol.TitleBgActive, HeaderBg),
            (ImGuiCol.TitleBgCollapsed, SidebarBg),
            (ImGuiCol.TabHovered, FrameHover),
            (ImGuiCol.TabActive, HeaderBg),
            (ImGuiCol.Tab, FrameBg),
        };
        foreach (var (c, v) in cols) ImGui.PushStyleColor(c, v);
        return cols.Length;
    }

    public static float Scale(float v) => v * ImGuiHelpers.GlobalScale;

    /// <summary>Height of a table row: tall enough for a frame-height icon button plus a little air.</summary>
    public static float RowHeight => MathF.Max(Scale(24f), ImGui.GetFrameHeight()) + Scale(2f);

    // ── Text ──────────────────────────────────────────────────────────────────

    public static void Dim(string text) => ImGui.TextColored(TextDim, text);

    public static void SectionHeader(string text, string? dimSuffix = null)
    {
        ImGui.Spacing();
        ImGui.TextColored(Accent, text);
        if (!string.IsNullOrEmpty(dimSuffix))
        {
            ImGui.SameLine(0, Scale(8f));
            ImGui.TextColored(TextDim, dimSuffix);
        }
        ImGui.Separator();
    }

    public static void Tooltip(string text)
    {
        if (!ImGui.IsItemHovered()) return;
        using var tt = ImRaii.Tooltip();
        using var wrap = ImRaii.TextWrapPos(ImGui.GetFontSize() * 30);
        ImGui.TextUnformatted(text);
    }

    /// <summary>Shortens text with an ellipsis so it fits <paramref name="maxWidth"/> pixels.</summary>
    public static string Truncate(string text, float maxWidth)
    {
        if (maxWidth <= 0f) return "";
        if (ImGui.CalcTextSize(text).X <= maxWidth) return text;
        const string ellipsis = "…";
        float ellipsisW = ImGui.CalcTextSize(ellipsis).X;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (ImGui.CalcTextSize(text[..mid]).X + ellipsisW <= maxWidth) lo = mid;
            else hi = mid - 1;
        }
        return text[..lo].TrimEnd() + ellipsis;
    }

    public static string Slugify(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return string.Empty;
        return System.Text.RegularExpressions.Regex.Replace(
            s.Trim().ToLowerInvariant().Replace(" ", "-"), "[^a-z0-9-]", "");
    }

    public static string? TwitchUser(string? twitchUrl)
    {
        if (string.IsNullOrWhiteSpace(twitchUrl)) return null;
        try
        {
            var uri = new Uri(twitchUrl);
            return uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        }
        catch
        {
            return twitchUrl.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        }
    }

    // ── Buttons ───────────────────────────────────────────────────────────────

    /// <summary>Square, flat icon button (transparent until hovered). Sized from the frame height, so it is exact at any UI scale.</summary>
    public static bool FlatIconButton(FontAwesomeIcon icon, string id, string? tooltip = null,
        Vector4? color = null, string? disabledReason = null, Vector2? size = null)
    {
        bool disabled = !string.IsNullOrEmpty(disabledReason);
        float h = ImGui.GetFrameHeight();
        bool clicked;
        using (ImRaii.PushColor(ImGuiCol.Button, Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.Text, color ?? TextDim))
        using (ImRaii.Disabled(disabled))
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            clicked = ImGui.Button($"{icon.ToIconString()}##{id}", size ?? new Vector2(h, h));
        }

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            var tip = disabled ? disabledReason : tooltip;
            if (!string.IsNullOrEmpty(tip))
            {
                using var tt = ImRaii.Tooltip();
                using var wrap = ImRaii.TextWrapPos(ImGui.GetFontSize() * 30);
                ImGui.TextUnformatted(tip);
            }
        }
        return clicked && !disabled;
    }

    /// <summary>
    /// Icon-only sidebar button: tinted when selected, with an accent bar on its left edge
    /// and an optional count badge in the top-right corner. Shared by the main and config windows.
    /// </summary>
    public static bool SidebarButton(string id, FontAwesomeIcon icon, string tooltip, bool selected, Vector2 size,
        int badge = 0, bool disabled = false)
    {
        bool clicked;
        var color = disabled ? TextFaint : selected ? Accent : TextDim;
        using (ImRaii.PushColor(ImGuiCol.Button, selected ? HeaderBg : Vector4.Zero))
        using (ImRaii.PushColor(ImGuiCol.Text, color))
        using (ImRaii.Disabled(disabled))
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            clicked = ImGui.Button($"{icon.ToIconString()}##{id}", size);
        }

        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Tooltip(tooltip);

        var dl = ImGui.GetWindowDrawList();

        // Accent bar on the selected item's left edge
        if (selected)
            dl.AddRectFilled(new Vector2(min.X - Scale(3f), min.Y + Scale(4f)),
                             new Vector2(min.X - Scale(1f), max.Y - Scale(4f)),
                             ImGui.GetColorU32(Accent), Scale(1.5f));

        // Count badge, top-right corner
        if (badge > 0)
        {
            var text = badge > 99 ? "99+" : badge.ToString();
            ImGui.SetWindowFontScale(0.72f);
            var ts   = ImGui.CalcTextSize(text);
            float px = Scale(3f);
            var pillMax = new Vector2(max.X - Scale(1f), min.Y + ts.Y + Scale(2f));
            var pillMin = new Vector2(pillMax.X - ts.X - px * 2f, min.Y + Scale(1f));
            dl.AddRectFilled(pillMin, pillMax, ImGui.GetColorU32(Accent), Scale(4f));
            dl.AddText(new Vector2(pillMin.X + px, pillMin.Y), ImGui.GetColorU32(WindowBg), text);
            ImGui.SetWindowFontScale(1.0f);
        }

        return clicked && !disabled;
    }

    public static void IconText(FontAwesomeIcon icon, Vector4 color)
    {
        using (ImRaii.PushFont(UiBuilder.IconFont))
            ImGui.TextColored(color, icon.ToIconString());
    }

    // ── Images ────────────────────────────────────────────────────────────────

    /// <summary>Draws a circular avatar at the cursor and advances past it. Falls back to a plain disc until the image loads.</summary>
    public static void Avatar(ISharedImmediateTexture? tex, float size, bool dim)
    {
        var pos = ImGui.GetCursorScreenPos();
        var dl  = ImGui.GetWindowDrawList();
        float r = size / 2f;

        var wrap = tex?.GetWrapOrDefault();
        if (wrap != null)
        {
            var tint = dim ? new Vector4(0.45f, 0.45f, 0.45f, 1f) : Vector4.One;
            dl.AddImageRounded(wrap.Handle, pos, new Vector2(pos.X + size, pos.Y + size),
                Vector2.Zero, Vector2.One, ImGui.GetColorU32(tint), r);
        }
        else
        {
            dl.AddCircleFilled(new Vector2(pos.X + r, pos.Y + r), r, ImGui.GetColorU32(FrameBg));
        }
        dl.AddCircle(new Vector2(pos.X + r, pos.Y + r), r, ImGui.GetColorU32(Border), 32, 1f);
        ImGui.Dummy(new Vector2(size, size));
    }

    /// <summary>Draws a rounded-square logo at the cursor and advances past it.</summary>
    public static void Logo(ISharedImmediateTexture? tex, float size, bool dim)
    {
        var pos = ImGui.GetCursorScreenPos();
        var dl  = ImGui.GetWindowDrawList();
        float rounding = Scale(4f);

        var wrap = tex?.GetWrapOrDefault();
        if (wrap != null)
        {
            var tint = dim ? new Vector4(0.45f, 0.45f, 0.45f, 1f) : Vector4.One;
            dl.AddImageRounded(wrap.Handle, pos, new Vector2(pos.X + size, pos.Y + size),
                Vector2.Zero, Vector2.One, ImGui.GetColorU32(tint), rounding);
        }
        else
        {
            dl.AddRectFilled(pos, new Vector2(pos.X + size, pos.Y + size), ImGui.GetColorU32(FrameBg), rounding);
        }
        dl.AddRect(pos, new Vector2(pos.X + size, pos.Y + size), ImGui.GetColorU32(Border), rounding);
        ImGui.Dummy(new Vector2(size, size));
    }

    /// <summary>Banner shown inside a hover tooltip. Keeps the image's own aspect ratio.</summary>
    public static void TooltipImage(ISharedImmediateTexture? tex, float width)
    {
        var wrap = tex?.GetWrapOrDefault();
        if (wrap == null || wrap.Width <= 0 || wrap.Height <= 0) return;
        float aspect = (float)wrap.Width / wrap.Height;
        ImGui.Image(wrap.Handle, new Vector2(width, width / aspect));
    }

    // ── Layout helpers ────────────────────────────────────────────────────────

    /// <summary>Moves the cursor down so an item of <paramref name="itemH"/> is vertically centred in a row of <paramref name="rowH"/>.</summary>
    public static void CenterInRow(float rowH, float itemH)
    {
        float off = (rowH - itemH) * 0.5f;
        if (off > 0f) ImGui.SetCursorPosY(ImGui.GetCursorPosY() + off);
    }

    /// <summary>Single line of text vertically centred in the row; truncates to the column width.</summary>
    public static void TextCell(string text, Vector4 color, float rowH)
    {
        CenterInRow(rowH, ImGui.GetTextLineHeight());
        float avail = ImGui.GetContentRegionAvail().X;
        var shown = Truncate(text, avail);
        ImGui.TextColored(color, shown);
    }

    /// <summary>Right-aligned single line of text vertically centred in the row.</summary>
    public static void TextCellRight(string text, Vector4 color, float rowH)
    {
        CenterInRow(rowH, ImGui.GetTextLineHeight());
        float avail = ImGui.GetContentRegionAvail().X;
        float w = ImGui.CalcTextSize(text).X;
        if (avail > w) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + avail - w);
        ImGui.TextColored(color, text);
    }

    /// <summary>Accent-coloured group label spanning a table row, drawn in the first wide column.</summary>
    public static void GroupRow(string title, int count)
    {
        ImGui.TableNextRow();
        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(HeaderBg));
        ImGui.TableSetColumnIndex(1);
        ImGui.TextColored(Accent, title);
        ImGui.SameLine(0, Scale(6f));
        ImGui.TextColored(TextDim, $"— {count}");
    }

    public static void NoteRow(string text)
    {
        ImGui.TableNextRow();
        ImGui.TableSetColumnIndex(1);
        ImGui.TextColored(TextFaint, text);
    }

    /// <summary>Centred dim message for an empty list.</summary>
    public static void EmptyState(string title, string? sub = null)
    {
        float width = ImGui.GetContentRegionAvail().X;
        ImGui.Spacing();
        ImGui.Spacing();

        var ts = ImGui.CalcTextSize(title);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (width - ts.X) * 0.5f));
        ImGui.TextColored(TextDim, title);

        if (!string.IsNullOrEmpty(sub))
        {
            var ss = ImGui.CalcTextSize(sub);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (width - ss.X) * 0.5f));
            ImGui.TextColored(TextFaint, sub);
        }
    }
}

/// <summary>
/// Per-row interaction state for table lists. Call <see cref="Begin"/> in the first cell:
/// it lays a full-row selectable underneath the cells (so the whole row highlights, is
/// clickable and takes a right-click menu) while still letting buttons on top receive
/// their own clicks.
/// </summary>
internal sealed class RowScope
{
    public bool Clicked;
    public bool Hovered;
    public bool ButtonHovered;
    public Vector2 CellStart;

    public void Begin(float rowH)
    {
        CellStart = ImGui.GetCursorScreenPos();
        Clicked = ImGui.Selectable("##row", false,
            ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowItemOverlap, new Vector2(0, rowH));
        Hovered = ImGui.IsItemHovered();
        ButtonHovered = false;
    }

    /// <summary>Opens the right-click menu for this row; call straight after <see cref="Begin"/>.</summary>
    public bool BeginContext() => ImGui.BeginPopupContextItem("##ctx");

    /// <summary>Call after an inline widget (badge, icon) that shows its own tooltip, so the row tooltip stays quiet.</summary>
    public void Claim() => ButtonHovered |= ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);

    /// <summary>Back to the top-left of the first cell, to draw content on top of the row selectable.</summary>
    public void ReturnToCell() => ImGui.SetCursorScreenPos(CellStart);

    public bool ShowTooltip => Hovered && !ButtonHovered && !ImGui.IsPopupOpen("##ctx");

    public bool Button(FontAwesomeIcon icon, string id, string? tooltip, Vector4? color = null, string? disabledReason = null)
    {
        var clicked = Ui.FlatIconButton(icon, id, tooltip, color, disabledReason);
        ButtonHovered |= ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
        return clicked;
    }
}
