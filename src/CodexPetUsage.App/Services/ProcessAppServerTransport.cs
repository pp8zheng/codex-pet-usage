using System.Diagnostics;
using System.IO;

namespace CodexPetUsage.App.Services;

public sealed class ProcessAppServerTransport : IAppServerTransport
{
    private readonly string codexPath;
    private readonly SemaphoreSlim writeLock = new(1, 1);
    private readonly CancellationTokenSource disposeCancellation = new();
    private Process? process;
    private Task? outputTask;
    private Task? errorTask;
    private bool disposed;

    public ProcessAppServerTransport(string codexPath)
    {
        this.codexPath = codexPath;
    }

    public event Action<string>? LineReceived;
    public event Action<string>? ErrorLineReceived;
    public event Action? Exited;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (process is not null)
        {
            throw new InvalidOperationException("The App Server transport is already started.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var processStartInfo = CreateStartInfo(codexPath);
        process = new Process
        {
            StartInfo = processStartInfo,
            EnableRaisingEvents = true,
        };
        process.Exited += (_, _) => Exited?.Invoke();
        if (!process.Start())
        {
            throw new InvalidOperationException("Could not start codex app-server.");
        }

        outputTask = ReadLinesAsync(process.StandardOutput, LineReceived, disposeCancellation.Token);
        errorTask = ReadLinesAsync(process.StandardError, ErrorLineReceived, disposeCancellation.Token);
        return Task.CompletedTask;
    }

    public async Task SendLineAsync(string line, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var activeProcess = process ?? throw new InvalidOperationException("The App Server transport is not started.");
        if (activeProcess.HasExited)
        {
            throw new EndOfStreamException("The App Server process has exited.");
        }

        await writeLock.WaitAsync(cancellationToken);
        try
        {
            await activeProcess.StandardInput.WriteLineAsync(line.AsMemory(), cancellationToken);
            await activeProcess.StandardInput.FlushAsync(cancellationToken);
        }
        finally
        {
            writeLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        disposeCancellation.Cancel();
        var activeProcess = process;
        if (activeProcess is not null)
        {
            try
            {
                activeProcess.StandardInput.Close();
                if (!activeProcess.HasExited)
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                    await activeProcess.WaitForExitAsync(timeout.Token);
                }
            }
            catch (OperationCanceledException)
            {
                if (!activeProcess.HasExited)
                {
                    activeProcess.Kill(true);
                }
            }
            catch (InvalidOperationException)
            {
                // The process has already completed or was never fully initialized.
            }

            activeProcess.Dispose();
        }

        await IgnoreCancellationAsync(outputTask);
        await IgnoreCancellationAsync(errorTask);
        writeLock.Dispose();
        disposeCancellation.Dispose();
    }

    private static ProcessStartInfo CreateStartInfo(string path)
    {
        var extension = Path.GetExtension(path);
        var info = new ProcessStartInfo
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        if (extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".bat", StringComparison.OrdinalIgnoreCase))
        {
            info.FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
            info.Arguments = $"/d /s /c \"\"{path}\" app-server --stdio\"";
        }
        else
        {
            info.FileName = path;
            info.ArgumentList.Add("app-server");
            info.ArgumentList.Add("--stdio");
        }

        return info;
    }

    private static async Task ReadLinesAsync(
        StreamReader reader,
        Action<string>? handler,
        CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken);
                if (line is null)
                {
                    break;
                }

                handler?.Invoke(line);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal during disposal.
        }
    }

    private static async Task IgnoreCancellationAsync(Task? task)
    {
        if (task is null)
        {
            return;
        }

        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
            // Normal during disposal.
        }
    }
}
