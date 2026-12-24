using SimpleAudio.Core.Models;
using Xunit;

namespace SimpleAudio.Core.Tests.Models;

public sealed class VolumeLevelTests
{
    [Theory]
    [InlineData(-50, 0)]
    [InlineData(0, 0)]
    [InlineData(50, 50)]
    [InlineData(100, 100)]
    [InlineData(150, 100)]
    public void FromPercent_ClampsInputToValidRange(int inputPercent, int expectedPercent)
    {
        // Act
        VolumeLevel level = VolumeLevel.FromPercent(inputPercent);

        // Assert
        Assert.Equal(expectedPercent, level.Percent);
    }

    [Fact]
    public void Silent_HasZeroLinearGainAndNegativeInfinityDecibels()
    {
        // Act
        VolumeLevel silent = VolumeLevel.Silent;

        // Assert
        Assert.Equal(0, silent.Percent);
        Assert.Equal(0.0f, silent.LinearGain);
        Assert.True(float.IsNegativeInfinity(silent.Decibels));
    }

    [Fact]
    public void Full_HasUnityLinearGainAndZeroDecibels()
    {
        // Act
        VolumeLevel full = VolumeLevel.Full;

        // Assert
        Assert.Equal(100, full.Percent);
        Assert.Equal(1.0f, full.LinearGain);
        Assert.Equal(0.0f, full.Decibels);
    }

    [Fact]
    public void FromPercent_AtFiftyPercent_AppliesQuadraticPerceptualTaper()
    {
        // Act
        VolumeLevel mid = VolumeLevel.FromPercent(50);

        // Assert
        Assert.Equal(0.25f, mid.LinearGain, precision: 5);
        Assert.InRange(mid.Decibels, -12.1f, -12.0f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(25)]
    [InlineData(50)]
    [InlineData(78)]
    [InlineData(100)]
    public void FromLinearGain_RoundTripsPerceptualPercentAccurately(int percent)
    {
        // Arrange
        VolumeLevel original = VolumeLevel.FromPercent(percent);

        // Act
        VolumeLevel restored = VolumeLevel.FromLinearGain(original.LinearGain);

        // Assert
        Assert.Equal(percent, restored.Percent);
    }

    [Fact]
    public void FromLinearGain_WhenNaNOrNegative_ReturnsSilent()
    {
        // Act & Assert
        Assert.Equal(VolumeLevel.Silent, VolumeLevel.FromLinearGain(float.NaN));
        Assert.Equal(VolumeLevel.Silent, VolumeLevel.FromLinearGain(-0.25f));
        Assert.Equal(VolumeLevel.Full, VolumeLevel.FromLinearGain(1.5f));
    }

    [Fact]
    public void FromDecibels_HandlesBoundaryAndTypicalValues()
    {
        // Act & Assert
        Assert.Equal(VolumeLevel.Silent, VolumeLevel.FromDecibels(float.NegativeInfinity));
        Assert.Equal(VolumeLevel.Silent, VolumeLevel.FromDecibels(-60.0f));
        Assert.Equal(VolumeLevel.Full, VolumeLevel.FromDecibels(0.0f));
        Assert.Equal(VolumeLevel.Full, VolumeLevel.FromDecibels(6.0f));
        Assert.Equal(50, VolumeLevel.FromDecibels(-12.0412f).Percent);
    }
}
