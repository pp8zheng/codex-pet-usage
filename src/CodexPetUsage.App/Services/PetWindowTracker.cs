using System.Windows.Threading;
using CodexPetUsage.App.Models;
using CodexPetUsage.App.Native;

namespace CodexPetUsage.App.Services;

public sealed class PetWindowTracker : IDisposable
{
    private const uint EventSystemMoveSizeStart = 0x000A;
    private const uint EventSystemMoveSizeEnd = 0x000B;
    private const uint EventObjectDestroy = 0x8001;
    private const uint EventObjectLocationChange = 0x800B;
    private const uint WinEventOutOfContext = 0;
    private const uint WinEventSkipOwnProcess = 2;
    private const int ObjidWindow = 0;

    private readonly PetWindowLocator locator;
    private readonly OverlayWindow overlay;
    private readonly SettingsService settingsService;
    private readonly AppSettings settings;
    private readonly NativeMethods.WinEventDelegate eventCallback;
    private readonly List<IntPtr> hooks = [];
    private readonly DispatcherTimer healthTimer;
    private readonly DispatcherTimer movementTimer;
    private IntPtr targetHandle;
    private bool movementPending;
    private int failedScans;
    private DateTimeOffset nextScanUtc;
    private bool disposed;

    public PetWindowTracker(
        PetWindowLocator locator,
        OverlayWindow overlay,
        SettingsService settingsService,
        AppSettings settings)
    {
        this.locator = locator;
        this.overlay = overlay;
        this.settingsService = settingsService;
        this.settings = settings;
        eventCallback = OnWindowEvent;

        healthTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2),
        };
        healthTimer.Tick += (_, _) => HealthCheck();

        movementTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(24),
        };
        movementTimer.Tick += (_, _) => FlushMovement();
    }

    public IntPtr TargetHandle => targetHandle;

    public void Start()
    {
        ThrowIfDisposed();
        AddHook(EventSystemMoveSizeStart, EventSystemMoveSizeEnd);
        AddHook(EventObjectDestroy, EventObjectLocationChange);
        healthTimer.Start();
        TryFindAndBind();
    }

    public async Task<bool> RebindManuallyAsync()
    {
        ThrowIfDisposed();
        var selector = new ManualBindingWindow();
        var handle = await selector.SelectAsync();
        if (handle is null)
        {
            return false;
        }

        var window = WindowInfo.TryRead(handle.Value);
        if (window is null || !locator.IsAllowedManualTarget(window))
        {
            return false;
        }

        var fingerprint = PetWindowLocator.CreateFingerprint(window);
        settings.ManualPetFingerprint = fingerprint;
        settingsService.Save(settings);
        locator.SetManualFingerprint(fingerprint);
        Bind(window);
        return true;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        healthTimer.Stop();
        movementTimer.Stop();
        foreach (var hook in hooks)
        {
            _ = NativeMethods.UnhookWinEvent(hook);
        }

        hooks.Clear();
        overlay.HideOverlay();
    }

    private void AddHook(uint minimumEvent, uint maximumEvent)
    {
        var hook = NativeMethods.SetWinEventHook(
            minimumEvent,
            maximumEvent,
            IntPtr.Zero,
            eventCallback,
            0,
            0,
            WinEventOutOfContext | WinEventSkipOwnProcess);
        if (hook != IntPtr.Zero)
        {
            hooks.Add(hook);
        }
    }

    private void OnWindowEvent(
        IntPtr hook,
        uint eventType,
        IntPtr handle,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime)
    {
        _ = hook;
        _ = childId;
        _ = eventThread;
        _ = eventTime;

        if (handle == IntPtr.Zero || handle != targetHandle ||
            (eventType >= EventObjectDestroy && objectId != ObjidWindow))
        {
            return;
        }

        _ = overlay.Dispatcher.BeginInvoke(() =>
        {
            if (eventType == EventObjectDestroy || !NativeMethods.IsWindow(targetHandle))
            {
                LoseTarget();
                return;
            }

            movementPending = true;
            if (!movementTimer.IsEnabled)
            {
                movementTimer.Start();
            }
        });
    }

    private void FlushMovement()
    {
        movementTimer.Stop();
        if (!movementPending)
        {
            return;
        }

        movementPending = false;
        RefreshOverlay();
    }

    private void HealthCheck()
    {
        if (targetHandle != IntPtr.Zero)
        {
            if (!NativeMethods.IsWindow(targetHandle))
            {
                LoseTarget();
            }
            else
            {
                RefreshOverlay();
            }

            return;
        }

        if (DateTimeOffset.UtcNow >= nextScanUtc)
        {
            TryFindAndBind();
        }
    }

    private void TryFindAndBind()
    {
        var candidate = locator.FindBestCandidate();
        if (candidate is not null)
        {
            Bind(candidate);
            return;
        }

        failedScans++;
        var backoffSeconds = Math.Min(30, Math.Pow(2, Math.Min(failedScans, 5)));
        nextScanUtc = DateTimeOffset.UtcNow.AddSeconds(backoffSeconds);
        overlay.HideOverlay();
    }

    private void Bind(WindowInfo window)
    {
        targetHandle = window.Handle;
        failedScans = 0;
        nextScanUtc = DateTimeOffset.MinValue;
        overlay.AttachTo(window);
    }

    private void LoseTarget()
    {
        targetHandle = IntPtr.Zero;
        overlay.HideOverlay();
        failedScans = 0;
        nextScanUtc = DateTimeOffset.UtcNow;
    }

    private void RefreshOverlay()
    {
        var window = WindowInfo.TryRead(targetHandle);
        if (window is null)
        {
            LoseTarget();
            return;
        }

        overlay.AttachTo(window);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
    }
}
