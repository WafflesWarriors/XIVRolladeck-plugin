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
/// Dense table of venues. Used for Open Venues (one list) and Fav Venues (a "Open now"
/// group and a "Closed" group in the same table).
/// </summary>
internal sealed class VenueList
{
    private readonly Configuration     _config;
    private readonly FavoritesManager  _favorites;
    private readonly ImageCacheService _images;
    private readonly RowActions        _actions;
    private readonly RowScope          _row = new();

    public VenueList(Configuration config, FavoritesManager favorites, ImageCacheService images, RowActions actions)
    {
        _config    = config;
        _favorites = favorites;
        _images    = images;
        _actions   = actions;
    }

    public void Draw(string id, IReadOnlyList<Venue> open, IReadOnlyList<Venue>? closed = null)
    {
        float avail     = ImGui.GetContentRegionAvail().X;
        bool  showDj    = avail >= Ui.Scale(340f);
        bool  showWorld = avail >= Ui.Scale(450f);

        float h        = ImGui.GetFrameHeight();
        float btnGap   = Ui.Scale(2f);
        float starW    = h + Ui.Scale(6f);
        float viewersW = MathF.Max(ImGui.CalcTextSize("Viewers").X, ImGui.CalcTextSize("00000").X) + Ui.Scale(12f);
        float actionsW = 4 * h + 3 * btnGap + Ui.Scale(10f);

        var flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY |
                    ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.NoSavedSettings;
        using var table = ImRaii.Table($"##venues_{id}", 6, flags, ImGui.GetContentRegionAvail());
        if (!table) return;

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("##star",    ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoHeaderLabel, starW);
        ImGui.TableSetupColumn("Venue",     ImGuiTableColumnFlags.WidthStretch, 2.4f);
        ImGui.TableSetupColumn("DJ",        ImGuiTableColumnFlags.WidthStretch, 1.8f);
        ImGui.TableSetupColumn("World",     ImGuiTableColumnFlags.WidthStretch, 1.5f);
        ImGui.TableSetupColumn("Viewers",   ImGuiTableColumnFlags.WidthFixed, viewersW);
        ImGui.TableSetupColumn("##actions", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoHeaderLabel, actionsW);
        ImGui.TableSetColumnEnabled(2, showDj);
        ImGui.TableSetColumnEnabled(3, showWorld);
        ImGui.TableHeadersRow();

        if (closed != null)
        {
            Ui.GroupRow("Open now", open.Count);
            if (open.Count == 0) Ui.NoteRow("None open right now");
        }

        for (int i = 0; i < open.Count; i++)
            DrawRow(open[i], closedVenue: false, i, showDj, showWorld, btnGap);

        if (closed != null)
        {
            Ui.GroupRow("Closed", closed.Count);
            if (closed.Count == 0) Ui.NoteRow("No other favorites yet");
            for (int i = 0; i < closed.Count; i++)
                DrawRow(closed[i], closedVenue: true, i, showDj, showWorld, btnGap);
        }
    }

