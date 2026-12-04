using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using XIVRolladeck.Api;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

public sealed class FavoritesManager
{
    private readonly Configuration _config;
    private readonly RolladeckClient _client;
    public Configuration Config => _config;

    // In-memory set of Firestore doc IDs synced from the web (populated on startup when linked).
    // These are the source of truth for IsTracked() in linked mode.
    private HashSet<string> _webDjIds = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _webVenueIds = new(StringComparer.OrdinalIgnoreCase);

    // Bumped whenever tracked favorites change (toggle or web sync); lets the UI
    // invalidate cached saved-tab lists without rescanning every frame.
    public int Version { get; private set; }

    /// <summary>Call after mutating favorites outside this class (e.g. debug reset).</summary>
    public void NotifyChanged() => Version++;

    /// <summary>
    /// Completes saved venues that only have a name and ID (favourites synced from the website
    /// and never seen live) from the venue directory: logo, banner, world, address, Lifestream.
    /// Safe to call repeatedly and from any thread — entries are updated in place, never
    /// replaced, so the UI can keep enumerating the cache. Whichever of "directory loaded" and
    /// "favourites synced" finishes second does the work.
    /// </summary>
    public void EnrichFromDirectory(VenueDirectoryService? directory)
    {
        if (directory == null || !directory.IsLoaded) return;

        int changed = 0;
        foreach (var venue in SavedVenueCache.Values.ToList())
        {
            var info = directory.FindById(venue.Dj?.VenueId);
            if (info != null && VenueEnricher.Fill(venue, info)) changed++;
        }

        if (changed == 0) return;
        _config.Save();
        Version++;
        Plugin.Log.Debug("FavoritesManager: completed {Count} saved venue(s) from the venue directory.", changed);
    }

    public FavoritesManager(Configuration config, RolladeckClient client)
    {
        _config = config;
        _client = client;
    }

    // ── Linked-mode state ─────────────────────────────────────────────────

    public DateTime? LastSynced { get; private set; }

    /// <summary>
    /// Fetches the user's web favorites (enriched with names) and applies them:
    /// updates the in-memory ID sets, prunes stale entries, and creates offline
    /// stubs so the Saved tab can show all favorites by name. The web is the
    /// source of truth. Called on startup, on link, and on periodic refresh.
    /// </summary>
    public async Task SyncFromWebAsync()
    {
        if (!_config.IsLinked) return;

        var favs = await _client.GetFavoritesAsync(_config.PluginToken!, enriched:true).ConfigureAwait(false);
        if (favs == null)
        {
            Plugin.Log.Warning("FavoritesManager: failed to fetch web favorites — using local cache.");
            return;
        }

        _webDjIds = new HashSet<string>(favs.Djs.Where(e => e.Id != null).Select(e => e.Id!),
                                           StringComparer.OrdinalIgnoreCase);
        _webVenueIds = new HashSet<string>(favs.Venues.Where(e => e.Id != null).Select(e => e.Id!),
                                           StringComparer.OrdinalIgnoreCase);

        // Prune stale stubs: Firestore-ID-keyed cache entries no longer in web favorites.
        // Name-keyed entries (unlinked mode, e.g. "dj:eggoless") are left untouched.
        foreach (var key in _config.SavedDjCache.Keys.ToList())
            if (key.StartsWith("dj-", StringComparison.OrdinalIgnoreCase) && !_webDjIds.Contains(key))
                _config.SavedDjCache.Remove(key);
        foreach (var key in _config.SavedVenueCache.Keys.ToList())
            if (key.StartsWith("venue-", StringComparison.OrdinalIgnoreCase) && !_webVenueIds.Contains(key))
                _config.SavedVenueCache.Remove(key);
        
        // Ensure TrackedDjs keys exist for linked entries so they behave consistently with unlinked mode
        foreach (var id in _webDjIds)// Ensure TrackedDjs keys exist for linked entries so they behave consistently with unlinked mode
        {
            if (!_config.TrackedDjs.Contains(id, StringComparer.OrdinalIgnoreCase))
                _config.TrackedDjs.Add(id);
        }
        foreach (var id in _webVenueIds)
        {
            if (!_config.TrackedVenues.Contains(id, StringComparer.OrdinalIgnoreCase))
                _config.TrackedVenues.Add(id);
        }
       
        // Prune keys no longer in web favorites
        _config.TrackedDjs.RemoveAll(k => k.StartsWith("dj-", StringComparison.OrdinalIgnoreCase) && !_webDjIds.Contains(k));
        _config.TrackedVenues.RemoveAll(k => k.StartsWith("venue-", StringComparison.OrdinalIgnoreCase) && !_webVenueIds.Contains(k));
        
        // Create minimal stubs for any web favorites not yet in cache
        foreach (var entry in favs.Djs)
        {
            if (entry.Id == null || entry.Name == null) continue;
            if (!_config.SavedDjCache.TryGetValue(entry.Id, out var existing) || 
            string.IsNullOrEmpty(existing.DjName) || existing.DjName == entry.Id)
            {
                _config.SavedDjCache[entry.Id] = new LiveDJ { DjId = entry.Id, DjName = entry.Name };
            }
        }
        foreach (var entry in favs.Venues)
        {
            if (entry.Id == null || entry.Name == null) continue;
            if (!_config.SavedVenueCache.TryGetValue(entry.Id, out var existing) ||
            string.IsNullOrEmpty(existing.Name) || existing.Name == entry.Id)
            {
                _config.SavedVenueCache[entry.Id] = new Venue(entry.Name, "", new LiveDJ { VenueId = entry.Id });
            }
        }
        // Drop saved venues that are no longer favourites. The web is the source of truth when
        // linked, and every real favourite now has a "venue-…" stub (created above), so anything
        // else in the cache is a leftover — typically copies keyed by the numeric IDs the API used
        // before the "venue-" prefix, which the prune above only matches by prefix. They would
        // otherwise show up in Fav Venues forever as duplicate, untracked rows.
        var leftovers = _config.SavedVenueCache
            .Where(kv => !IsTracked(kv.Value))
            .Select(kv => kv.Key)
            .ToList();
        foreach (var key in leftovers)
            _config.SavedVenueCache.Remove(key);
        if (leftovers.Count > 0)
            Plugin.Log.Information("FavoritesManager: removed {Count} saved venue(s) that are no longer favourites: {Keys}",
                                   leftovers.Count, string.Join(", ", leftovers));

        EnrichFromDirectory(Plugin.VenueDirectory);
        _config.Save();
        Version++;
        LastSynced = DateTime.Now;
        Plugin.Log.Debug("FavoritesManager: synced {DjCount} DJs, {VenueCount} venues from web.",
                         _webDjIds.Count, _webVenueIds.Count);
    }

