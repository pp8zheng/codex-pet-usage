using System.ComponentModel;
using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using CodexPetUsage.App.Models;
using CodexPetUsage.App.Services;
using CodexPetUsage.App.Utilities;
using Microsoft.Win32;

namespace CodexPetUsage.App;

public partial class App : System.Windows.Application
{
    private readonly CancellationTokenSource shutdownCancellation = new();
    private readonly SemaphoreSlim connectionGate = new(1, 1);
    private OverlayWindow? overlay;
    private PetWindowTracker? tracker;
    private RateLimitService? rateLimitService;
    private SingleInstanceService? singleInstanceService;
    private TrayService? trayService;
    private SettingsService? settingsService;
    private CacheService? cacheService;
    private StartupService? startupService;
    private AppSettings? settings;
    private DispatcherTimer? maintenanceTimer;
    private RateLimitSnapshot? currentSnapshot;
    private RateLimitConnectionState connectionState = RateLimitConnectionState.Connecting;
    private DateTimeOffset? resetRefreshRequestedFor;
    private DateTimeOffset? lastCountdownDisplayUpdateUtc;
    private string? countdownDisplayText;
    private int reconnectLoopRunning;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Logger.Initialize();

        singleInstanceService = new SingleInstanceService();
        if (!singleInstanceService.IsPrimary)
        {
            singleInstanceService.NotifyPrimary();
            Shutdown();
            return;
        }

        settingsService = new SettingsService();
        cacheService = new CacheService();
        startupService = new StartupService();
        settings = settingsService.Load();
        settings.OverlayOpacityPercent = OverlayAppearance.ClampOpacityPercent(settings.OverlayOpacityPercent);
        currentSnapshot = cacheService.Load()?.ToSnapshot();

        overlay = new OverlayWindow(settings.OverlayGapPx, settings.OverlayOpacityPercent);
        var locator = new PetWindowLocator(settings.ManualPetFingerprint);
        tracker = new PetWindowTracker(locator, overlay, settingsService, settings);
        tracker.Start();
        UpdateOverlayFromCurrent(forceCountdownUpdate: true);

        trayService = new TrayService(startupService.IsEnabled(), settings.OverlayOpacityPercent, GetAboutInfo);
        trayService.RefreshRequested += () => _ = RequestRefreshAsync(force: true);
        trayService.RebindRequested += () => _ = RebindPetAsync();
        trayService.CodexPathSelected += OnCodexPathSelected;
        trayService.OpacityChanged += OnOpacityChanged;
        trayService.StartupChanged += OnStartupChanged;
        trayService.ExitRequested += Shutdown;
        singleInstanceService.SecondInstanceSignaled += OnSecondInstanceSignaled;

        maintenanceTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMinutes(1),
        };
        maintenanceTimer.Tick += OnMaintenanceTick;
        maintenanceTimer.Start();

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        Logger.Information("application-started");
        _ = RestartUsageConnectionAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
        maintenanceTimer?.Stop();
        shutdownCancellation.Cancel();

        if (rateLimitService is not null)
        {
            UnsubscribeRateLimitService(rateLimitService);
            rateLimitService.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        tracker?.Dispose();
        trayService?.Dispose();
        overlay?.Close();
        singleInstanceService?.Dispose();
        Logger.Information("application-stopped");
        connectionGate.Dispose();
        shutdownCancellation.Dispose();
        base.OnExit(e);
    }

    private async Task RestartUsageConnectionAsync()
    {
        await connectionGate.WaitAsync();
        try
        {
            if (shutdownCancellation.IsCancellationRequested || settings is null)
            {
                return;
            }

            if (rateLimitService is not null)
            {
                var previous = rateLimitService;
                rateLimitService = null;
                UnsubscribeRateLimitService(previous);
                await previous.DisposeAsync();
            }

            var codexPath = PathResolver.FindCodexExecutable(settings.CodexExecutablePath);
            if (codexPath is null)
            {
                SetConnectionState(RateLimitConnectionState.CodexNotFound);
                return;
            }

            SetConnectionState(RateLimitConnectionState.Connecting);
            var client = new AppServerClient(new ProcessAppServerTransport(codexPath));
            client.ErrorOutputReceived += line => Logger.Warning($"app-server stderr: {line}");
            var service = new RateLimitService(client);
            rateLimitService = service;
            SubscribeRateLimitService(service);
            await service.StartAsync(shutdownCancellation.Token);
        }
        catch (OperationCanceledException) when (shutdownCancellation.IsCancellationRequested)
        {
            // Normal during application shutdown.
        }
        catch (Exception exception) when (
            exception is AppServerProtocolException or InvalidOperationException or IOException or
                TimeoutException or Win32Exception)
        {
            Logger.Warning($"app-server connection failed: {exception.GetType().Name}: {exception.Message}");
            if (rateLimitService is not null)
            {
                var failedService = rateLimitService;
                rateLimitService = null;
                UnsubscribeRateLimitService(failedService);
                await failedService.DisposeAsync();
            }

            SetConnectionState(RateLimitConnectionState.Disconnected);
            ScheduleReconnect();
        }
        finally
        {
            connectionGate.Release();
        }
    }

    private async Task RequestRefreshAsync(bool force)
    {
        if (connectionState == RateLimitConnectionState.Connecting)
        {
            return;
        }

        var service = rateLimitService;
        if (service is null)
        {
            await RestartUsageConnectionAsync();
            return;
        }

        try
        {
            if (force)
            {
                await service.RefreshAsync(shutdownCancellation.Token);
            }
            else
            {
                await service.RefreshIfDueAsync(shutdownCancellation.Token);
            }
        }
        catch (OperationCanceledException) when (shutdownCancellation.IsCancellationRequested)
        {
            // Normal during application shutdown.
        }
        catch (Exception exception) when (
            exception is AppServerProtocolException or IOException or TimeoutException or InvalidOperationException)
        {
            Logger.Warning($"rate-limit refresh failed: {exception.GetType().Name}: {exception.Message}");
            SetConnectionState(RateLimitConnectionState.Disconnected);
            ScheduleReconnect();
        }
    }

    private void OnSnapshotChanged(RateLimitSnapshot snapshot)
    {
        var resetChanged = currentSnapshot?.ResetsAtUtc != snapshot.ResetsAtUtc;
        currentSnapshot = snapshot;
        resetRefreshRequestedFor = null;
        try
        {
            cacheService?.Save(RateLimitCache.FromSnapshot(snapshot));
        }
        catch (IOException exception)
        {
            Logger.Warning($"cache write failed: {exception.Message}");
        }

        UpdateOverlayFromCurrent(forceCountdownUpdate: resetChanged);
    }

    private void OnRateLimitStateChanged(RateLimitConnectionState state)
    {
        SetConnectionState(state);
        if (state == RateLimitConnectionState.Disconnected)
        {
            ScheduleReconnect();
        }
    }

    private void SetConnectionState(RateLimitConnectionState state)
    {
        connectionState = state;
        if ((state == RateLimitConnectionState.Connecting || state == RateLimitConnectionState.Disconnected) &&
            currentSnapshot is not null)
        {
            UpdateOverlayFromCurrent();
            return;
        }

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

    private void UpdateOverlayFromCurrent(bool forceCountdownUpdate = false)
    {
        var snapshot = currentSnapshot;
        if (snapshot is null)
        {
            SetOverlayText("—%｜连接中");
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var resetBoundaryNeedsUpdate = now >= snapshot.ResetsAtUtc &&
            (lastCountdownDisplayUpdateUtc is null || lastCountdownDisplayUpdateUtc < snapshot.ResetsAtUtc);
        if (forceCountdownUpdate ||
            countdownDisplayText is null ||
            resetBoundaryNeedsUpdate ||
            RefreshPolicy.IsCountdownDisplayRefreshDue(lastCountdownDisplayUpdateUtc, now))
        {
            countdownDisplayText = TimeFormatter.FormatRemaining(snapshot.ResetsAtUtc, now);
            lastCountdownDisplayUpdateUtc = now;
        }

        SetOverlayText($"{snapshot.RemainingPercent}%｜{countdownDisplayText}");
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

    private void OnMaintenanceTick(object? sender, EventArgs eventArgs)
    {
        _ = sender;
        _ = eventArgs;
        UpdateOverlayFromCurrent();

        var snapshot = currentSnapshot;
        if (snapshot is not null && DateTimeOffset.UtcNow >= snapshot.ResetsAtUtc &&
            resetRefreshRequestedFor != snapshot.ResetsAtUtc)
        {
            resetRefreshRequestedFor = snapshot.ResetsAtUtc;
            _ = RequestRefreshAsync(force: true);
            return;
        }

        _ = RequestRefreshAsync(force: false);
    }

    private async Task RebindPetAsync()
    {
        if (tracker is null)
        {
            return;
        }

        var bound = await tracker.RebindManuallyAsync();
        Logger.Information(bound ? "manual-pet-binding succeeded" : "manual-pet-binding cancelled-or-rejected");
    }

    private void OnCodexPathSelected(string path)
    {
        if (settings is null || settingsService is null)
        {
            return;
        }

        settings.CodexExecutablePath = path;
        settingsService.Save(settings);
        Logger.Information("custom-codex-path updated");
        _ = RestartUsageConnectionAsync();
    }

    private void OnStartupChanged(bool enabled)
    {
        if (settings is null || settingsService is null || startupService is null)
        {
            return;
        }

        try
        {
            startupService.SetEnabled(enabled);
            settings.StartWithWindows = enabled;
            settingsService.Save(settings);
            Logger.Information($"startup-enabled={enabled}");
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            Logger.Warning($"startup setting failed: {exception.Message}");
        }
    }

    private void OnOpacityChanged(int opacityPercent)
    {
        if (settings is null || settingsService is null || overlay is null)
        {
            return;
        }

        var normalized = OverlayAppearance.ClampOpacityPercent(opacityPercent);
        settings.OverlayOpacityPercent = normalized;
        settingsService.Save(settings);
        _ = overlay.Dispatcher.BeginInvoke(() => overlay.SetBackgroundOpacity(normalized));
        Logger.Information($"overlay-opacity-percent={normalized}");
    }

    private AboutInfo GetAboutInfo()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.1.1";
        return new AboutInfo(
            version,
            connectionState,
            currentSnapshot?.WindowDurationMinutes,
            currentSnapshot?.UpdatedAtUtc);
    }

    private void OnSecondInstanceSignaled()
    {
        _ = Dispatcher.BeginInvoke(() =>
        {
            trayService?.ShowAlreadyRunningNotice();
            _ = RequestRefreshAsync(force: true);
        });
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs eventArgs)
    {
        _ = sender;
        if (eventArgs.Mode == PowerModes.Resume)
        {
            _ = Dispatcher.BeginInvoke(() => _ = RequestRefreshAsync(force: true));
        }
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs eventArgs)
    {
        _ = sender;
        if (eventArgs.IsAvailable)
        {
            _ = Dispatcher.BeginInvoke(() => _ = RequestRefreshAsync(force: true));
        }
    }

    private void ScheduleReconnect()
    {
        if (shutdownCancellation.IsCancellationRequested ||
            Interlocked.CompareExchange(ref reconnectLoopRunning, 1, 0) != 0)
        {
            return;
        }

        _ = ReconnectLoopAsync();
    }

    private async Task ReconnectLoopAsync()
    {
        try
        {
            foreach (var delay in new[]
                     {
                         TimeSpan.FromSeconds(5),
                         TimeSpan.FromSeconds(15),
                         TimeSpan.FromSeconds(30),
                         TimeSpan.FromMinutes(1),
                         TimeSpan.FromMinutes(5),
                     })
            {
                await Task.Delay(delay, shutdownCancellation.Token);
                await RestartUsageConnectionAsync();
                if (connectionState is RateLimitConnectionState.Connected or
                    RateLimitConnectionState.NotLoggedIn or RateLimitConnectionState.NoData)
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (shutdownCancellation.IsCancellationRequested)
        {
            // Normal during application shutdown.
        }
        finally
        {
            Interlocked.Exchange(ref reconnectLoopRunning, 0);
        }
    }

    private void SubscribeRateLimitService(RateLimitService service)
    {
        service.SnapshotChanged += OnSnapshotChanged;
        service.StateChanged += OnRateLimitStateChanged;
    }

    private void UnsubscribeRateLimitService(RateLimitService service)
    {
        service.SnapshotChanged -= OnSnapshotChanged;
        service.StateChanged -= OnRateLimitStateChanged;
    }
}
