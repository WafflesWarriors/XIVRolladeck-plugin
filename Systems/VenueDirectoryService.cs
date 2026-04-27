using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using XIVRolladeck.Api;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

/// <summary>
/// Caches the full Rolladeck venue list from apiVenues and provides address-based lookup.
/// Used by PartyFinderMonitor to match parsed PF addresses against known venues.
/// </summary>
public class VenueDirectoryService : IDisposable
{
    private readonly RolladeckClient _client;

    private List<VenueInfo>  _venues      = new();
    private HashSet<string>  _knownServers = new(StringComparer.OrdinalIgnoreCase);
    private DateTime         _lastFetch   = DateTime.MinValue;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    public IReadOnlyList<VenueInfo>      Venues       => _venues;
    public IReadOnlyCollection<string>   KnownServers => _knownServers;
    public bool                          IsLoaded     => _venues.Count > 0;
    public DateTime                      LastUpdated  => _lastFetch;

    public VenueDirectoryService(RolladeckClient client)
    {
        _client = client;
    }

    public async Task RefreshAsync()
    {
        if (DateTime.UtcNow - _lastFetch < CacheDuration)
            return;

        var response = await _client.GetVenuesAsync().ConfigureAwait(false);
        if (response?.Venues == null || response.Venues.Count == 0)
            return;

        _venues = response.Venues;
        _knownServers = new HashSet<string>(
            _venues.Select(v => v.Server).Where(s => !string.IsNullOrWhiteSpace(s))!,
            StringComparer.OrdinalIgnoreCase);
        _lastFetch = DateTime.UtcNow;

        Plugin.Log.Information(
            "[VenueDirectory] Loaded {Count} venues, {Servers} unique servers",
            _venues.Count, _knownServers.Count);
    }

    /// <summary>
    /// Returns the first venue whose server+district+ward+plot matches the parsed address.
    /// Returns null if no match is found or the address is incomplete.
    /// </summary>
    public VenueInfo? TryMatch(ParsedPFAddress address)
    {
        if (!address.IsComplete) return null;

        foreach (var v in _venues)
        {
            if (string.Equals(v.Server,   address.Server,   StringComparison.OrdinalIgnoreCase) &&
                string.Equals(v.District, address.District, StringComparison.OrdinalIgnoreCase) &&
                v.Ward == address.Ward &&
                v.Plot == address.Plot)
                return v;
        }

        return null;
    }

    /// <summary>
    /// Returns true when the address matches a known venue (convenience wrapper).
    /// </summary>
    public bool IsKnownAddress(ParsedPFAddress address) => TryMatch(address) != null;

    public void Dispose() { }
}
