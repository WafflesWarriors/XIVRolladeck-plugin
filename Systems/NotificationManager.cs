using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin.Services;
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

        foreach (var dj in liveDjs)
        {
            if (!_favorites.IsTracked(dj))
                continue;

            var trackedDjKey = _favorites.GetDjKey(dj);
            currentTrackedDjKeys.Add(trackedDjKey);

            var notificationKey = GetLiveNotificationKey(dj);
            currentNotificationKeys.Add(notificationKey);

            if (!_liveTrackedDjKeys.Contains(trackedDjKey) && !_liveNotificationKeys.Contains(notificationKey))
                NotifyTrackedDjLive(dj);
        }

        foreach (var venue in liveVenues)
        {
            if (!_favorites.IsTracked(venue))
                continue;

            var trackedVenueKey = _favorites.GetVenueKey(venue);
            currentTrackedVenueKeys.Add(trackedVenueKey);

            var notificationKey = GetLiveNotificationKey(venue);
            currentNotificationKeys.Add(notificationKey);

            if (!_liveTrackedVenueKeys.Contains(trackedVenueKey) && !_liveNotificationKeys.Contains(notificationKey))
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

        _notifications.AddNotification(new Notification
        {
            Title = "XIV Rolladeck",
            Content = $"{dj.DjName} is now live at {where}.",
            Type = NotificationType.Info
        });
    }

    private void NotifyTrackedVenueLive(Venue venue)
    {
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
}