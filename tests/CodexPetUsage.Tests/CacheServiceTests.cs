using System.Text.Json;
using CodexPetUsage.App.Models;
using CodexPetUsage.App.Services;

namespace CodexPetUsage.Tests;

public sealed class CacheServiceTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"CodexPetUsageTests-{Guid.NewGuid():N}");

    [Fact]
    public void SaveAndLoadRoundTripsAllowedFields()
    {
        var service = CreateService();
        var cache = new RateLimitCache(63, 10080, DateTimeOffset.UtcNow.AddDays(4), DateTimeOffset.UtcNow, "codex", "rateLimits.primary");

        service.Save(cache);
        var loaded = service.Load();

        Assert.Equal(cache, loaded);
        using var document = JsonDocument.Parse(File.ReadAllText(service.CachePath));
        Assert.Equal(6, document.RootElement.EnumerateObject().Count());
        Assert.False(document.RootElement.TryGetProperty("accessToken", out _));
    }

    [Fact]
    public void CorruptCacheReturnsNull()
    {
        var service = CreateService();
        Directory.CreateDirectory(directory);
        File.WriteAllText(service.CachePath, "{not-json");
        Assert.Null(service.Load());
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    private CacheService CreateService() => new(Path.Combine(directory, "cache.json"));
}
