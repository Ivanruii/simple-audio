namespace SimpleAudio.Core.Models;

/// <summary>
/// Centralized math helpers combining perceptual volume attenuation (0-100%) and positive digital gain boost (0 to +12 dB).
/// </summary>
public static class ChannelGainMath
{
    public const double ConsoleFaderMin = 0.0;
    public const double ConsoleFaderUnity = 60.0;
    public const double ConsoleFaderMax = 100.0;
    public const double ConsoleFaderBoostSpan = 40.0;
    public const float UnityDecibels = 0.0f;

    private const double FullPercentScale = VolumeLevel.MaxPercent;

    /// <summary>
    /// Computes the combined linear amplitude gain (perceptual attenuation multiplied by positive boost).
    /// </summary>
    public static float ComputeEffectiveLinearGain(VolumeLevel volume, GainBoost boost) =>
        volume.LinearGain * boost.LinearMultiplier;

    /// <summary>
    /// Computes the combined gain in decibels (-Infinity when volume is silent).
    /// </summary>
    public static float ComputeEffectiveDecibels(VolumeLevel volume, GainBoost boost) =>
        volume.Percent == VolumeLevel.MinPercent
            ? float.NegativeInfinity
            : volume.Decibels + boost.Decibels;

    /// <summary>
    /// Maps combined volume and boost to the continuous vertical console fader position:
    /// [0..60] represents -Infinity..0 dB (unity) and [60..100] represents 0..+12 dB.
    /// </summary>
    public static double ToConsoleFaderPosition(VolumeLevel volume, GainBoost boost)
    {
        if (volume.Percent == VolumeLevel.MinPercent)
        {
            return ConsoleFaderMin;
        }

        float effectiveDb = ComputeEffectiveDecibels(volume, boost);
        if (effectiveDb > UnityDecibels)
        {
            double boostRatio = Math.Clamp(
                effectiveDb / GainBoost.MaxDecibels,
                ConsoleFaderMin,
                GainBoost.UnityLinearGain);
            return ConsoleFaderUnity + (boostRatio * ConsoleFaderBoostSpan);
        }

        VolumeLevel effectiveVolume = VolumeLevel.FromDecibels(effectiveDb);
        return effectiveVolume.Percent / FullPercentScale * ConsoleFaderUnity;
    }

    /// <summary>
    /// Maps a continuous console fader position [0..100] back into perceptual volume and boost components.
    /// </summary>
    public static (VolumeLevel Volume, GainBoost Boost) FromConsoleFaderPosition(double position)
    {
        double clamped = Math.Clamp(position, ConsoleFaderMin, ConsoleFaderMax);
        if (clamped <= ConsoleFaderUnity)
        {
            int percent = (int)Math.Round(clamped / ConsoleFaderUnity * FullPercentScale);
            return (VolumeLevel.FromPercent(percent), GainBoost.None);
        }

        float boostDb = (float)((clamped - ConsoleFaderUnity) / ConsoleFaderBoostSpan * GainBoost.MaxDecibels);
        return (VolumeLevel.Full, GainBoost.FromDecibels(boostDb));
    }
}
