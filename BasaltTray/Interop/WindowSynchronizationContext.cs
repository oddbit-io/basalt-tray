using System.Collections.Concurrent;

namespace BasaltTray.Interop;

/// <summary>
/// Brings the continuations of awaited calls back to the thread of a window.
/// A posted callback waits in a queue, and a window message tells the thread to run it.
/// </summary>
/// <remarks>The owner of the window calls <see cref="RunPosted"/> when the window receives the wake message.</remarks>
public class WindowSynchronizationContext : SynchronizationContext
{
    private readonly ConcurrentQueue<Action> _posted = new();
    private readonly NativeWindow _window;
    private readonly uint _wakeMessage;

    public WindowSynchronizationContext(NativeWindow window, uint wakeMessage)
    {
        _window = window;
        _wakeMessage = wakeMessage;
    }

    public override void Post(SendOrPostCallback callback, object? state)
    {
        _posted.Enqueue(() => callback(state));
        _window.Post(_wakeMessage);
    }

    public override SynchronizationContext CreateCopy() => this;

    public void RunPosted()
    {
        while (_posted.TryDequeue(out var callback))
            callback();
    }
}
