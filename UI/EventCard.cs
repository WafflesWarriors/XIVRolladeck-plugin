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
using System.Collections.Generic;

namespace XIVRolladeck.UI;

public class EventCard : BaseCard
{
    private readonly Configuration        _config;
    private readonly ImageCacheService    _images;
    private readonly IPCLifestream        _lifestream;
    private readonly INotificationManager _notifications;
    private readonly IPluginLog           _log;

    public EventCard(Configuration config, ImageCacheService images, IPCLifestream lifestream,
                     INotificationManager notifications, IPluginLog log)
    {
        _config        = config;
        _images        = images;
        _lifestream    = lifestream;
        _notifications = notifications;
        _log           = log;
    }

    public void Draw(RolladeckEvent ev, IReadOnlyList<LiveDJ> liveDjs,
                     ViewMode viewMode = ViewMode.Card)
    {
        // Find any live DJ currently playing at this event
        LiveDJ? liveDj = ev.Id != null
            ? liveDjs.FirstOrDefault(dj => dj.EventId == ev.Id)
            : null;

        bool isActiveNow = ev.IsActiveNow;

        var bannerKey = $"eventbanner_{ev.Id}_{ev.BannerUrl}";
        var logoKey   = $"eventlogo_{ev.Id}_{ev.VenueLogoUrl}";

        if (!string.IsNullOrWhiteSpace(ev.BannerUrl))
            _images.QueueLoad(ev.BannerUrl!, bannerKey);
        if (!string.IsNullOrWhiteSpace(ev.VenueLogoUrl))
            _images.QueueLoad(ev.VenueLogoUrl!, logoKey);

        // ── Banner: drawn before BeginCard so it's outside the group ──────────
        // Always call DrawBanner (with fallback) so card width is primed even when
        // there is no event banner — mirrors VenueCard behaviour exactly.
        if (viewMode == ViewMode.Card)
        {
            var bannerTex = _images.GetCached(bannerKey) ?? _images.GetFallbackBanner();
            DrawBanner(bannerTex, isActiveNow);
        }

        // ── Card body ─────────────────────────────────────────────────────────
        var cardId = $"eventcard_{ev.Id}";
        BeginCard(cardId, isActiveNow, false);

        // Logo + name row
        DrawLogo(ev.VenueLogoUrl, logoKey, isActiveNow);
        ImGui.BeginGroup();

        // Event name (clickable → Rolladeck)
        ImGui.SetWindowFontScale(1.15f);
        ImGui.TextColored(new Vector4(0.9f, 0.8f, 1f, 1f), ev.Name);
        ImGui.SetWindowFontScale(1.0f);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Open on Rolladeck");
        if (ImGui.IsItemClicked())
            Dalamud.Utility.Util.OpenLink("https://xivrolladeck.com");

        // Badges — pushed right on same line as name
        if (ev.IsOfficial || ev.IsFeatured || ev.IsCharity)
        {
            var badges = new List<(string Text, Vector4 Color)>();
            if (ev.IsOfficial) badges.Add(("[Official]", new Vector4(0.3f, 0.7f, 1f,   1f)));
            if (ev.IsFeatured) badges.Add(("[Featured]", new Vector4(1f,   0.85f, 0.2f, 1f)));
            if (ev.IsCharity)  badges.Add(("[Charity]",  new Vector4(0.4f, 1f,   0.5f, 1f)));

            float totalW = badges.Sum(b => ImGui.CalcTextSize(b.Text).X + 4f.Scaled());
            float rightX = ImGui.GetContentRegionMax().X - totalW * 2f;

            ImGui.SameLine(rightX);
            foreach (var (text, color) in badges)
            {
                ImGui.TextColored(color, text);
                ImGui.SameLine(0, 4f.Scaled());
            }
            ImGui.NewLine();
        }

        // Status / time
        if (isActiveNow)
        {
            ImGui.TextColored(new Vector4(0.4f, 1f, 0.5f, 1f), "● Happening Now");
        }
        else if (ev.IsLaterToday)
        {
            if (DateTime.TryParse(ev.StartDate, out var start))
                ImGui.TextDisabled($"Starts at {start.ToLocalTime():h:mm tt}");
            else
                ImGui.TextDisabled("Later Today");
        }
        else
        {
            if (DateTime.TryParse(ev.StartDate, out var start))
                ImGui.TextDisabled($"Starts {start.ToLocalTime():ddd h:mm tt}");
        }

        ImGui.EndGroup();

        ImGui.Indent(BaseCard.CardPadLeft);

        // Venue name
        if (!string.IsNullOrEmpty(ev.VenueName))
            ImGui.TextDisabled($"Venue: {ev.VenueName}");

        // Location
        var addr = ev.FormattedAddress;
        if (!string.IsNullOrEmpty(addr))
            ImGui.TextDisabled($"Address: {addr}");

        if (!string.IsNullOrEmpty(ev.DataCenter) || !string.IsNullOrEmpty(ev.Server))
            ImGui.TextDisabled($"DC: {ev.DataCenter} | {ev.Server}");

        // Lineup — show up to 4 names, green if live during their timeslot
        if (ev.Lineup.Count > 0)
        {
            const int maxShown  = 4;
            var liveDjIds   = liveDjs.Select(d => d.DjId).Where(id => id != null).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var liveDjNames = liveDjs.Select(d => d.DjName).ToHashSet(StringComparer.OrdinalIgnoreCase);

            ImGui.TextDisabled("Lineup: ");
            ImGui.SameLine(0, 0);

            var shown = ev.Lineup.Take(maxShown).ToList();
            for (int i = 0; i < shown.Count; i++)
            {
                var entry = shown[i];
                bool isLive = false;
                if (entry.DjId != null && liveDjIds.Contains(entry.DjId))
                    isLive = IsLiveDuringSlot(entry, liveDjs);
                else if (liveDjNames.Contains(entry.DjName))
                    isLive = IsLiveDuringSlot(entry, liveDjs);

                string suffix = i < shown.Count - 1 ? ", " : "";

                if (isLive)
                    ImGui.TextColored(new Vector4(0.4f, 1f, 0.5f, 1f), entry.DjName + suffix);
                else
                    ImGui.TextDisabled(entry.DjName + suffix);

                if (i < shown.Count - 1) ImGui.SameLine(0, 0);
            }

            if (ev.Lineup.Count > maxShown)
            {
                ImGui.SameLine(0, 0);
                ImGui.TextDisabled($" +{ev.Lineup.Count - maxShown} more");
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(string.Join(", ", ev.Lineup.Select(l => l.DjName)));
            }
        }

        // ── Action bar ────────────────────────────────────────────────────────
        ImGui.Spacing();

        string? ls = _lifestream.IsAvailable() ? null : "Requires Lifestream plugin";

        bool hasLocation = ev.LocationType == "housing" &&
                           !string.IsNullOrEmpty(ev.Server) &&
                           ev.Ward    != null &&
                           !string.IsNullOrEmpty(ev.District);   // plot optional: events can cover a whole division

        bool hasDj = liveDj != null;

        var actions = new List<(FontAwesomeIcon, string, Action, string?)>();

        if (hasLocation)
        {
            actions.Add((FontAwesomeIcon.Copy, "Copy Address", () =>
            {
                var full = $"{ev.Server} {ev.FormattedAddress}";
                ImGui.SetClipboardText(full);
                if (_config.NotifyCopyAddress)
                    _notifications.AddNotification(new Notification
                        { Title = "XIV Rolladeck", Content = $"Copied: {full}", Type = NotificationType.Success });
            }, null));

            var lifestreamCmd = $"{ev.Server} {ev.District} {ev.Ward} {ev.LifestreamPlot}";
            actions.Add((FontAwesomeIcon.ArrowRight, "Go to Event", () =>
            {
                _lifestream.TryExecuteCommand(lifestreamCmd);
            }, ls));
        }

        if (hasDj)
        {
            var capturedDj = liveDj;
            actions.Add((FontAwesomeIcon.ExternalLinkAlt, "Open Current DJ", () =>
            {
                var u = ExtractTwitchUsername(capturedDj?.TwitchUrl);
                if (string.IsNullOrEmpty(u)) return;
                Dalamud.Utility.Util.OpenLink(_config.UseRolladeckWatchPage
                    ? $"https://xivrolladeck.com/{u}"
                    : $"https://www.twitch.tv/{u}");
            }, null));
        }

        // Reminder bell — only for events that haven't started yet
        if (!isActiveNow && !string.IsNullOrEmpty(ev.Id) &&
            DateTime.TryParse(ev.StartDate, out var evStart) && evStart.ToUniversalTime() > DateTime.UtcNow)
        {
            bool reminded = _config.EventReminderIds.Contains(ev.Id);
            actions.Add((reminded ? FontAwesomeIcon.BellSlash : FontAwesomeIcon.Bell,
                reminded ? "Cancel Reminder" : "Remind Me", () =>
            {
                if (!_config.EventReminderIds.Remove(ev.Id))
                    _config.EventReminderIds.Add(ev.Id);
                _config.Save();
                if (_config.EventReminderIds.Contains(ev.Id))
                    _notifications.AddNotification(new Notification
                    {
                        Title   = "XIV Rolladeck",
                        Content = $"You'll be reminded ~15 min before {ev.Name} starts.",
                        Type    = NotificationType.Success,
                    });
            }, null));
        }

        if (actions.Count > 0)
            DrawActionBar($"event_{ev.Id}", actions.ToArray());
        else
            ImGui.Spacing();

        ImGui.Unindent(BaseCard.CardPadLeft);
        EndCard();
    }

