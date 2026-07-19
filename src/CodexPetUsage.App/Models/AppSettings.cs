namespace CodexPetUsage.App.Models;

public sealed class AppSettings
{
    public string? CodexExecutablePath { get; set; }
    public bool StartWithWindows { get; set; }
    public int OverlayGapPx { get; set; } = 4;
    public int OverlayOpacityPercent { get; set; } = 85;
    public PetWindowFingerprint? ManualPetFingerprint { get; set; }
    public string? LastMonitorDeviceName { get; set; }
    public string LogLevel { get; set; } = "Information";
}

public sealed record PetWindowFingerprint(
    string? PackageFamilyName,
    string ProcessName,
    string ClassName,
    bool IsToolWindow,
    bool IsLayered,
    bool IsTopmost,
    int MinimumWidth,
    int MaximumWidth,
    int MinimumHeight,
    int MaximumHeight);
