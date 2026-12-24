using SimpleAudio.Core.Models;
using Xunit;

namespace SimpleAudio.Core.Tests.Models;

public sealed class MeterReadingTests
{
    [Fact]
    public void Constructor_ClampsOutOfRangeAndNaNValues()
    {
        // Act
        MeterReading reading = new(-0.5f, 1.8f);
        MeterReading nanReading = new(float.NaN, 0.4f);

        // Assert
        Assert.Equal(0.0f, reading.PeakLeft);
        Assert.Equal(1.0f, reading.PeakRight);
        Assert.True(reading.IsClipping);
        Assert.Equal(0.0f, nanReading.PeakLeft);
        Assert.Equal(0.4f, nanReading.PeakCombined);
        Assert.False(nanReading.IsClipping);
    }

    [Fact]
    public void IsClipping_TriggersAtOrAboveClippingThreshold()
    {
        // Arrange
        MeterReading safe = new(0.80f, 0.75f);
        MeterReading clipping = new(0.92f, 0.50f);

        // Assert
        Assert.False(safe.IsClipping);
        Assert.True(clipping.IsClipping);
    }
}
