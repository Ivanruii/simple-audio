using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.App.ViewModels;

public sealed partial class AudioSourceItemViewModel : ObservableObject
{
    private const double MutedMeterLevel = 0.0;
    private const int ZeroRoundedDecibels = 0;
    private const double HertzPerKilohertz = 1000.0;
    private const string DisplayCultureName = "es-ES";
    private const string OneDecimalFormat = "0.0";
    private const string KilohertzFormat = "0.#";
    private const string ZeroDecibelsText = "0,0 dB";
    private const string ZeroCompactDecibelsText = "0 dB";
    private const string NegativeInfinityDecibelsText = "-∞ dB";
    private const string DecibelsUnitSuffix = " dB";
    private const string KilohertzUnitSuffix = " kHz";
    private const string MillisecondsUnitSuffix = " ms";
    private const string MetadataSeparator = " · ";
    private const string RouteTooltipPrefix = "Enviar a ";

    private const string DefaultVolumeGlyph = "\uE767";
    private const string MonoMicrophoneGlyph = "\uE720";
    private const string MultiChannelInputGlyph = "\uE95E";
    private const string DiscordGlyph = "\uE8BD";
    private const string SpotifyGlyph = "\uE8D6";
    private const string GameGlyph = "\uE7FC";
    private const string SystemGlyph = "\uE7F4";
    private const string GenericAppGlyph = "\uE774";

    private const string DiscordProcessKey = "DISCORD";
    private const string SpotifyProcessKey = "SPOTIFY";
    private const string GameProcessKey = "GAME";
    private const string SystemProcessKey = "SYSTEM";

    private static readonly CultureInfo s_displayCulture = CultureInfo.GetCultureInfo(DisplayCultureName);

    private readonly IRoutingController _routingController;
    private readonly IVolumeController _volumeController;
    private readonly Action<SourceId, bool> _onEnabledChanged;
    private bool _isSyncing;

    public SourceId Id { get; }
    public AudioSourceKind Kind { get; }

    [ObservableProperty]
    public partial string DisplayName { get; set; }

    [ObservableProperty]
    public partial string Subtitle { get; set; }

    [ObservableProperty]
    public partial string DeviceSpecs { get; set; }

    [ObservableProperty]
    public partial string Glyph { get; set; }

    [ObservableProperty]
    public partial int VolumePercent { get; set; }

    [ObservableProperty]
    public partial double VolumeValue { get; set; }

    [ObservableProperty]
    public partial string DecibelsText { get; set; }

    [ObservableProperty]
    public partial string CompactDecibelsText { get; set; }

    [ObservableProperty]
    public partial bool IsMuted { get; set; }

    [ObservableProperty]
    public partial bool IsSolo { get; set; }

    [ObservableProperty]
    public partial bool IsEffectivelyMuted { get; set; }

    [ObservableProperty]
    public partial bool IsDirectMonitoringEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsPhysicalInput { get; set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsDimmed { get; set; }

    [ObservableProperty]
    public partial bool IsRoutedToA1 { get; set; }

    [ObservableProperty]
    public partial bool IsRoutedToA2 { get; set; }

    [ObservableProperty]
    public partial bool IsRoutedToB1 { get; set; }

    [ObservableProperty]
    public partial bool HasOutputA1 { get; set; }

    [ObservableProperty]
    public partial bool HasOutputA2 { get; set; }

    [ObservableProperty]
    public partial bool HasOutputB1 { get; set; }

    [ObservableProperty]
    public partial string OutputA1Tooltip { get; set; }

    [ObservableProperty]
    public partial string OutputA2Tooltip { get; set; }

    [ObservableProperty]
    public partial string OutputB1Tooltip { get; set; }

    [ObservableProperty]
    public partial double MeterLevel { get; set; }

    [ObservableProperty]
    public partial double MeterLevelLeft { get; set; }

    [ObservableProperty]
    public partial double MeterLevelRight { get; set; }

    [ObservableProperty]
    public partial bool IsClipping { get; set; }

    [ObservableProperty]
    public partial bool ShowLevelMeter { get; set; }

    public AudioSourceItemViewModel(
        AudioSource model,
        IRoutingController routingController,
        IVolumeController volumeController,
        Action<SourceId, bool> onEnabledChanged)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(routingController);
        ArgumentNullException.ThrowIfNull(volumeController);
        ArgumentNullException.ThrowIfNull(onEnabledChanged);

        Id = model.Id;
        Kind = model.Kind;
        _routingController = routingController;
        _volumeController = volumeController;
        _onEnabledChanged = onEnabledChanged;

        DisplayName = string.Empty;
        Subtitle = string.Empty;
        DeviceSpecs = string.Empty;
        Glyph = DefaultVolumeGlyph;
        DecibelsText = ZeroDecibelsText;
        CompactDecibelsText = ZeroCompactDecibelsText;
        OutputA1Tooltip = string.Empty;
        OutputA2Tooltip = string.Empty;
        OutputB1Tooltip = string.Empty;

        SyncFromModel(
            model,
            isEffectivelyMuted: model.IsMuted,
            routedOutputs: new HashSet<OutputBusId>(),
            sampleRateHz: AudioEngineSettings.DefaultSampleRateHz,
            isDimmed: false,
            showLevelMeter: true,
            availableOutputs: []);
    }

