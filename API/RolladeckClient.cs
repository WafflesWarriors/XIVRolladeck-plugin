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
            var response = await _httpClient.GetAsync(API_URL);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<LiveDJsResponse>(json);
        }
        catch
        {
            return null;
        }
    }

    public void Dispose() => _httpClient.Dispose();
}