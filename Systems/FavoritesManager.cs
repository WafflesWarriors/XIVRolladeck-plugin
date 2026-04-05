using System;
using System.Collections.Generic;
using System.Linq;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

public sealed class FavoritesManager
{
    private readonly Configuration _config;
    public Configuration Config => _config;


    public FavoritesManager(Configuration config)
    {
        _config = config;
    }

    public bool IsTracked(LiveDJ dj) => _config.TrackedDjs.Contains(GetDjKey(dj), StringComparer.OrdinalIgnoreCase);

    public bool IsTracked(Venue venue) => _config.TrackedVenues.Contains(GetVenueKey(venue), StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, LiveDJ> SavedDjCache => _config.SavedDjCache;
    public Dictionary<string, Venue> SavedVenueCache => _config.SavedVenueCache;



    public void ToggleDj(LiveDJ dj)
    {
        var key = GetDjKey(dj);

        // If already tracked → remove
        if (_config.TrackedDjs.Contains(key, StringComparer.OrdinalIgnoreCase))
        {
            _config.TrackedDjs.RemoveAll(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            SavedDjCache.Remove(key);
        }
        else
        {
            // Add key
            _config.TrackedDjs.Add(key);

            // Store snapshot for offline use
            SavedDjCache[key] = dj;
        }

        Save();
    }

    public void ToggleVenue(Venue venue)
    {
        var key = GetVenueKey(venue);

        // If already tracked → remove
        if (_config.TrackedVenues.Contains(key, StringComparer.OrdinalIgnoreCase))
        {
            _config.TrackedVenues.RemoveAll(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            SavedVenueCache.Remove(key);
        }
        else
        {
            // Add key
            _config.TrackedVenues.Add(key);

            // Store snapshot for offline use
            SavedVenueCache[key] = venue;
        }

        Save();
    }

    public IReadOnlyList<LiveDJ> GetTrackedLiveDjs(IReadOnlyList<LiveDJ> liveDjs)
    {
        return liveDjs.Where(IsTracked).ToList();
    }

    public IReadOnlyList<Venue> GetTrackedLiveVenues(IReadOnlyList<Venue> liveVenues)
    {
        return liveVenues.Where(IsTracked).ToList();
    }

    public IReadOnlyList<LiveDJ> GetTrackedDjs(IReadOnlyList<LiveDJ> allDjs)
    {
        return allDjs.Where(IsTracked).ToList();
    }

    public IReadOnlyList<Venue> GetTrackedVenues(IReadOnlyList<Venue> allVenues)
    {
        return allVenues.Where(IsTracked).ToList();
    }

    public IReadOnlyList<string> GetTrackedDjKeys()
    {
        return _config.TrackedDjs;
    }

    public IReadOnlyList<string> GetTrackedVenueKeys()
    {
        return _config.TrackedVenues;
    }


    public string GetDjKey(LiveDJ dj)
    {
        var djName = Normalize(dj.DjName);
        if (!string.IsNullOrWhiteSpace(djName))
            return $"dj:{djName}";

        var twitch = Normalize(dj.TwitchUrl);
        if (!string.IsNullOrWhiteSpace(twitch))
            return $"djurl:{twitch}";

        return $"djaddr:{Normalize(dj.Address)}";
    }

    public string GetVenueKey(Venue venue)
    {
        return $"venue:{Normalize(venue.World)}|{Normalize(venue.Name)}|{Normalize(venue.RawAddress)}";
    }

    /// <summary>
    /// Returns true if the venue associated with this DJ's current gig is tracked,
    /// without requiring the caller to manually construct a Venue object first.
    /// </summary>
    public bool IsVenueTrackedForDj(LiveDJ dj)
    {
        if (string.IsNullOrEmpty(dj.VenueName))
            return false;

        var venue = new Venue
        {
            Name = dj.VenueName,
            RawAddress = dj.Address ?? "",
            Dj = dj,
            Ward = dj.Ward,
            Plot = dj.Plot
        };

        if (Enum.TryParse<HousingZone>(dj.District ?? "", true, out var zone))
            venue.Zone = zone;

        var key = GetVenueKey(venue);
        return SavedVenueCache.Values.Any(v => GetVenueKey(v) == key);
    }

    private void Save()
    {
        _config.TrackedDjs = _config.TrackedDjs
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _config.TrackedVenues = _config.TrackedVenues
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Prune cache entries whose tracking keys no longer exist.
        // This prevents unbounded growth as DJs/venues are tracked and untracked over time.
        var djKeySet = new HashSet<string>(_config.TrackedDjs, StringComparer.OrdinalIgnoreCase);
        foreach (var key in _config.SavedDjCache.Keys.Except(djKeySet, StringComparer.OrdinalIgnoreCase).ToList())
            _config.SavedDjCache.Remove(key);

        var venueKeySet = new HashSet<string>(_config.TrackedVenues, StringComparer.OrdinalIgnoreCase);
        foreach (var key in _config.SavedVenueCache.Keys.Except(venueKeySet, StringComparer.OrdinalIgnoreCase).ToList())
            _config.SavedVenueCache.Remove(key);

        _config.Save();
    }

    private static string Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
    }
}