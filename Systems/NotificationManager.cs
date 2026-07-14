using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using XIVRolladeck.Types;
using DalamudNotificationManager = Dalamud.Plugin.Services.INotificationManager;

namespace XIVRolladeck.Systems;

public sealed class NotificationManager
{
    private readonly DalamudNotificationManager _notifications;
    private readonly FavoritesManager _favorites;
    private readonly IPluginLog _log;

    private readonly HashSet<string> _liveTrackedDjKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _liveTrackedVenueKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _liveNotificationKeys = new(StringComparer.OrdinalIgnoreCase);

    public NotificationManager(DalamudNotificationManager notifications, FavoritesManager favorites, IPluginLog log)
    {
        _notifications = notifications;
        _favorites = favorites;
        _log = log;
    }

    public void ProcessLiveState(IReadOnlyList<LiveDJ> liveDjs, IReadOnlyList<Venue> liveVenues)
    {
        var currentTrackedDjKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var currentTrackedVenueKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var currentNotificationKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool debug = _favorites.Config.DebugNotifications;

        // Debug logging to verify the live state processing
        if (debug)
        {
            _log.Info("=== Notification Debug Tick ===");
            _log.Info($"Live DJs: {liveDjs.Count}, Live Venues: {liveVenues.Count}");
        }

        foreach (var dj in liveDjs)
        {
            var key = _favorites.GetDjKey(dj);
            bool isTracked = _favorites.IsTracked(dj);

            if (debug)
                _log.Info($"DJ Check: {dj.DjName} | Key={key} | Tracked={isTracked}");

            if (!isTracked)
                continue;

            currentTrackedDjKeys.Add(key);

            var notificationKey = GetLiveNotificationKey(dj);
            currentNotificationKeys.Add(notificationKey);

            bool shouldNotify =
                !_liveTrackedDjKeys.Contains(key) &&
                !_liveNotificationKeys.Contains(notificationKey);

            if (debug)
                _log.Info($"DJ NotificationKey={notificationKey} | ShouldNotify={shouldNotify}");

            if (shouldNotify && _favorites.Config.NotifyDjLive)
                NotifyTrackedDjLive(dj);
        }

        foreach (var venue in liveVenues)
        {
            var key = _favorites.GetVenueKey(venue);
            bool isTracked = _favorites.IsTracked(venue);

            if (debug)
                _log.Info($"Venue Check: {venue.Name} | Key={key} | Tracked={isTracked}");

            if (!isTracked)
                continue;

            currentTrackedVenueKeys.Add(key);

            var notificationKey = GetLiveNotificationKey(venue);
            currentNotificationKeys.Add(notificationKey);

            bool shouldNotify =
                !_liveTrackedVenueKeys.Contains(key) &&
                !_liveNotificationKeys.Contains(notificationKey);

            if (debug)
                _log.Info($"Venue NotificationKey={notificationKey} | ShouldNotify={shouldNotify}");

            if (shouldNotify && _favorites.Config.NotifyVenueLive)
                NotifyTrackedVenueLive(venue);
        }

        _liveTrackedDjKeys.Clear();
        _liveTrackedDjKeys.UnionWith(currentTrackedDjKeys);

        _liveTrackedVenueKeys.Clear();
        _liveTrackedVenueKeys.UnionWith(currentTrackedVenueKeys);

        _liveNotificationKeys.Clear();
        _liveNotificationKeys.UnionWith(currentNotificationKeys);
    }

    private void NotifyTrackedDjLive(LiveDJ dj)
    {
        var where = string.IsNullOrWhiteSpace(dj.VenueName) ? "an unnamed venue" : dj.VenueName.Trim();

        _log.Info($"[Notification] DJ Live: {dj.DjName} at {where}");

        _notifications.AddNotification(new Notification
        {
            Title = "XIV Rolladeck",
            Content = $"{dj.DjName} is now live at {where}.",
            Type = NotificationType.Info
        });
    }

