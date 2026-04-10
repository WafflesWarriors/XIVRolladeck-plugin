# XIV Rolladeck API Documentation
## Dalamud Plugin Integration Guide

### Base URL
```
https://us-central1-xiv-rolladeck.cloudfunctions.net/apiLiveDjs
```

---

### Authentication
**No authentication required.** This is a public read-only endpoint.

---

### Rate Limiting
- **Maximum**: 1 request per 30 seconds per IP
- **Recommended**: Poll every 5 minutes
- **Cache TTL**: 120 seconds (responses are cached server-side)

Polling more frequently than every 2 minutes will return cached data without reducing latency.

---

### Request

**Method**: `GET`

**Headers**: None required

**Example**:
```bash
curl https://us-central1-xiv-rolladeck.cloudfunctions.net/apiLiveDjs
```

---

### Response Format

#### Success (200 OK)
```json
{
  "generatedAt": "2026-03-28T21:00:00.000Z",
  "cacheExpiresAt": "2026-03-28T21:02:00.000Z",
  "count": 1,
  "liveDjs": [
    {
      "djName": "DJ Neon",
      "twitchUrl": "https://twitch.tv/djneon",
      "venueName": "The Crystal Lounge",
      "slug": "the-crystal-lounge-balmung",
      "dataCenter": "Crystal",
      "world": "Balmung",
      "address": "Lavender Beds, Ward 12, Plot 8",
      "district": "Lavender Beds",
      "ward": 12,
      "plot": 8,
      "lifestream": "/li Balmung Lavender Beds 12 8",
      "avatarSmall": "https://static-cdn.jtvnw.net/jtv_user_pictures/...",
      "djBannerUrl": "https://firebasestorage.googleapis.com/...",
      "venueBannerUrl": "https://firebasestorage.googleapis.com/...",
      "venueLogoUrl": "https://firebasestorage.googleapis.com/...",
      "locationType": "housing",
      "cityState": null,
      "zone": null,
      "coordinates": null,
      "viewerCount": 42,
      "streamTitle": "🎵 DJ Neon @ The Crystal Lounge | Crystal | LB W12 P8",
      "djId": "dj-1769141951305",
      "venueId": "venue-1769732219724"
    }
  ]
}
```

#### No DJs Live (200 OK)
```json
{
  "generatedAt": "2026-03-28T21:00:00.000Z",
  "cacheExpiresAt": "2026-03-28T21:02:00.000Z",
  "message": "No DJs currently live",
  "liveDjs": []
}
```

---

### Field Reference

#### Top-Level Response Fields

| Field | Type | Description | Nullable |
|-------|------|-------------|----------|
| `generatedAt` | ISO 8601 string | When the response was generated | No |
| `cacheExpiresAt` | ISO 8601 string | When the server cache expires | No |
| `count` | number | Number of live DJs in this response | No* |
| `message` | string | Human-readable status (only present when `liveDjs` is empty) | Yes |
| `liveDjs` | array | List of currently live DJs | No |

*`count` is omitted on the empty-list response.

#### Per-DJ Fields

| Field | Type | Description | Nullable |
|-------|------|-------------|----------|
| `djName` | string | DJ's display name | No |
| `twitchUrl` | string | Full Twitch stream URL | No |
| `venueName` | string | Name of the matched Rolladeck venue | Yes |
| `slug` | string | Venue slug for profile URL (`/venue/{slug}`) | Yes |
| `dataCenter` | string | FFXIV datacenter (e.g. `"Crystal"`) | Yes |
| `world` | string | FFXIV world/server (e.g. `"Balmung"`) | Yes |
| `address` | string | Legacy formatted location string | Yes |
| `district` | string | Housing district (e.g. `"Lavender Beds"`) | Yes |
| `ward` | number | Ward number | Yes |
| `plot` | number | Plot number | Yes |
| `lifestream` | string | Ready-to-use `/li` command string | Yes |
| `avatarSmall` | string | DJ's Twitch profile avatar URL | Yes |
| `djBannerUrl` | string | DJ's Rolladeck banner image URL (800×200) | Yes |
| `venueBannerUrl` | string | Venue's Rolladeck banner image URL | Yes |
| `venueLogoUrl` | string | Venue logo URL; falls back to the XIV Rolladeck site logo if the venue has no logo set. `null` only when no venue is matched. | Yes |
| `locationType` | string | `"housing"`, `"city-state"`, or `"open-world"` | Yes |
| `cityState` | string | City-state name for non-housing locations | Yes |
| `zone` | string | Open-world zone name | Yes |
| `coordinates` | string | Open-world coordinates (e.g. `"15, 30"`) | Yes |
| `viewerCount` | number | Current Twitch viewer count | No |
| `streamTitle` | string | Current Twitch stream title | Yes |
| `djId` | string | Firestore doc ID for the DJ (e.g. `"dj-1769141951305"`). Used for account sync. | Yes |
| `venueId` | string | Firestore doc ID for the matched venue (e.g. `"venue-1769732219724"`). `null` if no venue matched. | Yes |

