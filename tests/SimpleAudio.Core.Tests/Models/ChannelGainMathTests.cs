using SimpleAudio.Core.Models;
using Xunit;

namespace SimpleAudio.Core.Tests.Models;

public sealed class ChannelGainMathTests
{
    [Fact]
    public void ComputeEffectiveLinearGain_MultipliesVolumeAndBoost()
    {
        // Arrange
        VolumeLevel volume = VolumeLevel.Full;
        GainBoost boost = GainBoost.FromDecibels(6.0f);

        // Act
        float gain = ChannelGainMath.ComputeEffectiveLinearGain(volume, boost);

        // Assert
        Assert.InRange(gain, 1.99f, 2.00f);
    }

    [Fact]
    public void ComputeEffectiveDecibels_WhenSilent_RemainsNegativeInfinity()
    {
        // Act
        float effectiveDb = ChannelGainMath.ComputeEffectiveDecibels(VolumeLevel.Silent, GainBoost.Max);

        // Assert
        Assert.True(float.IsNegativeInfinity(effectiveDb));
    }

    [Fact]
    public void ConsoleFaderMapping_UnityAndBoostRoundTripCleanly()
    {
        // Act & Assert: 0% -> 0
        Assert.Equal(ChannelGainMath.ConsoleFaderMin, ChannelGainMath.ToConsoleFaderPosition(VolumeLevel.Silent, GainBoost.None));

        // 100% + 0 dB -> 60 (unity)
        Assert.Equal(ChannelGainMath.ConsoleFaderUnity, ChannelGainMath.ToConsoleFaderPosition(VolumeLevel.Full, GainBoost.None), precision: 2);

        // 100% + 6 dB -> 80
        Assert.Equal(80.0, ChannelGainMath.ToConsoleFaderPosition(VolumeLevel.Full, GainBoost.FromDecibels(6.0f)), precision: 2);

        // 100% + 12 dB -> 100
        Assert.Equal(ChannelGainMath.ConsoleFaderMax, ChannelGainMath.ToConsoleFaderPosition(VolumeLevel.Full, GainBoost.Max), precision: 2);

        // Inverse: 80 -> 100% + 6 dB
        (VolumeLevel vol, GainBoost boost) = ChannelGainMath.FromConsoleFaderPosition(80.0);
        Assert.Equal(VolumeLevel.Full, vol);
        Assert.Equal(6.0f, boost.Decibels, precision: 1);

        // Inverse: 30 -> 50% + 0 dB
        (VolumeLevel attVol, GainBoost attBoost) = ChannelGainMath.FromConsoleFaderPosition(30.0);
        Assert.Equal(50, attVol.Percent);
        Assert.Equal(GainBoost.None, attBoost);
    }
}