    private void DrawRow(Venue venue, bool closedVenue, int idx, bool showDj, bool showWorld, float btnGap)
    {
        float rowH  = Ui.RowHeight;
        bool  saved = _favorites.IsTracked(venue);
        bool  hasPf = !closedVenue &&
                      Plugin.PartyFinderMonitor.HasListingForAddress(venue.Dj?.District, venue.Dj?.Ward, venue.Dj?.Plot);

        ImGui.TableNextRow(ImGuiTableRowFlags.None, rowH);
        ImGui.PushID($"{venue.Name}|{venue.RawAddress}|{(closedVenue ? "off" : "on")}|{idx}");

        // ── col 0: full-row selectable underneath, star on top ──────────────────
        ImGui.TableSetColumnIndex(0);
        _row.Begin(rowH);
        if (_row.BeginContext()) { DrawContext(venue, closedVenue, saved); ImGui.EndPopup(); }
        _row.ReturnToCell();
        Ui.CenterInRow(rowH, ImGui.GetFrameHeight());
        if (_row.Button(FontAwesomeIcon.Star, "star",
                saved ? "Untrack this venue from your favourites" : "Track this venue in your favourites",
                saved ? Ui.Gold : Ui.TextFaint))
            _favorites.ToggleVenue(venue);

        // ── col 1: logo + name (+ PF badge) ─────────────────────────────────────
        ImGui.TableSetColumnIndex(1);
        var logoKey = $"venuelogo_{venue.Name}_{venue.VenueLogoUrl}";
        float logo = rowH - Ui.Scale(6f);
        float y0 = ImGui.GetCursorPosY();
        ImGui.SetCursorPosY(y0 + (rowH - logo) * 0.5f);
        Ui.Logo(_images.GetLogoOrFallback(venue.VenueLogoUrl, logoKey), logo, closedVenue);
        ImGui.SameLine(0, Ui.Scale(6f));
        ImGui.SetCursorPosY(y0 + (rowH - ImGui.GetTextLineHeight()) * 0.5f);

        float pfW = hasPf ? ImGui.CalcTextSize("PF").X + Ui.Scale(10f) : 0f;
        ImGui.TextColored(closedVenue ? Ui.TextDim : Ui.Text, Ui.Truncate(venue.Name, ImGui.GetContentRegionAvail().X - pfW));
        if (hasPf)
        {
            ImGui.SameLine(0, Ui.Scale(6f));
            ImGui.TextColored(Ui.Blue, "PF");
            if (ImGui.IsItemHovered()) Ui.Tooltip("Also advertising via Party Finder");
            _row.Claim();
        }

        // ── col 2: DJ ───────────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(2);
        if (showDj)
            Ui.TextCell(closedVenue ? "" : (venue.DjName ?? ""), Ui.TextDim, rowH);

        // ── col 3: world ────────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(3);
        if (showWorld)
            Ui.TextCell(WorldText(venue), Ui.TextDim, rowH);

        // ── col 4: viewers / status ─────────────────────────────────────────────
        ImGui.TableSetColumnIndex(4);
        if (closedVenue)
            Ui.TextCellRight("Closed", Ui.Red, rowH);
        else if (_config.ShowViewerCount && venue.Dj?.ViewerCount > 0)
            Ui.TextCellRight(venue.Dj.ViewerCount.ToString(), Ui.Text, rowH);
        else
            Ui.TextCellRight("—", Ui.TextFaint, rowH);

        // ── col 5: actions ──────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(5);
        Ui.CenterInRow(rowH, ImGui.GetFrameHeight());
        if (closedVenue)
        {
            if (_row.Button(FontAwesomeIcon.ExternalLinkAlt, "open", "Open venue page"))
                _actions.OpenVenuePage(venue);
        }
        else
        {
            if (_row.Button(FontAwesomeIcon.Copy, "copy", "Copy address"))
                _actions.CopyAddress(venue);
            ImGui.SameLine(0, btnGap);
            if (_row.Button(FontAwesomeIcon.ArrowRight, "go", "Go to venue", disabledReason: _actions.GoDisabled(venue)))
                _actions.GoToVenue(venue);
            ImGui.SameLine(0, btnGap);
            if (_row.Button(FontAwesomeIcon.ExternalLinkAlt, "watch", "Watch DJ",
                    disabledReason: _actions.HasStream(venue) ? null : "No stream link"))
                _actions.WatchDj(venue);
            ImGui.SameLine(0, btnGap);
            if (_row.Button(FontAwesomeIcon.AddressBook, "save", "Save address to Lifestream",
                    disabledReason: _actions.LifestreamReason))
                _actions.SaveAddress(venue);
        }

        if (_row.Clicked && !_row.ButtonHovered) _actions.OpenVenuePage(venue);
        if (_row.ShowTooltip) DrawTooltip(venue, closedVenue);

        ImGui.PopID();
    }

    private static string WorldText(Venue venue)
    {
        if (string.IsNullOrEmpty(venue.World)) return venue.DataCenter ?? "";
        return string.IsNullOrEmpty(venue.DataCenter) ? venue.World! : $"{venue.World} ({venue.DataCenter})";
    }

    private void DrawTooltip(Venue venue, bool closedVenue)
    {
        // Banners are only fetched once someone actually hovers a row.
        var bannerKey = $"venuebanner_{venue.Name}_{venue.VenueBannerUrl}";
        if (!string.IsNullOrWhiteSpace(venue.VenueBannerUrl))
            _images.QueueLoad(venue.VenueBannerUrl, bannerKey);

        using var tt   = ImRaii.Tooltip();
        float w = Ui.Scale(320f);
        using var wrap = ImRaii.TextWrapPos(w);

        Ui.TooltipImage(_images.GetCached(bannerKey) ?? _images.GetFallbackBanner(), w);

        ImGui.TextColored(Ui.Accent, venue.Name);
        if (closedVenue)
            ImGui.TextColored(Ui.Red, "Closed");
        else if (_config.ShowViewerCount && venue.Dj?.ViewerCount > 0)
            Ui.Dim($"{venue.Dj.ViewerCount} viewers");

        if (!closedVenue && !string.IsNullOrEmpty(venue.DjName)) Ui.Dim($"DJ: {venue.DjName}");
        if (!string.IsNullOrEmpty(venue.DataCenter) || !string.IsNullOrEmpty(venue.World))
            Ui.Dim($"DC: {venue.DataCenter} | {venue.World}");
        if (!string.IsNullOrEmpty(venue.RawAddress)) Ui.Dim($"Address: {venue.RawAddress}");

        ImGui.Spacing();
        ImGui.TextColored(Ui.TextFaint, "Click to open venue page · right-click for more");
    }

    private void DrawContext(Venue venue, bool closedVenue, bool saved)
    {
        ImGui.TextColored(Ui.Accent, venue.Name);
        ImGui.Separator();

        if (!closedVenue)
        {
            if (ImGui.MenuItem("Copy Address")) _actions.CopyAddress(venue);
            if (ImGui.MenuItem("Go to Venue", "", false, _actions.GoDisabled(venue) == null)) _actions.GoToVenue(venue);
            if (ImGui.MenuItem("Save Address", "", false, _actions.LifestreamAvailable)) _actions.SaveAddress(venue);
            if (ImGui.MenuItem("Watch DJ", "", false, _actions.HasStream(venue))) _actions.WatchDj(venue);
        }

        if (ImGui.MenuItem("Open Venue Page")) _actions.OpenVenuePage(venue);
        ImGui.Separator();
        if (ImGui.MenuItem(saved ? "Untrack Venue" : "Track Venue")) _favorites.ToggleVenue(venue);
    }
}
