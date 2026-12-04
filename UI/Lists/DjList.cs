using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI.Lists;

/// <summary>
/// Dense table of DJs. Used for Live DJs (one list) and Fav DJs (a "Live now" group and
/// an "Offline" group in the same table).
/// </summary>
internal sealed class DjList
{
    private readonly Configuration     _config;
    private readonly FavoritesManager  _favorites;
    private readonly ImageCacheService _images;
    private readonly RowActions        _actions;
    private readonly RowScope          _row = new();

    public DjList(Configuration config, FavoritesManager favorites, ImageCacheService images, RowActions actions)
    {
        _config    = config;
        _favorites = favorites;
        _images    = images;
        _actions   = actions;
    }

    public void Draw(string id, IReadOnlyList<LiveDJ> live, IReadOnlyList<LiveDJ>? offline = null)
    {
        float avail      = ImGui.GetContentRegionAvail().X;
        bool  showVenue  = avail >= Ui.Scale(340f);
        bool  showWorld  = avail >= Ui.Scale(450f);

        float h        = ImGui.GetFrameHeight();
        float btnGap   = Ui.Scale(2f);
        float starW    = h + Ui.Scale(6f);
        float viewersW = MathF.Max(ImGui.CalcTextSize("Viewers").X, ImGui.CalcTextSize("00000").X) + Ui.Scale(12f);
        float actionsW = 4 * h + 3 * btnGap + Ui.Scale(10f);

        var flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY |
                    ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.NoSavedSettings;
        using var table = ImRaii.Table($"##djs_{id}", 6, flags, ImGui.GetContentRegionAvail());
        if (!table) return;

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("##star",    ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoHeaderLabel, starW);
        ImGui.TableSetupColumn("DJ",        ImGuiTableColumnFlags.WidthStretch, 2.4f);
        ImGui.TableSetupColumn("Venue",     ImGuiTableColumnFlags.WidthStretch, 1.8f);
        ImGui.TableSetupColumn("World",     ImGuiTableColumnFlags.WidthStretch, 1.5f);
        ImGui.TableSetupColumn("Viewers",   ImGuiTableColumnFlags.WidthFixed, viewersW);
        ImGui.TableSetupColumn("##actions", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoHeaderLabel, actionsW);
        ImGui.TableSetColumnEnabled(2, showVenue);
        ImGui.TableSetColumnEnabled(3, showWorld);
        ImGui.TableHeadersRow();

        if (offline != null)
        {
            Ui.GroupRow("Live now", live.Count);
            if (live.Count == 0) Ui.NoteRow("None live right now");
        }

        for (int i = 0; i < live.Count; i++)
            DrawRow(live[i], offline: false, i, showVenue, showWorld, btnGap);

        if (offline != null)
        {
            Ui.GroupRow("Offline", offline.Count);
            if (offline.Count == 0) Ui.NoteRow("No offline favorites yet");
            for (int i = 0; i < offline.Count; i++)
                DrawRow(offline[i], offline: true, i, showVenue, showWorld, btnGap);
        }
    }

    private void DrawRow(LiveDJ dj, bool offline, int idx, bool showVenue, bool showWorld, float btnGap)
    {
        float rowH  = Ui.RowHeight;
        bool  saved = _favorites.IsTracked(dj);

        ImGui.TableNextRow(ImGuiTableRowFlags.None, rowH);
        ImGui.PushID($"{dj.DjName}|{dj.Address}|{(offline ? "off" : "on")}|{idx}");

        // ── col 0: full-row selectable underneath, star on top ──────────────────
        ImGui.TableSetColumnIndex(0);
        _row.Begin(rowH);
        if (_row.BeginContext()) { DrawContext(dj, offline, saved); ImGui.EndPopup(); }
        _row.ReturnToCell();
        Ui.CenterInRow(rowH, ImGui.GetFrameHeight());
        if (_row.Button(FontAwesomeIcon.Star, "star",
                saved ? "Untrack this DJ from your favourites" : "Track this DJ in your favourites",
                saved ? Ui.Gold : Ui.TextFaint))
            _favorites.ToggleDj(dj);

        // ── col 1: avatar + name ────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(1);
        var avatarKey = $"avatar_{dj.DjName}_{dj.AvatarSmall}";
        if (!string.IsNullOrWhiteSpace(dj.AvatarSmall)) _images.QueueLoad(dj.AvatarSmall, avatarKey);
        float avatar = rowH - Ui.Scale(6f);
        float y0 = ImGui.GetCursorPosY();
        ImGui.SetCursorPosY(y0 + (rowH - avatar) * 0.5f);
        Ui.Avatar(_images.GetCached(avatarKey), avatar, offline);
        ImGui.SameLine(0, Ui.Scale(6f));
        ImGui.SetCursorPosY(y0 + (rowH - ImGui.GetTextLineHeight()) * 0.5f);
        ImGui.TextColored(offline ? Ui.TextDim : Ui.Text, Ui.Truncate(dj.DjName, ImGui.GetContentRegionAvail().X));

        // ── col 2: venue ────────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(2);
        if (showVenue)
        {
            var venue = !string.IsNullOrEmpty(dj.VenueName) ? dj.VenueName! : (dj.Address ?? "");
            Ui.TextCell(venue, Ui.TextDim, rowH);
        }

        // ── col 3: world ────────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(3);
        if (showWorld)
            Ui.TextCell(WorldText(dj), Ui.TextDim, rowH);

        // ── col 4: viewers / status ─────────────────────────────────────────────
        ImGui.TableSetColumnIndex(4);
        if (offline)
            Ui.TextCellRight("Offline", Ui.Red, rowH);
        else if (_config.ShowViewerCount && dj.ViewerCount > 0)
            Ui.TextCellRight(dj.ViewerCount.ToString(), Ui.Text, rowH);
        else
            Ui.TextCellRight("—", Ui.TextFaint, rowH);

        // ── col 5: actions ──────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(5);
        Ui.CenterInRow(rowH, ImGui.GetFrameHeight());
        if (offline)
        {
            if (_row.Button(FontAwesomeIcon.ExternalLinkAlt, "open", "Open Rolladeck profile",
                    disabledReason: _actions.HasStream(dj) ? null : "No stream link"))
                _actions.OpenStream(dj);
        }
        else
        {
            if (_row.Button(FontAwesomeIcon.Copy, "copy", "Copy address"))
                _actions.CopyAddress(dj);
            ImGui.SameLine(0, btnGap);
            if (_row.Button(FontAwesomeIcon.ArrowRight, "go", "Go to venue", disabledReason: _actions.GoDisabled(dj)))
                _actions.GoToVenue(dj);
            ImGui.SameLine(0, btnGap);
            if (_row.Button(FontAwesomeIcon.ExternalLinkAlt, "watch", "Watch DJ",
                    disabledReason: _actions.HasStream(dj) ? null : "No stream link"))
                _actions.WatchDj(dj);
            ImGui.SameLine(0, btnGap);
            if (_row.Button(FontAwesomeIcon.AddressBook, "save", "Save address to Lifestream",
                    disabledReason: _actions.LifestreamReason))
                _actions.SaveAddress(dj);
        }

        if (_row.Clicked && !_row.ButtonHovered) _actions.OpenProfile(dj);
        if (_row.ShowTooltip) DrawTooltip(dj, offline);

        ImGui.PopID();
    }

