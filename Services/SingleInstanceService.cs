using System;
using System.Threading;

namespace TerminalStudio.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\TerminalStudio_SingleInstance_Mutex";
    private const string ActivateEventName = @"Local\TerminalStudio_ActivateWindow_Event";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _activateEvent;
    private ManualResetEvent? _shutdownEvent;
    private Thread? _listenerThread;
    private bool _disposed;

    public bool TryAcquirePrimary()
    {
        _mutex = new Mutex(initiallyOwned: true, name: MutexName, out bool createdNew);
        _ownsMutex = createdNew;
        return createdNew;
    }

    public void SignalPrimaryInstance()
    {
        NativeMethods.AllowSetForegroundWindow(NativeMethods.ASFW_ANY);

        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (EventWaitHandle.TryOpenExisting(ActivateEventName, out var activateEvent))
            {
                using (activateEvent)
                {
                    activateEvent.Set();
                    return;
                }
            }

            Thread.Sleep(50);
        }
    }

    public void StartListening(Action onActivateRequested)
    {
        if (!_ownsMutex || _disposed) return;

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _shutdownEvent = new ManualResetEvent(false);

        _listenerThread = new Thread(() =>
        {
            var handles = new WaitHandle[] { _activateEvent, _shutdownEvent };
            while (!_disposed)
            {
                int signaled = WaitHandle.WaitAny(handles);
                if (signaled == 0 && !_disposed)
                {
                    try
                    {
                        onActivateRequested();
                    }
                    catch
                    {
                    }
                }
                else
                {
                    break;
                }
            }
        })
        {
            IsBackground = true,
            Name = "SingleInstanceListener"
        };

        _listenerThread.Start();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _shutdownEvent?.Set();
        _listenerThread?.Join(500);

        _activateEvent?.Dispose();
        _activateEvent = null;

        _shutdownEvent?.Dispose();
        _shutdownEvent = null;

        if (_mutex != null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch
                {
                }
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
