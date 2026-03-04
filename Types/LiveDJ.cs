using System.Collections.Generic;

namespace XIVRolladeck.Types;

public class LiveDJ
{
    public string DjName { get; set; } = "";
    public string TwitchUrl { get; set; } = "";
    public string? VenueName { get; set; }
    public string? DataCenter { get; set; }
    public string? World { get; set; }
    public string? Address { get; set; }
}

public class LiveDJsResponse
{
    public string GeneratedAt { get; set; } = "";
    public string CacheExpiresAt { get; set; } = "";
    public string? Message { get; set; }
    public List<LiveDJ> LiveDjs { get; set; } = new();
}