---

### Location Types

The `locationType` field indicates what kind of location the DJ is streaming from, which affects which other location fields are populated:

| `locationType` | Populated fields | Example `address` |
|----------------|-----------------|-------------------|
| `"housing"` | `district`, `ward`, `plot`, `lifestream` | `"Lavender Beds, Ward 12, Plot 8"` |
| `"city-state"` | `cityState` | `"Limsa Lominsa"` |
| `"open-world"` | `zone`, `coordinates` | `"Il Mheg (15, 30)"` |

> **Prefer `lifestream` over parsing `address`** — the `lifestream` field gives you the exact `/li` command string ready to use, including world. No parsing required.

---

### Image URL Notes

- **`djBannerUrl`** — Present if the DJ has uploaded a banner on their Rolladeck profile. `null` otherwise. Dimensions: 800×200px.
- **`venueBannerUrl`** — Present if the matched venue has a banner on their Rolladeck profile. `null` if no venue matched or no banner uploaded.
- **`venueLogoUrl`** — Present whenever a venue is matched. Falls back to `https://xivrolladeck.com/images/XIVRolladeckLogo.png` if the venue has no logo uploaded. `null` only when there is no matched venue.

---

### C# Example (Dalamud)

```csharp
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json;

public class LiveDJ
{
    [JsonProperty("djName")]       public string DjName { get; set; }
    [JsonProperty("twitchUrl")]    public string TwitchUrl { get; set; }
    [JsonProperty("venueName")]    public string? VenueName { get; set; }
    [JsonProperty("slug")]         public string? Slug { get; set; }
    [JsonProperty("dataCenter")]   public string? DataCenter { get; set; }
    [JsonProperty("world")]        public string? World { get; set; }
    [JsonProperty("address")]      public string? Address { get; set; }
    [JsonProperty("district")]     public string? District { get; set; }
    [JsonProperty("ward")]         public int? Ward { get; set; }
    [JsonProperty("plot")]         public int? Plot { get; set; }
    [JsonProperty("lifestream")]   public string? Lifestream { get; set; }
    [JsonProperty("avatarSmall")]  public string? AvatarSmall { get; set; }
    [JsonProperty("djBannerUrl")]  public string? DjBannerUrl { get; set; }
    [JsonProperty("venueBannerUrl")] public string? VenueBannerUrl { get; set; }
    [JsonProperty("venueLogoUrl")] public string? VenueLogoUrl { get; set; }
    [JsonProperty("locationType")] public string? LocationType { get; set; }
    [JsonProperty("cityState")]    public string? CityState { get; set; }
    [JsonProperty("zone")]         public string? Zone { get; set; }
    [JsonProperty("coordinates")]  public string? Coordinates { get; set; }
    [JsonProperty("viewerCount")]  public int ViewerCount { get; set; }
    [JsonProperty("streamTitle")]  public string? StreamTitle { get; set; }
    [JsonProperty("djId")]         public string? DjId { get; set; }
    [JsonProperty("venueId")]      public string? VenueId { get; set; }
}

public class LiveDJsResponse
{
    [JsonProperty("generatedAt")]    public string GeneratedAt { get; set; }
    [JsonProperty("cacheExpiresAt")] public string CacheExpiresAt { get; set; }
    [JsonProperty("count")]          public int Count { get; set; }
    [JsonProperty("message")]        public string? Message { get; set; }
    [JsonProperty("liveDjs")]        public List<LiveDJ> LiveDjs { get; set; }
}

public class XIVRolladeckAPI
{
    private readonly HttpClient _httpClient;
    private readonly string _apiUrl = "https://us-central1-xiv-rolladeck.cloudfunctions.net/apiLiveDjs";

    public XIVRolladeckAPI()
    {
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "YourPluginName/1.0");
    }

    public async Task<LiveDJsResponse> GetLiveDJsAsync()
    {
        var response = await _httpClient.GetAsync(_apiUrl);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        return JsonConvert.DeserializeObject<LiveDJsResponse>(json);
    }
}
```

