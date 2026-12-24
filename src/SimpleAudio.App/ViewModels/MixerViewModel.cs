using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.App.Services;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.App.ViewModels;

public sealed partial class MixerViewModel : ObservableObject
{
    private const double HertzPerKilohertz = 1000.0;
    private const int StartIndex = 0;
    private const int EmptyCount = 0;
    private const int LastIndexOffset = 1;
    private const int NotFoundIndex = -1;
    private const string KilohertzFormat = "0.#";
    private const string DefaultTelemetrySummary = "48 kHz · 256 muestras";
    private const string TelemetryMiddleSeparator = " kHz · ";
    private const string TelemetrySamplesSuffix = " muestras";

    private readonly AudioRoutingStateStore _stateStore;
    private readonly IAudioEngineService _engineService;
    private readonly AppSettingsCoordinator _settingsCoordinator;
    private readonly ProfileCoordinatorService _profileCoordinator;
    private readonly IUiDispatcher _uiDispatcher;

    private readonly Dictionary<OutputBusId, OutputBusItemViewModel> _outputVmCache = [];
    private readonly Dictionary<SourceId, AudioSourceItemViewModel> _sourceVmCache = [];
    private readonly bool _isInitialized;
    private bool _isSyncingProfileSelection;

    public ObservableCollection<OutputBusItemViewModel> Outputs { get; } = [];
    public ObservableCollection<AudioSourceItemViewModel> FilteredSources { get; } = [];
    public ObservableCollection<AudioSourceItemViewModel> InputSources { get; } = [];
    public ObservableCollection<AudioSourceItemViewModel> ApplicationSources { get; } = [];
    public ObservableCollection<ProfileItemViewModel> Profiles { get; } = [];

    [ObservableProperty]
    public partial ProfileItemViewModel? SelectedProfile { get; set; }

    [ObservableProperty]
    public partial string TelemetrySummary { get; set; }

    [ObservableProperty]
    public partial bool IsInputSectionEmpty { get; set; }

    [ObservableProperty]
    public partial bool IsApplicationSectionEmpty { get; set; }

    [ObservableProperty]
    public partial bool HasHighlightedOutput { get; set; }

    [ObservableProperty]
    public partial bool ShowLevelMeters { get; set; }

    [ObservableProperty]
    public partial bool IsAdvancedMixerMode { get; set; }

    [ObservableProperty]
    public partial bool IsStandardMixerMode { get; set; }

    [ObservableProperty]
    public partial string SearchQuery { get; set; }

    private OutputBusId? _highlightedOutputId;

    public MixerViewModel(
        AudioRoutingStateStore stateStore,
        IAudioEngineService engineService,
        AppSettingsCoordinator settingsCoordinator,
        ProfileCoordinatorService profileCoordinator,
        IUiDispatcher uiDispatcher)
    {
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(engineService);
        ArgumentNullException.ThrowIfNull(settingsCoordinator);
        ArgumentNullException.ThrowIfNull(profileCoordinator);
        ArgumentNullException.ThrowIfNull(uiDispatcher);

        _stateStore = stateStore;
        _engineService = engineService;
        _settingsCoordinator = settingsCoordinator;
        _profileCoordinator = profileCoordinator;
        _uiDispatcher = uiDispatcher;

        TelemetrySummary = DefaultTelemetrySummary;
        ShowLevelMeters = true;
        IsAdvancedMixerMode = _engineService.CurrentSettings.IsAdvancedMixerMode;
        IsStandardMixerMode = !IsAdvancedMixerMode;
        SearchQuery = string.Empty;
        _isInitialized = true;

        _stateStore.StateChanged += OnStateChanged;
        _engineService.SettingsChanged += OnEngineSettingsChanged;
        _engineService.TelemetryChanged += OnTelemetryChanged;
        _profileCoordinator.ProfilesChanged += OnProfilesChanged;

        SyncFromSnapshot(_stateStore.CurrentSnapshot);
        SyncProfiles();
        SyncTelemetry(_engineService.GetTelemetry());
    }

    public void UpdateMeters(MeterSnapshot meterSnapshot)
    {
        ArgumentNullException.ThrowIfNull(meterSnapshot);

        foreach (OutputBusItemViewModel output in Outputs)
        {
            MeterReading reading = meterSnapshot.OutputLevels.TryGetValue(output.Id, out MeterReading found)
                ? found
                : MeterReading.Silent;
            output.UpdateMeter(reading);
        }

        foreach (AudioSourceItemViewModel source in _sourceVmCache.Values)
        {
            MeterReading reading = meterSnapshot.SourceLevels.TryGetValue(source.Id, out MeterReading found)
                ? found
                : MeterReading.Silent;
            source.UpdateMeter(reading);
        }
    }

