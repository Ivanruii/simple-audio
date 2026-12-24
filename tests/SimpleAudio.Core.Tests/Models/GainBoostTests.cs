using SimpleAudio.Core.Models;
using Xunit;

namespace SimpleAudio.Core.Tests.Models;

public sealed class GainBoostTests
{
    [Theory]
    [InlineData(-10.0f, 0.0f)]
    [InlineData(0.0f, 0.0f)]
    [InlineData(3.0f, 3.0f)]
    [InlineData(6.0f, 6.0f)]
    [InlineData(12.0f, 12.0f)]
    [InlineData(24.0f, 12.0f)]
    public void FromDecibels_ClampsToValidBoostRange(float inputDb, float expectedDb)
    {
        // Act
        GainBoost boost = GainBoost.FromDecibels(inputDb);

        // Assert
        Assert.Equal(expectedDb, boost.Decibels, precision: 3);
    }

    [Fact]
    public void FromDecibels_WhenNaNOrInfinity_HandlesBoundariesSafely()
    {
        // Act & Assert
        Assert.Equal(GainBoost.None, GainBoost.FromDecibels(float.NaN));
        Assert.Equal(GainBoost.None, GainBoost.FromDecibels(float.NegativeInfinity));
        Assert.Equal(GainBoost.Max, GainBoost.FromDecibels(float.PositiveInfinity));
    }

    [Fact]
    public void None_HasUnityLinearMultiplierAndIsInactive()
    {
        // Act
        GainBoost none = GainBoost.None;

        // Assert
        Assert.False(none.IsActive);
        Assert.Equal(0.0f, none.Decibels);
        Assert.Equal(1.0f, none.LinearMultiplier);
        Assert.Equal("+0.0 dB", none.ToString());
    }

    [Fact]
    public void Max_HasPositiveLinearMultiplierNearFour()
    {
        // Act
        GainBoost max = GainBoost.Max;

        // Assert
        Assert.True(max.IsActive);
        Assert.Equal(12.0f, max.Decibels);
        Assert.InRange(max.LinearMultiplier, 3.98f, 3.99f);
        Assert.Equal("+12.0 dB", max.ToString());
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(3.0f)]
    [InlineData(6.0f)]
    [InlineData(9.5f)]
    [InlineData(12.0f)]
    public void FromLinearMultiplier_RoundTripsDecibelsAccurately(float decibels)
    {
        // Arrange
        GainBoost original = GainBoost.FromDecibels(decibels);

        // Act
        GainBoost restored = GainBoost.FromLinearMultiplier(original.LinearMultiplier);

        // Assert
        Assert.Equal(original.Decibels, restored.Decibels, precision: 1);
    }
}
