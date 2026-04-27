using Newtonsoft.Json;
using System.Collections.Generic;

namespace XIVRolladeck.Types;

public class VenueInfo
{
    [JsonProperty("id")]         public string  Id         { get; set; } = "";
    [JsonProperty("name")]       public string  Name       { get; set; } = "";
    [JsonProperty("slug")]       public string? Slug       { get; set; }
    [JsonProperty("server")]     public string? Server     { get; set; }
    [JsonProperty("district")]   public string? District   { get; set; }
    [JsonProperty("ward")]       public int?    Ward       { get; set; }
    [JsonProperty("plot")]       public int?    Plot       { get; set; }
    [JsonProperty("datacenter")] public string? Datacenter { get; set; }
    [JsonProperty("region")]     public string? Region     { get; set; }
    [JsonProperty("logoUrl")]    public string? LogoUrl    { get; set; }
    [JsonProperty("bannerUrl")]  public string? BannerUrl  { get; set; }
    [JsonProperty("verified")]   public bool    Verified   { get; set; }
    [JsonProperty("lifestream")] public string? Lifestream { get; set; }
}

public class VenuesResponse
{
    [JsonProperty("generatedAt")] public string          GeneratedAt { get; set; } = "";
    [JsonProperty("count")]       public int             Count       { get; set; }
    [JsonProperty("venues")]      public List<VenueInfo> Venues      { get; set; } = new();
}
