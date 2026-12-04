using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using XIVRolladeck.Api;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

/// <summary>
/// Caches the full Rolladeck venue list from apiVenues and provides address-based lookup.
/// Also caches parsing rules (server/district/datacenter abbreviations) from apiParsingRules with a 24h TTL.
/// Used by PartyFinderMonitor to match parsed PF addresses against known venues.
/// </summary>
public class VenueDirectoryService : IDisposable
{
    private readonly RolladeckClient _client;
    private readonly Configuration   _config;

    private List<VenueInfo>  _venues       = new();
    private HashSet<string>  _knownServers = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, VenueInfo> _byId = new(StringComparer.OrdinalIgnoreCase);
    private DateTime         _lastFetch    = DateTime.MinValue;

    private static readonly TimeSpan VenueCacheDuration = TimeSpan.FromHours(1);
    private static readonly TimeSpan RulesCacheDuration = TimeSpan.FromHours(24);

    public IReadOnlyList<VenueInfo>      Venues       => _venues;
    public IReadOnlyCollection<string>   KnownServers => _knownServers;
    public bool                          IsLoaded     => _venues.Count > 0;
    public DateTime                      LastUpdated  => _lastFetch;

    /// <summary>Looks a venue up by its Firestore ID, with or without the "venue-" prefix.</summary>
    public VenueInfo? FindById(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : _byId.TryGetValue(VenueEnricher.NormalizeId(id), out var v) ? v : null;

    // Exposed for PartyFinderParser — backed by persisted config so they survive restarts
    public IReadOnlyDictionary<string, string> ServerAbbreviations     => _config.CachedServerAbbreviations;
    public IReadOnlyDictionary<string, string> DatacenterAbbreviations => _config.CachedDatacenterAbbreviations;
    public IReadOnlyDictionary<string, string> DistrictAbbreviations   => _config.CachedDistrictAbbreviations;

    public VenueDirectoryService(RolladeckClient client, Configuration config)
    {
        _client = client;
        _config = config;
    }

    public async Task RefreshAsync()
    {
        await RefreshParsingRulesAsync().ConfigureAwait(false);

        if (DateTime.UtcNow - _lastFetch < VenueCacheDuration)
            return;

        var response = await _client.GetVenuesAsync().ConfigureAwait(false);
        if (response?.Venues == null || response.Venues.Count == 0)
            return;

        _venues = response.Venues;
        _knownServers = new HashSet<string>(
            _venues.Select(v => v.Server).Where(s => !string.IsNullOrWhiteSpace(s))!,
            StringComparer.OrdinalIgnoreCase);
        var byId = new Dictionary<string, VenueInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in _venues)
            if (!string.IsNullOrWhiteSpace(v.Id)) byId[VenueEnricher.NormalizeId(v.Id)] = v;
        _byId = byId;
        _lastFetch = DateTime.UtcNow;

        Plugin.Log.Information(
            "[VenueDirectory] Loaded {Count} venues, {Servers} unique servers",
            _venues.Count, _knownServers.Count);
    }

    private async Task RefreshParsingRulesAsync()
    {
        if (DateTime.UtcNow - _config.ParsingRulesLastFetched < RulesCacheDuration)
            return;

        var rules = await _client.GetParsingRulesAsync().ConfigureAwait(false);
        if (rules == null)
            return;

        _config.CachedServerAbbreviations     = rules.ServerAbbreviations;
        _config.CachedDatacenterAbbreviations = rules.DatacenterAbbreviations;
        _config.CachedDistrictAbbreviations   = rules.DistrictAbbreviations;
        _config.CachedCityStateAbbreviations  = rules.CityStateAbbreviations;
        _config.CachedZoneAbbreviations       = rules.ZoneAbbreviations;
        _config.ParsingRulesLastFetched       = DateTime.UtcNow;
        _config.Save();

        Plugin.Log.Information(
            "[VenueDirectory] Refreshed parsing rules — servers:{S} datacenters:{D} districts:{Di}",
            rules.ServerAbbreviations.Count, rules.DatacenterAbbreviations.Count, rules.DistrictAbbreviations.Count);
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
