using System.Globalization;

namespace SimpleAudio.Core.Models;

/// <summary>
/// Represents positive digital gain boost (0.0 to +12.0 dB) applied above unity (100% / 0 dB) with soft limiting.
/// </summary>
public readonly record struct GainBoost : IComparable<GainBoost>
{
    public const float MinDecibels = 0.0f;
    public const float MaxDecibels = 12.0f;
    public const float StepDecibels = 0.5f;
    public const float PresetThreeDecibels = 3.0f;
    public const float PresetSixDecibels = 6.0f;
    public const float PresetTwelveDecibels = 12.0f;
    public const float UnityLinearGain = 1.0f;

    private const float DecibelLogBase = 10.0f;
    private const float AmplitudeDecibelFactor = 20.0f;
    private const float RoundingPrecisionFactor = 10.0f;
    private const string OneDecimalFormat = "0.0";
    private const string DisplayFormatPrefix = "+";
    private const string DisplayFormatSuffix = " dB";

    public static readonly float MaxLinearGain = MathF.Pow(
        DecibelLogBase,
        MaxDecibels / AmplitudeDecibelFactor);

    public float Decibels { get; }

    private GainBoost(float decibels)
    {
        if (float.IsNaN(decibels) || float.IsNegativeInfinity(decibels))
        {
            Decibels = MinDecibels;
            return;
        }

        if (float.IsPositiveInfinity(decibels))
        {
            Decibels = MaxDecibels;
            return;
        }

        float clamped = Math.Clamp(decibels, MinDecibels, MaxDecibels);
        Decibels = MathF.Round(clamped * RoundingPrecisionFactor) / RoundingPrecisionFactor;
    }

    public static GainBoost None { get; } = new(MinDecibels);
    public static GainBoost Max { get; } = new(MaxDecibels);

    public bool IsActive => Decibels > MinDecibels;

    /// <summary>
    /// Linear amplitude multiplier corresponding to this boost (1.0f at 0 dB, ~3.981f at +12 dB).
    /// </summary>
    public float LinearMultiplier =>
        IsActive
            ? MathF.Pow(DecibelLogBase, Decibels / AmplitudeDecibelFactor)
            : UnityLinearGain;

    /// <summary>
    /// Creates a gain boost from decibels, clamping values to [0.0, 12.0] and rounding to 0.1 dB increments.
    /// </summary>
    public static GainBoost FromDecibels(float decibels) => new(decibels);

    /// <summary>
    /// Creates a gain boost from a linear amplitude multiplier, clamping values to [1.0, +12 dB].
    /// </summary>
    public static GainBoost FromLinearMultiplier(float linearMultiplier)
    {
        if (float.IsNaN(linearMultiplier) || linearMultiplier <= UnityLinearGain)
        {
            return None;
        }

        if (linearMultiplier >= MaxLinearGain)
        {
            return Max;
        }

        float decibels = AmplitudeDecibelFactor * MathF.Log10(linearMultiplier);
        return new GainBoost(decibels);
    }

    public int CompareTo(GainBoost other) => Decibels.CompareTo(other.Decibels);

    public static bool operator <(GainBoost left, GainBoost right) => left.Decibels < right.Decibels;

    public static bool operator <=(GainBoost left, GainBoost right) => left.Decibels <= right.Decibels;

    public static bool operator >(GainBoost left, GainBoost right) => left.Decibels > right.Decibels;

    public static bool operator >=(GainBoost left, GainBoost right) => left.Decibels >= right.Decibels;

    public override string ToString() =>
        $"{DisplayFormatPrefix}{Decibels.ToString(OneDecimalFormat, CultureInfo.InvariantCulture)}{DisplayFormatSuffix}";
}