    private void NotifyTrackedVenueLive(Venue venue)
    {
        _log.Info($"[Notification] Venue Live: {venue.Name}");

        _notifications.AddNotification(new Notification
        {
            Title = "XIV Rolladeck",
            Content = $"{venue.Name} is now live.",
            Type = NotificationType.Info
        });
    }

    private string GetLiveNotificationKey(LiveDJ dj)
    {
        return $"live:{Normalize(dj.World)}|{Normalize(dj.VenueName)}|{Normalize(dj.Address)}";
    }

    private string GetLiveNotificationKey(Venue venue)
    {
        return $"live:{Normalize(venue.World)}|{Normalize(venue.Name)}|{Normalize(venue.RawAddress)}";
    }

    private static string Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }

    // ── Event reminders ─────────────────────────────────────────────────────

    private static readonly TimeSpan EventReminderLead = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Fires reminder toasts for events the user opted into (bell on the event card).
    /// Called on a throttled framework tick so reminders fire between data refreshes
    /// too. Each reminder fires once and is then removed from the config.
    /// </summary>
    public void TickEventReminders(IReadOnlyList<RolladeckEvent> events)
    {
        var config = _favorites.Config;
        if (config.EventReminderIds.Count == 0) return;

        bool changed = false;
        foreach (var id in config.EventReminderIds.ToList())
        {
            var ev = events.FirstOrDefault(e => e.Id == id);
            if (ev == null)
            {
                // Event left the feed (ended/removed) — drop the reminder. Only prune
                // when we actually have event data, so an API hiccup doesn't wipe them.
                if (events.Count > 0)
                {
                    config.EventReminderIds.Remove(id);
                    changed = true;
                }
                continue;
            }

            if (!DateTime.TryParse(ev.StartDate, out var start)) continue;
            var untilStart = start.ToUniversalTime() - DateTime.UtcNow;
            if (untilStart > EventReminderLead) continue;

            var when = untilStart.TotalMinutes >= 1  ? $"starts in {(int)Math.Ceiling(untilStart.TotalMinutes)} min"
                     : untilStart.TotalMinutes >= -5 ? "is starting now"
                                                     : "has started";
            var at = string.IsNullOrWhiteSpace(ev.VenueName) ? "" : $" at {ev.VenueName!.Trim()}";

            _log.Info($"[Notification] Event reminder: {ev.Name} {when}");
            _notifications.AddNotification(new Notification
            {
                Title           = "XIV Rolladeck — Event Reminder",
                Content         = $"{ev.Name} {when}{at}.",
                Type            = NotificationType.Info,
                InitialDuration = TimeSpan.FromSeconds(15),
            });

            config.EventReminderIds.Remove(id);
            changed = true;
        }

        if (changed) config.Save();
    }

    public void SendTestNotification()
    {
        _log.Info("[Debug] Sending test notification through NotificationManager.");

        _notifications.AddNotification(new Notification
        {
            Title = "XIV Rolladeck (Test)",
            Content = "This is a test notification from NotificationManager.",
            Type = NotificationType.Info
        });
    }

    public void DebugSimulateDjLive()
    {
        var fakeDj = new LiveDJ
        {
            DjName = "TestDJ",
            VenueName = "Test Venue",
            World = "Gilgamesh",
            DataCenter = "Aether",
            Address = "Mist 1-1",
            ViewerCount = 42
        };

        _log.Info("[Debug] Simulating DJ live via NotificationManager.DebugSimulateDjLive");

        NotifyTrackedDjLive(fakeDj);
    }

    public void DebugSimulateVenueLive()
    {
        var fakeDj = new LiveDJ
        {
            DjName = "VenueDJ",
            VenueName = "Test Venue",
            World = "Gilgamesh",
            DataCenter = "Aether",
            Address = "Mist 2-2",
            ViewerCount = 99
        };

        var fakeVenue = new Venue("Test Venue", "Mist 2-2", fakeDj);

        _log.Info("[Debug] Simulating venue live via NotificationManager.DebugSimulateVenueLive");

        NotifyTrackedVenueLive(fakeVenue);
    }

}