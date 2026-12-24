namespace SimpleAudio.Core.Models;

/// <summary>
/// Lightweight peak level reading for real-time audio metering without heap allocations.
/// </summary>
public readonly record struct MeterReading
{
    public const float MinPeakLevel = 0.0f;
    public const float MaxPeakLevel = 1.0f;

    public float PeakLeft { get; }
    public float PeakRight { get; }

    public MeterReading(float peakLeft, float peakRight)
    {
        PeakLeft = float.IsNaN(peakLeft) ? MinPeakLevel : Math.Clamp(peakLeft, MinPeakLevel, MaxPeakLevel);
        PeakRight = float.IsNaN(peakRight) ? MinPeakLevel : Math.Clamp(peakRight, MinPeakLevel, MaxPeakLevel);
    }

    public static MeterReading Silent { get; } = new(MinPeakLevel, MinPeakLevel);

    public float PeakCombined => MathF.Max(PeakLeft, PeakRight);

    public bool IsClipping => PeakCombined >= VolumeLevel.ClippingThresholdLinear;
}

/// <summary>
/// Immutable metering snapshot sampled by the UI at a capped frame rate.
/// </summary>
public sealed record MeterSnapshot(
    IReadOnlyDictionary<SourceId, MeterReading> SourceLevels,
    IReadOnlyDictionary<OutputBusId, MeterReading> OutputLevels)
{
    public static MeterSnapshot Empty { get; } = new(
        new Dictionary<SourceId, MeterReading>(),
        new Dictionary<OutputBusId, MeterReading>());
}
