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
    private const double MutedMeterLevel = 0.0;
    private const double HertzPerKilohertz = 1000.0;
    private const string DisplayCultureName = "es-ES";
    private const string OneDecimalFormat = "0.0";
    private const string KilohertzFormat = "0.#";
    private const string ZeroDecibelsText = "0,0 dB";
    private const string ZeroCompactDecibelsText = "0 dB";
    private const string NegativeInfinityDecibelsText = "-∞ dB";
    private const string DecibelsUnitSuffix = " dB";
    private const string MetadataSeparator = " · ";
    private const string MasterClockSuffix = " · Reloj maestro";
    private const string SingularSourceLabel = "1 entrada";
    private const string PluralSourceSuffix = " entradas";
    private const string KilohertzUnitSuffix = " kHz";
    private const string MillisecondsUnitSuffix = " ms";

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
            VolumePercent = model.Volume.Percent;
            int currentRoundedVolume = (int)Math.Round(VolumeValue);
            if (currentRoundedVolume != model.Volume.Percent)
            {
                VolumeValue = model.Volume.Percent;
            }

            DecibelsText = FormatDecibels(model.Volume);
            CompactDecibelsText = FormatCompactDecibels(model.Volume);

            IsMuted = model.IsMuted;
            IsEffectivelyMuted = isEffectivelyMuted;
            IsSolo = model.IsSolo;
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
        DecibelsText = FormatDecibels(level);
        CompactDecibelsText = FormatCompactDecibels(level);

        if (_isSyncing)
        {
            return;
        }

        _volumeController.SetOutputVolume(Id, level);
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
