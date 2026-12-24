using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;

namespace SimpleAudio.App.ViewModels;

public sealed partial class OutputBusItemViewModel : ObservableObject
{
    private const int InitialRoutedSourceCount = 0;
    private const int SingularSourceCount = 1;
    private const int ZeroRoundedDecibels = 0;
    private const double BoostStepInverse = 2.0;
    private const double BoostPresetTolerance = 0.25;
    private const double ZeroBoostValue = 0.0;
    private const double ConsoleFaderSyncTolerance = 0.05;
    private const double MutedMeterLevel = 0.0;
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
    private const string MetadataSeparator = " · ";
    private const string MasterClockSuffix = " · Reloj maestro";
    private const string SingularSourceLabel = "1 entrada";
    private const string PluralSourceSuffix = " entradas";
    private const string KilohertzUnitSuffix = " kHz";
    private const string MillisecondsUnitSuffix = " ms";
    private const string BoostFlyoutTitlePrefix = "Ganancia extra · ";
    private const string ConsoleFlyoutTitlePrefix = "Ganancia · ";
    private const string EffectiveLevelPrefix = "Nivel efectivo: ";
    private const string MuteTooltipText = "Silenciar";
    private const string UnmuteTooltipText = "Activar sonido";
    private const string EnableSoloTooltipText = "Escuchar solo esta salida (silencia las demás)";
    private const string DisableSoloTooltipText = "Desactivar modo Solo";

    private const string AsioDriverLabel = "ASIO";
    private const string WasapiExclusiveDriverLabel = "WASAPI Excl.";
    private const string WasapiSharedDriverLabel = "WASAPI";
    private const string VirtualChannelDriverLabel = "Canal virtual";

    private const string HeadphonesGlyph = "\uE7F6";
    private const string SpeakersGlyph = "\uE7F5";
    private const string VirtualBusGlyph = "\uE909";

    private static readonly CultureInfo s_displayCulture = CultureInfo.GetCultureInfo(DisplayCultureName);

    private readonly IVolumeController _volumeController;
    private readonly IMasterClockService _masterClockService;
    private readonly Action<OutputBusId> _onFilterRoutesRequested;
    private readonly Action<OutputBusId, bool> _onEnabledChanged;
    private bool _isSyncing;

    public OutputBusId Id { get; }

    [ObservableProperty]
    public partial string Code { get; set; }

    [ObservableProperty]
    public partial string DisplayName { get; set; }

    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    public partial string HardwareSubtitle { get; set; }

    [ObservableProperty]
    public partial string HardwareDeviceName { get; set; }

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
    public partial bool IsEffectivelyMuted { get; set; }

    [ObservableProperty]
    public partial bool IsSolo { get; set; }

    [ObservableProperty]
    public partial string MuteTooltip { get; set; }

    [ObservableProperty]
    public partial string SoloTooltip { get; set; }

    [ObservableProperty]
    public partial bool IsMasterClock { get; set; }

    [ObservableProperty]
    public partial bool IsPhysicalOutput { get; set; }

    [ObservableProperty]
    public partial bool CanPromoteToMaster { get; set; }

    [ObservableProperty]
    public partial bool ShowSynchronizedLabel { get; set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }

    [ObservableProperty]
    public partial int RoutedSourceCount { get; set; }

    [ObservableProperty]
    public partial string RoutedSourceCountLabel { get; set; }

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

    public OutputBusItemViewModel(
        OutputBus model,
        IVolumeController volumeController,
        IMasterClockService masterClockService,
        Action<OutputBusId> onFilterRoutesRequested,
        Action<OutputBusId, bool> onEnabledChanged)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(volumeController);
        ArgumentNullException.ThrowIfNull(masterClockService);
        ArgumentNullException.ThrowIfNull(onFilterRoutesRequested);
        ArgumentNullException.ThrowIfNull(onEnabledChanged);

        Id = model.Id;
        _volumeController = volumeController;
        _masterClockService = masterClockService;
        _onFilterRoutesRequested = onFilterRoutesRequested;
        _onEnabledChanged = onEnabledChanged;

        Code = string.Empty;
        DisplayName = string.Empty;
        Title = string.Empty;
        HardwareSubtitle = string.Empty;
        HardwareDeviceName = string.Empty;
        DeviceSpecs = string.Empty;
        Glyph = HeadphonesGlyph;
        DecibelsText = ZeroDecibelsText;
        CompactDecibelsText = ZeroCompactDecibelsText;
        BoostBadgeText = ZeroBoostBadgeText;
        BoostExactText = ZeroBoostExactText;
        EffectiveLevelLabel = $"{EffectiveLevelPrefix}{ZeroDecibelsText}";
        BoostFlyoutTitle = string.Empty;
        ConsoleFlyoutTitle = string.Empty;
        MuteTooltip = MuteTooltipText;
        SoloTooltip = EnableSoloTooltipText;
        RoutedSourceCountLabel = string.Empty;

