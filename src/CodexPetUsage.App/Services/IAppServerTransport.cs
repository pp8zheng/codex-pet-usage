namespace CodexPetUsage.App.Services;

public interface IAppServerTransport : IAsyncDisposable
{
    event Action<string>? LineReceived;
    event Action<string>? ErrorLineReceived;
    event Action? Exited;

    Task StartAsync(CancellationToken cancellationToken);
    Task SendLineAsync(string line, CancellationToken cancellationToken);
}
