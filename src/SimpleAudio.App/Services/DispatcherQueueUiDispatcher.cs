using Microsoft.UI.Dispatching;
using SimpleAudio.Core.Abstractions;

namespace SimpleAudio.App.Services;

public sealed class DispatcherQueueUiDispatcher : IUiDispatcher
{
    private DispatcherQueue? _dispatcherQueue;

    public void Attach(DispatcherQueue dispatcherQueue)
    {
        ArgumentNullException.ThrowIfNull(dispatcherQueue);
        _dispatcherQueue = dispatcherQueue;
    }

    /// <summary>
    /// Always posts asynchronously onto the WinUI <see cref="DispatcherQueue"/> when attached
    /// to prevent synchronous re-entrancy inside active two-way XAML bindings (such as Slider drag events).
    /// </summary>
    public bool TryEnqueue(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_dispatcherQueue is null)
        {
            action();
            return true;
        }

        return _dispatcherQueue.TryEnqueue(() => action());
    }
}
