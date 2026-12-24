using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.App.ViewModels;

public sealed partial class DevicesViewModel : ObservableObject
{
    private const int EmptyCount = 0;
    private const int StartIndex = 0;
    private const int LastIndexOffset = 1;
    private const int NotFoundIndex = -1;
    private const double HertzPerKilohertz = 1000.0;
    private const string KilohertzFormat = "0.#";
    private const string RunningStateLabel = "Activo";
    private const string RestartingStateLabel = "Reiniciando...";
    private const string FaultedStateLabel = "Error";
    private const string StoppedStateLabel = "Detenido";
    private const string InternalMasterClockLabel = "Interno";
    private const string KilohertzUnitSuffix = " kHz";
    private const string MasterClockPrefix = " · Reloj maestro: ";
    private const string DropoutsSeparator = ") · ";
    private const string DropoutsSuffix = " cortes";

    private readonly AudioRoutingStateStore _stateStore;
    private readonly IAudioEngineService _engineService;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly Dictionary<OutputBusId, OutputBusItemViewModel> _outputVmCache = [];
    private readonly Dictionary<SourceId, AudioSourceItemViewModel> _inputVmCache = [];
    private readonly bool _isInitialized;

    public ObservableCollection<OutputBusItemViewModel> FilteredOutputs { get; } = [];
    public ObservableCollection<AudioSourceItemViewModel> FilteredInputs { get; } = [];

    [ObservableProperty]
    public partial DeviceFilterKind SelectedFilter { get; set; }

    [ObservableProperty]
    public partial bool IsFilterAll { get; set; }

    [ObservableProperty]
    public partial bool IsFilterOutputs { get; set; }

    [ObservableProperty]
    public partial bool IsFilterInputs { get; set; }

    [ObservableProperty]
    public partial bool IsFilterVirtual { get; set; }

    [ObservableProperty]
    public partial bool HasFilteredOutputs { get; set; }

    [ObservableProperty]
    public partial bool HasFilteredInputs { get; set; }

    [ObservableProperty]
    public partial string EngineStatusSummary { get; set; }

    [ObservableProperty]
    public partial bool IsRestarting { get; set; }

    [ObservableProperty]
    public partial string SearchQuery { get; set; }

    public DevicesViewModel(
        AudioRoutingStateStore stateStore,
        IAudioEngineService engineService,
        IUiDispatcher uiDispatcher)
    {
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(engineService);
        ArgumentNullException.ThrowIfNull(uiDispatcher);

        _stateStore = stateStore;
        _engineService = engineService;
        _uiDispatcher = uiDispatcher;

        SelectedFilter = DeviceFilterKind.All;
        IsFilterAll = true;
        EngineStatusSummary = string.Empty;
        SearchQuery = string.Empty;
        _isInitialized = true;

        _stateStore.StateChanged += (_, snapshot) => _uiDispatcher.TryEnqueue(() => Refresh(snapshot));
        _engineService.TelemetryChanged += (_, telemetry) => _uiDispatcher.TryEnqueue(() => UpdateEngineSummary(telemetry));

        Refresh(_stateStore.CurrentSnapshot);
        UpdateEngineSummary(_engineService.GetTelemetry());
    }

    partial void OnSearchQueryChanged(string value)
    {
        if (!_isInitialized)
        {
            return;
        }

        Refresh(_stateStore.CurrentSnapshot);
    }

    [RelayCommand]
    private void SelectFilterAll() => SetFilter(DeviceFilterKind.All);

    [RelayCommand]
    private void SelectFilterOutputs() => SetFilter(DeviceFilterKind.Outputs);

    [RelayCommand]
    private void SelectFilterInputs() => SetFilter(DeviceFilterKind.Inputs);

    [RelayCommand]
    private void SelectFilterVirtual() => SetFilter(DeviceFilterKind.VirtualChannels);

    [RelayCommand]
    private Task RefreshDevicesAsync(CancellationToken cancellationToken) =>
        _engineService.RefreshDevicesAndSessionsAsync(cancellationToken);

    [RelayCommand]
    private async Task RestartEngineAsync(CancellationToken cancellationToken)
    {
        IsRestarting = true;
        try
        {
            await _engineService.RestartEngineAsync(cancellationToken);
        }
        finally
        {
            IsRestarting = false;
        }
    }