    partial void OnSelectedProfileChanged(ProfileItemViewModel? value)
    {
        if (!_isInitialized || _isSyncingProfileSelection || value is null)
        {
            return;
        }

        _profileCoordinator.ApplyProfile(value.Id);
    }

    partial void OnSearchQueryChanged(string value)
    {
        if (!_isInitialized)
        {
            return;
        }

        SyncFromSnapshot(_stateStore.CurrentSnapshot);
    }

    [RelayCommand]
    private void ClearOutputHighlight()
    {
        _highlightedOutputId = null;
        HasHighlightedOutput = false;
        SyncFromSnapshot(_stateStore.CurrentSnapshot);
    }

    [RelayCommand]
    private void SelectStandardView() => SetMixerMode(isAdvanced: false);

    [RelayCommand]
    private void SelectAdvancedView() => SetMixerMode(isAdvanced: true);

    [RelayCommand]
    private void ToggleMuteAll()
    {
        bool nextMuted = !_stateStore.CurrentSnapshot.IsGlobalMuted;
        _stateStore.SetGlobalMuted(nextMuted);
    }

    [RelayCommand]
    private Task RefreshSourcesAsync(CancellationToken cancellationToken) =>
        _engineService.RefreshDevicesAndSessionsAsync(cancellationToken);

    private void ToggleOutputHighlight(OutputBusId outputId)
    {
        _highlightedOutputId = _highlightedOutputId == outputId ? null : outputId;
        HasHighlightedOutput = _highlightedOutputId.HasValue;
        SyncFromSnapshot(_stateStore.CurrentSnapshot);
    }

    private void OnStateChanged(object? sender, RoutingSnapshot snapshot)
    {
        _uiDispatcher.TryEnqueue(() =>
        {
            SyncFromSnapshot(snapshot);
            SyncSelectedProfileFromSnapshot(snapshot);
        });
    }

    private void SetMixerMode(bool isAdvanced)
    {
        if (IsAdvancedMixerMode == isAdvanced)
        {
            return;
        }

        IsAdvancedMixerMode = isAdvanced;
        IsStandardMixerMode = !isAdvanced;

        AudioEngineSettings next = _engineService.CurrentSettings with { IsAdvancedMixerMode = isAdvanced };
        _ = _settingsCoordinator.UpdateSettingsAsync(next);
    }

    private void OnEngineSettingsChanged(object? sender, AudioEngineSettings settings)
    {
        _uiDispatcher.TryEnqueue(() =>
        {
            ShowLevelMeters = settings.ShowLevelMeters;
            IsAdvancedMixerMode = settings.IsAdvancedMixerMode;
            IsStandardMixerMode = !settings.IsAdvancedMixerMode;
            SyncFromSnapshot(_stateStore.CurrentSnapshot);
        });
    }

    private void OnTelemetryChanged(object? sender, AudioEngineTelemetry telemetry)
    {
        _uiDispatcher.TryEnqueue(() => SyncTelemetry(telemetry));
    }

    private void OnProfilesChanged(object? sender, EventArgs e)
    {
        _uiDispatcher.TryEnqueue(SyncProfiles);
    }

    private void SyncTelemetry(AudioEngineTelemetry telemetry)
    {
        string rateText = (telemetry.ActiveSampleRateHz / HertzPerKilohertz).ToString(KilohertzFormat, CultureInfo.InvariantCulture);
        TelemetrySummary = $"{rateText}{TelemetryMiddleSeparator}{telemetry.ActiveBufferSizeSamples}{TelemetrySamplesSuffix}";
    }

    private void SyncProfiles()
    {
        _isSyncingProfileSelection = true;
        try
        {
            ProfileId? activeId = _stateStore.CurrentSnapshot.ActiveProfileId;
            Profiles.Clear();

            foreach (AudioProfile profile in _profileCoordinator.Profiles)
            {
                bool isActive = activeId.HasValue && activeId.Value == profile.Id;
                ProfileItemViewModel vm = new(
                    profile,
                    isActive,
                    id => _profileCoordinator.ApplyProfile(id),
                    id => _profileCoordinator.DuplicateProfileAsync(id),
                    id => _profileCoordinator.DeleteProfileAsync(id));
                Profiles.Add(vm);
            }

            SelectedProfile = Profiles.FirstOrDefault(p => p.IsActive) ?? Profiles.FirstOrDefault();
        }
        finally
        {
            _isSyncingProfileSelection = false;
        }
    }

