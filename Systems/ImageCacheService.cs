using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace XIVRolladeck.Systems;

public sealed class ImageCacheService : IDisposable
{
    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly ITextureProvider _textures;
    private readonly IPluginLog _log;
    private readonly HttpClient _http;

    private readonly ConcurrentDictionary<string, ISharedImmediateTexture?> _cache = new();
    private readonly System.Collections.Generic.HashSet<string> _pending = new();

    // Negative cache: cards call QueueLoad every frame, so without a backoff a
    // permanently failing URL (404, dead host) is re-fetched in a tight loop.
    private readonly ConcurrentDictionary<string, DateTime> _failedAt = new();
    private static readonly TimeSpan FailureRetryDelay = TimeSpan.FromMinutes(5);

    private readonly string _imageDir;
    private const string FallbackBannerKey = "__fallback_banner__";


    public ImageCacheService(
        IDalamudPluginInterface pluginInterface,
        ITextureProvider textures,
        IPluginLog log)
    {
        _pluginInterface = pluginInterface;
        _textures = textures;
        _log = log;

        _http = new HttpClient();

        _imageDir = Path.Combine(_pluginInterface.ConfigDirectory.FullName, "images");
        Directory.CreateDirectory(_imageDir);
    }

    public const string SiteLogoKey = "__rolladeck_logo__";
    public const string SiteLogoUrl = "https://xivrolladeck.com/images/XIVRolladeckLogo.png";

    /// <summary>
    /// Texture for a venue/event logo. When there is no logo URL it falls back to the Rolladeck
    /// logo (the same fallback the live API uses), so rows never show an empty box.
    /// Queues the load as needed; returns null until the image is ready.
    /// </summary>
    public ISharedImmediateTexture? GetLogoOrFallback(string? url, string key)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            QueueLoad(SiteLogoUrl, SiteLogoKey);
            return GetCached(SiteLogoKey);
        }
        QueueLoad(url, key);
        return GetCached(key);
    }

    public ISharedImmediateTexture? GetCached(string key)
    {
        _cache.TryGetValue(key, out var tex);
        return tex;
    }

    public void QueueLoad(string url, string key)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;

        // Allow re-try if a previous attempt resulted in null (failed load).
        // Only skip if we already have a successfully loaded texture.
        if (_cache.TryGetValue(key, out var existing) && existing != null)
            return;

        // Back off after a failure instead of retrying every frame.
        if (_failedAt.TryGetValue(key, out var failedAt) &&
            DateTime.UtcNow - failedAt < FailureRetryDelay)
            return;

        // Prevent spawning duplicate background tasks for the same key
        // while a load is already in flight.
        lock (_pending)
        {
            if (_pending.Contains(key))
                return;
            _pending.Add(key);
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var filePath = GetImagePath(key);
                var urlPath = GetUrlSidecarPath(key);

                // Re-download if the image file is missing OR the stored URL no longer matches.
                // If the file already exists and the URL matches, skip the HTTP fetch and load
                // directly from disk — this covers the case where the file was downloaded in a
                // previous session but the texture hasn't been loaded into memory yet this session.
                bool needsDownload = !File.Exists(filePath) ||
                                     !File.Exists(urlPath) ||
                                     (await File.ReadAllTextAsync(urlPath)).Trim() != url.Trim();

                if (needsDownload)
                {
                    var bytes = await _http.GetByteArrayAsync(url);
                    await File.WriteAllBytesAsync(filePath, bytes);
                    await File.WriteAllTextAsync(urlPath, url.Trim());
                }

                ISharedImmediateTexture tex = _textures.GetFromFile(filePath);
                _cache[key] = tex;
                _failedAt.TryRemove(key, out _);
            }
            catch (Exception ex)
            {
                _log.Warning($"ImageCacheService: failed to load image '{key}' from '{url}': {ex}");
                _cache[key] = null;
                _failedAt[key] = DateTime.UtcNow;
            }
            finally
            {
                lock (_pending)
                    _pending.Remove(key);
            }
        });
    }

    private string GetImagePath(string key)
    {
        var safe = SanitizeKey(key);
        return Path.Combine(_imageDir, safe + ".png");
    }

    private string GetUrlSidecarPath(string key)
    {
        var safe = SanitizeKey(key);
        return Path.Combine(_imageDir, safe + ".url");
    }

    private static string SanitizeKey(string key)
    {
        // Hash the key so filenames are always short regardless of URL length.
        // Firebase and CDN URLs can easily exceed Windows MAX_PATH when combined
        // with the config directory path, causing silent file write failures.
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public ISharedImmediateTexture? GetFallbackBanner()
{
    if (_cache.TryGetValue(FallbackBannerKey, out var cached))
        return cached;

    var path = Path.Combine(_imageDir, "RolladeckBanner.png");
    if (!File.Exists(path))
    {
        _cache[FallbackBannerKey] = null;
        return null;
    }

    try
    {
        var tex = _textures.GetFromFile(path);
        _cache[FallbackBannerKey] = tex;
        return tex;
    }
    catch (Exception ex)
    {
        _log.Warning($"AvatarService: failed to load fallback banner: {ex.Message}");
        _cache[FallbackBannerKey] = null;
        return null;
    }
}

    public void Dispose()
    {
        _http.Dispose();
    }
}