        SyncFromModel(
            model,
            isEffectivelyMuted: model.IsMuted,
            routedSourceCount: InitialRoutedSourceCount,
            sampleRateHz: AudioEngineSettings.DefaultSampleRateHz,
            isHighlighted: false,
            showLevelMeter: true);
    }

    public void SyncFromModel(
        OutputBus model,
        bool isEffectivelyMuted,
        int routedSourceCount,
        int sampleRateHz,
        bool isHighlighted,
        bool showLevelMeter = true)
    {
        _isSyncing = true;
        try
        {
            ShowLevelMeter = showLevelMeter;
            Code = model.Id.Value;
            DisplayName = model.DisplayName;
            Title = $"{model.Id.Value}{MetadataSeparator}{model.DisplayName}";
            HardwareDeviceName = model.HardwareDeviceName;
            HardwareSubtitle = model.IsMasterClock
                ? $"{model.HardwareDeviceName}{MasterClockSuffix}"
                : model.HardwareDeviceName;
            DeviceSpecs = FormatSpecs(model, sampleRateHz);
            Glyph = ResolveGlyph(model);
            BoostFlyoutTitle = $"{BoostFlyoutTitlePrefix}{model.Id.Value}";
            ConsoleFlyoutTitle = $"{ConsoleFlyoutTitlePrefix}{model.Id.Value}";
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
            IsEffectivelyMuted = isEffectivelyMuted;
            IsSolo = model.IsSolo;
            MuteTooltip = model.IsMuted ? UnmuteTooltipText : MuteTooltipText;
            SoloTooltip = model.IsSolo ? DisableSoloTooltipText : EnableSoloTooltipText;
            IsMasterClock = model.IsMasterClock;
            IsPhysicalOutput = model.Kind == OutputBusKind.PhysicalOutput;
            IsEnabled = model.IsEnabled;
            CanPromoteToMaster = !model.IsMasterClock && model.Kind == OutputBusKind.PhysicalOutput && model.CanReceiveAudio;
            ShowSynchronizedLabel = !model.IsMasterClock && model.Kind == OutputBusKind.VirtualOutput;
            IsHighlighted = isHighlighted;
            RoutedSourceCount = routedSourceCount;
            RoutedSourceCountLabel = routedSourceCount == SingularSourceCount
                ? SingularSourceLabel
                : $"{routedSourceCount}{PluralSourceSuffix}";
        }
        finally
        {
            _isSyncing = false;
        }
    }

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
        _volumeController.SetOutputVolume(Id, level);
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
        _volumeController.SetOutputGainBoost(Id, boost);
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

        _volumeController.SetOutputVolumeAndBoost(Id, volume, boost);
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
    private void ToggleMute() => _volumeController.SetOutputMuted(Id, !IsMuted);

    [RelayCommand]
    private void ToggleSolo() => _volumeController.ToggleOutputSolo(Id);

    [RelayCommand]
    private void FilterRoutes() => _onFilterRoutesRequested(Id);

    [RelayCommand]
    private void SetMasterClock() => _masterClockService.SetMasterClock(Id);

    [RelayCommand]
    private void ResetVolume() => _volumeController.ResetOutputVolume(Id);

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

    private static string FormatSpecs(OutputBus model, int sampleRateHz)
    {
        string rateText = $"{(sampleRateHz / HertzPerKilohertz).ToString(KilohertzFormat, CultureInfo.InvariantCulture)}{KilohertzUnitSuffix}";
        string latency = model.LatencyMilliseconds.ToString(OneDecimalFormat, s_displayCulture);
        string driver = model.DriverKind switch
        {
            AudioDriverKind.Asio => AsioDriverLabel,
            AudioDriverKind.WasapiExclusive => WasapiExclusiveDriverLabel,
            AudioDriverKind.WasapiShared => WasapiSharedDriverLabel,
            AudioDriverKind.Virtual => VirtualChannelDriverLabel,
            _ => WasapiSharedDriverLabel,
        };

        return model.Kind == OutputBusKind.VirtualOutput
            ? $"{driver}{MetadataSeparator}{rateText}{MetadataSeparator}{latency}{MillisecondsUnitSuffix}"
            : $"{model.HardwareDeviceName}{MetadataSeparator}{driver}{MetadataSeparator}{rateText}{MetadataSeparator}{latency}{MillisecondsUnitSuffix}";
    }

    private static string ResolveGlyph(OutputBus model)
    {
        if (model.Kind == OutputBusKind.VirtualOutput)
        {
            return VirtualBusGlyph;
        }

        return model.Id == OutputBusId.A1
            ? HeadphonesGlyph
            : SpeakersGlyph;
    }
}
