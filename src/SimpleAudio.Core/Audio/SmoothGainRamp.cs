namespace SimpleAudio.Core.Audio;

/// <summary>
/// Click-free linear gain smoother for real-time audio callbacks (zero allocations, lock-free target updates).
/// </summary>
public sealed class SmoothGainRamp
{
    public const double DefaultRampMilliseconds = 10.0;
    public const float SilentGain = 0.0f;
    public const float UnityGain = 1.0f;
    public const int DefaultChannelCount = 2;

    private const int MinimumSampleRateExclusive = 0;
    private const int MinimumRampSamples = 1;
    private const int MinimumChannelCount = 1;
    private const double MinimumRampMilliseconds = 0.0;
    private const double MillisecondsPerSecond = 1000.0;
    private const float GainConvergenceEpsilon = 1e-5f;
    private const float ZeroDelta = 0.0f;
    private const int StartIndex = 0;

    private readonly int _rampSamples;
    private float _currentGain;
    private float _targetGain;

    public SmoothGainRamp(
        int sampleRateHz,
        double rampMilliseconds = DefaultRampMilliseconds,
        float initialGain = UnityGain)
    {
        if (sampleRateHz <= MinimumSampleRateExclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRateHz), "Sample rate must be positive.");
        }

        double clampedRampMs = Math.Max(MinimumRampMilliseconds, rampMilliseconds);
        _rampSamples = Math.Max(MinimumRampSamples, (int)Math.Round(sampleRateHz * clampedRampMs / MillisecondsPerSecond));
        float clampedGain = Math.Clamp(initialGain, SilentGain, UnityGain);
        _currentGain = clampedGain;
        _targetGain = clampedGain;
    }

    public float CurrentGain => Volatile.Read(ref _currentGain);

    public float TargetGain => Volatile.Read(ref _targetGain);

    public void SetTarget(float targetGain)
    {
        Volatile.Write(ref _targetGain, Math.Clamp(targetGain, SilentGain, UnityGain));
    }

    /// <summary>
    /// Applies smoothly ramped gain in-place across interleaved float samples without heap allocations.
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

            for (int index = StartIndex; index < samples.Length; index++)
            {
                samples[index] *= current;
            }

            return;
        }

        float stepPerFrame = UnityGain / _rampSamples;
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

            int offset = frame * channels;
            for (int channel = StartIndex; channel < channels; channel++)
            {
                samples[offset + channel] *= current;
            }
        }

        _currentGain = current;
    }
}