    private void SyncSelectedProfileFromSnapshot(RoutingSnapshot snapshot)
    {
        _isSyncingProfileSelection = true;
        try
        {
            ProfileId? activeId = snapshot.ActiveProfileId;
            foreach (ProfileItemViewModel profile in Profiles)
            {
                profile.IsActive = activeId.HasValue && profile.Id == activeId.Value;
            }

            if (activeId.HasValue)
            {
                SelectedProfile = Profiles.FirstOrDefault(p => p.IsActive);
            }
        }
        finally
        {
            _isSyncingProfileSelection = false;
        }
    }

    private void SyncFromSnapshot(RoutingSnapshot snapshot)
    {
        int sampleRateHz = _engineService.CurrentSettings.SampleRateHz;
        ShowLevelMeters = _engineService.CurrentSettings.ShowLevelMeters;

        for (int index = StartIndex; index < snapshot.Outputs.Count; index++)
        {
            OutputBus model = snapshot.Outputs[index];
            int routedCount = snapshot.GetSourcesRoutedTo(model.Id).Count;
            bool effectivelyMuted = snapshot.IsOutputEffectivelyMuted(model.Id);
            bool highlighted = _highlightedOutputId.HasValue && _highlightedOutputId.Value == model.Id;

            if (!_outputVmCache.TryGetValue(model.Id, out OutputBusItemViewModel? vm))
            {
                vm = new OutputBusItemViewModel(
                    model,
                    _stateStore,
                    _engineService,
                    ToggleOutputHighlight,
                    (id, enabled) => _stateStore.SetOutputEnabled(id, enabled));
                _outputVmCache[model.Id] = vm;
            }

            vm.SyncFromModel(model, effectivelyMuted, routedCount, sampleRateHz, highlighted, ShowLevelMeters);

            if (index >= Outputs.Count)
            {
                Outputs.Add(vm);
            }
            else if (!ReferenceEquals(Outputs[index], vm))
            {
                Outputs[index] = vm;
            }
        }

        while (Outputs.Count > snapshot.Outputs.Count)
        {
            Outputs.RemoveAt(Outputs.Count - LastIndexOffset);
        }

        IReadOnlyList<AudioSource> filtered = RoutingQueries.FilterSources(snapshot, SourceFilterKind.All, SearchQuery);
        IReadOnlyList<AudioSource> inputs = RoutingQueries.FilterSources(snapshot, SourceFilterKind.Inputs, SearchQuery);
        IReadOnlyList<AudioSource> applications = RoutingQueries.FilterSources(snapshot, SourceFilterKind.Applications, SearchQuery);

        foreach (AudioSource model in filtered)
        {
            IReadOnlySet<OutputBusId> routedOutputs = snapshot.GetOutputsForSource(model.Id);
            bool effectivelyMuted = snapshot.IsSourceEffectivelyMuted(model.Id);
            bool isDimmed = _highlightedOutputId.HasValue && !routedOutputs.Contains(_highlightedOutputId.Value);

            if (!_sourceVmCache.TryGetValue(model.Id, out AudioSourceItemViewModel? vm))
            {
                vm = new AudioSourceItemViewModel(
                    model,
                    _stateStore,
                    _stateStore,
                    (id, enabled) => _stateStore.SetSourceEnabled(id, enabled));
                _sourceVmCache[model.Id] = vm;
            }

            vm.SyncFromModel(model, effectivelyMuted, routedOutputs, sampleRateHz, isDimmed, ShowLevelMeters, snapshot.Outputs);
        }

        SyncSourceCollection(FilteredSources, filtered);
        SyncSourceCollection(InputSources, inputs);
        SyncSourceCollection(ApplicationSources, applications);

        IsInputSectionEmpty = InputSources.Count == EmptyCount;
        IsApplicationSectionEmpty = ApplicationSources.Count == EmptyCount;
    }

    private void SyncSourceCollection(
        ObservableCollection<AudioSourceItemViewModel> target,
        IReadOnlyList<AudioSource> desiredModels)
    {
        HashSet<SourceId> visibleIds = new(desiredModels.Count);
        foreach (AudioSource model in desiredModels)
        {
            visibleIds.Add(model.Id);
        }

        for (int index = target.Count - LastIndexOffset; index >= StartIndex; index--)
        {
            if (!visibleIds.Contains(target[index].Id))
            {
                target.RemoveAt(index);
            }
        }

        for (int index = StartIndex; index < desiredModels.Count; index++)
        {
            AudioSourceItemViewModel desired = _sourceVmCache[desiredModels[index].Id];
            if (index >= target.Count)
            {
                target.Add(desired);
            }
            else if (!ReferenceEquals(target[index], desired))
            {
                int currentIdx = target.IndexOf(desired);
                if (currentIdx != NotFoundIndex)
                {
                    target.Move(currentIdx, index);
                }
                else
                {
                    target.Insert(index, desired);
                }
            }
        }
    }
}