    private void SetFilter(DeviceFilterKind filter)
    {
        SelectedFilter = filter;
        IsFilterAll = filter == DeviceFilterKind.All;
        IsFilterOutputs = filter == DeviceFilterKind.Outputs;
        IsFilterInputs = filter == DeviceFilterKind.Inputs;
        IsFilterVirtual = filter == DeviceFilterKind.VirtualChannels;
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterOutputs));
        OnPropertyChanged(nameof(IsFilterInputs));
        OnPropertyChanged(nameof(IsFilterVirtual));
        Refresh(_stateStore.CurrentSnapshot);
    }

    private void Refresh(RoutingSnapshot snapshot)
    {
        int sampleRateHz = _engineService.CurrentSettings.SampleRateHz;

        SyncOutputsInPlace(snapshot, sampleRateHz);
        SyncInputsInPlace(snapshot, sampleRateHz);

        HasFilteredOutputs = FilteredOutputs.Count > EmptyCount;
        HasFilteredInputs = FilteredInputs.Count > EmptyCount;
        UpdateEngineSummary(_engineService.GetTelemetry());
    }

    private void SyncOutputsInPlace(RoutingSnapshot snapshot, int sampleRateHz)
    {
        IReadOnlyList<OutputBus> outputs = RoutingQueries.FilterOutputs(snapshot, SelectedFilter, SearchQuery);
        HashSet<OutputBusId> visibleIds = new(outputs.Count);

        foreach (OutputBus output in outputs)
        {
            visibleIds.Add(output.Id);
            if (!_outputVmCache.TryGetValue(output.Id, out OutputBusItemViewModel? vm))
            {
                vm = new OutputBusItemViewModel(
                    output,
                    _stateStore,
                    _engineService,
                    _ => { },
                    (id, enabled) => _stateStore.SetOutputEnabled(id, enabled));
                _outputVmCache[output.Id] = vm;
            }

            vm.SyncFromModel(
                output,
                snapshot.IsOutputEffectivelyMuted(output.Id),
                snapshot.GetSourcesRoutedTo(output.Id).Count,
                sampleRateHz,
                isHighlighted: false);
        }

        for (int index = FilteredOutputs.Count - LastIndexOffset; index >= StartIndex; index--)
        {
            if (!visibleIds.Contains(FilteredOutputs[index].Id))
            {
                FilteredOutputs.RemoveAt(index);
            }
        }

        for (int index = StartIndex; index < outputs.Count; index++)
        {
            OutputBusItemViewModel desired = _outputVmCache[outputs[index].Id];
            if (index >= FilteredOutputs.Count)
            {
                FilteredOutputs.Add(desired);
            }
            else if (!ReferenceEquals(FilteredOutputs[index], desired))
            {
                int currentIdx = FilteredOutputs.IndexOf(desired);
                if (currentIdx != NotFoundIndex)
                {
                    FilteredOutputs.Move(currentIdx, index);
                }
                else
                {
                    FilteredOutputs.Insert(index, desired);
                }
            }
        }
    }

    private void SyncInputsInPlace(RoutingSnapshot snapshot, int sampleRateHz)
    {
        IReadOnlyList<AudioSource> inputs = RoutingQueries.FilterInputDevices(snapshot, SelectedFilter, SearchQuery);
        HashSet<SourceId> visibleIds = new(inputs.Count);

        foreach (AudioSource input in inputs)
        {
            visibleIds.Add(input.Id);
            if (!_inputVmCache.TryGetValue(input.Id, out AudioSourceItemViewModel? vm))
            {
                vm = new AudioSourceItemViewModel(
                    input,
                    _stateStore,
                    _stateStore,
                    (id, enabled) => _stateStore.SetSourceEnabled(id, enabled));
                _inputVmCache[input.Id] = vm;
            }

            vm.SyncFromModel(
                input,
                snapshot.IsSourceEffectivelyMuted(input.Id),
                snapshot.GetOutputsForSource(input.Id),
                sampleRateHz,
                isDimmed: false);
        }

        for (int index = FilteredInputs.Count - LastIndexOffset; index >= StartIndex; index--)
        {
            if (!visibleIds.Contains(FilteredInputs[index].Id))
            {
                FilteredInputs.RemoveAt(index);
            }
        }

        for (int index = StartIndex; index < inputs.Count; index++)
        {
            AudioSourceItemViewModel desired = _inputVmCache[inputs[index].Id];
            if (index >= FilteredInputs.Count)
            {
                FilteredInputs.Add(desired);
            }
            else if (!ReferenceEquals(FilteredInputs[index], desired))
            {
                int currentIdx = FilteredInputs.IndexOf(desired);
                if (currentIdx != NotFoundIndex)
                {
                    FilteredInputs.Move(currentIdx, index);
                }
                else
                {
                    FilteredInputs.Insert(index, desired);
                }
            }
        }
    }

    private void UpdateEngineSummary(AudioEngineTelemetry telemetry)
    {
        string stateText = telemetry.Health switch
        {
            EngineHealthState.Running => RunningStateLabel,
            EngineHealthState.Restarting => RestartingStateLabel,
            EngineHealthState.Faulted => FaultedStateLabel,
            _ => StoppedStateLabel,
        };
        string masterName = string.IsNullOrWhiteSpace(telemetry.MasterClockDeviceName)
            ? InternalMasterClockLabel
            : telemetry.MasterClockDeviceName;
        string rateText = $"{(telemetry.ActiveSampleRateHz / HertzPerKilohertz).ToString(KilohertzFormat, CultureInfo.InvariantCulture)}{KilohertzUnitSuffix}";

        EngineStatusSummary = $"{stateText}{MasterClockPrefix}{masterName} ({rateText}{DropoutsSeparator}{telemetry.DropoutCount}{DropoutsSuffix}";
    }
}
