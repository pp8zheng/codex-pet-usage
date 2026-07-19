using System.Runtime.InteropServices;
using System.Text;

namespace CodexPetUsage.App.Native;

internal static class NativeMethods
{
    public const int GwlStyle = -16;
    public const int GwlExStyle = -20;
    public const uint GwOwner = 4;
    public const uint GaRoot = 2;
    public const long WsCaption = 0x00C00000L;
    public const long WsExTopmost = 0x00000008L;
    public const long WsExTransparent = 0x00000020L;
    public const long WsExToolWindow = 0x00000080L;
    public const long WsExAppWindow = 0x00040000L;
    public const long WsExLayered = 0x00080000L;
    public const long WsExNoActivate = 0x08000000L;
    public const uint SwpNoActivate = 0x0010;
    public const uint SwpShowWindow = 0x0040;
    public const uint MonitorDefaultToNearest = 2;
    public const uint DwmwaCloaked = 14;
    public const uint ProcessQueryLimitedInformation = 0x1000;
    public const int ErrorInsufficientBuffer = 122;
    public static readonly IntPtr HwndTopmost = new(-1);

    public delegate bool EnumWindowsCallback(IntPtr handle, IntPtr parameter);
    public delegate int WindowTextReader(IntPtr handle, StringBuilder text, int maximumCount);
    public delegate void WinEventDelegate(
        IntPtr hook,
        uint eventType,
        IntPtr handle,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime);

    public static IReadOnlyList<IntPtr> EnumerateTopLevelWindows()
    {
        var handles = new List<IntPtr>();
        _ = EnumWindows((handle, _) =>
        {
            handles.Add(handle);
            return true;
        }, IntPtr.Zero);
        return handles;
    }

    public static long GetWindowStyle(IntPtr handle) => GetWindowLongValue(handle, GwlStyle);
    public static long GetWindowExtendedStyle(IntPtr handle) => GetWindowLongValue(handle, GwlExStyle);

    public static void SetWindowExtendedStyle(IntPtr handle, long style)
    {
        if (IntPtr.Size == 8)
        {
            _ = SetWindowLongPtr(handle, GwlExStyle, new IntPtr(style));
        }
        else
        {
            _ = SetWindowLong(handle, GwlExStyle, unchecked((int)style));
        }
    }

    public static bool IsWindowCloaked(IntPtr handle)
    {
        return DwmGetWindowAttribute(handle, DwmwaCloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0;
    }

    public static NativeRectangle GetMonitorWorkArea(IntPtr handle)
    {
        var monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info)
            ? info.WorkArea
            : new NativeRectangle
            {
                Left = 0,
                Top = 0,
                Right = GetSystemMetrics(0),
                Bottom = GetSystemMetrics(1),
            };
    }

    public static string? QueryProcessPath(uint processId)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var capacity = 32768;
            var result = new StringBuilder(capacity);
            return QueryFullProcessImageName(process, 0, result, ref capacity) ? result.ToString() : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    public static string? QueryPackageFamilyName(uint processId)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            uint length = 0;
            if (GetPackageFamilyName(process, ref length, null) != ErrorInsufficientBuffer || length == 0)
            {
                return null;
            }

            var result = new StringBuilder((int)length);
            return GetPackageFamilyName(process, ref length, result) == 0 ? result.ToString() : null;
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    private static long GetWindowLongValue(IntPtr handle, int index)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr(handle, index).ToInt64() : GetWindowLong(handle, index);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRectangle Monitor;
        public NativeRectangle WorkArea;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr handle, StringBuilder text, int maximumCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr handle, StringBuilder text, int maximumCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr handle, out NativeRectangle rectangle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(IntPtr handle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr handle);

    [DllImport("user32.dll")]
    public static extern IntPtr GetWindow(IntPtr handle, uint command);

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr handle, uint flags);

    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(NativePoint point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr handle);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(
        IntPtr handle,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(
        uint eventMinimum,
        uint eventMaximum,
        IntPtr module,
        WinEventDelegate callback,
        uint processId,
        uint threadId,
        uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr handle, int index, int value);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr handle, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr handle, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr handle, uint attribute, out int value, int valueSize);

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
