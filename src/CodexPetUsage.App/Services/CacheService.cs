using System.IO;
using System.Text.Json;
using CodexPetUsage.App.Models;

namespace CodexPetUsage.App.Services;

public sealed class CacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public CacheService(string? cachePath = null)
    {
        CachePath = cachePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CodexPetUsage",
            "cache.json");
    }

    public string CachePath { get; }

    public RateLimitCache? Load()
    {
        try
        {
            return File.Exists(CachePath)
                ? JsonSerializer.Deserialize<RateLimitCache>(File.ReadAllText(CachePath), JsonOptions)
                : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            return null;
        }
    }

    public void Save(RateLimitCache cache)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CachePath)!);
        var temporaryPath = CachePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(cache, JsonOptions));
        File.Move(temporaryPath, CachePath, true);
    }
}
