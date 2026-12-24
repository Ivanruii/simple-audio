using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Audio;

/// <summary>
/// Click-free linear gain smoother with positive boost headroom and a transparent soft-clipping limiter
/// for real-time audio callbacks (zero allocations, lock-free target updates).
/// </summary>
public sealed class SmoothGainRamp
{
    public const double DefaultRampMilliseconds = 10.0;
    public const float SilentGain = 0.0f;
    public const float UnityGain = 1.0f;
    public const int DefaultChannelCount = 2;
    public const float SoftLimitThreshold = 0.90f;
    public const float SoftLimitHeadroom = 0.099f;

    public static readonly float DefaultMaxGain = GainBoost.MaxLinearGain * GainBoost.MaxLinearGain;

    private const int MinimumSampleRateExclusive = 0;
    private const int MinimumRampSamples = 1;
    private const int MinimumChannelCount = 1;
    private const double MinimumRampMilliseconds = 0.0;
    private const double MillisecondsPerSecond = 1000.0;
    private const float GainConvergenceEpsilon = 1e-5f;
    private const float ZeroDelta = 0.0f;
    private const float ZeroSample = 0.0f;
    private const int StartIndex = 0;

    private readonly int _rampSamples;
    private readonly float _maxGain;
    private float _currentGain;
    private float _targetGain;

    public SmoothGainRamp(
        int sampleRateHz,
        double rampMilliseconds = DefaultRampMilliseconds,
        float initialGain = UnityGain,
        float maxGain = float.NaN)
    {
        if (sampleRateHz <= MinimumSampleRateExclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRateHz), "Sample rate must be positive.");
        }

        double clampedRampMs = Math.Max(MinimumRampMilliseconds, rampMilliseconds);
        _rampSamples = Math.Max(MinimumRampSamples, (int)Math.Round(sampleRateHz * clampedRampMs / MillisecondsPerSecond));
        _maxGain = float.IsNaN(maxGain) ? DefaultMaxGain : Math.Max(UnityGain, maxGain);
        float clampedGain = Math.Clamp(initialGain, SilentGain, _maxGain);
        _currentGain = clampedGain;
        _targetGain = clampedGain;
    }

    public float CurrentGain => Volatile.Read(ref _currentGain);

    public float TargetGain => Volatile.Read(ref _targetGain);

    public float MaxGain => _maxGain;

    public void SetTarget(float targetGain)
    {
        float safeTarget = float.IsNaN(targetGain) ? SilentGain : targetGain;
        Volatile.Write(ref _targetGain, Math.Clamp(safeTarget, SilentGain, _maxGain));
    }

    /// <summary>
    /// Transparent soft-knee limiter that leaves samples within [-0.90, 0.90] untouched and smoothly compresses peaks toward +/-0.999.
    /// </summary>
    public static float SoftLimitSample(float sample)
    {
        float magnitude = MathF.Abs(sample);
        if (magnitude <= SoftLimitThreshold)
        {
            return sample;
        }

        float excess = (magnitude - SoftLimitThreshold) / SoftLimitHeadroom;
        float limited = SoftLimitThreshold + (SoftLimitHeadroom * MathF.Tanh(excess));
        return sample >= ZeroSample ? limited : -limited;
    }

    /// <summary>
    /// Applies smoothly ramped gain in-place across interleaved float samples without heap allocations.
    /// Engages soft-clipping protection automatically whenever gain exceeds unity (1.0f).
    /// </summary>
    public void ApplyInPlace(Span<float> samples, int channelCount = DefaultChannelCount)
    {
        if (samples.IsEmpty)
        {
            return;
        }

        int channels = Math.Max(MinimumChannelCount, channelCount);
        float target = Volatile.Read(ref _targetGain);
        float current = _currentGain;

        if (MathF.Abs(target - current) <= GainConvergenceEpsilon)
        {
            current = target;
            _currentGain = current;

            if (current <= SilentGain)
            {
                samples.Clear();
                return;
            }

            if (MathF.Abs(current - UnityGain) <= GainConvergenceEpsilon)
            {
                return;
            }

            if (current > UnityGain)
            {
                for (int index = StartIndex; index < samples.Length; index++)
                {
                    samples[index] = SoftLimitSample(samples[index] * current);
                }

                return;
            }

            for (int index = StartIndex; index < samples.Length; index++)
            {
                samples[index] *= current;
            }

            return;
        }

        float stepScale = MathF.Max(UnityGain, MathF.Max(current, target));
        float stepPerFrame = stepScale / _rampSamples;
        int frameCount = samples.Length / channels;

        for (int frame = StartIndex; frame < frameCount; frame++)
        {
            float delta = target - current;
            if (MathF.Abs(delta) <= stepPerFrame)
            {
                current = target;
            }
            else
            {
                current += delta > ZeroDelta ? stepPerFrame : -stepPerFrame;
            }

            bool applyLimiter = current > UnityGain;
            int offset = frame * channels;
            for (int channel = StartIndex; channel < channels; channel++)
            {
                float scaled = samples[offset + channel] * current;
                samples[offset + channel] = applyLimiter ? SoftLimitSample(scaled) : scaled;
            }
        }

        _currentGain = current;
    }
}
