using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.RegularExpressions;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class PartyFinderCard : BaseCard
{
    private readonly IPCLifestream      _lifestream;
    private readonly INotificationManager _notifications;
    private readonly ImageCacheService  _images;
    private readonly HashSet<ulong>     _expanded = new();

    private static readonly Regex UrlRegex = new(
        @"https?://[^\s]+|[\w-]+\.(?:carrd\.co|com)[\w./-]*", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Vector4 ColMatched   = new(0.5f, 1.0f, 0.6f, 1f);  // green
    private static readonly Vector4 ColUnmatched = new(0.7f, 0.7f, 0.7f, 0.7f); // muted
    private static readonly Vector4 ColName      = new(0.9f, 0.8f, 1.0f, 1f);   // lavender

    public PartyFinderCard(IPCLifestream lifestream, INotificationManager notifications, ImageCacheService images)
    {
        _lifestream    = lifestream;
        _notifications = notifications;
        _images        = images;
    }

    public void Draw(EnrichedPFListing listing, string idSuffix)
    {
        var venue    = listing.MatchedVenue;
        var address  = listing.Address;
        bool matched = venue != null;

        string logoKey   = matched ? $"pf_logo_{venue!.Id}"   : "";
        string bannerKey = matched ? $"pf_banner_{venue!.Id}" : "";

        if (matched)
        {
            if (!string.IsNullOrWhiteSpace(venue!.BannerUrl))
                _images.QueueLoad(venue.BannerUrl, bannerKey);
            if (!string.IsNullOrWhiteSpace(venue.LogoUrl))
                _images.QueueLoad(venue.LogoUrl, logoKey);
        }

        // ── Banner ─────────────────────────────────────────────────────────
        if (matched && !string.IsNullOrWhiteSpace(venue!.BannerUrl))
        {
            var bannerTex = _images.GetCached(bannerKey);
            DrawBanner(bannerTex as ISharedImmediateTexture, true);
        }

        // ── Card body ───────────────────────────────────────────────────────
        BeginCard($"pfcard_{idSuffix}", isLive: matched);

        // Logo (42px) — only for matched venues
        if (matched && !string.IsNullOrWhiteSpace(venue!.LogoUrl))
        {
            var tex = _images.GetCached(logoKey) as ISharedImmediateTexture;
            if (tex != null)
            {
                var wrap = tex.GetWrapOrEmpty();
                if (wrap != null)
                    DrawLogoImage(wrap.Handle, 42f.Scaled());
            }
            else
            {
                ImGui.Dummy(new Vector2(42f.Scaled(), 42f.Scaled()));
                ImGui.SameLine(0, 8f.Scaled());
            }
        }

        ImGui.BeginGroup();

        // Line 1: venue name (or address fallback) + inline Rolladeck check + verified star
        ImGui.SetWindowFontScale(1.1f);
        if (matched)
        {
            ImGui.TextColored(ColName, venue!.Name);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Open on Rolladeck");
            if (ImGui.IsItemClicked() && !string.IsNullOrWhiteSpace(venue.Slug))
                Dalamud.Utility.Util.OpenLink($"https://xivrolladeck.com/venue/{venue.Slug}?utm_source=plugin&utm_medium=dalamud");

            ImGui.SameLine(0, 5f.Scaled());
            ImGui.PushFont(UiBuilder.IconFont);
            ImGui.PushStyleColor(ImGuiCol.Text, ColMatched);
            ImGui.TextUnformatted(FontAwesomeIcon.CheckCircle.ToIconString());
            ImGui.PopStyleColor();
            ImGui.PopFont();
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("In Rolladeck");

            if (venue.Verified)
            {
                ImGui.SameLine(0, 4f.Scaled());
                ImGui.PushFont(UiBuilder.IconFont);
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.4f, 0.8f, 1f, 1f));
                ImGui.TextUnformatted(FontAwesomeIcon.Star.ToIconString());
                ImGui.PopStyleColor();
                ImGui.PopFont();
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("Verified venue");
            }
        }
        else
        {
            ImGui.TextColored(ColUnmatched, $"{address?.District ?? "?"} W{address?.Ward} P{address?.Plot}");
        }
        ImGui.SetWindowFontScale(1.0f);

        ImGui.EndGroup();

        ImGui.Indent(CardPadLeft);

        // DC / server line — matches Open Venues "DC: X | World" format
        string? dc     = matched ? venue!.Datacenter : address?.Datacenter;
        string? server = address?.Server ?? (matched ? venue!.Server : null);
        if (!string.IsNullOrWhiteSpace(dc) || !string.IsNullOrWhiteSpace(server))
            ImGui.TextDisabled($"DC: {dc ?? "?"} | {server ?? "?"}");

        // Address line — same format as Open Venues tab
        if (address?.IsComplete == true)
            ImGui.TextDisabled($"Address: {address.District}, Ward {address.Ward}, Plot {address.Plot}");

        // PF description — expandable, clickable URL extracted below
        if (!string.IsNullOrWhiteSpace(listing.Description))
        {
            float availWidth    = ImGui.GetContentRegionAvail().X;
            bool  wouldTruncate = ImGui.CalcTextSize(listing.Description).X > availWidth;
            bool  isExpanded    = _expanded.Contains(listing.ListingId);

            if (wouldTruncate)
            {
                ImGui.PushFont(UiBuilder.IconFont);
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.55f, 0.55f, 0.55f, 1f));
                ImGui.TextUnformatted((isExpanded ? FontAwesomeIcon.ChevronUp : FontAwesomeIcon.ChevronDown).ToIconString());
                ImGui.PopStyleColor();
                ImGui.PopFont();
                if (ImGui.IsItemClicked())
                {
                    if (isExpanded) _expanded.Remove(listing.ListingId);
                    else            _expanded.Add(listing.ListingId);
                    isExpanded = !isExpanded;
                }
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(isExpanded ? "Collapse" : "Show full description");
                ImGui.SameLine(0, 4f.Scaled());
            }

            if (isExpanded)
            {
                ImGui.PushTextWrapPos(0f);
                ImGui.TextDisabled(listing.Description);
                ImGui.PopTextWrapPos();
            }
            else if (wouldTruncate)
                ImGui.TextDisabled(TruncateWithEllipsis(listing.Description, ImGui.GetContentRegionAvail().X));
            else
                ImGui.TextDisabled(listing.Description);

            var urlMatch = UrlRegex.Match(listing.Description);
            if (urlMatch.Success)
            {
                string url = urlMatch.Value.TrimEnd('.', ',', ')', ']');
                if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    url = "https://" + url;
                ImGui.PushFont(UiBuilder.IconFont);
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.4f, 0.75f, 1f, 1f));
                ImGui.TextUnformatted(FontAwesomeIcon.ExternalLinkAlt.ToIconString());
                ImGui.PopStyleColor();
                ImGui.PopFont();
                ImGui.SameLine(0, 4f.Scaled());
                string displayUrl = url.Length > 45 ? url[..42] + "..." : url;
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.4f, 0.75f, 1f, 1f));
                ImGui.TextUnformatted(displayUrl);
                ImGui.PopStyleColor();
                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip($"Open: {url}");
                    ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                }
                if (ImGui.IsItemClicked())
                    Dalamud.Utility.Util.OpenLink(url);
            }
        }

        // ── Action bar ──────────────────────────────────────────────────────
        ImGui.Spacing();
        string? lsReason  = _lifestream.IsAvailable() ? null : "Requires Lifestream plugin";
        bool hasAddr      = address?.HasAddress  == true;  // district+ward+plot
        bool hasFullAddr  = address?.IsComplete  == true;  // + server (needed for Lifestream)
        string? noAddr    = hasAddr     ? null : "No address parsed";
        string? noFull    = hasFullAddr ? lsReason : "Server not parsed";

        string copyAddrText = hasAddr
            ? $"{address!.Server}, {address.District}, Ward {address.Ward}, Plot {address.Plot}"
            : "";
        string venueLabelForSave = matched
            ? venue!.Name
            : $"{address?.District} W{address?.Ward}P{address?.Plot}";

        string? noSubmit = matched ? "Already in Rolladeck" : noAddr;
        string submitUrl = hasAddr
            ? "https://xivrolladeck.com/?" +
              $"submit-venue=1" +
              (address!.Server   != null ? $"&server={Uri.EscapeDataString(address.Server)}"     : "") +
              $"&district={Uri.EscapeDataString(address!.District!)}" +
              $"&ward={address.Ward}&plot={address.Plot}" +
              "&utm_source=plugin&utm_medium=dalamud"
            : "";

        DrawActionBar($"pf_{idSuffix}",
            (FontAwesomeIcon.Copy, "Copy Address", () =>
            {
                ImGui.SetClipboardText(copyAddrText);
                _notifications.AddNotification(new Notification
                {
                    Title   = "XIV Rolladeck",
                    Content = $"Copied: {copyAddrText}",
                    Type    = NotificationType.Success
                });
            }, noAddr),
            (FontAwesomeIcon.ArrowRight, "Go to Venue", () =>
            {
                _lifestream.TryGoToVenue(address!.LifestreamArg);
            }, noFull),
            (FontAwesomeIcon.AddressBook, "Save Address", () =>
            {
                _lifestream.TryAddAddressBookEntry(
                    address!.Server ?? "", address.District ?? "",
                    address.Ward?.ToString() ?? "", address.Plot?.ToString() ?? "",
                    false, false, venueLabelForSave);
                _notifications.AddNotification(new Notification
                {
                    Title   = "XIV Rolladeck",
                    Content = $"Saved: {venueLabelForSave}",
                    Type    = NotificationType.Success
                });
            }, noFull),
            (FontAwesomeIcon.PlusCircle, "Submit to Rolladeck", () =>
            {
                Dalamud.Utility.Util.OpenLink(submitUrl);
            }, noSubmit)
        );

        ImGui.Unindent(CardPadLeft);
        EndCard();
    }

    private static void DrawLogoImage(ImTextureID texture, float size)
    {
        var pos      = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        float rounding = 6f.Scaled();

        drawList.AddImageRounded(texture, pos, new Vector2(pos.X + size, pos.Y + size),
            new Vector2(0, 0), new Vector2(1, 1),
            ImGui.GetColorU32(new Vector4(1, 1, 1, 1)), rounding);

        drawList.AddRect(pos, new Vector2(pos.X + size, pos.Y + size),
            ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.3f)), rounding, ImDrawFlags.None, 1.5f.Scaled());

        ImGui.Dummy(new Vector2(size, size));
        ImGui.SameLine(0, 8f.Scaled());
    }
}
