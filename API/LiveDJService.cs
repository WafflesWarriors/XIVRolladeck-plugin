using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using XIVRolladeck.Api;
using XIVRolladeck.Types;

namespace XIVRolladeck.API;

public class LiveDJService : IDisposable
{
    private readonly RolladeckClient _client = new();
    private readonly TimeSpan _manualCooldown = TimeSpan.FromSeconds(30);

    public IReadOnlyList<LiveDJ> CurrentDJs => _currentDJs;
    public DateTime LastUpdated { get; private set; } = DateTime.MinValue;
    public DateTime CacheExpiresAt { get; private set; } = DateTime.MinValue;
    public bool IsRefreshing { get; private set; } = false;
    public string LastError { get; private set; } = "";

    private List<LiveDJ> _currentDJs = new();
    private DateTime _lastManualRefresh = DateTime.MinValue;

    public bool CanManualRefresh =>
        !IsRefreshing &&
        (DateTime.Now - _lastManualRefresh) >= _manualCooldown;

    public async Task RefreshAsync(bool isManual = false)
    {
        if (IsRefreshing)
            return;

        if (isManual)
            _lastManualRefresh = DateTime.Now;

        IsRefreshing = true;
        LastError = "";

        try 
        { 
            var response = await _client.GetLiveDJsAsync();
            
            if (response == null) 
            { 
                LastError = "Failed to fetch live DJs.";
                return;
            } 
            
            _currentDJs = (response.LiveDjs ?? new List<LiveDJ>()).Where(dj => !string.IsNullOrWhiteSpace(dj.Address)).ToList();
            LastUpdated = DateTime.Now;

            if (DateTime.TryParse(response.CacheExpiresAt, out var expires)) CacheExpiresAt = expires.ToLocalTime();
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

    public TimeSpan TimeUntilCacheExpiry =>
        CacheExpiresAt > DateTime.Now
            ? CacheExpiresAt - DateTime.Now
            : TimeSpan.Zero;

    public void Dispose() => _client.Dispose();
}
