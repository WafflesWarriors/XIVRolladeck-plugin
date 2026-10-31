using Newtonsoft.Json;
using System;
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

    // Event annotation — non-null when an active Rolladeck event matches this DJ's address
    [JsonProperty("eventName")]  public string? EventName  { get; set; }
    [JsonProperty("eventId")]    public string? EventId    { get; set; }
    [JsonProperty("eventStart")] public string? EventStart { get; set; }
    [JsonProperty("eventEnd")]   public string? EventEnd   { get; set; }
}

public class EventLineupEntry
{
    [JsonProperty("djName")]         public string  DjName         { get; set; } = "";
    [JsonProperty("twitchUsername")] public string? TwitchUsername { get; set; }
    [JsonProperty("djId")]           public string? DjId           { get; set; }
    [JsonProperty("timeSlot")]       public string? TimeSlot       { get; set; }
}

public class RolladeckEvent
{
    [JsonProperty("id")]           public string  Id           { get; set; } = "";
    [JsonProperty("name")]         public string  Name         { get; set; } = "";
    [JsonProperty("startDate")]    public string  StartDate    { get; set; } = "";
    [JsonProperty("endDate")]      public string  EndDate      { get; set; } = "";

    [JsonProperty("venueId")]      public string? VenueId      { get; set; }
    [JsonProperty("venueName")]    public string? VenueName    { get; set; }
    [JsonProperty("venueLogoUrl")] public string? VenueLogoUrl { get; set; }

    [JsonProperty("bannerUrl")]    public string? BannerUrl    { get; set; }
    [JsonProperty("description")]  public string? Description  { get; set; }

    [JsonProperty("isOfficial")]   public bool    IsOfficial   { get; set; }
    [JsonProperty("isFeatured")]   public bool    IsFeatured   { get; set; }
    [JsonProperty("isCharity")]    public bool    IsCharity    { get; set; }
    [JsonProperty("charityInfo")]  public string? CharityInfo  { get; set; }

    [JsonProperty("website")]        public string? Website       { get; set; }
    [JsonProperty("discordServer")]  public string? DiscordServer { get; set; }

    [JsonProperty("lineup")]       public List<EventLineupEntry> Lineup { get; set; } = new();

    [JsonProperty("locationType")] public string? LocationType { get; set; }
    [JsonProperty("district")]     public string? District     { get; set; }
    [JsonProperty("ward")]         public int?    Ward         { get; set; }

    // Event plots aren't always numbers: the API also sends "main" (plots 1–30) or "sub"
    // (plots 31–60) when an event covers a whole division. Binding this to an int? made
    // the entire live-DJ response fail to parse. Keep the raw text and derive from it.
    [JsonProperty("plot")]         public string? PlotText     { get; set; }

    [JsonProperty("server")]       public string? Server       { get; set; }
    [JsonProperty("dataCenter")]   public string? DataCenter   { get; set; }
    [JsonProperty("region")]       public string? Region       { get; set; }

    /// <summary>Numeric plot, or null for "main"/"sub"/empty.</summary>
    [JsonIgnore] public int? Plot => int.TryParse(PlotText, out var p) ? p : null;

    /// <summary>
    /// Plot to pass to Lifestream, mirroring the website: a number as-is, "sub" → 31
    /// (first sub-division plot), "main" or empty → 1.
    /// </summary>
    [JsonIgnore] public int LifestreamPlot => PlotText?.Trim().ToLowerInvariant() switch
    {
        "sub"  => 31,
        "main" => 1,
        _      => Plot ?? 1
    };

    /// <summary>"Plot 12", "Sub-Division", "Main Division", or null when no plot is set.</summary>
    [JsonIgnore] public string? PlotLabel => PlotText?.Trim().ToLowerInvariant() switch
    {
        null or "" => null,
        "sub"      => "Sub-Division",
        "main"     => "Main Division",
        _          => Plot != null ? $"Plot {Plot}" : null
    };

    // Helpers — classify using local time after deserialization
    [JsonIgnore] public bool IsActiveNow =>
        DateTime.TryParse(StartDate, out var s) && DateTime.TryParse(EndDate, out var e) &&
        s.ToUniversalTime() <= DateTime.UtcNow && DateTime.UtcNow <= e.ToUniversalTime().AddMinutes(30);

    [JsonIgnore] public bool IsLaterToday =>
        DateTime.TryParse(StartDate, out var s) &&
        s.ToLocalTime() > DateTime.Now && s.ToLocalTime().Date == DateTime.Now.Date;

    /// <summary>
    /// Formatted address string for display, matching the LiveDJ address style.
    /// </summary>
    [JsonIgnore] public string? FormattedAddress =>
        LocationType == "housing" && District != null && Ward != null
            ? PlotLabel != null ? $"{District}, Ward {Ward}, {PlotLabel}" : $"{District}, Ward {Ward}"
            : null;
}

public class LiveDJsResponse
{
    [JsonProperty("generatedAt")]    public string  GeneratedAt    { get; set; } = "";
    [JsonProperty("cacheExpiresAt")] public string  CacheExpiresAt { get; set; } = "";
    [JsonProperty("count")]          public int     Count          { get; set; }
    [JsonProperty("message")]        public string? Message        { get; set; }
    [JsonProperty("liveDjs")]        public List<LiveDJ>          LiveDjs { get; set; } = new();
    [JsonProperty("events")]         public List<RolladeckEvent>  Events  { get; set; } = new();
}