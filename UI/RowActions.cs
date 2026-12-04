using System;
using System.Text.RegularExpressions;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin.Services;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.UI;

/// <summary>
/// Every row action (copy, go, watch, save, open pages, …) in one place, so the table
/// buttons and the right-click menus can never drift apart.
/// </summary>
internal sealed class RowActions
{
    private const string Utm = "utm_source=plugin&utm_medium=dalamud";

    private readonly Configuration        _config;
    private readonly FavoritesManager     _favorites;
    private readonly IPCLifestream        _lifestream;
    private readonly INotificationManager _notifications;
    private readonly IPluginLog           _log;

    public RowActions(Configuration config, FavoritesManager favorites, IPCLifestream lifestream,
                      INotificationManager notifications, IPluginLog log)
    {
        _config        = config;
        _favorites     = favorites;
        _lifestream    = lifestream;
        _notifications = notifications;
        _log           = log;
    }

    public bool   LifestreamAvailable => _lifestream.IsAvailable();
    public string? LifestreamReason   => _lifestream.IsAvailable() ? null : "Requires Lifestream plugin";

    private void Toast(string content, NotificationType type = NotificationType.Success) =>
        _notifications.AddNotification(new Notification { Title = "XIV Rolladeck", Content = content, Type = type });

    private void CopyText(string text)
    {
        ImGui.SetClipboardText(text);
        if (_config.NotifyCopyAddress) Toast($"Copied: {text}");
    }

    // ── DJ ────────────────────────────────────────────────────────────────────

    public void OpenProfile(LiveDJ dj) =>
        Dalamud.Utility.Util.OpenLink($"https://xivrolladeck.com/dj/{Ui.Slugify(dj.DjName)}?{Utm}");

    public void CopyAddress(LiveDJ dj) =>
        CopyText(string.IsNullOrEmpty(dj.World) ? (dj.Address ?? string.Empty) : $"{dj.World} {dj.Address}");

    public string? GoDisabled(LiveDJ dj) =>
        LifestreamReason ?? (string.IsNullOrWhiteSpace(dj.Lifestream) ? "No Lifestream address" : null);

    public void GoToVenue(LiveDJ dj)
    {
        if (string.IsNullOrWhiteSpace(dj.Lifestream)) return;
        _lifestream.TryGoToVenue(dj.Lifestream);
    }

    public bool HasStream(LiveDJ dj) => !string.IsNullOrEmpty(Ui.TwitchUser(dj.TwitchUrl));

    public void WatchDj(LiveDJ dj)
    {
        var u = Ui.TwitchUser(dj.TwitchUrl);
        if (string.IsNullOrEmpty(u)) return;
        Dalamud.Utility.Util.OpenLink(_config.UseRolladeckWatchPage
            ? $"https://xivrolladeck.com/?watch={u}&{Utm}"
            : $"https://www.twitch.tv/{u}?{Utm}");
    }

    /// <summary>For offline DJs: their Rolladeck profile (or Twitch when the watch page is off).</summary>
    public void OpenStream(LiveDJ dj)
    {
        var u = Ui.TwitchUser(dj.TwitchUrl);
        if (string.IsNullOrEmpty(u)) return;
        Dalamud.Utility.Util.OpenLink(_config.UseRolladeckWatchPage
            ? $"https://xivrolladeck.com/dj/{Ui.Slugify(dj.DjName)}?{Utm}"
            : $"https://www.twitch.tv/{u}?{Utm}");
    }

    public void SaveAddress(LiveDJ dj)
    {
        if (string.IsNullOrWhiteSpace(dj.World) || string.IsNullOrWhiteSpace(dj.District) ||
            dj.Ward == null || dj.Plot == null)
        {
            Toast($"Cannot create address book entry for {dj.VenueName ?? dj.DjName} — missing location data.", NotificationType.Error);
            return;
        }
        if (!_lifestream.TryAddAddressBookEntry(dj.World, dj.District, dj.Ward.ToString()!, dj.Plot.ToString()!,
                false, false, dj.VenueName))
            return;
        Toast($"Created address book entry for {dj.VenueName ?? dj.DjName}");
    }

    // ── Venue ─────────────────────────────────────────────────────────────────

    public void OpenVenuePage(Venue venue) =>
        Dalamud.Utility.Util.OpenLink(
            $"https://xivrolladeck.com/venue/{Ui.Slugify(venue.Name)}-{Ui.Slugify(venue.World ?? "")}?{Utm}");

    public void CopyAddress(Venue venue) =>
        CopyText(string.IsNullOrEmpty(venue.World) ? venue.RawAddress : $"{venue.World} {venue.RawAddress}");

    public string? GoDisabled(Venue venue) =>
        LifestreamReason ?? (string.IsNullOrWhiteSpace(venue.Dj?.Lifestream) ? "No Lifestream address" : null);

    public void GoToVenue(Venue venue)
    {
        if (venue.Dj == null || string.IsNullOrWhiteSpace(venue.Dj.Lifestream)) return;
        _lifestream.TryGoToVenue(venue.Dj.Lifestream);
    }

