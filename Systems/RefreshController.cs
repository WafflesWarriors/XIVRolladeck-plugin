using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using XIVRolladeck.Types;
using XIVRolladeck.Systems;

namespace XIVRolladeck.Systems;

public class RefreshController : IDisposable
{
    private readonly IFramework _framework;
    private readonly LiveDJService _service;
    private readonly Configuration _config;
    private readonly NotificationManager _notifications;

    private DateTime _nextRefresh = DateTime.MinValue;

    public IReadOnlyList<LiveDJ> CurrentDJs { get; private set; } = Array.Empty<LiveDJ>();
    public IReadOnlyList<Venue> CurrentVenues { get; private set; } = Array.Empty<Venue>();

    public DateTime LastUpdated { get; private set; } = DateTime.MinValue;

    public event Action? OnDataUpdated;

    public RefreshController(IFramework framework, LiveDJService service, Configuration config, NotificationManager notifications)
    {
        _framework = framework;
        _service = service;
        _config = config;
        _notifications = notifications;

        _framework.Update += OnFrameworkUpdate;
        PerformRefresh();
    }

    private TimeSpan Interval =>
        TimeSpan.FromSeconds(_config.AutoRefreshIntervalSeconds);

    private void OnFrameworkUpdate(IFramework framework)
    {
        if (!_config.EnableAutoRefresh)
            return;

        if (DateTime.UtcNow < _nextRefresh)
            return;

        PerformRefresh();
    }

    public void ForceRefresh()
    {
        PerformRefresh();
    }

    private async void PerformRefresh()
    {
        _nextRefresh = DateTime.UtcNow + Interval;

        await _service.RefreshAsync();

        // Apply region/DC/world filtering
        var allDjs = _service.GetLiveDJs();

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

        CurrentVenues = _service.GetLiveVenues()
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

        _notifications.ProcessLiveState(CurrentDJs, CurrentVenues);

        OnDataUpdated?.Invoke();
    }

    public void Dispose()
    {
        _framework.Update -= OnFrameworkUpdate;
    }
}