---

### Recommended Implementation Pattern

```csharp
// Call this every 5 minutes (300 seconds)
public async Task RefreshLiveDJs()
{
    try
    {
        var data = await _api.GetLiveDJsAsync();

        if (data.LiveDjs.Count == 0)
        {
            // No DJs live - clear your UI or show message
            ClearLiveDJList();
            return;
        }

        // Update your UI with live DJs
        UpdateLiveDJList(data.LiveDjs);

        // Optional: Use cacheExpiresAt to schedule next refresh
        var expiresAt = DateTime.Parse(data.CacheExpiresAt);
        var nextRefresh = expiresAt.AddSeconds(10); // Small buffer
    }
    catch (Exception ex)
    {
        // Log error, retry in 5 minutes
        // Inject IPluginLog via [PluginService] in your plugin class
        Log.Error($"Failed to fetch live DJs: {ex.Message}");
    }
}
```

---

### Lifestream Integration

Use the `lifestream` field directly — no parsing needed:

```csharp
public void TeleportToDJ(LiveDJ dj)
{
    if (!string.IsNullOrEmpty(dj.Lifestream))
    {
        // Execute via Dalamud's command handler
        // Example: "/li Balmung Lavender Beds 12 8"
        Chat.SendMessage(dj.Lifestream);
    }
}
```

---

### Error Handling

| Status Code | Meaning | Action |
|-------------|---------|--------|
| 200 | Success | Parse response normally |
| 405 | Method Not Allowed | Use GET, not POST/PUT |
| 500 | Server Error | Retry in 5 minutes |

---

### Changelog

| Version | Date | Changes |
|---------|------|---------|
| 1.4 | 2026-04-08 | Added `djId`, `venueId` — Firestore doc IDs for plugin account sync |
| 1.3 | 2026-03-28 | Added `djBannerUrl`, `venueBannerUrl`, `venueLogoUrl` (with site logo fallback) |
| 1.2 | 2026-03-01 | Added `avatarSmall`, `viewerCount`, `streamTitle` |
| 1.1 | 2026-03-01 | Added `slug`, `district`, `ward`, `plot`, `lifestream`, `locationType`, `cityState`, `zone`, `coordinates`, `count` |
| 1.0 | 2026-03-01 | Initial release |

---

### Support

For questions or issues:
- **Website**: https://xivrolladeck.com
- **API Issues**: Contact the XIV Rolladeck admin team

---

## Quick Reference Card

```
Endpoint: GET /apiLiveDjs
Poll:     Every 5 minutes
Auth:     None
Cache:    2 minutes server-side

Core fields:
  djName          — display name
  twitchUrl       — stream URL
  world           — Balmung, Gilgamesh, etc.
  lifestream      — ready-to-use /li command (preferred over parsing address)
  avatarSmall     — DJ's Twitch avatar
  djBannerUrl     — DJ profile banner (null if none)
  venueName       — matched venue name (null if unmatched)
  venueLogoUrl    — venue logo (falls back to site logo; null if no venue)
  venueBannerUrl  — venue banner (null if none or no venue)
  viewerCount     — current viewer count
  djId            — Firestore doc ID for account sync (null if DJ not in Rolladeck)
  venueId         — Firestore doc ID for account sync (null if no matched venue)
```
