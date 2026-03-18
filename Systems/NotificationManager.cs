using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Common.Lua;
using System;
using System.Collections.Generic;
using XIVRolladeck.Types;
using DalamudNotificationManager = Dalamud.Plugin.Services.INotificationManager;

namespace XIVRolladeck.Systems;

public sealed class NotificationManager
{
    private readonly DalamudNotificationManager _notifications;
    private readonly FavoritesManager _favorites;

    private readonly HashSet<string> _liveTrackedDjKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _liveTrackedVenueKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _liveNotificationKeys = new(StringComparer.OrdinalIgnoreCase);
    

    public NotificationManager(DalamudNotificationManager notifications, FavoritesManager favorites)
    {
        _notifications = notifications;
        _favorites = favorites;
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
            Plugin.Log.Info("=== Notification Debug Tick ===");
            Plugin.Log.Info($"Live DJs: {liveDjs.Count}, Live Venues: {liveVenues.Count}");
        }

        foreach (var dj in liveDjs)
        {
            var key = _favorites.GetDjKey(dj);
            bool isTracked = _favorites.IsTracked(dj);

            if (debug)
            {
                Plugin.Log.Info($"DJ Check: {dj.DjName} | Key={key} | Tracked={isTracked}");
            }

            if (!isTracked)
                continue;

            currentTrackedDjKeys.Add(key);

            var notificationKey = GetLiveNotificationKey(dj);
            currentNotificationKeys.Add(notificationKey);

            bool shouldNotify =
                !_liveTrackedDjKeys.Contains(key) &&
                !_liveNotificationKeys.Contains(notificationKey);

            if (debug)
            {
                Plugin.Log.Info($"DJ NotificationKey={notificationKey} | ShouldNotify={shouldNotify}");
            }

            if (shouldNotify)
                NotifyTrackedDjLive(dj);
        }

        foreach (var venue in liveVenues)
        {
            var key = _favorites.GetVenueKey(venue);
            bool isTracked = _favorites.IsTracked(venue);

            if (debug)
            {
                Plugin.Log.Info($"Venue Check: {venue.Name} | Key={key} | Tracked={isTracked}");
            }

            if (!isTracked)
                continue;

            currentTrackedVenueKeys.Add(key);

            var notificationKey = GetLiveNotificationKey(venue);
            currentNotificationKeys.Add(notificationKey);

            bool shouldNotify =
                !_liveTrackedVenueKeys.Contains(key) &&
                !_liveNotificationKeys.Contains(notificationKey);

            if (debug)
            {
                Plugin.Log.Info($"Venue NotificationKey={notificationKey} | ShouldNotify={shouldNotify}");
            }

            if (shouldNotify)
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

        Plugin.Log.Info($"[Notification] DJ Live: {dj.DjName} at {where}");

        _notifications.AddNotification(new Notification
        {
            Title = "XIV Rolladeck",
            Content = $"{dj.DjName} is now live at {where}.",
            Type = NotificationType.Info
        });
    }

    private void NotifyTrackedVenueLive(Venue venue)
    {
        Plugin.Log.Info($"[Notification] Venue Live: {venue.Name}");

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

    public void SendTestNotification()
    {
        Plugin.Log.Info("[Debug] Sending test notification through NotificationManager.");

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

        Plugin.Log.Info("[Debug] Simulating DJ live via NotificationManager.DebugSimulateDjLive");

        // Bypass tracking logic and call the real notification method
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

        Plugin.Log.Info("[Debug] Simulating venue live via NotificationManager.DebugSimulateVenueLive");

        NotifyTrackedVenueLive(fakeVenue);
    }

}