    /// <summary>
    /// Sync at link time. SyncFromWebAsync already fetches enriched entries, creates
    /// offline stubs, and prunes stale IDs — pruning is safe on a fresh link because
    /// the web is the source of truth.
    /// </summary>
    public Task SyncFromWebWithStubsAsync() => SyncFromWebAsync();

    /// <summary>
    /// After a live DJ list refresh, update SavedDjCache for any web-favorited DJs that are
    /// now live (so they show in the Saved tab even if they later go offline).
    /// </summary>
    public void ReconcileLiveDJsWithWebFavorites(IReadOnlyList<LiveDJ> liveDjs)
    {
        if (!_config.IsLinked) return;

        foreach (var dj in liveDjs)
        {
            if (dj.DjId == null || !_webDjIds.Contains(dj.DjId)) continue;
            // Cache under the Firestore ID so offline display works
            _config.SavedDjCache[dj.DjId] = dj;
        }
    }

    public void ReconcileLiveVenuesWithWebFavorites(IReadOnlyList<Venue> liveVenues)
    {
        if (!_config.IsLinked) return;

        foreach (var venue in liveVenues)
        {
            if (venue.VenueId == null || !_webVenueIds.Contains(venue.VenueId)) continue;
            _config.SavedVenueCache[venue.VenueId] = venue;
        }
    }

    // ── IsTracked ─────────────────────────────────────────────────────────

    public bool IsTracked(LiveDJ dj)
    {
        if (_config.IsLinked)
        {
            // Primary: Firestore ID match against web favorites
            if (dj.DjId != null && _webDjIds.Contains(dj.DjId))
                return true;
            // Fallback: name-based key (catches DJs seen before linking was enabled)
            return _config.TrackedDjs.Contains(GetDjKey(dj), StringComparer.OrdinalIgnoreCase);
        }
        return _config.TrackedDjs.Contains(GetDjKey(dj), StringComparer.OrdinalIgnoreCase);
    }

    public bool IsTracked(Venue venue)
    {
        if (_config.IsLinked)
        {
            if (venue.VenueId != null && _webVenueIds.Contains(venue.VenueId))
                return true;
            return _config.TrackedVenues.Contains(GetVenueKey(venue), StringComparer.OrdinalIgnoreCase);
        }
        return _config.TrackedVenues.Contains(GetVenueKey(venue), StringComparer.OrdinalIgnoreCase);
    }

    // ── Toggle ────────────────────────────────────────────────────────────

