using System.Text.Json;
using CodexPetUsage.App.Services;

namespace CodexPetUsage.Tests;

public sealed class RateLimitServiceTests
{
    private static readonly DateTimeOffset UpdatedAt = new(2026, 7, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SelectsWeeklyWindowAcrossMultipleBuckets()
    {
        var snapshot = Select("""
        {
          "rateLimitsByLimitId": {
            "other": {
              "limitId": "other",
              "primary": { "usedPercent": 5, "windowDurationMins": 300, "resetsAt": 1785000000 },
              "secondary": { "usedPercent": 20, "windowDurationMins": 10000, "resetsAt": 1785100000 }
            },
            "codex": {
              "limitId": "codex",
              "limitName": "Weekly Codex",
              "primary": { "usedPercent": 37, "windowDurationMins": 10080, "resetsAt": 1785200000 }
            }
          }
        }
        """);

        Assert.NotNull(snapshot);
        Assert.Equal("codex", snapshot.LimitId);
        Assert.Equal(10080, snapshot.WindowDurationMinutes);
        Assert.Equal(37, snapshot.UsedPercent);
        Assert.Equal("rateLimitsByLimitId.codex.primary", snapshot.SourcePath);
        Assert.False(snapshot.UsedFallback);
    }

    [Fact]
    public void UsesSecondaryWhenItIsWeekly()
    {
        var snapshot = Select("""
        {
          "rateLimits": {
            "limitId": "codex",
            "primary": { "usedPercent": 10, "windowDurationMins": 300, "resetsAt": 1785000000 },
            "secondary": { "usedPercent": 44, "windowDurationMins": 10080, "resetsAt": 1785200000 }
          }
        }
        """);

        Assert.Equal("rateLimits.secondary", snapshot?.SourcePath);
        Assert.Equal(56, snapshot?.RemainingPercent);
    }

    [Fact]
    public void PrefersCodexWhenDurationsTie()
    {
        var snapshot = Select("""
        {
          "rateLimitsByLimitId": {
            "general": {
              "limitId": "general",
              "primary": { "usedPercent": 10, "windowDurationMins": 10080, "resetsAt": 1785000000 }
            },
            "codex": {
              "limitId": "codex",
              "primary": { "usedPercent": 30, "windowDurationMins": 10080, "resetsAt": 1785000000 }
            }
          }
        }
        """);

        Assert.Equal("codex", snapshot?.LimitId);
    }

    [Fact]
    public void PrefersMultiBucketPathOverLegacyMirror()
    {
        var snapshot = Select("""
        {
          "rateLimitsByLimitId": {
            "codex": {
              "limitId": "codex",
              "primary": { "usedPercent": 37, "windowDurationMins": 10080, "resetsAt": 1785000000 }
            }
          },
          "rateLimits": {
            "limitId": "codex",
            "primary": { "usedPercent": 37, "windowDurationMins": 10080, "resetsAt": 1785000000 }
          }
        }
        """);

        Assert.Equal("rateLimitsByLimitId.codex.primary", snapshot?.SourcePath);
    }

    [Fact]
    public void FallsBackToLongestWindowWhenWeeklyIsMissing()
    {
        var snapshot = Select("""
        {
          "rateLimits": {
            "primary": { "usedPercent": 10, "windowDurationMins": 300, "resetsAt": 1785000000 },
            "secondary": { "usedPercent": 20, "windowDurationMins": 1440, "resetsAt": 1785100000 }
          }
        }
        """);

        Assert.Equal(1440, snapshot?.WindowDurationMinutes);
        Assert.True(snapshot?.UsedFallback);
    }

    [Fact]
    public void MissingRequiredFieldsAreIgnored()
    {
        var snapshot = Select("""
        {
          "rateLimits": {
            "primary": { "usedPercent": 10, "resetsAt": 1785000000 },
            "secondary": { "windowDurationMins": 10080, "resetsAt": 1785100000 }
          }
        }
        """);

        Assert.Null(snapshot);
    }

    [Fact]
    public void UnknownFieldsDoNotBreakParsing()
    {
        var snapshot = Select("""
        {
          "futureTopLevel": { "anything": true },
          "rateLimits": {
            "limitId": "codex",
            "futureSnapshotField": [1, 2, 3],
            "primary": {
              "usedPercent": 12,
              "windowDurationMins": 10080,
              "resetsAt": 1785000000,
              "futureWindowField": "ignored"
            }
          }
        }
        """);

        Assert.Equal(88, snapshot?.RemainingPercent);
    }

    private static CodexPetUsage.App.Models.RateLimitSnapshot? Select(string json)
    {
        using var document = JsonDocument.Parse(json);
        return RateLimitService.SelectWeeklyWindow(document.RootElement, UpdatedAt);
    }
}
