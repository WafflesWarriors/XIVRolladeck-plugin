using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

public class RefreshController : IDisposable
{
    private readonly IFramework _framework;
    private readonly LiveDJService _service;
    private readonly Configuration _config;

    private DateTime _nextRefresh = DateTime.MinValue;

    public IReadOnlyList<LiveDJ> CurrentDJs { get; private set; } = Array.Empty<LiveDJ>();
    public IReadOnlyList<Venue> CurrentVenues { get; private set; } = Array.Empty<Venue>();

    public DateTime LastUpdated { get; private set; } = DateTime.MinValue;

    public event Action? OnDataUpdated;

    public RefreshController(IFramework framework, LiveDJService service, Configuration config)
    {
        _framework = framework;
        _service = service;
        _config = config;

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

        CurrentDJs = allDjs
            .Where(dj =>
                (string.IsNullOrEmpty(_config.SelectedRegion) || dj.Region == _config.SelectedRegion) &&
                (string.IsNullOrEmpty(_config.SelectedDataCenter) || dj.DataCenter == _config.SelectedDataCenter) &&
                (string.IsNullOrEmpty(_config.SelectedWorld) || dj.World == _config.SelectedWorld)
            )
            .ToList();

        CurrentVenues = _service.GetLiveVenues()
            .Where(v =>
                (string.IsNullOrEmpty(_config.SelectedRegion) || v.Dj.Region == _config.SelectedRegion) &&
                (string.IsNullOrEmpty(_config.SelectedDataCenter) || v.Dj.DataCenter == _config.SelectedDataCenter) &&
                (string.IsNullOrEmpty(_config.SelectedWorld) || v.Dj.World == _config.SelectedWorld)
            )
            .ToList();

        LastUpdated = DateTime.Now;

        OnDataUpdated?.Invoke();
    }

    public void Dispose()
    {
        _framework.Update -= OnFrameworkUpdate;
    }
}
