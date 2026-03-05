using System;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json;
using XIVRolladeck.Types;

namespace XIVRolladeck.Api;

public class RolladeckClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private const string API_URL = "https://us-central1-xiv-rolladeck.cloudfunctions.net/apiLiveDjs";

    public RolladeckClient()
    {
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "XIVRolladeck/1.0");
        _httpClient.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<LiveDJsResponse?> GetLiveDJsAsync()
    {
        try
        {
            using var response = await _httpClient.GetAsync(API_URL).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return JsonConvert.DeserializeObject<LiveDJsResponse>(json);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error("Failed to fetch live DJs: {Message}", ex.Message);
            return null;
        }
    }

    public void Dispose() => _httpClient.Dispose();
}