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
    private const double BoostStepInverse = 2.0;
    private const double BoostPresetTolerance = 0.25;
    private const double ZeroBoostValue = 0.0;
    private const double ConsoleFaderSyncTolerance = 0.05;
    private const double HertzPerKilohertz = 1000.0;
    private const string DisplayCultureName = "es-ES";
    private const string OneDecimalFormat = "0.0";
    private const string KilohertzFormat = "0.#";
    private const string PlusSignPrefix = "+";
    private const string ZeroDecibelsText = "0,0 dB";
    private const string ZeroCompactDecibelsText = "0 dB";
    private const string ZeroBoostBadgeText = "+0 dB";
    private const string ZeroBoostExactText = "+0,0 dB";
    private const string NegativeInfinityDecibelsText = "-∞ dB";
    private const string DecibelsUnitSuffix = " dB";
    private const string KilohertzUnitSuffix = " kHz";
    private const string MillisecondsUnitSuffix = " ms";
    private const string MetadataSeparator = " · ";
    private const string RouteTooltipPrefix = "Enviar a ";
    private const string BoostFlyoutTitlePrefix = "Ganancia extra · ";
    private const string ConsoleFlyoutTitlePrefix = "Ganancia · ";
    private const string EffectiveLevelPrefix = "Nivel efectivo: ";
    private const string MuteTooltipText = "Silenciar";
    private const string UnmuteTooltipText = "Activar sonido";
    private const string EnableSoloTooltipText = "Escuchar solo esta fuente (silencia las demás)";
    private const string DisableSoloTooltipText = "Desactivar modo Solo";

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
    public partial double BoostDecibels { get; set; }

    [ObservableProperty]
    public partial bool HasGainBoost { get; set; }

    [ObservableProperty]
    public partial string BoostBadgeText { get; set; }

    [ObservableProperty]
    public partial string BoostExactText { get; set; }

    [ObservableProperty]
    public partial string EffectiveLevelLabel { get; set; }

    [ObservableProperty]
    public partial double ConsoleFaderValue { get; set; }

    [ObservableProperty]
    public partial string BoostFlyoutTitle { get; set; }

    [ObservableProperty]
    public partial string ConsoleFlyoutTitle { get; set; }

    [ObservableProperty]
    public partial bool IsBoostPreset0 { get; set; }

    [ObservableProperty]
    public partial bool IsBoostPreset3 { get; set; }

    [ObservableProperty]
    public partial bool IsBoostPreset6 { get; set; }

    [ObservableProperty]
    public partial bool IsBoostPreset12 { get; set; }

    [ObservableProperty]
    public partial string DecibelsText { get; set; }

    [ObservableProperty]
    public partial string CompactDecibelsText { get; set; }

    [ObservableProperty]
    public partial bool IsMuted { get; set; }

    [ObservableProperty]
    public partial bool IsSolo { get; set; }

    [ObservableProperty]
    public partial string MuteTooltip { get; set; }

    [ObservableProperty]
    public partial string SoloTooltip { get; set; }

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
        BoostBadgeText = ZeroBoostBadgeText;
        BoostExactText = ZeroBoostExactText;
        EffectiveLevelLabel = $"{EffectiveLevelPrefix}{ZeroDecibelsText}";
        BoostFlyoutTitle = string.Empty;
        ConsoleFlyoutTitle = string.Empty;
        MuteTooltip = MuteTooltipText;
        SoloTooltip = EnableSoloTooltipText;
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
            BoostFlyoutTitle = $"{BoostFlyoutTitlePrefix}{model.DisplayName}";
            ConsoleFlyoutTitle = $"{ConsoleFlyoutTitlePrefix}{model.DisplayName}";
            VolumePercent = model.Volume.Percent;
            int currentRoundedVolume = (int)Math.Round(VolumeValue);
            if (currentRoundedVolume != model.Volume.Percent)
            {
                VolumeValue = model.Volume.Percent;
            }

            if (Math.Abs(BoostDecibels - model.GainBoost.Decibels) > BoostPresetTolerance)
            {
                BoostDecibels = model.GainBoost.Decibels;
            }

            double consolePos = ChannelGainMath.ToConsoleFaderPosition(model.Volume, model.GainBoost);
            if (Math.Abs(ConsoleFaderValue - consolePos) > ConsoleFaderSyncTolerance)
            {
                ConsoleFaderValue = consolePos;
            }

            ApplyGainPresentation(model.Volume, model.GainBoost);
            IsMuted = model.IsMuted;
            IsSolo = model.IsSolo;
            MuteTooltip = model.IsMuted ? UnmuteTooltipText : MuteTooltipText;
            SoloTooltip = model.IsSolo ? DisableSoloTooltipText : EnableSoloTooltipText;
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
        GainBoost boost = GainBoost.FromDecibels((float)BoostDecibels);
        ApplyGainPresentation(level, boost);

        if (_isSyncing)
        {
            return;
        }

        SyncConsoleFaderFromParts(level, boost);
        _volumeController.SetSourceVolume(Id, level);
    }

    partial void OnBoostDecibelsChanged(double value)
    {
        float snapped = (float)(Math.Round(value * BoostStepInverse) / BoostStepInverse);
        GainBoost boost = GainBoost.FromDecibels(snapped);
        VolumeLevel level = VolumeLevel.FromPercent(VolumePercent);
        ApplyGainPresentation(level, boost);

        if (_isSyncing)
        {
            return;
        }

        SyncConsoleFaderFromParts(level, boost);
        _volumeController.SetSourceGainBoost(Id, boost);
    }

    partial void OnConsoleFaderValueChanged(double value)
    {
        if (_isSyncing)
        {
            return;
        }

        (VolumeLevel volume, GainBoost boost) = ChannelGainMath.FromConsoleFaderPosition(value);
        _isSyncing = true;
        try
        {
            VolumePercent = volume.Percent;
            VolumeValue = volume.Percent;
            BoostDecibels = boost.Decibels;
            ApplyGainPresentation(volume, boost);
        }
        finally
        {
            _isSyncing = false;
        }

        _volumeController.SetSourceVolumeAndBoost(Id, volume, boost);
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
    private void SetBoostPreset0() => ApplyBoostPreset(GainBoost.MinDecibels);

    [RelayCommand]
    private void SetBoostPreset3() => ApplyBoostPreset(GainBoost.PresetThreeDecibels);

    [RelayCommand]
    private void SetBoostPreset6() => ApplyBoostPreset(GainBoost.PresetSixDecibels);

    [RelayCommand]
    private void SetBoostPreset12() => ApplyBoostPreset(GainBoost.PresetTwelveDecibels);

    [RelayCommand]
    private void ResetBoost() => ApplyBoostPreset(GainBoost.MinDecibels);

    private void ApplyBoostPreset(float decibels)
    {
        GainBoost boost = GainBoost.FromDecibels(decibels);
        BoostDecibels = boost.Decibels;
    }

    private void SyncConsoleFaderFromParts(VolumeLevel volume, GainBoost boost)
    {
        _isSyncing = true;
        try
        {
            ConsoleFaderValue = ChannelGainMath.ToConsoleFaderPosition(volume, boost);
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void ApplyGainPresentation(VolumeLevel volume, GainBoost boost)
    {
        float effectiveDb = ChannelGainMath.ComputeEffectiveDecibels(volume, boost);
        DecibelsText = FormatEffectiveDecibels(effectiveDb);
        CompactDecibelsText = FormatCompactEffectiveDecibels(effectiveDb);
        EffectiveLevelLabel = $"{EffectiveLevelPrefix}{DecibelsText}";
        HasGainBoost = boost.IsActive;
        BoostBadgeText = FormatBoostBadge(boost);
        BoostExactText = FormatBoostExact(boost);
        IsBoostPreset0 = Math.Abs(boost.Decibels - ZeroBoostValue) <= BoostPresetTolerance;
        IsBoostPreset3 = Math.Abs(boost.Decibels - GainBoost.PresetThreeDecibels) <= BoostPresetTolerance;
        IsBoostPreset6 = Math.Abs(boost.Decibels - GainBoost.PresetSixDecibels) <= BoostPresetTolerance;
        IsBoostPreset12 = Math.Abs(boost.Decibels - GainBoost.PresetTwelveDecibels) <= BoostPresetTolerance;
    }

    [RelayCommand]
    private void ToggleRouteA1() => _routingController.ToggleRoute(Id, OutputBusId.A1);

    [RelayCommand]
    private void ToggleRouteA2() => _routingController.ToggleRoute(Id, OutputBusId.A2);

    [RelayCommand]
    private void ToggleRouteB1() => _routingController.ToggleRoute(Id, OutputBusId.B1);

    private static string FormatEffectiveDecibels(float decibels)
    {
        if (float.IsNegativeInfinity(decibels))
        {
            return NegativeInfinityDecibelsText;
        }

        string formatted = decibels.ToString(OneDecimalFormat, s_displayCulture);
        return decibels > VolumeLevel.UnityGainDecibels
            ? $"{PlusSignPrefix}{formatted}{DecibelsUnitSuffix}"
            : $"{formatted}{DecibelsUnitSuffix}";
    }

    private static string FormatCompactEffectiveDecibels(float decibels)
    {
        if (float.IsNegativeInfinity(decibels))
        {
            return NegativeInfinityDecibelsText;
        }

        int rounded = (int)MathF.Round(decibels);
        if (rounded == ZeroRoundedDecibels)
        {
            return ZeroCompactDecibelsText;
        }

        return rounded > ZeroRoundedDecibels
            ? $"{PlusSignPrefix}{rounded}{DecibelsUnitSuffix}"
            : $"{rounded}{DecibelsUnitSuffix}";
    }

    private static string FormatBoostBadge(GainBoost boost) =>
        $"{PlusSignPrefix}{(int)MathF.Round(boost.Decibels)}{DecibelsUnitSuffix}";

    private static string FormatBoostExact(GainBoost boost) =>
        $"{PlusSignPrefix}{boost.Decibels.ToString(OneDecimalFormat, s_displayCulture)}{DecibelsUnitSuffix}";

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