    public void SyncFromModel(
        AudioSource model,
        bool isEffectivelyMuted,
        IReadOnlySet<OutputBusId> routedOutputs,
        int sampleRateHz,
        bool isDimmed,
        bool showLevelMeter = true,
        IReadOnlyList<OutputBus>? availableOutputs = null)
    {
        _isSyncing = true;
        try
        {
            ShowLevelMeter = showLevelMeter;
            DisplayName = model.DisplayName;
            Subtitle = model.Subtitle;
            DeviceSpecs = FormatSpecs(model, sampleRateHz);
            Glyph = ResolveGlyph(model);
            VolumePercent = model.Volume.Percent;
            int currentRoundedVolume = (int)Math.Round(VolumeValue);
            if (currentRoundedVolume != model.Volume.Percent)
            {
                VolumeValue = model.Volume.Percent;
            }

            DecibelsText = FormatDecibels(model.Volume);
            CompactDecibelsText = FormatCompactDecibels(model.Volume);
            IsMuted = model.IsMuted;
            IsSolo = model.IsSolo;
            IsEffectivelyMuted = isEffectivelyMuted;
            IsDirectMonitoringEnabled = model.IsDirectMonitoringEnabled;
            IsPhysicalInput = model.Kind == AudioSourceKind.PhysicalInput;
            IsEnabled = model.IsEnabled;
            IsDimmed = isDimmed;
            IsRoutedToA1 = routedOutputs.Contains(OutputBusId.A1);
            IsRoutedToA2 = routedOutputs.Contains(OutputBusId.A2);
            IsRoutedToB1 = routedOutputs.Contains(OutputBusId.B1);
            UpdateAvailableOutputs(availableOutputs);
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void UpdateAvailableOutputs(IReadOnlyList<OutputBus>? availableOutputs)
    {
        OutputBus? a1 = FindOutput(availableOutputs, OutputBusId.A1);
        OutputBus? a2 = FindOutput(availableOutputs, OutputBusId.A2);
        OutputBus? b1 = FindOutput(availableOutputs, OutputBusId.B1);

        HasOutputA1 = a1 is not null;
        HasOutputA2 = a2 is not null;
        HasOutputB1 = b1 is not null;

        OutputA1Tooltip = FormatRouteTooltip(a1);
        OutputA2Tooltip = FormatRouteTooltip(a2);
        OutputB1Tooltip = FormatRouteTooltip(b1);
    }

    private static OutputBus? FindOutput(IReadOnlyList<OutputBus>? outputs, OutputBusId busId)
    {
        if (outputs is null)
        {
            return null;
        }

        foreach (OutputBus output in outputs)
        {
            if (output.Id == busId)
            {
                return output;
            }
        }

        return null;
    }

    private static string FormatRouteTooltip(OutputBus? output) =>
        output is null
            ? string.Empty
            : $"{RouteTooltipPrefix}{output.Id.Value}{MetadataSeparator}{output.DisplayName}";

    public void UpdateMeter(MeterReading reading)
    {
        MeterLevel = IsEffectivelyMuted ? MutedMeterLevel : reading.PeakCombined;
        MeterLevelLeft = IsEffectivelyMuted ? MutedMeterLevel : reading.PeakLeft;
        MeterLevelRight = IsEffectivelyMuted ? MutedMeterLevel : reading.PeakRight;
        IsClipping = !IsEffectivelyMuted && reading.IsClipping;
    }

    partial void OnVolumeValueChanged(double value)
    {
        int rounded = Math.Clamp((int)Math.Round(value), VolumeLevel.MinPercent, VolumeLevel.MaxPercent);
        VolumePercent = rounded;
        VolumeLevel level = VolumeLevel.FromPercent(rounded);
        DecibelsText = FormatDecibels(level);
        CompactDecibelsText = FormatCompactDecibels(level);

        if (_isSyncing)
        {
            return;
        }

        _volumeController.SetSourceVolume(Id, level);
    }

    partial void OnIsDirectMonitoringEnabledChanged(bool value)
    {
        if (_isSyncing)
        {
            return;
        }

        _volumeController.SetSourceDirectMonitoring(Id, value);
    }

    partial void OnIsEnabledChanged(bool value)
    {
        if (_isSyncing)
        {
            return;
        }

        _onEnabledChanged(Id, value);
    }

    [RelayCommand]
    private void ToggleMute() => _volumeController.SetSourceMuted(Id, !IsMuted);

    [RelayCommand]
    private void ToggleSolo() => _volumeController.ToggleSourceSolo(Id);

    [RelayCommand]
    private void ResetVolume() => _volumeController.ResetSourceVolume(Id);

    [RelayCommand]
    private void ToggleRouteA1() => _routingController.ToggleRoute(Id, OutputBusId.A1);

    [RelayCommand]
    private void ToggleRouteA2() => _routingController.ToggleRoute(Id, OutputBusId.A2);

    [RelayCommand]
    private void ToggleRouteB1() => _routingController.ToggleRoute(Id, OutputBusId.B1);

    private static string FormatDecibels(VolumeLevel level)
    {
        if (float.IsNegativeInfinity(level.Decibels))
        {
            return NegativeInfinityDecibelsText;
        }

        return $"{level.Decibels.ToString(OneDecimalFormat, s_displayCulture)}{DecibelsUnitSuffix}";
    }

    private static string FormatCompactDecibels(VolumeLevel level)
    {
        if (float.IsNegativeInfinity(level.Decibels))
        {
            return NegativeInfinityDecibelsText;
        }

        int rounded = (int)MathF.Round(level.Decibels);
        return rounded == ZeroRoundedDecibels ? ZeroCompactDecibelsText : $"{rounded}{DecibelsUnitSuffix}";
    }

    private static string FormatSpecs(AudioSource model, int sampleRateHz)
    {
        string rateText = $"{(sampleRateHz / HertzPerKilohertz).ToString(KilohertzFormat, CultureInfo.InvariantCulture)}{KilohertzUnitSuffix}";
        string latency = model.LatencyMilliseconds.ToString(OneDecimalFormat, s_displayCulture);
        return $"{model.Subtitle}{MetadataSeparator}{rateText}{MetadataSeparator}{latency}{MillisecondsUnitSuffix}";
    }

    private static string ResolveGlyph(AudioSource model)
    {
        if (model.Kind == AudioSourceKind.PhysicalInput)
        {
            return model.ChannelCount == AudioEngineSettings.MonoChannelCount
                ? MonoMicrophoneGlyph
                : MultiChannelInputGlyph;
        }

        return model.ProcessName?.ToUpperInvariant() switch
        {
            DiscordProcessKey => DiscordGlyph,
            SpotifyProcessKey => SpotifyGlyph,
            GameProcessKey => GameGlyph,
            SystemProcessKey => SystemGlyph,
            _ => GenericAppGlyph,
        };
    }
}
