using SimpleAudio.Core.Models;
using Xunit;

namespace SimpleAudio.Core.Tests.Models;

public sealed class AudioEngineSettingsTests
{
    [Fact]
    public void DefaultSettings_AreValidAndComputeNominalLatency()
    {
        // Arrange
        AudioEngineSettings settings = new();

        // Act
        OperationResult validation = settings.Validate();

        // Assert
        Assert.True(validation.IsSuccess);
        Assert.Equal(48_000, settings.SampleRateHz);
        Assert.Equal(256, settings.BufferSizeSamples);
        Assert.False(settings.IsAdvancedMixerMode);
        Assert.True(settings.AutoCheckForUpdates);
        Assert.Equal(GainBoostBackendMode.Automatic, settings.GainBoostMode);
        Assert.InRange(settings.NominalLatencyMilliseconds, 5.33, 5.34);
    }

    [Fact]
    public void AutoCheckForUpdates_WhenDisabled_RemainsValid()
    {
        // Arrange
        AudioEngineSettings settings = new() { AutoCheckForUpdates = false };

        // Act
        OperationResult validation = settings.Validate();

        // Assert
        Assert.True(validation.IsSuccess);
        Assert.False(settings.AutoCheckForUpdates);
    }

    [Fact]
    public void IsAdvancedMixerMode_WhenEnabled_RemainsValid()
    {
        // Arrange
        AudioEngineSettings settings = new() { IsAdvancedMixerMode = true };

        // Act
        OperationResult validation = settings.Validate();

        // Assert
        Assert.True(validation.IsSuccess);
        Assert.True(settings.IsAdvancedMixerMode);
    }

    [Fact]
    public void Validate_WhenSampleRateUnsupported_ReturnsInvalidFormatFailure()
    {
        // Arrange
        AudioEngineSettings settings = new() { SampleRateHz = 22_050 };

        // Act
        OperationResult result = settings.Validate();

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(AudioErrorCode.InvalidFormat, result.Error?.Code);
    }

    [Fact]
    public void Validate_WhenBufferSizeUnsupported_ReturnsInvalidFormatFailure()
    {
        // Arrange
        AudioEngineSettings settings = new() { BufferSizeSamples = 64 };

        // Act
        OperationResult result = settings.Validate();

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(AudioErrorCode.InvalidFormat, result.Error?.Code);
    }
}