    public void ToggleDj(LiveDJ dj)
    {
        if (_config.IsLinked && dj.DjId != null)
        {
            var legacyKey = GetDjKey(dj);
            var inWeb = _webDjIds.Contains(dj.DjId);
            var inLegacy = _config.TrackedDjs.Contains(legacyKey, StringComparer.OrdinalIgnoreCase);

            // Determine action: adding only if not in EITHER system
            var adding = !inWeb && !inLegacy;

            if (adding)
            {
                // Add to web
                _webDjIds.Add(dj.DjId);
                _config.SavedDjCache[dj.DjId] = dj;
            }
            else
            {
                // Remove from both web and legacy systems
                _webDjIds.Remove(dj.DjId);
                _config.SavedDjCache.Remove(dj.DjId);

                // Clean up legacy entry if it exists (handles pre-sync locally-favorited DJs)
                if (inLegacy)
                    _config.TrackedDjs.RemoveAll(x => string.Equals(x, legacyKey, StringComparison.OrdinalIgnoreCase));
            }
            _config.Save();
            Version++;

            // Fire-and-forget web sync
            _ = _client.SyncFavoriteAsync(_config.PluginToken!, dj.DjId, adding);
            return;
        }

        // Unlinked path (unchanged)
        var key = GetDjKey(dj);
        if (_config.TrackedDjs.Contains(key, StringComparer.OrdinalIgnoreCase))
        {
            _config.TrackedDjs.RemoveAll(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            SavedDjCache.Remove(key);
        }
        else
        {
            _config.TrackedDjs.Add(key);
            SavedDjCache[key] = dj;
        }
        Save();
    }

    public void ToggleVenue(Venue venue)
    {
        if (_config.IsLinked && venue.VenueId != null)
        {
            var legacyKey = GetVenueKey(venue);
            var inWeb = _webVenueIds.Contains(venue.VenueId);
            var inLegacy = _config.TrackedVenues.Contains(legacyKey, StringComparer.OrdinalIgnoreCase);

            // Determine action: adding only if not in EITHER system
            var adding = !inWeb && !inLegacy;

            if (adding)
            {
                // Add to web
                _webVenueIds.Add(venue.VenueId);
                _config.SavedVenueCache[venue.VenueId] = venue;
            }
            else
            {
                // Remove from both web and legacy systems
                _webVenueIds.Remove(venue.VenueId);
                _config.SavedVenueCache.Remove(venue.VenueId);

                // Clean up legacy entry if it exists (handles pre-sync locally-favorited venues)
                if (inLegacy)
                    _config.TrackedVenues.RemoveAll(x => string.Equals(x, legacyKey, StringComparison.OrdinalIgnoreCase));
            }
            _config.Save();
            Version++;

            _ = _client.SyncFavoriteAsync(_config.PluginToken!, venue.VenueId, adding);
            return;
        }

        // Unlinked path (unchanged)
        var key = GetVenueKey(venue);
        if (_config.TrackedVenues.Contains(key, StringComparer.OrdinalIgnoreCase))
        {
            _config.TrackedVenues.RemoveAll(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            SavedVenueCache.Remove(key);
        }
        else
        {
            _config.TrackedVenues.Add(key);
            SavedVenueCache[key] = venue;
        }
        Save();
    }

    // ── Saved-tab helpers ─────────────────────────────────────────────────

    public Dictionary<string, LiveDJ> SavedDjCache => _config.SavedDjCache;
    public Dictionary<string, Venue> SavedVenueCache => _config.SavedVenueCache;

    public IReadOnlyList<LiveDJ> GetTrackedLiveDjs(IReadOnlyList<LiveDJ> liveDjs)
        => liveDjs.Where(IsTracked).ToList();

    public IReadOnlyList<Venue> GetTrackedLiveVenues(IReadOnlyList<Venue> liveVenues)
        => liveVenues.Where(IsTracked).ToList();

    public IReadOnlyList<LiveDJ> GetTrackedDjs(IReadOnlyList<LiveDJ> allDjs)
        => allDjs.Where(IsTracked).ToList();

    public IReadOnlyList<Venue> GetTrackedVenues(IReadOnlyList<Venue> allVenues)
        => allVenues.Where(IsTracked).ToList();

    public IReadOnlyList<string> GetTrackedDjKeys() => _config.TrackedDjs;
    public IReadOnlyList<string> GetTrackedVenueKeys() => _config.TrackedVenues;

    // ── Key helpers ───────────────────────────────────────────────────────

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
        => $"venue:{Normalize(venue.World)}|{Normalize(venue.Name)}|{Normalize(venue.RawAddress)}";

    /// <summary>
    /// Returns true if the venue associated with this DJ's current gig is tracked.
    /// </summary>
    public bool IsVenueTrackedForDj(LiveDJ dj)
    {
        if (string.IsNullOrEmpty(dj.VenueName))
            return false;

        // Linked mode: check by VenueId directly
        if (_config.IsLinked && dj.VenueId != null)
            return _webVenueIds.Contains(dj.VenueId);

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

    // ── Internal ──────────────────────────────────────────────────────────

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
        var djKeySet = new HashSet<string>(_config.TrackedDjs, StringComparer.OrdinalIgnoreCase);
        foreach (var key in _config.SavedDjCache.Keys.Except(djKeySet, StringComparer.OrdinalIgnoreCase).ToList())
            _config.SavedDjCache.Remove(key);

        var venueKeySet = new HashSet<string>(_config.TrackedVenues, StringComparer.OrdinalIgnoreCase);
        foreach (var key in _config.SavedVenueCache.Keys.Except(venueKeySet, StringComparer.OrdinalIgnoreCase).ToList())
            _config.SavedVenueCache.Remove(key);

        _config.Save();
        Version++;
    }

    private static string Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();
}
