using System.Collections.Concurrent;
using System.IO;
using System.Text.Json;

namespace CodexPetUsage.App.Services;

public sealed class AppServerClient : IAsyncDisposable
{
    private static readonly HashSet<string> AllowedRequestMethods = new(StringComparer.Ordinal)
    {
        "initialize",
        "account/read",
        "account/login/start",
        "account/rateLimits/read",
    };

    private static readonly HashSet<string> AllowedNotificationMethods = new(StringComparer.Ordinal)
    {
        "initialized",
    };

    private readonly IAppServerTransport transport;
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> pendingRequests = new();
    private long nextRequestId;
    private bool initialized;
    private bool disposed;

    public AppServerClient(IAppServerTransport transport)
    {
        this.transport = transport;
        transport.LineReceived += OnLineReceived;
        transport.Exited += OnTransportExited;
    }

    public event Action<string, JsonElement>? NotificationReceived;
    public event Action? ConnectionClosed;
    public event Action<string>? ErrorOutputReceived
    {
        add => transport.ErrorLineReceived += value;
        remove => transport.ErrorLineReceived -= value;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        await transport.StartAsync(cancellationToken);
        _ = await SendRequestCoreAsync(
            "initialize",
            new
            {
                clientInfo = new
                {
                    name = "codex_pet_usage",
                    title = "Codex Pet Usage",
                    version = "0.1.0",
                },
            },
            cancellationToken);
        await SendNotificationAsync("initialized", new { }, cancellationToken);
        initialized = true;
    }

    public async Task<bool> IsLoggedInAsync(CancellationToken cancellationToken)
    {
        EnsureInitialized();
        var response = await SendRequestCoreAsync(
            "account/read",
            new { refreshToken = false },
            cancellationToken);
        var result = GetResult(response);
        return result.TryGetProperty("account", out var account) && account.ValueKind == JsonValueKind.Object;
    }

    public async Task<JsonElement> ReadRateLimitsAsync(CancellationToken cancellationToken)
    {
        EnsureInitialized();
        var response = await SendRequestCoreAsync(
            "account/rateLimits/read",
            new { },
            cancellationToken);
        return GetResult(response).Clone();
    }

    internal Task<JsonElement> SendRequestForTestAsync(
        string method,
        object parameters,
        CancellationToken cancellationToken) =>
        SendRequestCoreAsync(method, parameters, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        transport.LineReceived -= OnLineReceived;
        transport.Exited -= OnTransportExited;
        FailPending(new ObjectDisposedException(nameof(AppServerClient)));
        await transport.DisposeAsync();
    }

    private async Task<JsonElement> SendRequestCoreAsync(
        string method,
        object parameters,
        CancellationToken cancellationToken)
    {
        if (!AllowedRequestMethods.Contains(method))
        {
            throw new InvalidOperationException($"App Server method '{method}' is not allowed.");
        }

        ObjectDisposedException.ThrowIf(disposed, this);
        var id = Interlocked.Increment(ref nextRequestId);
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!pendingRequests.TryAdd(id, completion))
        {
            throw new InvalidOperationException("Could not register App Server request.");
        }

        try
        {
            var payload = JsonSerializer.Serialize(new { method, id, @params = parameters });
            await transport.SendLineAsync(payload, cancellationToken);
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
        }
        finally
        {
            pendingRequests.TryRemove(id, out _);
        }
    }

    private async Task SendNotificationAsync(
        string method,
        object parameters,
        CancellationToken cancellationToken)
    {
        if (!AllowedNotificationMethods.Contains(method))
        {
            throw new InvalidOperationException($"App Server notification '{method}' is not allowed.");
        }

        var payload = JsonSerializer.Serialize(new { method, @params = parameters });
        await transport.SendLineAsync(payload, cancellationToken);
    }

    private void OnLineReceived(string line)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            return;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.TryGetProperty("id", out var idElement) && idElement.TryGetInt64(out var id))
            {
                if (!pendingRequests.TryGetValue(id, out var completion))
                {
                    return;
                }

                if (root.TryGetProperty("error", out var error))
                {
                    var message = error.TryGetProperty("message", out var messageElement)
                        ? messageElement.GetString()
                        : "Unknown App Server error.";
                    completion.TrySetException(new AppServerProtocolException(message ?? "Unknown App Server error."));
                }
                else
                {
                    completion.TrySetResult(root.Clone());
                }

                return;
            }

            if (root.TryGetProperty("method", out var methodElement) &&
                methodElement.GetString() is { } method &&
                root.TryGetProperty("params", out var parameters))
            {
                NotificationReceived?.Invoke(method, parameters.Clone());
            }
        }
    }

    private void OnTransportExited()
    {
        FailPending(new EndOfStreamException("The App Server process exited."));
        ConnectionClosed?.Invoke();
    }

    private void FailPending(Exception exception)
    {
        foreach (var pending in pendingRequests.Values)
        {
            pending.TrySetException(exception);
        }
    }

    private static JsonElement GetResult(JsonElement response)
    {
        if (!response.TryGetProperty("result", out var result))
        {
            throw new AppServerProtocolException("App Server response did not contain a result.");
        }

        return result;
    }

    private void EnsureInitialized()
    {
        if (!initialized)
        {
            throw new InvalidOperationException("App Server initialization has not completed.");
        }
    }
}

public sealed class AppServerProtocolException : Exception
{
    public AppServerProtocolException(string message)
        : base(message)
    {
    }
}
