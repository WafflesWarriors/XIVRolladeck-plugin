using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.Gui.PartyFinder;
using Dalamud.Game.Gui.PartyFinder.Types;
using Dalamud.Plugin.Services;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

/// <summary>
/// Subscribes to party finder listings, parses housing venue addresses from the
/// description text, and enriches matching listings with Rolladeck venue data.
/// </summary>
public class PartyFinderMonitor : IDisposable
{
    private readonly IPartyFinderGui        _partyFinder;
    private readonly VenueDirectoryService  _directory;

    // Keyed by listing ID. Updated each time a PF refresh fires.
    private readonly ConcurrentDictionary<ulong, EnrichedPFListing> _listings = new();

    // Listings are only ever removed when the same ID comes back without a venue
    // address, so without a TTL delisted venues linger until plugin reload. Venue ads
    // are re-broadcast while active (which refreshes ReceivedAt); anything not seen
    // within this window is treated as delisted.
    private static readonly TimeSpan ListingTtl = TimeSpan.FromMinutes(15);

    private void PruneStale()
    {
        var cutoff = DateTime.UtcNow - ListingTtl;
        foreach (var (id, entry) in _listings)
            if (entry.ReceivedAt < cutoff)
                _listings.TryRemove(id, out _);
    }

    public IEnumerable<EnrichedPFListing> EnrichedListings =>
        _listings.Values;

    /// <summary>
    /// Venue listings deduplicated by address — one card per distinct (district, ward, plot).
    /// Prefers the listing that has a Rolladeck match; ties broken by most-recently received.
    /// </summary>
    public IEnumerable<EnrichedPFListing> VenueListings
    {
        get
        {
            PruneStale();
            return _listings.Values
                .Where(l => l.HasVenueAddress)
                .GroupBy(l => (l.Address!.District, l.Address.Ward, l.Address.Plot))
                .Select(g => g.FirstOrDefault(l => l.HasRolladeckMatch)
                             ?? g.OrderByDescending(l => l.ReceivedAt).First());
        }
    }

    /// <summary>
    /// Returns true if any deduplicated PF venue listing matches the given housing address.
    /// Uses district+ward+plot so it works regardless of venue ID format differences.
    /// </summary>
    public bool HasListingForAddress(string? district, int? ward, int? plot) =>
        !string.IsNullOrWhiteSpace(district) && ward.HasValue && plot.HasValue &&
        VenueListings.Any(l =>
            string.Equals(l.Address?.District, district, StringComparison.OrdinalIgnoreCase) &&
            l.Address?.Ward == ward &&
            l.Address?.Plot == plot);

    /// <summary>Listings with a Rolladeck venue match.</summary>
    public IEnumerable<EnrichedPFListing> MatchedListings =>
        _listings.Values.Where(l => l.HasRolladeckMatch);

    /// <summary>
    /// Parsed addresses that have no Rolladeck match — candidates for venue submission.
    /// </summary>
    public IEnumerable<EnrichedPFListing> UnknownVenueListings =>
        _listings.Values.Where(l => l.HasVenueAddress && !l.HasRolladeckMatch);

    public PartyFinderMonitor(IPartyFinderGui partyFinder, VenueDirectoryService directory)
    {
        _partyFinder = partyFinder;
        _directory   = directory;
        _partyFinder.ReceiveListing += OnReceiveListing;
    }

    private void OnReceiveListing(IPartyFinderListing listing, IPartyFinderListingEventArgs args)
    {
        PruneStale();

        var description = listing.Description.TextValue ?? "";

        if (!PartyFinderParser.TryParse(description, _directory.KnownServers,
                _directory.ServerAbbreviations, _directory.DistrictAbbreviations, out var address))
        {
            // Not a venue listing — drop any stale entry
            _listings.TryRemove(listing.Id, out _);
            return;
        }

        var matched = _directory.IsLoaded ? _directory.TryMatch(address) : null;

        _listings[listing.Id] = new EnrichedPFListing
        {
            ListingId    = listing.Id,
            Description  = description,
            ReceivedAt   = DateTime.UtcNow,
            Address      = address,
            MatchedVenue = matched,
            IsOpenNow    = PartyFinderParser.DetectOpenNow(description),
        };

        Plugin.Log.Debug(
            "[PFMonitor] {Id} → {Addr} | match={Match}",
            listing.Id,
            $"{address.District ?? "?"} W{address.Ward}P{address.Plot}",
            matched?.Name ?? "none");
    }

    /// <summary>
    /// Re-parses and re-matches all cached listings against the current venue directory and
    /// abbreviation rules. Call after VenueDirectoryService.RefreshAsync() completes so that
    /// listings received before the rules HTTP response arrived get their server resolved.
    /// </summary>
    public void Reprocess()
    {
        foreach (var (id, entry) in _listings)
        {
            if (string.IsNullOrEmpty(entry.Description)) continue;

            if (!PartyFinderParser.TryParse(entry.Description, _directory.KnownServers,
                    _directory.ServerAbbreviations, _directory.DistrictAbbreviations, out var address))
            {
                _listings.TryRemove(id, out _);
                continue;
            }

            var matched = _directory.IsLoaded ? _directory.TryMatch(address) : null;
            _listings[id] = entry with { Address = address, MatchedVenue = matched };
        }
    }

    public void Dispose()
    {
        _partyFinder.ReceiveListing -= OnReceiveListing;
    }
}
