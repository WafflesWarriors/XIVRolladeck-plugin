using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using System;
using System.Linq;
using System.Numerics;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

public class DJCard : BaseCard
{
    private readonly Configuration _config;
    private readonly FavoritesManager _favorites;
    private readonly ImageCacheService _images;
    private readonly RefreshController _refresh;
    private readonly IPluginLog _log;
    private readonly IPCLifestream _lifestream;
    private readonly INotificationManager _notifications;

    public DJCard(Configuration config, FavoritesManager favorites, ImageCacheService images,
                  RefreshController refresh, IPluginLog log, IPCLifestream lifestream,
                  INotificationManager notifications)
    {
        _config        = config;
        _favorites     = favorites;
        _images        = images;
        _refresh       = refresh;
        _log           = log;
        _lifestream    = lifestream;
        _notifications = notifications;
    }

    // Queues avatar load and draws it at the current cursor position if ready.
    // Always participates in ImGui layout (cursor advances past the image).
    private void DrawAvatar(string? url, string key, bool isLive, bool isSaved,
                            bool isSavedVenue, bool isSavedTab)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;

        var tex = _images.GetCached(key);
        if (tex is ISharedImmediateTexture shared)
        {
            var wrap = shared.GetWrapOrEmpty();
            if (wrap != null)
                DrawCircularImage(wrap.Handle, 42f.Scaled(), isLive, isSaved, isSavedVenue, isSavedTab);
            return;
        }

