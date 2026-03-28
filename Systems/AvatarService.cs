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

public sealed class AvatarService : IDisposable
{
    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly ITextureProvider _textures;
    private readonly IPluginLog _log;
    private readonly HttpClient _http;

    private readonly ConcurrentDictionary<string, ISharedImmediateTexture?> _cache = new();

    private readonly string _avatarDir;

    public AvatarService(
        IDalamudPluginInterface pluginInterface,
        ITextureProvider textures,
        IPluginLog log)
    {
        _pluginInterface = pluginInterface;
        _textures = textures;
        _log = log;

        _http = new HttpClient();

        _avatarDir = Path.Combine(_pluginInterface.ConfigDirectory.FullName, "avatars");
        Directory.CreateDirectory(_avatarDir);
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

        if (_cache.ContainsKey(key))
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                var filePath = GetAvatarPath(key);

                if (!File.Exists(filePath))
                {
                    var bytes = await _http.GetByteArrayAsync(url);
                    await File.WriteAllBytesAsync(filePath, bytes);
                }

                ISharedImmediateTexture tex = _textures.GetFromFile(filePath);
                _cache[key] = tex;

            }
            catch (Exception ex)
            {
                _log.Warning($"AvatarService: failed to load avatar '{key}' from '{url}': {ex}");
                _cache[key] = null;
            }
        });
    }

    private string GetAvatarPath(string key)
    {
        var safe = string.Join("_", key.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        if (string.IsNullOrWhiteSpace(safe))
            safe = "avatar";

        return Path.Combine(_avatarDir, safe + ".png");
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
