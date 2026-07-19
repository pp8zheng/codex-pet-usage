using CodexPetUsage.App.Utilities;

namespace CodexPetUsage.Tests;

public sealed class LoggerTests
{
    [Fact]
    public void RedactsRawAndJsonEscapedUserProfiles()
    {
        var raw = Logger.Redact(@"C:\Users\ExampleUser\.codex\logs");
        var escaped = Logger.Redact("C:\\\\Users\\\\ExampleUser\\\\.codex\\\\logs");

        Assert.DoesNotContain("ExampleUser", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ExampleUser", escaped, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[USER]", raw, StringComparison.Ordinal);
        Assert.Contains("[USER]", escaped, StringComparison.Ordinal);
    }

    [Fact]
    public void RedactsTokensAndEmailAddresses()
    {
        var redacted = Logger.Redact("token=secret-value user@example.com");
        Assert.DoesNotContain("secret-value", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("user@example.com", redacted, StringComparison.OrdinalIgnoreCase);
    }
}
