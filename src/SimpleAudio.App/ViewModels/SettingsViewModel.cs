using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.App.Services;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private const int SampleRate44100Index = 0;
    private const int SampleRate48000Index = 1;
    private const int SampleRate96000Index = 2;

    private const int BufferSize128Index = 0;
    private const int BufferSize256Index = 1;
    private const int BufferSize512Index = 2;

    private const int ClockSyncSoftIndex = 0;
    private const int ClockSyncStrictIndex = 1;

    private const string SampleRate44100Label = "44 100 Hz";
    private const string SampleRate48000Label = "48 000 Hz (Recomendado)";
    private const string SampleRate96000Label = "96 000 Hz";

    private const string BufferSize128Label = "128 muestras (2,7 ms)";
    private const string BufferSize256Label = "256 muestras (5,3 ms)";
    private const string BufferSize512Label = "512 muestras (10,6 ms)";

    private const string ClockSyncSoftLabel = "Automática (Suave)";
    private const string ClockSyncStrictLabel = "Estricta";

    private const string DefaultStatusDescription = "Funcionando correctamente · 0 cortes detectados";
    private const string RestartingStatusDescription = "Reiniciando motor de audio...";
    private const string FaultedStatusDescription = "Error en el motor de audio";
    private const string StoppedStatusDescription = "Motor detenido";
    private const string RunningStatusPrefix = "Funcionando correctamente · ";
    private const string RunningStatusSuffix = " cortes detectados";

    private readonly IAudioEngineService _engineService;
    private readonly AppSettingsCoordinator _settingsCoordinator;
    private readonly IStartupRegistrationService _startupRegistration;
    private readonly ISystemLauncher _systemLauncher;
    private readonly IUiDispatcher _uiDispatcher;
    private bool _isSyncing;

    public IReadOnlyList<string> SampleRateOptions { get; } =
    [
        SampleRate44100Label,
        SampleRate48000Label,
        SampleRate96000Label,
    ];

    public IReadOnlyList<string> BufferSizeOptions { get; } =
    [
        BufferSize128Label,
        BufferSize256Label,
        BufferSize512Label,
    ];

    public IReadOnlyList<string> ClockSyncOptions { get; } =
    [
        ClockSyncSoftLabel,
        ClockSyncStrictLabel,
    ];

    [ObservableProperty]
    public partial int SelectedSampleRateIndex { get; set; }

    [ObservableProperty]
    public partial int SelectedBufferSizeIndex { get; set; }

    [ObservableProperty]
    public partial int SelectedClockSyncIndex { get; set; }

    [ObservableProperty]
    public partial bool AutoReconnectUsb { get; set; }

    [ObservableProperty]
    public partial bool LaunchOnStartupMinimized { get; set; }

    [ObservableProperty]
    public partial bool ShowLevelMeters { get; set; }

    [ObservableProperty]
    public partial bool IsAdvancedMixerMode { get; set; }

    [ObservableProperty]
    public partial string EngineStatusDescription { get; set; }

    [ObservableProperty]
    public partial bool IsRestarting { get; set; }

    public SettingsViewModel(
        IAudioEngineService engineService,
        AppSettingsCoordinator settingsCoordinator,
        IStartupRegistrationService startupRegistration,
        ISystemLauncher systemLauncher,
        IUiDispatcher uiDispatcher)
    {
        ArgumentNullException.ThrowIfNull(engineService);
        ArgumentNullException.ThrowIfNull(settingsCoordinator);
        ArgumentNullException.ThrowIfNull(startupRegistration);
        ArgumentNullException.ThrowIfNull(systemLauncher);
        ArgumentNullException.ThrowIfNull(uiDispatcher);

        _engineService = engineService;
        _settingsCoordinator = settingsCoordinator;
        _startupRegistration = startupRegistration;
        _systemLauncher = systemLauncher;
        _uiDispatcher = uiDispatcher;

        EngineStatusDescription = DefaultStatusDescription;

        _engineService.SettingsChanged += (_, settings) => _uiDispatcher.TryEnqueue(() => SyncFromSettings(settings));
        _engineService.TelemetryChanged += (_, telemetry) => _uiDispatcher.TryEnqueue(() => UpdateTelemetry(telemetry));
        SyncFromSettings(_engineService.CurrentSettings);
        UpdateTelemetry(_engineService.GetTelemetry());
    }

    partial void OnSelectedSampleRateIndexChanged(int value) => PushSettings();
    partial void OnSelectedBufferSizeIndexChanged(int value) => PushSettings();
    partial void OnSelectedClockSyncIndexChanged(int value) => PushSettings();
    partial void OnAutoReconnectUsbChanged(bool value) => PushSettings();

    partial void OnLaunchOnStartupMinimizedChanged(bool value)
    {
        if (!_isSyncing)
        {
            _startupRegistration.SetRegistered(value, startMinimized: true);
        }

        PushSettings();
    }

    partial void OnShowLevelMetersChanged(bool value) => PushSettings();
    partial void OnIsAdvancedMixerModeChanged(bool value) => PushSettings();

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

    [RelayCommand]
    private async Task OpenWindowsColorsAsync()
    {
        _ = await _systemLauncher.OpenWindowsColorsSettingsAsync();
    }

    private void SyncFromSettings(AudioEngineSettings settings)
    {
        _isSyncing = true;
        try
        {
            SelectedSampleRateIndex = settings.SampleRateHz switch
            {
                AudioEngineSettings.SampleRate44100Hz => SampleRate44100Index,
                AudioEngineSettings.SampleRate96000Hz => SampleRate96000Index,
                _ => SampleRate48000Index,
            };

            SelectedBufferSizeIndex = settings.BufferSizeSamples switch
            {
                AudioEngineSettings.BufferSize128Samples => BufferSize128Index,
                AudioEngineSettings.BufferSize512Samples => BufferSize512Index,
                _ => BufferSize256Index,
            };

            SelectedClockSyncIndex = settings.ClockSyncMode == ClockSyncMode.Strict
                ? ClockSyncStrictIndex
                : ClockSyncSoftIndex;
            AutoReconnectUsb = settings.AutoReconnectUsb;
            LaunchOnStartupMinimized = _startupRegistration.IsRegistered();
            ShowLevelMeters = settings.ShowLevelMeters;
            IsAdvancedMixerMode = settings.IsAdvancedMixerMode;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void PushSettings()
    {
        if (_isSyncing)
        {
            return;
        }

        int sampleRate = SelectedSampleRateIndex switch
        {
            SampleRate44100Index => AudioEngineSettings.SampleRate44100Hz,
            SampleRate96000Index => AudioEngineSettings.SampleRate96000Hz,
            _ => AudioEngineSettings.SampleRate48000Hz,
        };

        int bufferSize = SelectedBufferSizeIndex switch
        {
            BufferSize128Index => AudioEngineSettings.BufferSize128Samples,
            BufferSize512Index => AudioEngineSettings.BufferSize512Samples,
            _ => AudioEngineSettings.BufferSize256Samples,
        };

        AudioEngineSettings next = new()
        {
            SampleRateHz = sampleRate,
            BufferSizeSamples = bufferSize,
            ClockSyncMode = SelectedClockSyncIndex == ClockSyncStrictIndex ? ClockSyncMode.Strict : ClockSyncMode.Soft,
            AutoReconnectUsb = AutoReconnectUsb,
            LaunchOnStartupMinimized = LaunchOnStartupMinimized,
            ShowLevelMeters = ShowLevelMeters,
            IsAdvancedMixerMode = IsAdvancedMixerMode,
        };

        _ = _settingsCoordinator.UpdateSettingsAsync(next);
    }

    private void UpdateTelemetry(AudioEngineTelemetry telemetry)
    {
        EngineStatusDescription = telemetry.Health switch
        {
            EngineHealthState.Restarting => RestartingStatusDescription,
            EngineHealthState.Faulted => FaultedStatusDescription,
            EngineHealthState.Stopped => StoppedStatusDescription,
            _ => $"{RunningStatusPrefix}{telemetry.DropoutCount}{RunningStatusSuffix}",
        };
    }
}
