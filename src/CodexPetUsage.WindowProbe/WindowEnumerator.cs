using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace CodexPetUsage.WindowProbe;

internal static class WindowEnumerator
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const uint GwOwner = 4;
    private const long WsExTopmost = 0x00000008L;
    private const long WsExToolWindow = 0x00000080L;
    private const long WsExAppWindow = 0x00040000L;
    private const long WsExLayered = 0x00080000L;
    private const uint DwmwaCloaked = 14;
    private const uint MonitorDefaultToNearest = 2;
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const int ErrorInsufficientBuffer = 122;

    public static IReadOnlyList<WindowInfo> Enumerate()
    {
        var windows = new List<WindowInfo>();
        EnumWindows((hwnd, _) =>
        {
            try
            {
                windows.Add(ReadWindow(hwnd));
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
            {
                Console.Error.WriteLine($"Could not inspect 0x{hwnd.ToInt64():X}: {exception.Message}");
            }

            return true;
        }, IntPtr.Zero);

        return windows
            .OrderBy(window => window.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(window => window.Hwnd, StringComparer.Ordinal)
            .ToArray();
    }

    public static WindowInfo ReadWindow(IntPtr hwnd)
    {
        _ = GetWindowThreadProcessId(hwnd, out var processId);
        var owner = GetWindow(hwnd, GwOwner);
        var style = GetWindowLongValue(hwnd, GwlStyle);
        var extendedStyle = GetWindowLongValue(hwnd, GwlExStyle);
        var visible = IsWindowVisible(hwnd);
        var rectangle = TryReadRectangle(hwnd);
        var process = ReadProcess(processId);
        var monitor = ReadMonitor(hwnd);

        return new WindowInfo(
            Hwnd: FormatHwnd(hwnd),
            ProcessId: processId,
            ProcessName: process.Name,
            ProcessPath: process.Path,
            PackageFamilyName: ReadPackageFamilyName(processId),
            Title: ReadText(hwnd, GetWindowText),
            ClassName: ReadText(hwnd, GetClassName),
            Rectangle: rectangle ?? new WindowRectangle(0, 0, 0, 0),
            IsVisible: visible,
            IsCloaked: IsCloaked(hwnd),
            OwnerHwnd: FormatHwnd(owner),
            Style: $"0x{style:X16}",
            ExtendedStyle: $"0x{extendedStyle:X16}",
            IsTopmost: (extendedStyle & WsExTopmost) != 0,
            IsLayered: (extendedStyle & WsExLayered) != 0,
            IsToolWindow: (extendedStyle & WsExToolWindow) != 0,
            AppearsInTaskbar: visible && ((extendedStyle & WsExAppWindow) != 0 ||
                (owner == IntPtr.Zero && (extendedStyle & WsExToolWindow) == 0)),
            Dpi: GetDpiForWindow(hwnd),
            MonitorDeviceName: monitor);
    }

    public static WindowRectangle? TryReadRectangle(IntPtr hwnd)
    {
        return GetWindowRect(hwnd, out var rectangle)
            ? new WindowRectangle(rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom)
            : null;
    }

    private static string ReadText(IntPtr hwnd, WindowTextReader reader)
    {
        var buffer = new StringBuilder(1024);
        _ = reader(hwnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    private static (string? Name, string? Path) ReadProcess(uint processId)
    {
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return (process.ProcessName, QueryProcessPath(processId));
        }
        catch (ArgumentException)
        {
            return (null, null);
        }
    }

    private static string? QueryProcessPath(uint processId)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var capacity = 32768;
            var path = new StringBuilder(capacity);
            return QueryFullProcessImageName(process, 0, path, ref capacity) ? path.ToString() : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    private static string? ReadPackageFamilyName(uint processId)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            uint length = 0;
            var result = GetPackageFamilyName(process, ref length, null);
            if (result != ErrorInsufficientBuffer || length == 0)
            {
                return null;
            }

            var familyName = new StringBuilder((int)length);
            return GetPackageFamilyName(process, ref length, familyName) == 0
                ? familyName.ToString()
                : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    private static string ReadMonitor(IntPtr hwnd)
    {
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
        return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info)
            ? info.DeviceName
            : string.Empty;
    }

    private static bool IsCloaked(IntPtr hwnd)
    {
        return DwmGetWindowAttribute(hwnd, DwmwaCloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0;
    }

    private static long GetWindowLongValue(IntPtr hwnd, int index)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr(hwnd, index).ToInt64() : GetWindowLong(hwnd, index);
    }

    internal static string FormatHwnd(IntPtr hwnd) => $"0x{hwnd.ToInt64():X}";

    private delegate bool EnumWindowsCallback(IntPtr hwnd, IntPtr parameter);
    private delegate int WindowTextReader(IntPtr hwnd, StringBuilder text, int maximumCount);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public NativeRectangle Monitor;
        public NativeRectangle WorkArea;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maximumCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int maximumCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRectangle rectangle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx monitorInfo);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint attribute, out int value, int valueSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetPackageFamilyName(IntPtr process, ref uint packageFamilyNameLength, StringBuilder? packageFamilyName);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}

