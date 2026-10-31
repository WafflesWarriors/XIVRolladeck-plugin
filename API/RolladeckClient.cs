using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using XIVRolladeck.Types;

namespace XIVRolladeck.Api;

public class RolladeckClient : IDisposable
{
    private readonly HttpClient _httpClient;

    private const string BaseUrl         = "https://us-central1-xiv-rolladeck.cloudfunctions.net";
    private const string LiveDJsUrl      = BaseUrl + "/apiLiveDjs";
    private const string VenuesUrl       = BaseUrl + "/apiVenues";
    private const string ParsingRulesUrl = BaseUrl + "/apiParsingRules";
    private const string FavoritesUrl    = BaseUrl + "/getPluginFavorites";
    private const string SyncFavUrl      = BaseUrl + "/syncPluginFavorite";
    private const string ExchangeUrl     = BaseUrl + "/exchangePluginLinkCode";
    private const string UnlinkUrl       = BaseUrl + "/unlinkPluginByToken";

    public RolladeckClient()
    {
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "XIVRolladeck/1.0");
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
    }

    /// <summary>
    /// Lenient parsing for the public feeds: if one field has an unexpected type or value
    /// (e.g. an event plot of "sub" where a number was expected), skip just that field and
    /// log it rather than throwing — otherwise a single odd value empties the whole list.
    /// </summary>
    private static JsonSerializerSettings LenientSettings(string feed) => new()
    {
        Error = (_, e) =>
        {
            Plugin.Log.Warning("[{Feed}] Skipped unreadable field {Path}: {Message}",
                feed, e.ErrorContext.Path ?? "?", e.ErrorContext.Error.Message);
            e.ErrorContext.Handled = true;
        }
    };

    // ── Live DJ feed ──────────────────────────────────────────────────────

    public async Task<LiveDJsResponse?> GetLiveDJsAsync()
    {
        try
        {
            using var response = await _httpClient.GetAsync(LiveDJsUrl).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return JsonConvert.DeserializeObject<LiveDJsResponse>(json, LenientSettings("LiveDJs"));
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("Failed to fetch live DJs: {Message}", ex.Message);
            return null;
        }
    }

    // ── Venue directory ───────────────────────────────────────────────────

    public async Task<VenuesResponse?> GetVenuesAsync()
    {
        try
        {
            using var response = await _httpClient.GetAsync(VenuesUrl).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return JsonConvert.DeserializeObject<VenuesResponse>(json, LenientSettings("Venues"));
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("Failed to fetch venue directory: {Message}", ex.Message);
            return null;
        }
    }

    // ── Account sync ──────────────────────────────────────────────────────

    /// <summary>
    /// Exchange a 6-char link code for a persistent plugin token.
    /// Returns the token string on success, null on failure.
    /// </summary>
    public async Task<string?> ExchangeLinkCodeAsync(string code, string instanceLabel)
    {
        try
        {
            var body    = JsonConvert.SerializeObject(new { code, instanceLabel });
            var content = new StringContent(body, Encoding.UTF8, "application/json");

            using var response = await _httpClient.PostAsync(ExchangeUrl, content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                Plugin.Log.Warning("Link code exchange failed ({Status}): {Body}", (int)response.StatusCode, err);
                return null;
            }

            var json   = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var result = JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
            return result?.GetValueOrDefault("token");
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("ExchangeLinkCodeAsync failed: {Message}", ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Fetch the user's web favorites as two lists of Firestore doc IDs.
    /// Returns null on failure.
    /// </summary>
    public async Task<PluginFavoritesResponse?> GetFavoritesAsync(string pluginToken, bool enriched = false)
    {
        try
        {
            var url = enriched ? FavoritesUrl + "?enriched=true" : FavoritesUrl;
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Add("X-Plugin-Token", pluginToken);

            using var response = await _httpClient.SendAsync(req).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                Plugin.Log.Warning("GetFavorites failed: {Status}", (int)response.StatusCode);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return JsonConvert.DeserializeObject<PluginFavoritesResponse>(json);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("GetFavoritesAsync failed: {Message}", ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Add or remove one Firestore doc ID from the user's web favorites.
    /// </summary>
    public async Task<bool> SyncFavoriteAsync(string pluginToken, string id, bool add)
    {
        try
        {
            var body    = JsonConvert.SerializeObject(new { id, add });
            var content = new StringContent(body, Encoding.UTF8, "application/json");

            using var req = new HttpRequestMessage(HttpMethod.Post, SyncFavUrl);
            req.Content = content;
            req.Headers.Add("X-Plugin-Token", pluginToken);

            using var response = await _httpClient.SendAsync(req).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("SyncFavoriteAsync failed: {Message}", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Revoke this plugin install's token (self-unlink).
    /// </summary>
    public async Task<bool> UnlinkAsync(string pluginToken)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, UnlinkUrl);
            req.Headers.Add("X-Plugin-Token", pluginToken);
            req.Content = new StringContent("{}", Encoding.UTF8, "application/json");

            using var response = await _httpClient.SendAsync(req).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("UnlinkAsync failed: {Message}", ex.Message);
            return false;
        }
    }

    // ── Parsing rules ─────────────────────────────────────────────────────

    public async Task<ParsingRulesResponse?> GetParsingRulesAsync()
    {
        try
        {
            using var response = await _httpClient.GetAsync(ParsingRulesUrl).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return JsonConvert.DeserializeObject<ParsingRulesResponse>(json);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("Failed to fetch parsing rules: {Message}", ex.Message);
            return null;
        }
    }

    public void Dispose() => _httpClient.Dispose();
}

// ── Response types ────────────────────────────────────────────────────────

public class FavoriteEntry
{
    [JsonProperty("id")]   public string? Id   { get; set; }
    [JsonProperty("name")] public string? Name { get; set; }
}

public class PluginFavoritesResponse
{
    [JsonProperty("djs")]    public List<FavoriteEntry> Djs    { get; set; } = new();
    [JsonProperty("venues")] public List<FavoriteEntry> Venues { get; set; } = new();
}

public class ParsingRulesResponse
{
    [JsonProperty("serverAbbreviations")]     public Dictionary<string, string> ServerAbbreviations     { get; set; } = new();
    [JsonProperty("datacenterAbbreviations")] public Dictionary<string, string> DatacenterAbbreviations { get; set; } = new();
    [JsonProperty("districtAbbreviations")]   public Dictionary<string, string> DistrictAbbreviations   { get; set; } = new();
    [JsonProperty("cityStateAbbreviations")]  public Dictionary<string, string> CityStateAbbreviations  { get; set; } = new();
    [JsonProperty("zoneAbbreviations")]       public Dictionary<string, string> ZoneAbbreviations       { get; set; } = new();
}