    // ── Logo ─────────────────────────────────────────────────────────────────

    private void DrawLogo(string? url, string key, bool isLive)
    {
        if (string.IsNullOrWhiteSpace(url)) return;

        var tex = _images.GetCached(key);
        if (tex is ISharedImmediateTexture shared)
        {
            var wrap = shared.GetWrapOrEmpty();
            if (wrap != null) DrawSquareLogo(wrap.Handle, 42f.Scaled(), isLive);
            return;
        }
        _images.QueueLoad(url, key);
    }

    private void DrawSquareLogo(ImTextureID texture, float size, bool isLive)
    {
        var pos      = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();
        float rounding = 6f.Scaled();

        Vector4 tint = isLive ? new(1, 1, 1, 1) : new Vector4(0.33f, 0.33f, 0.33f, 1f) * 0.8f;
        drawList.AddImageRounded(texture, pos, new Vector2(pos.X + size, pos.Y + size),
            new Vector2(0, 0), new Vector2(1, 1), ImGui.GetColorU32(tint), rounding);

        if (!isLive)
            drawList.AddRectFilled(pos, new Vector2(pos.X + size, pos.Y + size),
                ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.25f)), rounding);

        float borderThickness = 2f.Scaled();
        uint  borderColor;

        if (isLive)
        {
            float pulse = (float)(0.5 + 0.5 * Math.Sin(ImGui.GetTime() * 3.0));
            borderThickness = (2f + pulse * 1f).Scaled();
            // Teal/cyan pulse for events
            borderColor = ImGui.GetColorU32(new Vector4(0.2f + pulse * 0.1f, 0.85f + pulse * 0.1f, 0.9f, 0.7f + pulse * 0.3f));
        }
        else
        {
            borderColor = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.5f));
        }

        drawList.AddRect(pos, new Vector2(pos.X + size, pos.Y + size),
            borderColor, rounding, ImDrawFlags.None, borderThickness);

        ImGui.Dummy(new Vector2(size, size));
        ImGui.SameLine(0, 8f.Scaled());
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static bool IsLiveDuringSlot(EventLineupEntry entry, IReadOnlyList<LiveDJ> liveDjs)
    {
        var match = liveDjs.FirstOrDefault(d =>
            (entry.DjId != null && d.DjId != null &&
             string.Equals(d.DjId.Replace("dj-", ""), entry.DjId.Replace("dj-", ""), StringComparison.OrdinalIgnoreCase))
            || string.Equals(d.DjName, entry.DjName, StringComparison.OrdinalIgnoreCase));

        if (match == null) return false;
        if (string.IsNullOrWhiteSpace(entry.TimeSlot)) return true;

        var parts = entry.TimeSlot.Split(new[] { '–', '-' }, 2, StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return false;

        if (DateTime.TryParse(parts[0], out var slotStart) &&
            DateTime.TryParse(parts[1], out var slotEnd))
        {
            var now = DateTime.Now;
            slotStart = DateTime.Today.Add(slotStart.TimeOfDay);
            slotEnd   = DateTime.Today.Add(slotEnd.TimeOfDay);
            if (slotEnd < slotStart) slotEnd = slotEnd.AddDays(1);
            return now >= slotStart && now <= slotEnd;
        }

        return false;
    }
}