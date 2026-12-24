using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.App.ViewModels;

/// <summary>
/// ViewModel backing the taskbar Quick Sound Flyout, sharing live state directly with <see cref="MixerViewModel"/>.
/// </summary>
public sealed partial class QuickVolumeFlyoutViewModel : ObservableObject
{
    private const int StartIndex = 0;
    private const int LastIndexOffset = 1;
    private const int MaxQuickSourcesCount = 4;
    private const string MuteAllText = "Silenciar todo";
    private const string UnmuteAllText = "Activar todo";

    private readonly AudioRoutingStateStore _stateStore;
    private readonly IUiDispatcher _uiDispatcher;

    public MixerViewModel Mixer { get; }

    public ObservableCollection<AudioSourceItemViewModel> QuickSources { get; } = [];

    [ObservableProperty]
    public partial bool IsGlobalMuted { get; set; }

    [ObservableProperty]
    public partial string MuteAllLabel { get; set; }

    public event EventHandler? OpenMainWindowRequested;
    public event EventHandler? OpenSettingsRequested;

    public QuickVolumeFlyoutViewModel(
        MixerViewModel mixerViewModel,
        AudioRoutingStateStore stateStore,
        IUiDispatcher uiDispatcher)
    {
        ArgumentNullException.ThrowIfNull(mixerViewModel);
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(uiDispatcher);

        Mixer = mixerViewModel;
        _stateStore = stateStore;
        _uiDispatcher = uiDispatcher;

        MuteAllLabel = MuteAllText;

        _stateStore.StateChanged += (_, snapshot) => _uiDispatcher.TryEnqueue(() => Sync(snapshot));
        Mixer.FilteredSources.CollectionChanged += (_, _) => SyncQuickSources();

        Sync(_stateStore.CurrentSnapshot);
    }

    [RelayCommand]
    private void ToggleMuteAll()
    {
        _stateStore.SetGlobalMuted(!_stateStore.CurrentSnapshot.IsGlobalMuted);
    }

    [RelayCommand]
    private void OpenMainWindow() => OpenMainWindowRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void OpenSettings() => OpenSettingsRequested?.Invoke(this, EventArgs.Empty);

    private void Sync(RoutingSnapshot snapshot)
    {
        IsGlobalMuted = snapshot.IsGlobalMuted;
        MuteAllLabel = IsGlobalMuted ? UnmuteAllText : MuteAllText;
        SyncQuickSources();
    }

    /// <summary>
    /// Synchronizes the top quick-source items in-place without clearing active Slider containers mid-drag.
    /// </summary>
    private void SyncQuickSources()
    {
        int targetCount = Math.Min(MaxQuickSourcesCount, Mixer.FilteredSources.Count);

        for (int index = StartIndex; index < targetCount; index++)
        {
            AudioSourceItemViewModel desired = Mixer.FilteredSources[index];
            if (index >= QuickSources.Count)
            {
                QuickSources.Add(desired);
            }
            else if (!ReferenceEquals(QuickSources[index], desired))
            {
                QuickSources[index] = desired;
            }
        }

        while (QuickSources.Count > targetCount)
        {
            QuickSources.RemoveAt(QuickSources.Count - LastIndexOffset);
        }
    }
}