    public bool HasStream(Venue venue) => venue.Dj != null && HasStream(venue.Dj);

    public void WatchDj(Venue venue)
    {
        if (venue.Dj != null) WatchDj(venue.Dj);
    }

    public void SaveAddress(Venue venue)
    {
        if (string.IsNullOrWhiteSpace(venue.World))        { _log.Warning($"Missing world for '{venue.Name}'");    Toast($"Cannot save {venue.Name} — missing world.", NotificationType.Error);    return; }
        if (string.IsNullOrWhiteSpace(venue.Dj?.District)) { _log.Warning($"Missing district for '{venue.Name}'"); Toast($"Cannot save {venue.Name} — missing district.", NotificationType.Error); return; }
        if (venue.Dj?.Ward == null)                         { _log.Warning($"Missing ward for '{venue.Name}'");     Toast($"Cannot save {venue.Name} — missing ward.", NotificationType.Error);     return; }
        if (venue.Dj?.Plot == null)                         { _log.Warning($"Missing plot for '{venue.Name}'");     Toast($"Cannot save {venue.Name} — missing plot.", NotificationType.Error);     return; }

        if (!_lifestream.TryAddAddressBookEntry(venue.World, venue.Dj.District, venue.Dj.Ward.Value.ToString(),
                venue.Dj.Plot.Value.ToString(), false, false, venue.Name))
            return;
        Toast($"Created address book entry for {venue.Name}");
    }

    // ── Event ─────────────────────────────────────────────────────────────────

    public bool HasLocation(RolladeckEvent ev) =>
        ev.LocationType == "housing" && !string.IsNullOrEmpty(ev.Server) &&
        ev.Ward != null && !string.IsNullOrEmpty(ev.District);

    public void CopyAddress(RolladeckEvent ev) => CopyText($"{ev.Server} {ev.FormattedAddress}");

    public void GoToEvent(RolladeckEvent ev) =>
        _lifestream.TryExecuteCommand($"{ev.Server} {ev.District} {ev.Ward} {ev.LifestreamPlot}");

    public void OpenCurrentDj(LiveDJ dj)
    {
        var u = Ui.TwitchUser(dj.TwitchUrl);
        if (string.IsNullOrEmpty(u)) return;
        Dalamud.Utility.Util.OpenLink(_config.UseRolladeckWatchPage
            ? $"https://xivrolladeck.com/{u}"
            : $"https://www.twitch.tv/{u}");
    }

    public bool HasReminder(RolladeckEvent ev) => _config.EventReminderIds.Contains(ev.Id);

    public void ToggleReminder(RolladeckEvent ev)
    {
        if (!_config.EventReminderIds.Remove(ev.Id))
            _config.EventReminderIds.Add(ev.Id);
        _config.Save();
        if (_config.EventReminderIds.Contains(ev.Id))
            Toast($"You'll be reminded ~15 min before {ev.Name} starts.");
    }

    // ── Party Finder ──────────────────────────────────────────────────────────

    private static readonly Regex UrlRegex = new(
        @"https?://[^\s]+|[\w-]+\.(?:carrd\.co|com)[\w./-]*", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>First link found in a Party Finder description, normalised to https://, or null.</summary>
    public static string? FirstUrl(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return null;
        var m = UrlRegex.Match(description);
        if (!m.Success) return null;
        var url = m.Value.TrimEnd('.', ',', ')', ']');
        return url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : "https://" + url;
    }

    public void OpenLink(string url) => Dalamud.Utility.Util.OpenLink(url);

    public void OpenVenuePage(VenueInfo venue)
    {
        if (!string.IsNullOrWhiteSpace(venue.Slug))
            Dalamud.Utility.Util.OpenLink($"https://xivrolladeck.com/venue/{venue.Slug}?{Utm}");
    }

    public void CopyPfAddress(ParsedPFAddress a) =>
        CopyText($"{a.Server}, {a.District}, Ward {a.Ward}, Plot {a.Plot}");

    public void GoToPf(ParsedPFAddress a) => _lifestream.TryGoToVenue(a.LifestreamArg);

    public void SavePfAddress(ParsedPFAddress a, string label)
    {
        _lifestream.TryAddAddressBookEntry(
            a.Server ?? "", a.District ?? "", a.Ward?.ToString() ?? "", a.Plot?.ToString() ?? "",
            false, false, label);
        Toast($"Saved: {label}");
    }

    public void SubmitVenue(ParsedPFAddress a)
    {
        if (!a.HasAddress) return;
        var url = "https://xivrolladeck.com/?submit-venue=1" +
                  (a.Server != null ? $"&server={Uri.EscapeDataString(a.Server)}" : "") +
                  $"&district={Uri.EscapeDataString(a.District!)}" +
                  $"&ward={a.Ward}&plot={a.Plot}&{Utm}";
        Dalamud.Utility.Util.OpenLink(url);
    }
}
