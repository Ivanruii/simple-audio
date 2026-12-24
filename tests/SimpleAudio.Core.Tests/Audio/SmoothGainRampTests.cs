using SimpleAudio.Core.Audio;
using Xunit;

namespace SimpleAudio.Core.Tests.Audio;

public sealed class SmoothGainRampTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-48_000)]
    public void Constructor_WhenSampleRateNotPositive_ThrowsArgumentOutOfRange(int sampleRate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SmoothGainRamp(sampleRate));
    }

    [Fact]
    public void SetTarget_ClampsValuesToMaxBoostHeadroom()
    {
        // Arrange
        SmoothGainRamp ramp = new(48_000, maxGain: 4.0f);

        // Act & Assert
        ramp.SetTarget(10.0f);
        Assert.Equal(4.0f, ramp.TargetGain);

        ramp.SetTarget(-0.75f);
        Assert.Equal(0.0f, ramp.TargetGain);

        ramp.SetTarget(float.NaN);
        Assert.Equal(0.0f, ramp.TargetGain);
    }

    [Fact]
    public void SoftLimitSample_LeavesHeadroomTransparentAndBoundsHotPeaks()
    {
        // Act & Assert: transparent below threshold
        Assert.Equal(0.5f, SmoothGainRamp.SoftLimitSample(0.5f));
        Assert.Equal(-0.85f, SmoothGainRamp.SoftLimitSample(-0.85f));

        // Hot positive & negative peaks stay smoothly bounded inside (-1, 1)
        float limitedPositive = SmoothGainRamp.SoftLimitSample(3.5f);
        float limitedNegative = SmoothGainRamp.SoftLimitSample(-3.5f);
        Assert.InRange(limitedPositive, SmoothGainRamp.SoftLimitThreshold, 0.9999f);
        Assert.InRange(limitedNegative, -0.9999f, -SmoothGainRamp.SoftLimitThreshold);
    }

    [Fact]
    public void ApplyInPlace_WhenBoostedAboveUnity_AmplifiesAndSoftLimitsWithoutHardClipping()
    {
        // Arrange: +6 dB (~2x) applied to quiet (0.2) and hot (0.8) stereo samples
        SmoothGainRamp ramp = new(48_000, rampMilliseconds: 10.0, initialGain: 2.0f);
        float[] samples = [0.2f, -0.2f, 0.8f, -0.8f];

        // Act
        ramp.ApplyInPlace(samples, channelCount: 2);

        // Assert: quiet sample doubles cleanly; hot sample compresses smoothly below 1.0
        Assert.Equal(0.4f, samples[0], precision: 4);
        Assert.Equal(-0.4f, samples[1], precision: 4);
        Assert.InRange(samples[2], SmoothGainRamp.SoftLimitThreshold, 0.9999f);
        Assert.InRange(samples[3], -0.9999f, -SmoothGainRamp.SoftLimitThreshold);
    }

    [Fact]
    public void ApplyInPlace_WhenRampingDownStereo_AppliesSmoothMonotonicRampAndSnapsToZero()
    {
        // Arrange: 1000 Hz * 10 ms = 10 frames for full 1.0 -> 0.0 ramp
        SmoothGainRamp ramp = new(sampleRateHz: 1_000, rampMilliseconds: 10.0, initialGain: 1.0f);
        ramp.SetTarget(0.0f);

        float[] stereoSamples = new float[12 * 2];
        Array.Fill(stereoSamples, 1.0f);

        // Act
        ramp.ApplyInPlace(stereoSamples, channelCount: 2);

        // Assert: monotonic decrease per frame, identical L/R per frame, final frames at exact 0
        float previous = 1.0f;
        for (int frame = 0; frame < 12; frame++)
        {
            float left = stereoSamples[frame * 2];
            float right = stereoSamples[(frame * 2) + 1];
            Assert.Equal(left, right);
            Assert.True(left <= previous);
            previous = left;
        }

        Assert.Equal(0.0f, stereoSamples[^2], precision: 5);
        Assert.Equal(0.0f, stereoSamples[^1], precision: 5);
        Assert.Equal(0.0f, ramp.CurrentGain, precision: 5);
    }

    [Fact]
    public void ApplyInPlace_WhenMutedSteadyState_ClearsEntireBuffer()
    {
        // Arrange
        SmoothGainRamp ramp = new(48_000, rampMilliseconds: 10.0, initialGain: 0.0f);
        float[] samples = [0.8f, -0.4f, 0.2f, -0.9f];

        // Act
        ramp.ApplyInPlace(samples, channelCount: 2);

        // Assert
        Assert.All(samples, s => Assert.Equal(0.0f, s));
    }

    [Fact]
    public void ApplyInPlace_WhenUnitySteadyState_LeavesSamplesUnchanged()
    {
        // Arrange
        SmoothGainRamp ramp = new(48_000, rampMilliseconds: 10.0, initialGain: 1.0f);
        float[] samples = [0.25f, -0.5f, 0.75f, -1.0f];

        // Act
        ramp.ApplyInPlace(samples, channelCount: 2);

        // Assert
        Assert.Equal([0.25f, -0.5f, 0.75f, -1.0f], samples);
    }
}
