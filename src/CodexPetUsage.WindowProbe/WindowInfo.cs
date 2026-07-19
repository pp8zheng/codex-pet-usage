namespace CodexPetUsage.WindowProbe;

internal sealed record WindowInfo(
    string Hwnd,
    uint ProcessId,
    string? ProcessName,
    string? ProcessPath,
    string? PackageFamilyName,
    string Title,
    string ClassName,
    WindowRectangle Rectangle,
    bool IsVisible,
    bool IsCloaked,
    string OwnerHwnd,
    string Style,
    string ExtendedStyle,
    bool IsTopmost,
    bool IsLayered,
    bool IsToolWindow,
    bool AppearsInTaskbar,
    uint Dpi,
    string MonitorDeviceName);

internal sealed record WindowRectangle(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;
}

internal sealed record WindowEventInfo(
    DateTimeOffset TimestampUtc,
    string EventName,
    string Hwnd,
    uint ProcessId,
    WindowRectangle? Rectangle,
    bool IsVisible);