        _images.QueueLoad(url, key);
    }

    private void DrawCircularImage(ImTextureID texture, float size, bool isLive, bool isSaved,
                                   bool isSavedVenue, bool isSavedTab)
    {
        var pos      = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        float radius = size / 2f;

        Vector4 tint = new(1, 1, 1, 1);
        if (!isLive) { tint = new Vector4(0.33f, 0.33f, 0.33f, 1f) * 0.8f; }

        drawList.AddImageRounded(
            texture, pos, new Vector2(pos.X + size, pos.Y + size),
            new Vector2(0, 0), new Vector2(1, 1),
            ImGui.GetColorU32(tint), radius);

        if (!isLive)
            drawList.AddRectFilled(pos, new Vector2(pos.X + size, pos.Y + size),
                ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.25f)), radius);

        float borderThickness = 2f.Scaled();
        uint  borderColor     = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.5f));

        if (isLive)
        {
            float pulse = (float)(0.5 + 0.5 * Math.Sin(ImGui.GetTime() * 3.0));
            borderThickness = (2f + pulse * 1f).Scaled();
            if      (isSavedTab)   borderColor = ImGui.GetColorU32(new Vector4(0.9f + pulse*0.1f, 0.2f + pulse*0.2f, 0.2f + pulse*0.2f, 0.6f + pulse*0.3f));
            else if (isSaved)      borderColor = ImGui.GetColorU32(new Vector4(1.0f, 0.9f + pulse*0.1f, 0.2f, 0.7f + pulse*0.3f));
            else if (isSavedVenue) borderColor = ImGui.GetColorU32(new Vector4(0.75f + pulse*0.15f, 0.2f + pulse*0.1f, 1.0f, 0.7f + pulse*0.3f));
        }

        drawList.AddCircle(new Vector2(pos.X + radius, pos.Y + radius),
            radius, borderColor, 64, borderThickness);

        ImGui.Dummy(new Vector2(size, size));
        ImGui.SameLine(0, 8f.Scaled());
    }

    public void Draw(LiveDJ dj, ViewMode viewMode = ViewMode.Card)                               => DrawInternal(dj, true, false, false, viewMode);
    public void DrawTracked(LiveDJ dj, ViewMode viewMode = ViewMode.Card, bool isOffline = false) => DrawInternal(dj, true, isOffline, true, viewMode);

    private void DrawInternal(LiveDJ dj, bool showFullActions, bool isOffline, bool isSavedTab, ViewMode viewMode = ViewMode.Card)
    {
        // Check liveness against the unfiltered set — CurrentDJs is display-filtered,
        // which made saved DJs on a filtered-out DC render as offline.
        bool isLive       = !isOffline && _refresh.LiveDjNames.Contains(dj.DjName);
        bool isSaved      = _favorites.IsTracked(dj);
        bool isSavedVenue = _favorites.IsVenueTrackedForDj(dj);

        if (viewMode == ViewMode.Compact)
        {
            DrawCompactRow(dj, isLive, isSaved, isOffline);
            return;
        }

        var avatarKey = $"avatar_{dj.DjName}_{dj.AvatarSmall}";
        var bannerKey = $"djbanner_{dj.DjName}_{dj.DjBannerUrl}";

        if (!string.IsNullOrWhiteSpace(dj.DjBannerUrl))
            _images.QueueLoad(dj.DjBannerUrl, bannerKey);
        if (!string.IsNullOrWhiteSpace(dj.AvatarSmall))
            _images.QueueLoad(dj.AvatarSmall, avatarKey);

        // ── Banner: drawn before BeginCard so it's outside the group ──────────
        var bannerTex = _images.GetCached(bannerKey);
        DrawBanner(bannerTex, isLive);

        // ── Card body ──────────────────────────────────────────────────────────
        if (isOffline)
        {
            ImGui.PushStyleColor(ImGuiCol.Text,   new Vector4(1f, 1f, 1f, 0.7f));
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.18f, 0.18f, 0.22f, 1f));
        }

        var cardId = $"djcard_{dj.DjName}_{dj.Address}";
        BeginCard(cardId, isLive, isOffline);

        // Avatar + [name ★ / viewers] header
        DrawAvatar(dj.AvatarSmall, avatarKey, isLive, isSaved, isSavedVenue, isSavedTab);

        ImGui.BeginGroup();

        // Line 1: name (click → profile, right-click → context menu) + star
        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextUnformatted(dj.DjName);
        ImGui.SetWindowFontScale(1.0f);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Open Rolladeck profile\nRight-click for more options");
        if (ImGui.IsItemClicked()) OpenProfile(dj);
        DrawContextMenu(dj, isLive: !isOffline, isSaved);

        ImGui.SameLine();
        DrawStar(dj, isSaved);

        // Line 2: viewer count or offline status
        if (isOffline)
            ImGui.TextColored(new Vector4(1f, 0.1f, 0.1f, 1f), "● Offline");
        else if (_config.ShowViewerCount && dj.ViewerCount > 0)
            ImGui.TextDisabled($"{dj.ViewerCount} viewers");

        ImGui.EndGroup();

        ImGui.Indent(BaseCard.CardPadLeft);

        if (!string.IsNullOrEmpty(dj.DataCenter) && !string.IsNullOrEmpty(dj.World))
            ImGui.TextDisabled($"DC: {dj.DataCenter} | {dj.World}");

        if (!string.IsNullOrEmpty(dj.Address))
            ImGui.TextDisabled($"Address: {dj.Address}");

        // Always render venue row — empty spacing reserves height so buttons align in 2-col layout
        if (!string.IsNullOrEmpty(dj.VenueName))
            ImGui.TextDisabled($"Venue: {dj.VenueName}");
        else
            ImGui.Spacing();

        if (!string.IsNullOrEmpty(dj.StreamTitle))
        {
            // Full card interior minus the right inner padding; the 0.72f cap this
            // replaced was only needed when cards grew to fit their content.
            float maxWidth = ImGui.GetContentRegionAvail().X - 16f.Scaled();
            string display = TruncateWithEllipsis($"Title: {dj.StreamTitle}", maxWidth);
            ImGui.TextDisabled(display);
            if (display.EndsWith("...") && ImGui.IsItemHovered())
                ImGui.SetTooltip(dj.StreamTitle);
        }

        // ── Action bar ─────────────────────────────────────────────────────────
        if (isOffline)
        {
            ImGui.Spacing();
            DrawActionBar($"offline_dj_{dj.DjName}",
                (FontAwesomeIcon.ExternalLinkAlt, "Open Stream", () => OpenStream(dj))
            );
        }
        else if (showFullActions)
        {
            string? ls = _lifestream.IsAvailable() ? null : "Requires Lifestream plugin";
            DrawActionBar($"dj_{dj.DjName}_{dj.Address}",
                (FontAwesomeIcon.Copy,            "Copy Address", () => CopyAddress(dj), null),
                (FontAwesomeIcon.ArrowRight,      "Go to Venue",  () => GoToVenue(dj),   ls),
                (FontAwesomeIcon.ExternalLinkAlt, "Watch DJ",     () => WatchDj(dj),     null),
                (FontAwesomeIcon.AddressBook,     "Save Address", () => SaveAddress(dj), ls)
            );
        }
        else
        {
            string? ls = _lifestream.IsAvailable() ? null : "Requires Lifestream plugin";
            DrawActionBar($"tracked_dj_{dj.DjName}_{dj.Address}",
                (FontAwesomeIcon.Copy,       "Copy Address", () => CopyAddress(dj), null),
                (FontAwesomeIcon.ArrowRight, "Go to Venue",  () => GoToVenue(dj),   ls)
            );
        }
        ImGui.Unindent(BaseCard.CardPadLeft);
        EndCard();

        if (isOffline)
            ImGui.PopStyleColor(2);
    }

    // ── Compact mode: one row per DJ ─────────────────────────────────────────

    private void DrawCompactRow(LiveDJ dj, bool isLive, bool isSaved, bool isOffline)
    {
        if (isOffline)
        {
            ImGui.PushStyleColor(ImGuiCol.Text,   new Vector4(1f, 1f, 1f, 0.7f));
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.18f, 0.18f, 0.22f, 1f));
        }

        BeginCard($"djrow_{dj.DjName}_{dj.Address}", isLive, isOffline);

        float h  = ImGui.GetFrameHeight();
        float sp = 4f.Scaled();

        // Right block: [viewers] [icon buttons]
        int    iconCount = isOffline ? 1 : 3;
        string viewers   = !isOffline && _config.ShowViewerCount && dj.ViewerCount > 0 ? dj.ViewerCount.ToString() : "";
        float  viewersW  = viewers.Length > 0 ? ImGui.CalcTextSize(viewers).X + sp * 2f : 0f;
        float  rightW    = iconCount * h + (iconCount - 1) * sp + viewersW + CardPadLeft;
        float  rightX    = ImGui.GetContentRegionMax().X - rightW;

        // Status dot
        ImGui.AlignTextToFramePadding();
        var dot = isOffline ? new Vector4(1f, 0.25f, 0.25f, 1f)
                : isLive    ? new Vector4(0.35f, 1f, 0.5f, 1f)
                            : new Vector4(1f, 1f, 1f, 0.35f);
        ImGui.TextColored(dot, "●");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(isOffline ? "Offline" : "Live");
        ImGui.SameLine(0, 6f.Scaled());

        // Name (click → profile, right-click → context menu) + star
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(dj.DjName);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Open Rolladeck profile\nRight-click for more options");
        if (ImGui.IsItemClicked()) OpenProfile(dj);
        DrawContextMenu(dj, isLive: !isOffline, isSaved);

        ImGui.SameLine(0, 2f.Scaled());
        DrawStar(dj, isSaved, "_row");

        // Venue, truncated to the space left of the button block
        if (!string.IsNullOrEmpty(dj.VenueName))
        {
            ImGui.SameLine(0, 6f.Scaled());
            float maxW = rightX - ImGui.GetCursorPosX() - sp;
            if (maxW > 20f.Scaled())
            {
                ImGui.AlignTextToFramePadding();
                string display = TruncateWithEllipsis($"· {dj.VenueName}", maxW);
                ImGui.TextDisabled(display);
                if (display.EndsWith("...") && ImGui.IsItemHovered())
                    ImGui.SetTooltip(dj.VenueName);
            }
        }

        // Right-aligned block
        ImGui.SameLine();
        ImGui.SetCursorPosX(rightX);

        if (viewers.Length > 0)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(viewers);
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{dj.ViewerCount} viewers");
            ImGui.SameLine(0, sp);
        }

        if (isOffline)
        {
            if (IconButton(FontAwesomeIcon.ExternalLinkAlt, $"row_open_{dj.DjName}", "Open Stream"))
                OpenStream(dj);
        }
        else
        {
            string? ls = _lifestream.IsAvailable() ? null : "Requires Lifestream plugin";
            if (IconButton(FontAwesomeIcon.Copy, $"row_copy_{dj.DjName}_{dj.Address}", "Copy Address"))
                CopyAddress(dj);
            ImGui.SameLine(0, sp);
            if (IconButton(FontAwesomeIcon.ArrowRight, $"row_go_{dj.DjName}_{dj.Address}", "Go to Venue",
                    string.IsNullOrWhiteSpace(dj.Lifestream) ? "No Lifestream address" : ls))
                GoToVenue(dj);
            ImGui.SameLine(0, sp);
            if (IconButton(FontAwesomeIcon.ExternalLinkAlt, $"row_watch_{dj.DjName}", "Watch DJ"))
                WatchDj(dj);
        }

        EndCard();

        if (isOffline)
            ImGui.PopStyleColor(2);
    }

    // ── Shared pieces ─────────────────────────────────────────────────────────

    private void DrawStar(LiveDJ dj, bool isSaved, string idSuffix = "")
    {
        var starColor = isSaved
            ? new Vector4(1f, 0.85f, 0.2f, 1f)
            : new Vector4(1f, 1f, 1f, 0.25f);
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.PushStyleColor(ImGuiCol.Text, starColor);
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(1f, 1f, 1f, 0.08f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(1f, 1f, 0.4f, 0.15f));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(2f.Scaled(), 0f));
        if (ImGui.SmallButton($"{FontAwesomeIcon.Star.ToIconString()}##track_{dj.DjName}{idSuffix}"))
            _favorites.ToggleDj(dj);
        bool starHovered = ImGui.IsItemHovered();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(4);
        ImGui.PopFont();
        if (starHovered)
            ImGui.SetTooltip(isSaved ? "Untrack this DJ from your Favourites" : "Track this DJ in your Favourites");
    }

    private void DrawContextMenu(LiveDJ dj, bool isLive, bool isSaved)
    {
        var ctxId = $"djctx_{dj.DjName}_{dj.Address}";
        if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            ImGui.OpenPopup(ctxId);
        if (!ImGui.BeginPopup(ctxId)) return;

        ImGui.TextDisabled(dj.DjName);
        ImGui.Separator();

        bool lsAvail = _lifestream.IsAvailable();
        if (isLive)
        {
            if (ImGui.MenuItem("Copy Address")) CopyAddress(dj);
            if (ImGui.MenuItem("Go to Venue", "", false, lsAvail && !string.IsNullOrWhiteSpace(dj.Lifestream))) GoToVenue(dj);
            if (ImGui.MenuItem("Save Address", "", false, lsAvail)) SaveAddress(dj);
            if (ImGui.MenuItem("Watch DJ")) WatchDj(dj);
        }
        else
        {
            if (ImGui.MenuItem("Open Stream")) OpenStream(dj);
        }
        if (ImGui.MenuItem("Open Rolladeck Profile")) OpenProfile(dj);
        ImGui.Separator();
        if (ImGui.MenuItem(isSaved ? "Untrack DJ" : "Track DJ")) _favorites.ToggleDj(dj);

        ImGui.EndPopup();
    }

    // ── Actions ───────────────────────────────────────────────────────────────

    private void CopyAddress(LiveDJ dj)
    {
        var fullAddress = string.IsNullOrEmpty(dj.World) ? (dj.Address ?? string.Empty) : $"{dj.World} {dj.Address}";
        ImGui.SetClipboardText(fullAddress);
        if (_config.NotifyCopyAddress)
            _notifications.AddNotification(new Notification { Title = "XIV Rolladeck", Content = $"Copied: {fullAddress}", Type = NotificationType.Success });
    }

    private void GoToVenue(LiveDJ dj)
    {
        if (string.IsNullOrWhiteSpace(dj.Lifestream)) return;
        _lifestream.TryGoToVenue(dj.Lifestream);
    }

    private void WatchDj(LiveDJ dj)
    {
        var u = ExtractTwitchUsername(dj.TwitchUrl);
        if (string.IsNullOrEmpty(u)) return;
        Dalamud.Utility.Util.OpenLink(_config.UseRolladeckWatchPage
            ? $"https://xivrolladeck.com/?watch={u}&utm_source=plugin&utm_medium=dalamud"
            : $"https://www.twitch.tv/{u}?utm_source=plugin&utm_medium=dalamud");
    }

    private void OpenStream(LiveDJ dj)
    {
        var u = ExtractTwitchUsername(dj.TwitchUrl);
        if (string.IsNullOrEmpty(u)) return;
        Dalamud.Utility.Util.OpenLink(_config.UseRolladeckWatchPage
            ? $"https://xivrolladeck.com/dj/{Slugify(dj.DjName)}?utm_source=plugin&utm_medium=dalamud"
            : $"https://www.twitch.tv/{u}?utm_source=plugin&utm_medium=dalamud");
    }

    private static void OpenProfile(LiveDJ dj) =>
        Dalamud.Utility.Util.OpenLink($"https://xivrolladeck.com/dj/{Slugify(dj.DjName)}?utm_source=plugin&utm_medium=dalamud");

    private void SaveAddress(LiveDJ dj)
    {
        if (!CheckEntryData(dj)) return;
        if (!_lifestream.TryAddAddressBookEntry(
                dj.World ?? "", dj.District ?? "",
                dj.Ward?.ToString() ?? "", dj.Plot?.ToString() ?? "",
                false, false, dj.VenueName))
            return;
        _notifications.AddNotification(new Notification
        {
            Title = "XIV Rolladeck",
            Content = $"Created address book entry for {dj.VenueName ?? dj.DjName}",
            Type = NotificationType.Success
        });
    }

    private bool CheckEntryData(LiveDJ dj)
    {
        if (string.IsNullOrWhiteSpace(dj.World) || string.IsNullOrWhiteSpace(dj.District) ||
            dj.Ward == null || dj.Plot == null)
        {
            _notifications.AddNotification(new Notification
            {
                Title   = "XIV Rolladeck",
                Content = $"Cannot create address book entry for {dj.VenueName ?? dj.DjName} — missing location data.",
                Type    = NotificationType.Error
            });
            return false;
        }
        return true;
    }

    private static string Slugify(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return string.Empty;
        return System.Text.RegularExpressions.Regex.Replace(
            s.Trim().ToLowerInvariant().Replace(" ", "-"), "[^a-z0-9-]", "");
    }
}
