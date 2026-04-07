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

    public IReadOnlyList<LiveDJ> CurrentDJs { get; private set; } = Array.Empty<LiveDJ>();
    public IReadOnlyList<Venue> CurrentVenues { get; private set; } = Array.Empty<Venue>();

    public DateTime LastUpdated { get; private set; } = DateTime.MinValue;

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

    /// <summary>
    /// Injects or removes a fake live DJ for testing. Re-processes display immediately
    /// without hitting the network.
    /// </summary>
    public void SetDebugFakeDJ(LiveDJ? dj)
    {
        _service.SetDebugFakeDJ(dj);
        ReprocessCurrentData();
    }

    /// <summary>
    /// Re-runs filtering and fires OnDataUpdated without fetching from the API.
    /// Used after debug state changes to update the display immediately.
    /// </summary>
    public void ReprocessCurrentData()
    {
        var allDjs    = _service.GetLiveDJs();
        var allVenues = _service.GetLiveVenues();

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
                (string.IsNullOrEmpty(_config.SelectedRegion)     || v.Dj.Region     == _config.SelectedRegion) &&
                (string.IsNullOrEmpty(_config.SelectedDataCenter) || v.Dj.DataCenter == _config.SelectedDataCenter) &&
                (string.IsNullOrEmpty(_config.SelectedWorld)      || v.Dj.World      == _config.SelectedWorld) &&
                (string.IsNullOrEmpty(search) || v.Dj.DjName.ToLowerInvariant().Contains(search) || v.Name.ToLowerInvariant().Contains(search))
            )
            .ToList();

        OnDataUpdated?.Invoke();
    }

    // Safely awaits a Task on a background thread and logs any unhandled exceptions
    // instead of letting them propagate to the game's unhandled exception handler.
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

            // Notifications always see the full unfiltered live state.
            var allDjs = _service.GetLiveDJs();
            var allVenues = _service.GetLiveVenues();
            _notifications.ProcessLiveState(allDjs, allVenues);

            // Apply region/DC/world/search filtering for display only
            string search = _config.SearchTerm?.Trim().ToLowerInvariant() ?? "";

            CurrentDJs = allDjs
                .Where(dj =>
                    dj != null &&
                    (string.IsNullOrEmpty(_config.SelectedRegion) || dj.Region == _config.SelectedRegion) &&
                    (string.IsNullOrEmpty(_config.SelectedDataCenter) || dj.DataCenter == _config.SelectedDataCenter) &&
                    (string.IsNullOrEmpty(_config.SelectedWorld) || dj.World == _config.SelectedWorld) &&
                    (string.IsNullOrEmpty(search) || dj.DjName.ToLowerInvariant().Contains(search) || (dj.VenueName?.ToLowerInvariant().Contains(search) ?? false))
                )
                .ToList();

            CurrentVenues = allVenues
                .Where(v =>
                    v != null &&
                    v.Dj != null &&
                    (string.IsNullOrEmpty(_config.SelectedRegion) || v.Dj.Region == _config.SelectedRegion) &&
                    (string.IsNullOrEmpty(_config.SelectedDataCenter) || v.Dj.DataCenter == _config.SelectedDataCenter) &&
                    (string.IsNullOrEmpty(_config.SelectedWorld) || v.Dj.World == _config.SelectedWorld) &&
                    (string.IsNullOrEmpty(search) || v.Dj.DjName.ToLowerInvariant().Contains(search) || v.Name.ToLowerInvariant().Contains(search))
                )
                .ToList();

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