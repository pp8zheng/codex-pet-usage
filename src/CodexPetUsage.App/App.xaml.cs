using System.IO;
using System.ComponentModel;
using System.Windows;
using CodexPetUsage.App.Models;
using CodexPetUsage.App.Services;
using CodexPetUsage.App.Utilities;

namespace CodexPetUsage.App;

public partial class App : System.Windows.Application
{
    private OverlayWindow? overlay;
    private PetWindowTracker? tracker;
    private RateLimitService? rateLimitService;
    private readonly CancellationTokenSource shutdownCancellation = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsService = new SettingsService();
        var settings = settingsService.Load();
        overlay = new OverlayWindow(settings.OverlayGapPx);
        var locator = new PetWindowLocator(settings.ManualPetFingerprint);
        tracker = new PetWindowTracker(locator, overlay, settingsService, settings);
        tracker.Start();
        overlay.SetText("—%｜连接中");
        _ = StartUsageAsync(settings);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        shutdownCancellation.Cancel();
        if (rateLimitService is not null)
        {
            rateLimitService.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        tracker?.Dispose();
        overlay?.Close();
        shutdownCancellation.Dispose();
        base.OnExit(e);
    }

    private async Task StartUsageAsync(AppSettings settings)
    {
        var codexPath = PathResolver.FindCodexExecutable(settings.CodexExecutablePath);
        if (codexPath is null)
        {
            SetOverlayText("—%｜未连接");
            return;
        }

        var transport = new ProcessAppServerTransport(codexPath);
        var client = new AppServerClient(transport);
        rateLimitService = new RateLimitService(client);
        rateLimitService.SnapshotChanged += OnSnapshotChanged;
        rateLimitService.StateChanged += OnRateLimitStateChanged;

        try
        {
            await rateLimitService.StartAsync(shutdownCancellation.Token);
        }
        catch (OperationCanceledException) when (shutdownCancellation.IsCancellationRequested)
        {
            // Normal during application shutdown.
        }
        catch (Exception exception) when (
            exception is AppServerProtocolException or InvalidOperationException or IOException or TimeoutException or Win32Exception)
        {
            SetOverlayText("—%｜未连接");
        }
    }

    private void OnSnapshotChanged(RateLimitSnapshot snapshot)
    {
        var timeText = TimeFormatter.FormatRemaining(snapshot.ResetsAtUtc, DateTimeOffset.UtcNow);
        SetOverlayText($"{snapshot.RemainingPercent}%｜{timeText}");
    }

    private void OnRateLimitStateChanged(RateLimitConnectionState state)
    {
        var text = state switch
        {
            RateLimitConnectionState.Connecting => "—%｜连接中",
            RateLimitConnectionState.CodexNotFound => "—%｜未连接",
            RateLimitConnectionState.NotLoggedIn => "—%｜未登录",
            RateLimitConnectionState.NoData => "—%｜暂无数据",
            RateLimitConnectionState.Disconnected => "—%｜未连接",
            _ => null,
        };
        if (text is not null)
        {
            SetOverlayText(text);
        }
    }

    private void SetOverlayText(string text)
    {
        var currentOverlay = overlay;
        if (currentOverlay is null)
        {
            return;
        }

        _ = currentOverlay.Dispatcher.BeginInvoke(() => currentOverlay.SetText(text));
    }
}
