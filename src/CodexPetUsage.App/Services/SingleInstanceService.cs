namespace CodexPetUsage.App.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\CodexPetUsage.SingleInstance";
    private const string SignalName = @"Local\CodexPetUsage.Activate";
    private readonly Mutex mutex;
    private EventWaitHandle? signal;
    private RegisteredWaitHandle? registeredWait;
    private bool disposed;

    public SingleInstanceService()
    {
        mutex = new Mutex(true, MutexName, out var createdNew);
        IsPrimary = createdNew;
        if (IsPrimary)
        {
            signal = new EventWaitHandle(false, EventResetMode.AutoReset, SignalName);
            registeredWait = ThreadPool.RegisterWaitForSingleObject(
                signal,
                (_, _) => SecondInstanceSignaled?.Invoke(),
                null,
                Timeout.Infinite,
                false);
        }
    }

    public bool IsPrimary { get; }

    public event Action? SecondInstanceSignaled;

    public void NotifyPrimary()
    {
        if (IsPrimary)
        {
            return;
        }

        try
        {
            using var existingSignal = EventWaitHandle.OpenExisting(SignalName);
            _ = existingSignal.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The primary instance may still be initializing.
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        _ = registeredWait?.Unregister(null);
        signal?.Dispose();
        if (IsPrimary)
        {
            mutex.ReleaseMutex();
        }

        mutex.Dispose();
    }
}
