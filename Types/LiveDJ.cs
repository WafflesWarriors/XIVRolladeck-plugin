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

    public string Region { get; set; } = "";
    public string District { get; set; } = "";
    public string Ward { get; set; } = "";
    public string Plot { get; set; } = "";
    public string Lifestream { get; set; } = "";

    public string AvatarSmall { get; set; } = "";

    public string LocationType { get; set; } = "";
    public int ViewerCount { get; set; }
    public string StreamTitle { get; set; } = "";

}

public class LiveDJsResponse
{
    public string GeneratedAt { get; set; } = "";
    public string CacheExpiresAt { get; set; } = "";
    public string? Message { get; set; }
    public List<LiveDJ> LiveDjs { get; set; } = new();
}