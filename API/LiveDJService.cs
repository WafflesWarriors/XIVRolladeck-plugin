using System;
using System.Collections.Generic;
using XIVRolladeck.Api;
using XIVRolladeck.Types;
using System.Linq;
using System.Threading.Tasks;

public class LiveDJService : IDisposable
{
    private readonly RolladeckClient _client = new();
    private readonly TimeSpan _manualCooldown = TimeSpan.FromSeconds(180);

    // Replaced wholesale on refresh (reference swap) rather than mutated in place —
    // RefreshAsync runs on a background thread while the framework/UI thread iterates
    // these lists, so in-place Clear/AddRange can throw mid-enumeration.
    private List<LiveDJ>           _currentDJs    = new();
    private List<RolladeckEvent>   _currentEvents = new();
    private DateTime _lastManualRefresh = DateTime.MinValue;

    private LiveDJ? _debugFakeDJ = null;
    public bool HasDebugFakeDJ => _debugFakeDJ != null;
    public void SetDebugFakeDJ(LiveDJ? dj) => _debugFakeDJ = dj;
    private RolladeckEvent? _debugFakeEvent = null;
    public bool HasDebugFakeEvent => _debugFakeEvent != null;
    public void SetDebugFakeEvent(RolladeckEvent? ev) => _debugFakeEvent = ev;


    public IReadOnlyList<LiveDJ> CurrentDJs => _currentDJs;

    public IReadOnlyList<LiveDJ> GetLiveDJs()
    {
        var current = _currentDJs;
        if (_debugFakeDJ == null) return current;
        var list = new List<LiveDJ>(current) { _debugFakeDJ };
        return list;
    }

    public IReadOnlyList<RolladeckEvent> GetLiveEvents()
    {
        var current = _currentEvents;
        if (_debugFakeEvent == null) return current;
        var list = new List<RolladeckEvent>(current) { _debugFakeEvent };
        return list;
    }

    public DateTime LastUpdated { get; private set; } = DateTime.MinValue;
    public DateTime CacheExpiresAt { get; private set; } = DateTime.MinValue;
    public bool IsRefreshing { get; private set; }
    public string LastError { get; private set; } = "";

    public bool CanManualRefresh =>
        !IsRefreshing &&
        (DateTime.UtcNow - _lastManualRefresh) >= _manualCooldown;

    public async Task RefreshAsync(bool isManual = false)
    {
        if (IsRefreshing)
            return;

        if (isManual)
            _lastManualRefresh = DateTime.UtcNow;

        IsRefreshing = true;
        LastError = "";

        try
        {
            var response = await _client.GetLiveDJsAsync().ConfigureAwait(false);

            if (response == null)
            {
                LastError = "Failed to fetch live DJs.";
                return;
            }

            var allDjs = response.LiveDjs ?? new List<LiveDJ>();

            // Enrich DC and Region on the full response before filtering,
            // so all downstream consumers (filters, notifications) see complete data.
            foreach (var dj in allDjs)
            {
                if (string.IsNullOrWhiteSpace(dj.DataCenter) && !string.IsNullOrWhiteSpace(dj.World))
                {
                    if (WorldToDcMap.Map.TryGetValue(dj.World, out var dc))
                        dj.DataCenter = dc;
                }

                if (!string.IsNullOrWhiteSpace(dj.DataCenter) && RegionLookup.DataCenterToRegion.TryGetValue(dj.DataCenter, out var region))
                {
                    dj.Region = region;
                }
            }

            _currentDJs = allDjs.Where(dj => !string.IsNullOrWhiteSpace(dj.Address)).ToList();

            // Store events — API already filters to active + 24h lookahead
            _currentEvents = response.Events != null
                ? new List<RolladeckEvent>(response.Events)
                : new List<RolladeckEvent>();

            LastUpdated = DateTime.UtcNow;

            if (DateTime.TryParse(response.CacheExpiresAt, out var expires))
                CacheExpiresAt = expires.ToUniversalTime();
        }
        catch (Exception ex)
        {
            LastError = $"Error: {ex.Message}";
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    public IReadOnlyList<Venue> GetLiveVenues()
    {
        var current = _currentDJs;
        var source = _debugFakeDJ != null
            ? current.Append(_debugFakeDJ)
            : (IEnumerable<LiveDJ>)current;

        return source
            .Select(dj => new Venue(
                dj.VenueName ?? "(Unnamed Venue)",
                dj.Address ?? "",
                dj
            ))
            .ToList();
    }

    public TimeSpan TimeUntilCacheExpiry =>
        CacheExpiresAt > DateTime.UtcNow
            ? CacheExpiresAt - DateTime.UtcNow
            : TimeSpan.Zero;

    public void Dispose() => _client.Dispose();
}