using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using System;
using System.Numerics;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class VenueCard : BaseCard
{
    private readonly Configuration _config;
    private readonly FavoritesManager _favorites;
    private readonly IPluginLog _log;
    private readonly IPCLifestream _lifestream;
    private readonly INotificationManager _notifications;
    private readonly ImageCacheService _images;

    public VenueCard(Configuration config, FavoritesManager favorites, IPluginLog log,
                     IPCLifestream lifestream, INotificationManager notifications, ImageCacheService images)
    {
        _config        = config;
        _favorites     = favorites;
        _log           = log;
        _lifestream    = lifestream;
        _notifications = notifications;
        _images        = images;
    }

    public void Draw(Venue venue, ViewMode viewMode = ViewMode.Card)                               => DrawInternal(venue, true, false, false, viewMode);
    public void DrawTracked(Venue venue, ViewMode viewMode = ViewMode.Card, bool isOffline = false) => DrawInternal(venue, true, isOffline, true, viewMode);

    private void DrawLogo(string? url, string key, bool isLive, bool isDjSaved, bool isSaved, bool isSavedTab)
    {
        if (string.IsNullOrWhiteSpace(url)) return;

        var tex = _images.GetCached(key);
        if (tex is ISharedImmediateTexture shared)
        {
            var wrap = shared.GetWrapOrEmpty();
            if (wrap != null) DrawSquareImage(wrap.Handle, 42f, isLive, isDjSaved, isSaved, isSavedTab);
            return;
        }
        _images.QueueLoad(url, key);
    }

    private void DrawSquareImage(ImTextureID texture, float size, bool isLive, bool isDjSaved, bool isSaved, bool isSavedTab)
    {
        var pos      = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        float rounding = 6f;

        Vector4 tint = new(1, 1, 1, 1);
        if (!isLive) { tint = new Vector4(0.33f, 0.33f, 0.33f, 1f) * 0.8f; }

        drawList.AddImageRounded(texture, pos, new Vector2(pos.X + size, pos.Y + size),
            new Vector2(0, 0), new Vector2(1, 1), ImGui.GetColorU32(tint), rounding);

        if (!isLive)
            drawList.AddRectFilled(pos, new Vector2(pos.X + size, pos.Y + size),
                ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.25f)), rounding);

        float borderThickness = 2f;
        uint  borderColor     = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.5f));

        if (isLive)
        {
            float pulse = (float)(0.5 + 0.5 * Math.Sin(ImGui.GetTime() * 3.0));
            borderThickness = 2f + pulse * 1f;
            if      (isSavedTab) borderColor = ImGui.GetColorU32(new Vector4(0.9f + pulse*0.1f, 0.2f + pulse*0.2f, 0.2f + pulse*0.2f, 0.6f + pulse*0.3f)); // red
            else if (isDjSaved)  borderColor = ImGui.GetColorU32(new Vector4(1.0f, 0.9f + pulse*0.1f, 0.2f, 0.7f + pulse*0.3f));                             // gold — saved DJ performing
            else if (isSaved)    borderColor = ImGui.GetColorU32(new Vector4(0.75f + pulse*0.15f, 0.2f + pulse*0.1f, 1.0f, 0.7f + pulse*0.3f));              // purple — saved venue, unsaved DJ
        }

        drawList.AddRect(pos, new Vector2(pos.X + size, pos.Y + size),
            borderColor, rounding, ImDrawFlags.None, borderThickness);

        ImGui.Dummy(new Vector2(size, size));
        ImGui.SameLine(0, 8f);
    }

    private void DrawInternal(Venue venue, bool showFullActions, bool isOffline = false, bool isSavedTab = false, ViewMode viewMode = ViewMode.Card)
    {
        bool isLive    = !isOffline;
        bool isSaved   = _favorites.IsTracked(venue);
        bool isDjSaved = venue.Dj != null && _favorites.IsTracked(venue.Dj);

        var logoKey   = $"venuelogo_{venue.Name}_{venue.VenueLogoUrl}";
        var bannerKey = $"venuebanner_{venue.Name}_{venue.VenueBannerUrl}";

        if (!string.IsNullOrWhiteSpace(venue.VenueBannerUrl))
            _images.QueueLoad(venue.VenueBannerUrl, bannerKey);
        if (!string.IsNullOrWhiteSpace(venue.VenueLogoUrl))
            _images.QueueLoad(venue.VenueLogoUrl, logoKey);

        // ── Banner: drawn before BeginCard so it's outside the group ──────────
        if (viewMode == ViewMode.Card)
        {
            var bannerTex = _images.GetCached(bannerKey) ?? _images.GetFallbackBanner();
            DrawBanner(bannerTex, isLive);
        }

        // ── Card body ──────────────────────────────────────────────────────────
        var cardId = $"venuecard_{venue.Name}_{venue.RawAddress}";
        BeginCard(cardId, isLive, isOffline);

        // Logo + [name ★ / viewers] header
        DrawLogo(venue.VenueLogoUrl, logoKey, isLive, isDjSaved, isSaved, isSavedTab);
        ImGui.BeginGroup();

        // Line 1: name + star (clickable → Rolladeck profile)
        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextColored(new Vector4(0.9f, 0.8f, 1f, 1f), venue.Name);
        ImGui.SetWindowFontScale(1.0f);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Open Rolladeck profile");
        if (ImGui.IsItemClicked())
            Dalamud.Utility.Util.OpenLink($"https://xivrolladeck.com/venue/{Slugify(venue.Name)}-{Slugify(venue.World ?? "")}?utm_source=plugin&utm_medium=dalamud");

        ImGui.SameLine();
        var starColor = isSaved
            ? new Vector4(1f, 0.85f, 0.2f, 1f)
            : new Vector4(1f, 1f, 1f, 0.25f);
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.PushStyleColor(ImGuiCol.Text, starColor);
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 1f, 1f, 0.08f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(1f, 1f, 0.4f, 0.15f));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(2f, 0f));
        if (ImGui.SmallButton($"{FontAwesomeIcon.Star.ToIconString()}##track_{venue.Name}_{venue.RawAddress}"))
            _favorites.ToggleVenue(venue);
        bool starHovered = ImGui.IsItemHovered();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(4);
        ImGui.PopFont();
        if (starHovered)
            ImGui.SetTooltip(isSaved ? "Untrack this Venue from your Favourites" : "Track this Venue in your Favourites");

        // Line 2: viewer count or offline status
        bool hadViewerLine = false;
        if (isOffline)
        {
            ImGui.TextColored(new Vector4(1f, 0.1f, 0.1f, 1f), "● Offline");
            hadViewerLine = true;
        }
        else if (_config.ShowViewerCount && venue.Dj?.ViewerCount > 0)
        {
            ImGui.TextDisabled($"{venue.Dj.ViewerCount} viewers");
            hadViewerLine = true;
        }

        if (!isOffline && Plugin.PartyFinderMonitor.HasListingForAddress(venue.Dj?.District, venue.Dj?.Ward, venue.Dj?.Plot))
        {
            if (hadViewerLine) ImGui.SameLine(0, 8f);
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(0.4f, 0.85f, 1f, 0.9f));
            ImGui.TextUnformatted("[PF]");
            ImGui.PopStyleColor();
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Also advertising via Party Finder");
        }

        ImGui.EndGroup();

        ImGui.Indent(BaseCard.CardPadLeft);

        if (!string.IsNullOrEmpty(venue.DataCenter) || !string.IsNullOrEmpty(venue.World))
            ImGui.TextDisabled($"DC: {venue.DataCenter} | {venue.World}");

        ImGui.TextDisabled($"Address: {venue.RawAddress}");

        if (!isOffline && venue.DjName != null)
            ImGui.Text($"DJ: {venue.DjName}");

        // ── Action bar ─────────────────────────────────────────────────────────
        if (isOffline)
        {
            ImGui.Spacing();
            DrawActionBar($"offline_venue_{venue.Name}",
                (FontAwesomeIcon.ExternalLinkAlt, "Open Venue", () =>
                {
                    Dalamud.Utility.Util.OpenLink(
                        $"https://xivrolladeck.com/venue/{Slugify(venue.Name)}-{Slugify(venue.World ?? "")}?utm_source=plugin&utm_medium=dalamud");
                })
            );
        }
        else if (showFullActions)
        {
            string? ls = _lifestream.IsAvailable() ? null : "Requires Lifestream plugin";
            DrawActionBar($"venue_{venue.DjName}_{venue.RawAddress}",
                (FontAwesomeIcon.Copy, "Copy Address", () =>
                {
                    var fullAddress = string.IsNullOrEmpty(venue.World) ? venue.RawAddress : $"{venue.World} {venue.RawAddress}";
                    ImGui.SetClipboardText(fullAddress);
                    if (_config.NotifyCopyAddress)
                        _notifications.AddNotification(new Notification { Title = "XIV Rolladeck", Content = $"Copied: {fullAddress}", Type = NotificationType.Success });
                }, null),
                (FontAwesomeIcon.ArrowRight, "Go to Venue", () =>
                {
                    if (venue.Dj == null || string.IsNullOrWhiteSpace(venue.Dj.Lifestream)) return;
                    _lifestream.TryGoToVenue(venue.Dj.Lifestream);
                }, ls),
                (FontAwesomeIcon.ExternalLinkAlt, "Watch DJ", () =>
                {
                    var u = ExtractTwitchUsername(venue.Dj?.TwitchUrl);
                    if (string.IsNullOrEmpty(u)) return;
                    Dalamud.Utility.Util.OpenLink(_config.UseRolladeckWatchPage
                        ? $"https://xivrolladeck.com/?watch={u}&utm_source=plugin&utm_medium=dalamud"
                        : $"https://www.twitch.tv/{u}?utm_source=plugin&utm_medium=dalamud");
                }, null),
                (FontAwesomeIcon.AddressBook, "Save Address", () =>
                {
                    if (!CheckEntryData(venue)) return;
                    if (!_lifestream.TryAddAddressBookEntry(
                            venue.World ?? "", venue.Dj?.District ?? "",
                            venue.Dj?.Ward?.ToString() ?? "", venue.Dj?.Plot?.ToString() ?? "",
                            false, false, venue.Name))
                        return;
                    _notifications.AddNotification(new Notification
                    {
                        Title = "XIV Rolladeck", Content = $"Created address book entry for {venue.Name}",
                        Type  = NotificationType.Success
                    });
                }, ls)
            );
        }
        else
        {
            string? ls = _lifestream.IsAvailable() ? null : "Requires Lifestream plugin";
            DrawActionBar($"tracked_venue_{venue.DjName}_{venue.RawAddress}",
                (FontAwesomeIcon.Copy, "Copy Address", () =>
                {
                    var fullAddress = string.IsNullOrEmpty(venue.World) ? venue.RawAddress : $"{venue.World} {venue.RawAddress}";
                    ImGui.SetClipboardText(fullAddress);
                    if (_config.NotifyCopyAddress)
                        _notifications.AddNotification(new Notification { Title = "XIV Rolladeck", Content = $"Copied: {fullAddress}", Type = NotificationType.Success });
                }, null),
                (FontAwesomeIcon.ArrowRight, "Go to Venue", () =>
                {
                    if (venue.Dj == null || string.IsNullOrWhiteSpace(venue.Dj.Lifestream)) return;
                    _lifestream.TryGoToVenue(venue.Dj.Lifestream);
                }, ls)
            );
        }
        ImGui.Unindent(BaseCard.CardPadLeft);
        
        EndCard();
    }

    private bool CheckEntryData(Venue venue)
    {
        if (string.IsNullOrWhiteSpace(venue.World))         { _log.Warning($"Missing world for '{venue.Name}'");    return false; }
        if (string.IsNullOrWhiteSpace(venue.Dj?.District))  { _log.Warning($"Missing district for '{venue.Name}'"); return false; }
        if (venue.Dj?.Ward == null)                          { _log.Warning($"Missing ward for '{venue.Name}'");     return false; }
        if (venue.Dj?.Plot == null)                          { _log.Warning($"Missing plot for '{venue.Name}'");     return false; }
        return true;
    }

    private static string Slugify(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return string.Empty;
        return System.Text.RegularExpressions.Regex.Replace(
            s.Trim().ToLowerInvariant().Replace(" ", "-"), "[^a-z0-9-]", "");
    }
}