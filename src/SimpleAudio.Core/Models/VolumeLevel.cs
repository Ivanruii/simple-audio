namespace SimpleAudio.Core.Models;

/// <summary>
/// Represents a perceptual volume setting (0-100%) with invertible quadratic gain taper and decibel conversion.
/// </summary>
public readonly record struct VolumeLevel : IComparable<VolumeLevel>
{
    public const int MinPercent = 0;
    public const int MaxPercent = 100;
    public const float SilentLinearGain = 0.0f;
    public const float UnityLinearGain = 1.0f;
    public const float UnityGainDecibels = 0.0f;
    public const float MinGainDecibels = -60.0f;
    public const float ClippingThresholdDecibels = -1.0f;

    private const float DecibelLogBase = 10.0f;
    private const float AmplitudeDecibelFactor = 20.0f;

    public static readonly float ClippingThresholdLinear = MathF.Pow(
        DecibelLogBase,
        ClippingThresholdDecibels / AmplitudeDecibelFactor);

    public int Percent { get; }

    private VolumeLevel(int percent)
    {
        Percent = Math.Clamp(percent, MinPercent, MaxPercent);
    }

    public static VolumeLevel Silent { get; } = new(MinPercent);
    public static VolumeLevel Full { get; } = new(MaxPercent);

    /// <summary>
    /// Creates a volume level from a percentage, clamping values to [0, 100].
    /// </summary>
    public static VolumeLevel FromPercent(int percent) => new(percent);

    /// <summary>
    /// Creates a volume level from a normalized linear gain [0.0, 1.0] using the inverse perceptual taper.
    /// </summary>
    public static VolumeLevel FromLinearGain(float linearGain)
    {
        if (float.IsNaN(linearGain) || linearGain <= SilentLinearGain)
        {
            return Silent;
        }

        if (linearGain >= UnityLinearGain)
        {
            return Full;
        }

        int percent = (int)MathF.Round(MathF.Sqrt(linearGain) * MaxPercent);
        return new VolumeLevel(percent);
    }

    /// <summary>
    /// Creates a volume level from decibels (0 dB = 100%, &lt;= -60 dB or -Infinity = 0%).
    /// </summary>
    public static VolumeLevel FromDecibels(float decibels)
    {
        if (float.IsNaN(decibels) || float.IsNegativeInfinity(decibels) || decibels <= MinGainDecibels)
        {
            return Silent;
        }

        if (decibels >= UnityGainDecibels)
        {
            return Full;
        }

        float linearGain = MathF.Pow(DecibelLogBase, decibels / AmplitudeDecibelFactor);
        return FromLinearGain(linearGain);
    }

    /// <summary>
    /// Perceptual linear amplitude scalar in [0.0, 1.0] (quadratic taper: 50% = 0.25 linear = -12.0 dB).
    /// </summary>
    public float LinearGain
    {
        get
        {
            if (Percent == MinPercent)
            {
                return SilentLinearGain;
            }

            if (Percent == MaxPercent)
            {
                return UnityLinearGain;
            }

            float normalized = Percent / (float)MaxPercent;
            return normalized * normalized;
        }
    }

    /// <summary>
    /// Equivalent gain in decibels (-Infinity when silent, 0.0 dB at full volume).
    /// </summary>
    public float Decibels
    {
        get
        {
            if (Percent == MinPercent)
            {
                return float.NegativeInfinity;
            }

            if (Percent == MaxPercent)
            {
                return UnityGainDecibels;
            }

            return AmplitudeDecibelFactor * MathF.Log10(LinearGain);
        }
    }

    public int CompareTo(VolumeLevel other) => Percent.CompareTo(other.Percent);

    public static bool operator <(VolumeLevel left, VolumeLevel right) => left.Percent < right.Percent;

    public static bool operator <=(VolumeLevel left, VolumeLevel right) => left.Percent <= right.Percent;

    public static bool operator >(VolumeLevel left, VolumeLevel right) => left.Percent > right.Percent;

    public static bool operator >=(VolumeLevel left, VolumeLevel right) => left.Percent >= right.Percent;

    public override string ToString() => $"{Percent}%";
}
