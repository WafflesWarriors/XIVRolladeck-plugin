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

    public void Draw(Venue venue)                                  => DrawInternal(venue, true);
    public void DrawTracked(Venue venue, bool isOffline = false)   => DrawInternal(venue, false, isOffline);

    private void DrawLogo(string? url, string key, bool isLive)
    {
        if (string.IsNullOrWhiteSpace(url)) return;

        var tex = _images.GetCached(key);
        if (tex is ISharedImmediateTexture shared)
        {
            var wrap = shared.GetWrapOrEmpty();
            if (wrap != null) DrawSquareImage(wrap.Handle, 42f, isLive);
            return;
        }
        _images.QueueLoad(url, key);
    }

    private void DrawSquareImage(ImTextureID texture, float size, bool isLive)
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
            borderColor = ImGui.GetColorU32(new Vector4(
                0.75f + pulse * 0.15f, 0.2f + pulse * 0.1f, 1.0f, 0.7f + pulse * 0.3f));
        }

        drawList.AddRect(pos, new Vector2(pos.X + size, pos.Y + size),
            borderColor, rounding, ImDrawFlags.None, borderThickness);

        ImGui.SetCursorScreenPos(new Vector2(pos.X + size + 8f, pos.Y + size / 2f - 8f));
    }

    private void DrawInternal(Venue venue, bool showFullActions, bool isOffline = false)
    {
        bool isLive = !isOffline;

        var logoKey   = $"venuelogo_{venue.Name}_{venue.VenueLogoUrl}";
        var bannerKey = $"venuebanner_{venue.Name}_{venue.VenueBannerUrl}";

        if (!string.IsNullOrWhiteSpace(venue.VenueBannerUrl))
            _images.QueueLoad(venue.VenueBannerUrl, bannerKey);
        if (!string.IsNullOrWhiteSpace(venue.VenueLogoUrl))
            _images.QueueLoad(venue.VenueLogoUrl, logoKey);

        // ── Banner: drawn before BeginCard so it's outside the group ──────────
        var bannerTex  = _images.GetCached(bannerKey);
        if (bannerTex == null)
            bannerTex = _images.GetFallbackBanner();
        
        var bannerInfo = DrawBanner(bannerTex, isLive);

        // ── Card body ──────────────────────────────────────────────────────────
        var cardId = $"venuecard_{venue.Name}_{venue.RawAddress}";
        BeginCard(cardId, isLive, isOffline);

        // Logo + name on the same line
        DrawLogo(venue.VenueLogoUrl, logoKey, isLive);

        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextColored(new Vector4(0.9f, 0.8f, 1f, 1f), venue.Name);
        ImGui.SetWindowFontScale(1.0f);

        ImGui.Indent(BaseCard.CardPadLeft);

        if (isOffline)
            ImGui.TextColored(new Vector4(1f, 0.1f, 0.1f, 1f), "● Offline");

        if (!string.IsNullOrEmpty(venue.DataCenter) || !string.IsNullOrEmpty(venue.World))
            ImGui.TextDisabled($"DC: {venue.DataCenter} | {venue.World}");

        ImGui.TextDisabled($"Address: {venue.RawAddress}");

        if (!isOffline && venue.DjName != null)
            ImGui.Text($"DJ: {venue.DjName}");

        if (!isOffline && _config.ShowViewerCount && venue.Dj?.ViewerCount > 0)
            ImGui.TextDisabled($"{venue.Dj.ViewerCount} viewers");

        // ── Action bar ─────────────────────────────────────────────────────────
        if (isOffline)
        {
            ImGui.Spacing();
            DrawActionBar($"offline_venue_{venue.Name}",
                (FontAwesomeIcon.ExternalLinkAlt, "Open Venue", () =>
                {
                    Dalamud.Utility.Util.OpenLink(
                        $"https://xivrolladeck.com/venue/{Slugify(venue.Name)}-{Slugify(venue.World ?? "")}");
                }),
                (FontAwesomeIcon.Star, "Untrack Venue", () => _favorites.ToggleVenue(venue))
            );
        }
        else if (showFullActions)
        {
            var tracked = _favorites.IsTracked(venue) ? "Untrack Venue" : "Track Venue";
            DrawActionBar($"venue_{venue.DjName}_{venue.RawAddress}",
                (FontAwesomeIcon.Copy, "Copy Address", () =>
                    ImGui.SetClipboardText(venue.RawAddress)),
                (FontAwesomeIcon.ArrowRight, "Go to Venue", () =>
                {
                    if (venue.Dj == null || string.IsNullOrWhiteSpace(venue.Dj.Lifestream)) return;
                    _lifestream.TryGoToVenue(venue.Dj.Lifestream);
                }),
                (FontAwesomeIcon.ExternalLinkAlt, "Open Stream", () =>
                {
                    var u = ExtractTwitchUsername(venue.Dj?.TwitchUrl);
                    if (string.IsNullOrEmpty(u)) return;
                    Dalamud.Utility.Util.OpenLink(_config.UseRolladeckWatchPage
                        ? $"https://xivrolladeck.com/?watch={u}"
                        : $"https://www.twitch.tv/{u}");
                }),
                (FontAwesomeIcon.Star, tracked, () =>
                {
                    _favorites.ToggleVenue(venue);
                    _log.Info($"{tracked} clicked for {venue.Name}");
                }),
                (FontAwesomeIcon.AddressBook, "Save", () =>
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
                })
            );
        }
        else
        {
            DrawActionBar($"tracked_venue_{venue.DjName}_{venue.RawAddress}",
                (FontAwesomeIcon.Copy, "Copy Address", () =>
                    ImGui.SetClipboardText(venue.RawAddress)),
                (FontAwesomeIcon.ArrowRight, "Go to Venue", () =>
                {
                    if (venue.Dj == null || string.IsNullOrWhiteSpace(venue.Dj.Lifestream)) return;
                    _lifestream.TryGoToVenue(venue.Dj.Lifestream);
                })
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