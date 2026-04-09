using Newtonsoft.Json;
using System.Collections.Generic;

namespace XIVRolladeck.Types;

public class LiveDJ
{
    [JsonProperty("djName")] public string DjName { get; set; } = "";
    [JsonProperty("twitchUrl")] public string TwitchUrl { get; set; } = "";
    [JsonProperty("venueName")] public string? VenueName { get; set; }
    [JsonProperty("slug")] public string? Slug { get; set; }

    [JsonProperty("dataCenter")] public string? DataCenter { get; set; }
    [JsonProperty("world")] public string? World { get; set; }
    [JsonProperty("address")] public string? Address { get; set; }

    [JsonProperty("region")] public string Region { get; set; } = "";
    [JsonProperty("district")] public string? District { get; set; }
    [JsonProperty("ward")] public int? Ward { get; set; }
    [JsonProperty("plot")] public int? Plot { get; set; }
    [JsonProperty("lifestream")] public string? Lifestream { get; set; }

    [JsonProperty("avatarSmall")] public string? AvatarSmall { get; set; }
    [JsonProperty("djBannerUrl")] public string? DjBannerUrl { get; set; }
    [JsonProperty("venueBannerUrl")] public string? VenueBannerUrl { get; set; }
    [JsonProperty("venueLogoUrl")] public string? VenueLogoUrl { get; set; }

    [JsonProperty("locationType")] public string? LocationType { get; set; }
    [JsonProperty("cityState")] public string? CityState { get; set; }
    [JsonProperty("zone")] public string? Zone { get; set; }
    [JsonProperty("coordinates")] public string? Coordinates { get; set; }

    [JsonProperty("viewerCount")] public int ViewerCount { get; set; }
    [JsonProperty("streamTitle")] public string? StreamTitle { get; set; }

    [JsonProperty("djId")]    public string? DjId    { get; set; }
    [JsonProperty("venueId")] public string? VenueId { get; set; }
}

public class LiveDJsResponse
{
    [JsonProperty("generatedAt")] public string GeneratedAt { get; set; } = "";
    [JsonProperty("cacheExpiresAt")] public string CacheExpiresAt { get; set; } = "";
    [JsonProperty("count")] public int Count { get; set; }
    [JsonProperty("message")] public string? Message { get; set; }
    [JsonProperty("liveDjs")] public List<LiveDJ> LiveDjs { get; set; } = new();
}