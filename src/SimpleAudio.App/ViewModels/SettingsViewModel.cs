using System.Globalization;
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

    private const int GainBoostAutoIndex = 0;
    private const int GainBoostDspOnlyIndex = 1;
    private const int GainBoostApoOnlyIndex = 2;

    private const string SampleRate44100Label = "44 100 Hz";
    private const string SampleRate48000Label = "48 000 Hz (Recomendado)";
    private const string SampleRate96000Label = "96 000 Hz";

    private const string BufferSize128Label = "128 muestras (2,7 ms)";
    private const string BufferSize256Label = "256 muestras (5,3 ms)";
    private const string BufferSize512Label = "512 muestras (10,6 ms)";

    private const string ClockSyncSoftLabel = "Automática (Suave)";
    private const string ClockSyncStrictLabel = "Estricta";

    private const string GainBoostAutoLabel = "Automático (DSP + APO)";
    private const string GainBoostDspOnlyLabel = "Solo DSP (Puentes / Virtual)";
    private const string GainBoostApoOnlyLabel = "Solo Equalizer APO";

    private const string DefaultGainBoostDescription = "Motor híbrido (DSP con limitador suave + Equalizer APO) · Hasta +12 dB";
    private const string ApoDetectedGainBoostDescription = "Equalizer APO detectado · Amplificación directa + DSP con limitador suave hasta +12 dB";
    private const string ApoReadOnlyGainBoostDescription = "Equalizer APO detectado sin permisos de escritura · Ejecuta como administrador o habilita escritura en EqualizerAPO\\config";
    private const string ApoMissingGainBoostDescription = "Equalizer APO no detectado · Usará DSP con limitador suave en puentes y canales compatibles";

    private const string DefaultStatusDescription = "Funcionando correctamente · 0 cortes detectados";
    private const string RestartingStatusDescription = "Reiniciando motor de audio...";
    private const string FaultedStatusDescription = "Error en el motor de audio";
    private const string StoppedStatusDescription = "Motor detenido";
    private const string RunningStatusPrefix = "Funcionando correctamente · ";
    private const string RunningStatusSuffix = " cortes detectados";

    private const string EmptyText = "";
    private const string CompletedGlyph = "\uE930";
    private const string DownloadGlyph = "\uE896";
    private const string RefreshGlyph = "\uE72C";
    private const string SyncGlyph = "\uE895";
    private const string InfoGlyph = "\uE946";
    private const string TimeFormatHoursMinutes = "HH:mm";
    private const string UpToDateHeader = "Todo está actualizado";
    private const string CheckingHeader = "Buscando actualizaciones…";
    private const string AvailableHeaderPrefix = "Actualización disponible · v";
    private const string DownloadingHeaderPrefix = "Descargando versión ";
    private const string ReadyHeaderPrefix = "Actualización lista para instalar · v";
    private const string UnavailableHeader = "Actualizaciones no disponibles";
    private const string ErrorHeader = "No se pudo actualizar";
    private const string InstalledVersionPrefix = "Versión instalada: ";
    private const string LastCheckedSeparator = " · Última comprobación: hoy, ";
    private const string CheckingDescription = "Comprobando nuevas versiones en GitHub Releases";
    private const string DefaultReleaseSummary = "Mejoras de estabilidad en el motor de audio y correcciones";
    private const string SummarySeparator = " · ";
    private const string DownloadingDescriptionSuffix = " % completado · Puedes seguir usando la aplicación";
    private const string ReadyDescription = "Reinicia la aplicación para completar la actualización";
    private const string UnavailableDescriptionSuffix = " · Ejecución sin instalador de Velopack";
    private const string DefaultErrorDescription = "Comprueba tu conexión e inténtalo de nuevo";
    private const string CheckUpdatesButtonText = "Buscar actualizaciones";
    private const string CheckingButtonText = "Buscando…";
    private const string EllipsisSuffix = "…";
    private const double ZeroProgress = 0.0;

    private readonly IAudioEngineService _engineService;
    private readonly AppSettingsCoordinator _settingsCoordinator;
    private readonly IStartupRegistrationService _startupRegistration;
    private readonly ISystemLauncher _systemLauncher;
    private readonly IAppUpdateService _updateService;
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

    public IReadOnlyList<string> GainBoostModeOptions { get; } =
    [
        GainBoostAutoLabel,
        GainBoostDspOnlyLabel,
        GainBoostApoOnlyLabel,
    ];

    [ObservableProperty]
    public partial int SelectedSampleRateIndex { get; set; }

    [ObservableProperty]
    public partial int SelectedBufferSizeIndex { get; set; }

    [ObservableProperty]
    public partial int SelectedClockSyncIndex { get; set; }

    [ObservableProperty]
    public partial int SelectedGainBoostModeIndex { get; set; }

    [ObservableProperty]
    public partial string GainBoostDescription { get; set; }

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

    [ObservableProperty]
    public partial bool AutoCheckForUpdates { get; set; }

    [ObservableProperty]
    public partial string UpdateHeader { get; set; }

    [ObservableProperty]
    public partial string UpdateDescription { get; set; }

    [ObservableProperty]
    public partial string UpdateIconGlyph { get; set; }

    [ObservableProperty]
    public partial bool IsUpdateIconAccent { get; set; }

    [ObservableProperty]
    public partial bool IsUpdateProgressVisible { get; set; }

    [ObservableProperty]
    public partial double UpdateDownloadProgress { get; set; }

    [ObservableProperty]
    public partial bool HasReleaseNotes { get; set; }

    [ObservableProperty]
    public partial bool IsCheckUpdatesButtonVisible { get; set; }

    [ObservableProperty]
    public partial bool IsCheckUpdatesButtonEnabled { get; set; }

    [ObservableProperty]
    public partial string CheckUpdatesButtonLabel { get; set; }

    [ObservableProperty]
    public partial bool IsDownloadUpdateButtonVisible { get; set; }

    [ObservableProperty]
    public partial bool IsDownloadingButtonVisible { get; set; }

    [ObservableProperty]
    public partial bool IsRestartUpdateButtonVisible { get; set; }

    public SettingsViewModel(
        IAudioEngineService engineService,
        AppSettingsCoordinator settingsCoordinator,
        IStartupRegistrationService startupRegistration,
        ISystemLauncher systemLauncher,
        IAppUpdateService updateService,
        IUiDispatcher uiDispatcher)
    {
        ArgumentNullException.ThrowIfNull(engineService);
        ArgumentNullException.ThrowIfNull(settingsCoordinator);
        ArgumentNullException.ThrowIfNull(startupRegistration);
        ArgumentNullException.ThrowIfNull(systemLauncher);
        ArgumentNullException.ThrowIfNull(updateService);
        ArgumentNullException.ThrowIfNull(uiDispatcher);

        _engineService = engineService;
        _settingsCoordinator = settingsCoordinator;
        _startupRegistration = startupRegistration;
        _systemLauncher = systemLauncher;
        _updateService = updateService;
        _uiDispatcher = uiDispatcher;

        EngineStatusDescription = DefaultStatusDescription;
        GainBoostDescription = DefaultGainBoostDescription;
        UpdateHeader = UpToDateHeader;
        UpdateDescription = EmptyText;
        UpdateIconGlyph = CompletedGlyph;
        CheckUpdatesButtonLabel = CheckUpdatesButtonText;
        UpdateDownloadProgress = ZeroProgress;

        _engineService.SettingsChanged += (_, settings) => _uiDispatcher.TryEnqueue(() => SyncFromSettings(settings));
        _engineService.TelemetryChanged += (_, telemetry) => _uiDispatcher.TryEnqueue(() => UpdateTelemetry(telemetry));
        _updateService.StateChanged += (_, state) => _uiDispatcher.TryEnqueue(() => ApplyUpdateState(state));
        SyncFromSettings(_engineService.CurrentSettings);
        UpdateTelemetry(_engineService.GetTelemetry());
        ApplyUpdateState(_updateService.CurrentState);
    }

    partial void OnSelectedSampleRateIndexChanged(int value) => PushSettings();
    partial void OnSelectedBufferSizeIndexChanged(int value) => PushSettings();
    partial void OnSelectedClockSyncIndexChanged(int value) => PushSettings();
    partial void OnSelectedGainBoostModeIndexChanged(int value) => PushSettings();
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
    partial void OnAutoCheckForUpdatesChanged(bool value) => PushSettings();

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

    [RelayCommand]
    private async Task CheckForUpdatesAsync(CancellationToken cancellationToken)
    {
        _ = await _updateService.CheckForUpdatesAsync(cancellationToken);
    }

    [RelayCommand]
    private async Task DownloadUpdateAsync(CancellationToken cancellationToken)
    {
        _ = await _updateService.DownloadUpdateAsync(cancellationToken);
    }

    [RelayCommand]
    private void RestartAndUpdate()
    {
        _ = _updateService.ApplyUpdateAndRestart();
    }

    [RelayCommand]
    private async Task OpenReleaseNotesAsync()
    {
        string? url = _updateService.CurrentState.ReleaseNotesUrl;
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? releaseUri))
        {
            _ = await _systemLauncher.OpenExternalUriAsync(releaseUri);
        }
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
            SelectedGainBoostModeIndex = settings.GainBoostMode switch
            {
                GainBoostBackendMode.DspOnly => GainBoostDspOnlyIndex,
                GainBoostBackendMode.EqualizerApoOnly => GainBoostApoOnlyIndex,
                _ => GainBoostAutoIndex,
            };
            AutoReconnectUsb = settings.AutoReconnectUsb;
            LaunchOnStartupMinimized = _startupRegistration.IsRegistered();
            ShowLevelMeters = settings.ShowLevelMeters;
            IsAdvancedMixerMode = settings.IsAdvancedMixerMode;
            AutoCheckForUpdates = settings.AutoCheckForUpdates;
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

        GainBoostBackendMode gainBoostMode = SelectedGainBoostModeIndex switch
        {
            GainBoostDspOnlyIndex => GainBoostBackendMode.DspOnly,
            GainBoostApoOnlyIndex => GainBoostBackendMode.EqualizerApoOnly,
            _ => GainBoostBackendMode.Automatic,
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
            AutoCheckForUpdates = AutoCheckForUpdates,
            GainBoostMode = gainBoostMode,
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
        GainBoostDescription = telemetry.IsEqualizerApoAvailable
            ? (telemetry.IsEqualizerApoWritable
                ? ApoDetectedGainBoostDescription
                : ApoReadOnlyGainBoostDescription)
            : ApoMissingGainBoostDescription;
    }

    private void ApplyUpdateState(AppUpdateState state)
    {
        string targetVersion = state.AvailableVersion ?? AppUpdateState.UnknownVersionLabel;
        string summary = string.IsNullOrWhiteSpace(state.ReleaseSummary)
            ? DefaultReleaseSummary
            : state.ReleaseSummary;

        IsUpdateProgressVisible = false;
        UpdateDownloadProgress = ZeroProgress;
        HasReleaseNotes = false;
        IsCheckUpdatesButtonVisible = false;
        IsCheckUpdatesButtonEnabled = false;
        CheckUpdatesButtonLabel = CheckUpdatesButtonText;
        IsDownloadUpdateButtonVisible = false;
        IsDownloadingButtonVisible = false;
        IsRestartUpdateButtonVisible = false;
        IsUpdateIconAccent = false;

        switch (state.Status)
        {
            case AppUpdateStatus.Checking:
                UpdateIconGlyph = SyncGlyph;
                UpdateHeader = CheckingHeader;
                UpdateDescription = $"{InstalledVersionPrefix}{state.CurrentVersion}{SummarySeparator}{CheckingDescription}";
                IsCheckUpdatesButtonVisible = true;
                IsCheckUpdatesButtonEnabled = false;
                CheckUpdatesButtonLabel = CheckingButtonText;
                break;

            case AppUpdateStatus.Available:
                UpdateIconGlyph = DownloadGlyph;
                IsUpdateIconAccent = true;
                UpdateHeader = $"{AvailableHeaderPrefix}{targetVersion}";
                UpdateDescription = $"{InstalledVersionPrefix}{state.CurrentVersion}{SummarySeparator}{summary}";
                HasReleaseNotes = !string.IsNullOrWhiteSpace(state.ReleaseNotesUrl);
                IsDownloadUpdateButtonVisible = true;
                break;

            case AppUpdateStatus.Downloading:
                UpdateIconGlyph = DownloadGlyph;
                IsUpdateIconAccent = true;
                UpdateHeader = $"{DownloadingHeaderPrefix}{targetVersion}{EllipsisSuffix}";
                UpdateDescription = $"{state.DownloadProgressPercent}{DownloadingDescriptionSuffix}";
                IsUpdateProgressVisible = true;
                UpdateDownloadProgress = state.DownloadProgressPercent;
                IsDownloadingButtonVisible = true;
                break;

            case AppUpdateStatus.ReadyToRestart:
                UpdateIconGlyph = RefreshGlyph;
                IsUpdateIconAccent = true;
                UpdateHeader = $"{ReadyHeaderPrefix}{targetVersion}";
                UpdateDescription = ReadyDescription;
                IsRestartUpdateButtonVisible = true;
                break;

            case AppUpdateStatus.Unavailable:
                UpdateIconGlyph = InfoGlyph;
                UpdateHeader = UnavailableHeader;
                UpdateDescription = $"{InstalledVersionPrefix}{state.CurrentVersion}{UnavailableDescriptionSuffix}";
                IsCheckUpdatesButtonVisible = true;
                IsCheckUpdatesButtonEnabled = true;
                break;

            case AppUpdateStatus.Error:
                UpdateIconGlyph = InfoGlyph;
                UpdateHeader = ErrorHeader;
                UpdateDescription = string.IsNullOrWhiteSpace(state.ErrorMessage)
                    ? DefaultErrorDescription
                    : state.ErrorMessage;
                IsCheckUpdatesButtonVisible = true;
                IsCheckUpdatesButtonEnabled = true;
                break;

            default:
                UpdateIconGlyph = CompletedGlyph;
                UpdateHeader = UpToDateHeader;
                UpdateDescription = state.LastCheckedAt is { } checkedAt
                    ? $"{InstalledVersionPrefix}{state.CurrentVersion}{LastCheckedSeparator}{checkedAt.ToString(TimeFormatHoursMinutes, CultureInfo.InvariantCulture)}"
                    : $"{InstalledVersionPrefix}{state.CurrentVersion}";
                IsCheckUpdatesButtonVisible = true;
                IsCheckUpdatesButtonEnabled = true;
                break;
        }
    }
}
