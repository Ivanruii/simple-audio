namespace SimpleAudio.Core.Models;

/// <summary>
/// Immutable engine quality, clock synchronization, and system behavior settings.
/// </summary>
public sealed record AudioEngineSettings
{
    public const int SampleRate44100Hz = 44_100;
    public const int SampleRate48000Hz = 48_000;
    public const int SampleRate96000Hz = 96_000;
    public const int DefaultSampleRateHz = SampleRate48000Hz;

    public const int BufferSize128Samples = 128;
    public const int BufferSize256Samples = 256;
    public const int BufferSize512Samples = 512;
    public const int DefaultBufferSizeSamples = BufferSize256Samples;

    public const int MonoChannelCount = 1;
    public const int StereoChannelCount = 2;

    private const int MinimumSampleRateExclusive = 0;
    private const double ZeroLatencyMilliseconds = 0.0;
    private const double MillisecondsPerSecond = 1000.0;

    public static readonly IReadOnlyList<int> SupportedSampleRatesHz =
    [
        SampleRate44100Hz,
        SampleRate48000Hz,
        SampleRate96000Hz,
    ];

    public static readonly IReadOnlyList<int> SupportedBufferSizesSamples =
    [
        BufferSize128Samples,
        BufferSize256Samples,
        BufferSize512Samples,
    ];

    public int SampleRateHz { get; init; } = DefaultSampleRateHz;
    public int BufferSizeSamples { get; init; } = DefaultBufferSizeSamples;
    public ClockSyncMode ClockSyncMode { get; init; } = ClockSyncMode.Soft;
    public bool AutoReconnectUsb { get; init; } = true;
    public bool LaunchOnStartupMinimized { get; init; } = true;
    public bool ShowLevelMeters { get; init; } = true;
    public bool IsAdvancedMixerMode { get; init; }
    public bool AutoCheckForUpdates { get; init; } = true;
    public GainBoostBackendMode GainBoostMode { get; init; } = GainBoostBackendMode.Automatic;

    public double NominalLatencyMilliseconds =>
        SampleRateHz > MinimumSampleRateExclusive
            ? (double)BufferSizeSamples / SampleRateHz * MillisecondsPerSecond
            : ZeroLatencyMilliseconds;

    public OperationResult Validate()
    {
        if (!SupportedSampleRatesHz.Contains(SampleRateHz))
        {
            return OperationResult.Failure(
                AudioErrorCode.InvalidFormat,
                AudioErrorKeys.UnsupportedSampleRate,
                $"Unsupported sample rate: {SampleRateHz} Hz.");
        }

        if (!SupportedBufferSizesSamples.Contains(BufferSizeSamples))
        {
            return OperationResult.Failure(
                AudioErrorCode.InvalidFormat,
                AudioErrorKeys.UnsupportedBufferSize,
                $"Unsupported buffer size: {BufferSizeSamples} samples.");
        }

        return OperationResult.Success();
    }
}

/// <summary>
/// Immutable live telemetry snapshot reported by the audio engine.
/// </summary>
public sealed record AudioEngineTelemetry
{
    public EngineHealthState Health { get; init; } = EngineHealthState.Stopped;
    public OutputBusId? MasterClockBusId { get; init; }
    public string? MasterClockDeviceName { get; init; }
    public int ActiveSampleRateHz { get; init; } = AudioEngineSettings.DefaultSampleRateHz;
    public int ActiveBufferSizeSamples { get; init; } = AudioEngineSettings.DefaultBufferSizeSamples;
    public long DropoutCount { get; init; }
    public double ClockDriftPercent { get; init; }
    public bool IsEqualizerApoAvailable { get; init; }
    public bool IsEqualizerApoWritable { get; init; }
}
