using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using XIVRolladeck.Systems;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

public class RefreshController : IDisposable
{
    private readonly IFramework _framework;
    private readonly LiveDJService _service;
    private readonly Configuration _config;
    private readonly NotificationManager _notifications;
    private readonly IPluginLog _log;

    private DateTime _nextRefresh = DateTime.MinValue;
    private bool _isRefreshing = false;

    public IReadOnlyList<LiveDJ>          CurrentDJs    { get; private set; } = Array.Empty<LiveDJ>();
    public IReadOnlyList<Venue>           CurrentVenues { get; private set; } = Array.Empty<Venue>();
    public IReadOnlyList<RolladeckEvent>  CurrentEvents { get; private set; } = Array.Empty<RolladeckEvent>();

    // Unfiltered live state (no region/DC/world/search filter). Used where true
    // liveness matters regardless of display filters — e.g. the Saved tabs, so a
    // favorite streaming on another DC doesn't get shown as "Offline".
    public IReadOnlyList<LiveDJ>         AllDJs    { get; private set; } = Array.Empty<LiveDJ>();
    public IReadOnlyList<Venue>          AllVenues { get; private set; } = Array.Empty<Venue>();
    public IReadOnlyList<RolladeckEvent> AllEvents { get; private set; } = Array.Empty<RolladeckEvent>();

    // O(1) liveness lookup for cards (drawn every frame).
    public IReadOnlySet<string> LiveDjNames { get; private set; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // Bumped whenever the live data changes; lets the UI cache sorted/derived
    // lists per frame instead of re-sorting on every draw.
    public int DataVersion { get; private set; }

    public DateTime LastUpdated { get; private set; } = DateTime.MinValue;

    /// <summary>Why the most recent fetch failed, or empty if it succeeded.</summary>
    public string LastError => _service.LastError;

    public event Action? OnDataUpdated;

    public RefreshController(IFramework framework, LiveDJService service, Configuration config, NotificationManager notifications, IPluginLog log)
    {
        _framework = framework;
        _service = service;
        _config = config;
        _notifications = notifications;
        _log = log;

        _framework.Update += OnFrameworkUpdate;
        FireAndForget(PerformRefresh());
    }

    private TimeSpan Interval =>
        TimeSpan.FromSeconds(_config.AutoRefreshIntervalSeconds);

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (!_config.EnableAutoRefresh)
            return;

        if (DateTime.UtcNow < _nextRefresh)
            return;

        if (_isRefreshing)
            return;

        FireAndForget(PerformRefresh());
    }

    public void ForceRefresh()
    {
        if (_isRefreshing)
            return;

        FireAndForget(PerformRefresh());
    }

    // ── Debug DJ injection ───────────────────────────────────────────────────

    public bool HasDebugFakeDJ => _service.HasDebugFakeDJ;
    public void SetDebugFakeDJ(LiveDJ? dj)
    {
        _service.SetDebugFakeDJ(dj);
        ReprocessCurrentData();
    }
    public bool HasDebugFakeEvent => _service.HasDebugFakeEvent;
    public void SetDebugFakeEvent(RolladeckEvent? ev)
    {
        _service.SetDebugFakeEvent(ev);
        ReprocessCurrentData();
    }

    public void ReprocessCurrentData()
    {
        var allDjs    = _service.GetLiveDJs();
        var allVenues = _service.GetLiveVenues();
        var allEvents = _service.GetLiveEvents();

        PublishLiveState(allDjs, allVenues, allEvents);
        ApplyFilters(allDjs, allVenues, allEvents);

        OnDataUpdated?.Invoke();
    }

    private void PublishLiveState(IReadOnlyList<LiveDJ> allDjs, IReadOnlyList<Venue> allVenues,
                                  IReadOnlyList<RolladeckEvent> allEvents)
    {
        AllDJs      = allDjs;
        AllVenues   = allVenues;
        AllEvents   = allEvents;
        LiveDjNames = allDjs.Select(d => d.DjName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        DataVersion++;
    }

    private void ApplyFilters(IReadOnlyList<LiveDJ> allDjs, IReadOnlyList<Venue> allVenues,
                              IReadOnlyList<RolladeckEvent> allEvents)
    {
        string search = _config.SearchTerm?.Trim().ToLowerInvariant() ?? "";

        CurrentDJs = allDjs
            .Where(dj =>
                dj != null &&
                (string.IsNullOrEmpty(_config.SelectedRegion)     || dj.Region     == _config.SelectedRegion) &&
                (string.IsNullOrEmpty(_config.SelectedDataCenter) || dj.DataCenter == _config.SelectedDataCenter) &&
                (string.IsNullOrEmpty(_config.SelectedWorld)      || dj.World      == _config.SelectedWorld) &&
                (string.IsNullOrEmpty(search) || dj.DjName.ToLowerInvariant().Contains(search) || (dj.VenueName?.ToLowerInvariant().Contains(search) ?? false))
            )
            .ToList();

        CurrentVenues = allVenues
            .Where(v =>
                v != null &&
                v.Dj != null &&
                v.Name != "(Unnamed Venue)" &&
                (string.IsNullOrEmpty(_config.SelectedRegion)     || v.Dj.Region     == _config.SelectedRegion) &&
                (string.IsNullOrEmpty(_config.SelectedDataCenter) || v.Dj.DataCenter == _config.SelectedDataCenter) &&
                (string.IsNullOrEmpty(_config.SelectedWorld)      || v.Dj.World      == _config.SelectedWorld) &&
                (string.IsNullOrEmpty(search) || v.Dj.DjName.ToLowerInvariant().Contains(search) || v.Name.ToLowerInvariant().Contains(search))
            )
            .ToList();

        // Events: filter by region/DC/server; search matches event name or venue name
        CurrentEvents = allEvents
            .Where(ev =>
                ev != null &&
                (string.IsNullOrEmpty(_config.SelectedRegion)     || ev.Region     == _config.SelectedRegion) &&
                (string.IsNullOrEmpty(_config.SelectedDataCenter) || ev.DataCenter == _config.SelectedDataCenter) &&
                (string.IsNullOrEmpty(_config.SelectedWorld)      || ev.Server     == _config.SelectedWorld) &&
                (string.IsNullOrEmpty(search) ||
                 ev.Name.ToLowerInvariant().Contains(search) ||
                 (ev.VenueName?.ToLowerInvariant().Contains(search) ?? false))
            )
            .ToList();
    }

    private void FireAndForget(Task task)
    {
        task.ContinueWith(
            t => _log.Error($"[RefreshController] Unhandled exception during refresh: {t.Exception?.Flatten()}"),
            System.Threading.CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default
        );
    }

    private async Task PerformRefresh()
    {
        _isRefreshing = true;
        _nextRefresh = DateTime.UtcNow + Interval;

        try
        {
            await _service.RefreshAsync();

            var allDjs    = _service.GetLiveDJs();
            var allVenues = _service.GetLiveVenues();
            var allEvents = _service.GetLiveEvents();

            // Notifications always see the full unfiltered live state.
            _notifications.ProcessLiveState(allDjs, allVenues);

            // Apply region/DC/world/search filtering for display only
            PublishLiveState(allDjs, allVenues, allEvents);
            ApplyFilters(allDjs, allVenues, allEvents);
            // Only claim a fresh update when the fetch actually succeeded — on failure the
            // service keeps its previous data, so "Updated just now" would be misleading.
            if (string.IsNullOrEmpty(_service.LastError))
                LastUpdated = DateTime.Now;
            OnDataUpdated?.Invoke();
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    public void Dispose()
    {
        _framework.Update -= OnFrameworkUpdate;
    }
}