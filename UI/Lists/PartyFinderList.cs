using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI.Lists;

/// <summary>
/// Dense table of venue listings found in Party Finder, matched against the Rolladeck
/// venue directory. "Likely open now" first, matched venues ahead of unknown ones.
/// </summary>
internal sealed class PartyFinderList
{
    private readonly ImageCacheService _images;
    private readonly RowActions        _actions;
    private readonly RowScope          _row = new();

    public PartyFinderList(ImageCacheService images, RowActions actions)
    {
        _images  = images;
        _actions = actions;
    }

    public void Draw(IReadOnlyList<EnrichedPFListing> listings)
    {
        var openNow   = listings.Where(l => l.IsOpenNow)
                                .OrderByDescending(l => l.HasRolladeckMatch).ToList();
        var uncertain = listings.Where(l => !l.IsOpenNow)
                                .OrderByDescending(l => l.HasRolladeckMatch).ToList();

        float avail     = ImGui.GetContentRegionAvail().X;
        bool  showDesc  = avail >= Ui.Scale(430f);
        bool  showWorld = avail >= Ui.Scale(540f);

        float h        = ImGui.GetFrameHeight();
        float btnGap   = Ui.Scale(2f);
        float statusW  = h + Ui.Scale(6f);
        float actionsW = 5 * h + 4 * btnGap + Ui.Scale(10f);

        var flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY |
                    ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.NoSavedSettings;
        using var table = ImRaii.Table("##pf", 6, flags, ImGui.GetContentRegionAvail());
        if (!table) return;

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("##status",    ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoHeaderLabel, statusW);
        ImGui.TableSetupColumn("Venue",       ImGuiTableColumnFlags.WidthStretch, 2.2f);
        ImGui.TableSetupColumn("Address",     ImGuiTableColumnFlags.WidthStretch, 1.7f);
        ImGui.TableSetupColumn("World",       ImGuiTableColumnFlags.WidthStretch, 1.2f);
        ImGui.TableSetupColumn("Description", ImGuiTableColumnFlags.WidthStretch, 2.2f);
        ImGui.TableSetupColumn("##actions",   ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoHeaderLabel, actionsW);
        ImGui.TableSetColumnEnabled(3, showWorld);
        ImGui.TableSetColumnEnabled(4, showDesc);
        ImGui.TableHeadersRow();

        if (openNow.Count > 0)
        {
            Ui.GroupRow("Likely open now", openNow.Count);
            for (int i = 0; i < openNow.Count; i++)
                DrawRow(openNow[i], i, showWorld, showDesc, btnGap);
        }

        if (uncertain.Count > 0)
        {
            Ui.GroupRow("Upcoming / unconfirmed", uncertain.Count);
            for (int i = 0; i < uncertain.Count; i++)
                DrawRow(uncertain[i], i + openNow.Count, showWorld, showDesc, btnGap);
        }
    }

