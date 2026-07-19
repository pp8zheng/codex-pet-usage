using System.Collections.Concurrent;
using System.Text.Json;
using CodexPetUsage.App.Services;

namespace CodexPetUsage.Tests;

public sealed class AppServerClientTests
{
    [Fact]
    public async Task InitializationHandshakeIsOrdered()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);

        await client.StartAsync(CancellationToken.None);

        Assert.Equal(2, transport.SentLines.Count);
        Assert.Equal("initialize", ReadMethod(transport.SentLines[0]));
        Assert.Equal("initialized", ReadMethod(transport.SentLines[1]));
    }

    [Fact]
    public async Task RateLimitsCannotBeReadBeforeInitialization()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.ReadRateLimitsAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReadsAccountWithoutExposingAccountFields()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await client.StartAsync(CancellationToken.None);
        Assert.True(await client.IsLoggedInAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReadsRateLimitResponse()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await client.StartAsync(CancellationToken.None);

        var result = await client.ReadRateLimitsAsync(CancellationToken.None);

        Assert.Equal(37, result.GetProperty("rateLimits").GetProperty("primary").GetProperty("usedPercent").GetInt32());
    }

    [Fact]
    public async Task DeliversRateLimitUpdatedNotification()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await client.StartAsync(CancellationToken.None);
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.NotificationReceived += (method, _) => completion.TrySetResult(method);

        transport.EmitLine("""
        {"method":"account/rateLimits/updated","params":{"rateLimits":{"primary":{"usedPercent":38}}}}
        """);

        Assert.Equal("account/rateLimits/updated", await completion.Task.WaitAsync(TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public async Task ErrorResponseRaisesProtocolException()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await client.StartAsync(CancellationToken.None);
        transport.ResponseOverride = (method, id) =>
        {
            if (method == "account/rateLimits/read")
            {
                transport.EmitError(id, "rate limit unavailable");
                return true;
            }

            return false;
        };

        var exception = await Assert.ThrowsAsync<AppServerProtocolException>(
            () => client.ReadRateLimitsAsync(CancellationToken.None));
        Assert.Equal("rate limit unavailable", exception.Message);
    }

    [Fact]
    public async Task UnexpectedExitFailsPendingRequest()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await client.StartAsync(CancellationToken.None);
        transport.ResponseOverride = (method, _) => method == "account/rateLimits/read";

        var pending = client.ReadRateLimitsAsync(CancellationToken.None);
        transport.EmitExit();

        await Assert.ThrowsAsync<EndOfStreamException>(() => pending);
    }

    [Fact]
    public async Task InvalidJsonLineIsIgnored()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await client.StartAsync(CancellationToken.None);
        transport.ResponseOverride = (method, id) =>
        {
            if (method != "account/rateLimits/read")
            {
                return false;
            }

            transport.EmitLine("{not-json");
            transport.EmitRateLimits(id);
            return true;
        };

        var result = await client.ReadRateLimitsAsync(CancellationToken.None);
        Assert.True(result.TryGetProperty("rateLimits", out _));
    }

    [Fact]
    public async Task ResponseIdsMustMatchPendingRequest()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await client.StartAsync(CancellationToken.None);
        transport.ResponseOverride = (method, id) =>
        {
            if (method != "account/rateLimits/read")
            {
                return false;
            }

            transport.EmitResult(id + 100, new { ignored = true });
            transport.EmitRateLimits(id);
            return true;
        };

        var result = await client.ReadRateLimitsAsync(CancellationToken.None);
        Assert.True(result.TryGetProperty("rateLimits", out _));
    }

    [Fact]
    public async Task CancellationStopsPendingRequest()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        await client.StartAsync(CancellationToken.None);
        transport.ResponseOverride = (method, _) => method == "account/rateLimits/read";
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.ReadRateLimitsAsync(cancellation.Token));
    }

    [Fact]
    public async Task StandardErrorIsKeptSeparate()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        var errors = new List<string>();
        client.ErrorOutputReceived += errors.Add;
        await client.StartAsync(CancellationToken.None);

        transport.EmitErrorLine("diagnostic only");

        Assert.Equal(["diagnostic only"], errors);
    }

    [Fact]
    public async Task ThreadAndTurnMethodsAreRejectedBeforeTransport()
    {
        var transport = CreateTransport();
        await using var client = new AppServerClient(transport);
        var before = transport.SentLines.Count;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.SendRequestForTestAsync("thread/start", new { }, CancellationToken.None));

        Assert.Contains("not allowed", exception.Message, StringComparison.Ordinal);
        Assert.Equal(before, transport.SentLines.Count);
    }

    [Fact]
    public async Task NewClientCanConnectAfterPreviousTransportExit()
    {
        var firstTransport = CreateTransport();
        await using (var firstClient = new AppServerClient(firstTransport))
        {
            await firstClient.StartAsync(CancellationToken.None);
            firstTransport.EmitExit();
        }

        var secondTransport = CreateTransport();
        await using var secondClient = new AppServerClient(secondTransport);
        await secondClient.StartAsync(CancellationToken.None);
        Assert.True(await secondClient.IsLoggedInAsync(CancellationToken.None));
    }

    private static FakeAppServerTransport CreateTransport() => new();

    private static string? ReadMethod(string line)
    {
        using var document = JsonDocument.Parse(line);
        return document.RootElement.GetProperty("method").GetString();
    }
}

internal sealed class FakeAppServerTransport : IAppServerTransport
{
    public ConcurrentQueue<string> SentQueue { get; } = new();
    public IReadOnlyList<string> SentLines => SentQueue.ToArray();
    public Func<string, long, bool>? ResponseOverride { get; set; }

    public event Action<string>? LineReceived;
    public event Action<string>? ErrorLineReceived;
    public event Action? Exited;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task SendLineAsync(string line, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SentQueue.Enqueue(line);
        using var document = JsonDocument.Parse(line);
        var root = document.RootElement;
        if (!root.TryGetProperty("id", out var idElement))
        {
            return Task.CompletedTask;
        }

        var id = idElement.GetInt64();
        var method = root.GetProperty("method").GetString() ?? string.Empty;
        if (ResponseOverride?.Invoke(method, id) == true)
        {
            return Task.CompletedTask;
        }

        switch (method)
        {
            case "initialize":
                EmitResult(id, new { serverInfo = new { name = "fake", version = "1" } });
                break;
            case "account/read":
                EmitResult(id, new { account = new { type = "chatgpt", planType = "plus" }, requiresOpenaiAuth = true });
                break;
            case "account/rateLimits/read":
                EmitRateLimits(id);
                break;
        }

        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public void EmitLine(string line) => LineReceived?.Invoke(line);
    public void EmitErrorLine(string line) => ErrorLineReceived?.Invoke(line);
    public void EmitExit() => Exited?.Invoke();

    public void EmitResult(long id, object result)
    {
        EmitLine(JsonSerializer.Serialize(new { id, result }));
    }

    public void EmitError(long id, string message)
    {
        EmitLine(JsonSerializer.Serialize(new { id, error = new { code = -32000, message } }));
    }

    public void EmitRateLimits(long id)
    {
        EmitResult(id, new
        {
            rateLimits = new
            {
                limitId = "codex",
                primary = new
                {
                    usedPercent = 37,
                    windowDurationMins = 10080,
                    resetsAt = 1785000000,
                },
            },
        });
    }
}
