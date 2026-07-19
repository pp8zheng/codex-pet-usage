using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace CodexPetUsage.WindowProbe;

internal sealed class EventWatcher : IDisposable
{
    private const uint EventSystemMoveSizeStart = 0x000A;
    private const uint EventSystemMoveSizeEnd = 0x000B;
    private const uint EventObjectDestroy = 0x8001;
    private const uint EventObjectShow = 0x8002;
    private const uint EventObjectHide = 0x8003;
    private const uint EventObjectLocationChange = 0x800B;
    private const uint WineventOutOfContext = 0;
    private const int ObjidWindow = 0;

    private readonly ConcurrentQueue<WindowEventInfo> events = new();
    private readonly WinEventDelegate callback;
    private readonly List<IntPtr> hooks = [];

    public EventWatcher()
    {
        callback = HandleEvent;
    }

    public void Start()
    {
        if (hooks.Count != 0)
        {
            return;
        }

        AddHook(EventSystemMoveSizeStart, EventSystemMoveSizeEnd);
        AddHook(EventObjectDestroy, EventObjectLocationChange);
    }

    public void Stop()
    {
        foreach (var hook in hooks)
        {
            _ = UnhookWinEvent(hook);
        }

        hooks.Clear();
    }

    public IReadOnlyList<WindowEventInfo> Snapshot() => events.ToArray();

    public void Dispose()
    {
        Stop();
        GC.SuppressFinalize(this);
    }

    private void AddHook(uint minimumEvent, uint maximumEvent)
    {
        var hook = SetWinEventHook(
            minimumEvent,
            maximumEvent,
            IntPtr.Zero,
            callback,
            0,
            0,
            WineventOutOfContext);
        if (hook != IntPtr.Zero)
        {
            hooks.Add(hook);
        }
    }

    private void HandleEvent(
        IntPtr hook,
        uint eventType,
        IntPtr hwnd,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime)
    {
        _ = hook;
        _ = childId;
        _ = eventThread;
        _ = eventTime;

        if (hwnd == IntPtr.Zero || (eventType >= EventObjectDestroy && objectId != ObjidWindow))
        {
            return;
        }

        _ = GetWindowThreadProcessId(hwnd, out var processId);
        events.Enqueue(new WindowEventInfo(
            DateTimeOffset.UtcNow,
            EventName(eventType),
            WindowEnumerator.FormatHwnd(hwnd),
            processId,
            WindowEnumerator.TryReadRectangle(hwnd),
            IsWindowVisible(hwnd)));
    }

    private static string EventName(uint eventType) => eventType switch
    {
        EventSystemMoveSizeStart => "EVENT_SYSTEM_MOVESIZESTART",
        EventSystemMoveSizeEnd => "EVENT_SYSTEM_MOVESIZEEND",
        EventObjectDestroy => "EVENT_OBJECT_DESTROY",
        EventObjectShow => "EVENT_OBJECT_SHOW",
        EventObjectHide => "EVENT_OBJECT_HIDE",
        EventObjectLocationChange => "EVENT_OBJECT_LOCATIONCHANGE",
        _ => $"0x{eventType:X}",
    };

    private delegate void WinEventDelegate(
        IntPtr hook,
        uint eventType,
        IntPtr hwnd,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(
        uint eventMinimum,
        uint eventMaximum,
        IntPtr module,
        WinEventDelegate callback,
        uint processId,
        uint threadId,
        uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
}