    private void DrawRow(EnrichedPFListing listing, int idx, bool showWorld, bool showDesc, float btnGap)
    {
        float rowH    = Ui.RowHeight;
        var   venue   = listing.MatchedVenue;
        var   address = listing.Address;
        bool  matched = venue != null;

        ImGui.TableNextRow(ImGuiTableRowFlags.None, rowH);
        ImGui.PushID($"{listing.ListingId}|{idx}");

        // ── col 0: status icon (full-row selectable underneath) ─────────────────
        ImGui.TableSetColumnIndex(0);
        _row.Begin(rowH);
        if (_row.BeginContext()) { DrawContext(listing); ImGui.EndPopup(); }
        _row.ReturnToCell();
        Ui.CenterInRow(rowH, ImGui.GetFrameHeight());
        float pad = (ImGui.GetFrameHeight() - ImGui.GetTextLineHeight()) * 0.5f;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Ui.Scale(4f));
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + pad);
        if (matched) Ui.IconText(FontAwesomeIcon.CheckCircle, Ui.Green);
        else         ImGui.TextColored(Ui.TextFaint, "?");

        // ── col 1: venue (logo + name, or the parsed address when unknown) ──────
        ImGui.TableSetColumnIndex(1);
        if (matched)
        {
            var logoKey = $"pf_logo_{venue!.Id}";
            if (!string.IsNullOrWhiteSpace(venue.LogoUrl)) _images.QueueLoad(venue.LogoUrl, logoKey);
            float logo = rowH - Ui.Scale(6f);
            float y0 = ImGui.GetCursorPosY();
            ImGui.SetCursorPosY(y0 + (rowH - logo) * 0.5f);
            Ui.Logo(_images.GetCached(logoKey), logo, false);
            ImGui.SameLine(0, Ui.Scale(6f));
            ImGui.SetCursorPosY(y0 + (rowH - ImGui.GetTextLineHeight()) * 0.5f);
            float vW = venue.Verified ? ImGui.GetTextLineHeight() + Ui.Scale(6f) : 0f;
            ImGui.TextColored(Ui.Text, Ui.Truncate(venue.Name, ImGui.GetContentRegionAvail().X - vW));
            if (venue.Verified)
            {
                ImGui.SameLine(0, Ui.Scale(6f));
                Ui.IconText(FontAwesomeIcon.Star, Ui.Blue);
                if (ImGui.IsItemHovered()) Ui.Tooltip("Verified venue");
                _row.Claim();
            }
        }
        else
        {
            Ui.TextCell(AddressText(address) is { Length: > 0 } a ? a : "Unknown venue", Ui.TextDim, rowH);
        }

        // ── col 2: address ──────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(2);
        Ui.TextCell(matched ? AddressText(address) : "", Ui.TextDim, rowH);

        // ── col 3: world ────────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(3);
        if (showWorld) Ui.TextCell(WorldText(listing), Ui.TextDim, rowH);

        // ── col 4: description ──────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(4);
        if (showDesc) Ui.TextCell(OneLine(listing.Description), Ui.TextFaint, rowH);

        // ── col 5: actions ──────────────────────────────────────────────────────
        ImGui.TableSetColumnIndex(5);
        Ui.CenterInRow(rowH, ImGui.GetFrameHeight());
        bool    hasAddr = address?.HasAddress == true;
        bool    hasFull = address?.IsComplete == true;
        string? noAddr  = hasAddr ? null : "No address parsed";
        string? noFull  = hasFull ? _actions.LifestreamReason : "Server not parsed";
        string label    = matched ? venue!.Name : $"{address?.District} W{address?.Ward}P{address?.Plot}";
        var     url     = RowActions.FirstUrl(listing.Description);

        if (_row.Button(FontAwesomeIcon.Copy, "copy", "Copy address", disabledReason: noAddr))
            _actions.CopyPfAddress(address!);
        ImGui.SameLine(0, btnGap);
        if (_row.Button(FontAwesomeIcon.ArrowRight, "go", "Go to venue", disabledReason: noFull))
            _actions.GoToPf(address!);
        ImGui.SameLine(0, btnGap);
        if (_row.Button(FontAwesomeIcon.AddressBook, "save", "Save address to Lifestream", disabledReason: noFull))
            _actions.SavePfAddress(address!, label);
        ImGui.SameLine(0, btnGap);
        if (_row.Button(FontAwesomeIcon.PlusCircle, "submit", "Submit this venue to Rolladeck",
                disabledReason: matched ? "Already in Rolladeck" : noAddr))
            _actions.SubmitVenue(address!);
        ImGui.SameLine(0, btnGap);
        if (_row.Button(FontAwesomeIcon.Link, "link", url == null ? null : $"Open {url}", Ui.Blue,
                disabledReason: url == null ? "No link in the description" : null))
            _actions.OpenLink(url!);

        if (_row.Clicked && !_row.ButtonHovered && matched) _actions.OpenVenuePage(venue!);
        if (_row.ShowTooltip) DrawTooltip(listing);

        ImGui.PopID();
    }

    private static string AddressText(ParsedPFAddress? a) =>
        a == null || !a.HasAddress ? "" : $"{a.District}, W{a.Ward} P{a.Plot}";

    private static string WorldText(EnrichedPFListing l)
    {
        var server = l.Address?.Server ?? l.MatchedVenue?.Server;
        var dc     = l.Address?.Datacenter ?? l.MatchedVenue?.Datacenter;
        if (string.IsNullOrEmpty(server)) return dc ?? "";
        return string.IsNullOrEmpty(dc) ? server : $"{server} ({dc})";
    }

    private static string OneLine(string s) =>
        string.IsNullOrWhiteSpace(s) ? "" : System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();

    private void DrawTooltip(EnrichedPFListing listing)
    {
        var venue = listing.MatchedVenue;

        string? bannerKey = null;
        if (venue != null && !string.IsNullOrWhiteSpace(venue.BannerUrl))
        {
            bannerKey = $"pf_banner_{venue.Id}";
            _images.QueueLoad(venue.BannerUrl, bannerKey);
        }

        using var tt   = ImRaii.Tooltip();
        float w = Ui.Scale(340f);
        using var wrap = ImRaii.TextWrapPos(w);

        if (bannerKey != null) Ui.TooltipImage(_images.GetCached(bannerKey), w);

        ImGui.TextColored(Ui.Accent, venue?.Name ?? (AddressText(listing.Address) is { Length: > 0 } a ? a : "Unknown venue"));
        if (venue != null) ImGui.TextColored(Ui.Green, "In Rolladeck");
        else               Ui.Dim("Not in Rolladeck yet — you can submit it");

        var addr = AddressText(listing.Address);
        if (addr.Length > 0)            Ui.Dim($"Address: {addr}");
        var world = WorldText(listing);
        if (world.Length > 0)           Ui.Dim($"World: {world}");
        if (listing.IsOpenNow)          ImGui.TextColored(Ui.Green, "Looks open right now");

        if (!string.IsNullOrWhiteSpace(listing.Description))
        {
            ImGui.Spacing();
            var d = OneLine(listing.Description);
            ImGui.TextUnformatted(d.Length > 600 ? d[..600].TrimEnd() + "…" : d);
        }

        ImGui.Spacing();
        ImGui.TextColored(Ui.TextFaint, venue != null ? "Click to open venue page · right-click for more" : "Right-click for more");
    }

    private void DrawContext(EnrichedPFListing listing)
    {
        var address = listing.Address;
        var venue   = listing.MatchedVenue;
        bool hasAddr = address?.HasAddress == true;
        bool hasFull = address?.IsComplete == true;
        string label = venue != null ? venue.Name : $"{address?.District} W{address?.Ward}P{address?.Plot}";
        var url = RowActions.FirstUrl(listing.Description);

        ImGui.TextColored(Ui.Accent, label);
        ImGui.Separator();
        if (ImGui.MenuItem("Copy Address", "", false, hasAddr)) _actions.CopyPfAddress(address!);
        if (ImGui.MenuItem("Go to Venue", "", false, hasFull && _actions.LifestreamAvailable)) _actions.GoToPf(address!);
        if (ImGui.MenuItem("Save Address", "", false, hasFull && _actions.LifestreamAvailable)) _actions.SavePfAddress(address!, label);
        ImGui.Separator();
        if (venue != null && ImGui.MenuItem("Open Venue Page")) _actions.OpenVenuePage(venue);
        if (venue == null && ImGui.MenuItem("Submit to Rolladeck", "", false, hasAddr)) _actions.SubmitVenue(address!);
        if (ImGui.MenuItem("Open Link", "", false, url != null)) _actions.OpenLink(url!);
    }
}