    private static string WorldText(LiveDJ dj)
    {
        if (string.IsNullOrEmpty(dj.World)) return dj.DataCenter ?? "";
        return string.IsNullOrEmpty(dj.DataCenter) ? dj.World! : $"{dj.World} ({dj.DataCenter})";
    }

    private void DrawTooltip(LiveDJ dj, bool offline)
    {
        // Banners are only fetched once someone actually hovers a row.
        string? bannerKey = null;
        if (!string.IsNullOrWhiteSpace(dj.DjBannerUrl))
        {
            bannerKey = $"djbanner_{dj.DjName}_{dj.DjBannerUrl}";
            _images.QueueLoad(dj.DjBannerUrl, bannerKey);
        }

        using var tt   = ImRaii.Tooltip();
        float w = Ui.Scale(320f);
        using var wrap = ImRaii.TextWrapPos(w);

        if (bannerKey != null) Ui.TooltipImage(_images.GetCached(bannerKey), w);

        ImGui.TextColored(Ui.Accent, dj.DjName);
        if (offline)
            ImGui.TextColored(Ui.Red, "Offline");
        else if (_config.ShowViewerCount && dj.ViewerCount > 0)
            Ui.Dim($"{dj.ViewerCount} viewers");

        if (!string.IsNullOrEmpty(dj.VenueName))    Ui.Dim($"Venue: {dj.VenueName}");
        if (!string.IsNullOrEmpty(dj.DataCenter) || !string.IsNullOrEmpty(dj.World))
            Ui.Dim($"DC: {dj.DataCenter} | {dj.World}");
        if (!string.IsNullOrEmpty(dj.Address))      Ui.Dim($"Address: {dj.Address}");
        if (!string.IsNullOrEmpty(dj.StreamTitle))  { ImGui.Spacing(); ImGui.TextUnformatted(dj.StreamTitle); }

        ImGui.Spacing();
        ImGui.TextColored(Ui.TextFaint, "Click to open profile · right-click for more");
    }

    private void DrawContext(LiveDJ dj, bool offline, bool saved)
    {
        ImGui.TextColored(Ui.Accent, dj.DjName);
        ImGui.Separator();

        if (!offline)
        {
            if (ImGui.MenuItem("Copy Address")) _actions.CopyAddress(dj);
            if (ImGui.MenuItem("Go to Venue", "", false, _actions.GoDisabled(dj) == null)) _actions.GoToVenue(dj);
            if (ImGui.MenuItem("Save Address", "", false, _actions.LifestreamAvailable)) _actions.SaveAddress(dj);
            if (ImGui.MenuItem("Watch DJ", "", false, _actions.HasStream(dj))) _actions.WatchDj(dj);
        }
        else if (ImGui.MenuItem("Open Stream", "", false, _actions.HasStream(dj)))
        {
            _actions.OpenStream(dj);
        }

        if (ImGui.MenuItem("Open Rolladeck Profile")) _actions.OpenProfile(dj);
        ImGui.Separator();
        if (ImGui.MenuItem(saved ? "Untrack DJ" : "Track DJ")) _favorites.ToggleDj(dj);
    }
}
