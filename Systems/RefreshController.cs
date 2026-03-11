using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

public class RefreshController : IDisposable
{
    private readonly IFramework _framework;
    private readonly LiveDJService _service;
    private readonly NotificationManager _notifications;

    private readonly TimeSpan _interval = TimeSpan.FromSeconds(30);
    private DateTime _nextRefresh = DateTime.MinValue;

    public IReadOnlyList<LiveDJ> CurrentDJs { get; private set; } = Array.Empty<LiveDJ>();
    public IReadOnlyList<Venue> CurrentVenues { get; private set; } = Array.Empty<Venue>();

    public DateTime LastUpdated { get; private set; } = DateTime.MinValue;

    public event Action? OnDataUpdated;

    public RefreshController(IFramework framework, LiveDJService service, NotificationManager notifications)
    {
        _framework = framework;
        _service = service;
        _notifications = notifications;

        _framework.Update += OnFrameworkUpdate;
        PerformRefresh();
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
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
        _nextRefresh = DateTime.UtcNow + _interval;

        await _service.RefreshAsync();

        CurrentDJs = _service.GetLiveDJs();
        CurrentVenues = _service.GetLiveVenues();

        _notifications.ProcessLiveState(CurrentDJs, CurrentVenues);

        LastUpdated = DateTime.Now;
        OnDataUpdated?.Invoke();
    }

    public void Dispose()
    {
        _framework.Update -= OnFrameworkUpdate;
    }
}