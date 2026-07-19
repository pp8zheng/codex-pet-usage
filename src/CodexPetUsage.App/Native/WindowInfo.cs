using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace CodexPetUsage.App.Native;

public sealed record WindowInfo(
    IntPtr Handle,
    uint ProcessId,
    string ProcessName,
    string? ProcessPath,
    string? PackageFamilyName,
    string Title,
    string ClassName,
    NativeRectangle Rectangle,
    bool IsVisible,
    bool IsCloaked,
    IntPtr OwnerHandle,
    long Style,
    long ExtendedStyle,
    uint Dpi)
{
    public bool IsTopmost => (ExtendedStyle & NativeMethods.WsExTopmost) != 0;
    public bool IsLayered => (ExtendedStyle & NativeMethods.WsExLayered) != 0;
    public bool IsToolWindow => (ExtendedStyle & NativeMethods.WsExToolWindow) != 0;
    public bool AppearsInTaskbar => IsVisible &&
        ((ExtendedStyle & NativeMethods.WsExAppWindow) != 0 ||
         (OwnerHandle == IntPtr.Zero && !IsToolWindow));
    public bool HasCaption => (Style & NativeMethods.WsCaption) == NativeMethods.WsCaption;

    public static WindowInfo? TryRead(IntPtr handle)
    {
        if (handle == IntPtr.Zero || !NativeMethods.IsWindow(handle) ||
            !NativeMethods.GetWindowRect(handle, out var rectangle))
        {
            return null;
        }

        _ = NativeMethods.GetWindowThreadProcessId(handle, out var processId);
        string processName;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            processName = process.ProcessName;
        }
        catch (ArgumentException)
        {
            return null;
        }

        return new WindowInfo(
            handle,
            processId,
            processName,
            NativeMethods.QueryProcessPath(processId),
            NativeMethods.QueryPackageFamilyName(processId),
            ReadText(handle, NativeMethods.GetWindowText),
            ReadText(handle, NativeMethods.GetClassName),
            rectangle,
            NativeMethods.IsWindowVisible(handle),
            NativeMethods.IsWindowCloaked(handle),
            NativeMethods.GetWindow(handle, NativeMethods.GwOwner),
            NativeMethods.GetWindowStyle(handle),
            NativeMethods.GetWindowExtendedStyle(handle),
            NativeMethods.GetDpiForWindow(handle));
    }

    private static string ReadText(IntPtr handle, NativeMethods.WindowTextReader reader)
    {
        var buffer = new StringBuilder(1024);
        _ = reader(handle, buffer, buffer.Capacity);
        return buffer.ToString();
    }
}

[StructLayout(LayoutKind.Sequential)]
public struct NativeRectangle
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}

[StructLayout(LayoutKind.Sequential)]
public struct NativePoint
{
    public int X;
    public int Y;
}
