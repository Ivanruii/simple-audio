namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Minimal UI-thread marshaling abstraction so ViewModels remain independent of WinUI DispatcherQueue and unit-testable.
/// </summary>
public interface IUiDispatcher
{
    bool TryEnqueue(Action action);
}
