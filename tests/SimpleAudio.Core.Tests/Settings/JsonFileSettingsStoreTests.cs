using SimpleAudio.Core.Models;
using SimpleAudio.Core.Settings;
using Xunit;

namespace SimpleAudio.Core.Tests.Settings;

public sealed class JsonFileSettingsStoreTests : IDisposable
{
    private const string CorruptJsonContent = "{ invalid-json }";
    private const int InvalidSampleRateHz = 22_050;
    private const int InvalidBufferSizeSamples = 64;

    private readonly string _tempDirectory;
    private readonly string _settingsFilePath;

    public JsonFileSettingsStoreTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), $"simple-audio-settings-{Guid.NewGuid():N}");
        _settingsFilePath = Path.Combine(_tempDirectory, "settings.json");
    }

    [Fact]
    public async Task LoadAsync_WhenFileDoesNotExist_ReturnsDefaultSettings()
    {
        // Arrange
        using JsonFileSettingsStore store = new(_settingsFilePath);

        // Act
        OperationResult<AudioEngineSettings> result = await store.LoadAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(new AudioEngineSettings(), result.Value);
        Assert.False(result.Value.IsAdvancedMixerMode);
        Assert.True(result.Value.AutoCheckForUpdates);
    }

    [Fact]
    public async Task SaveAndLoadAsync_RoundTripsAllSettingsIncludingUpdatesPreference()
    {
        // Arrange
        using JsonFileSettingsStore store = new(_settingsFilePath);
        AudioEngineSettings expected = new()
        {
            SampleRateHz = AudioEngineSettings.SampleRate96000Hz,
            BufferSizeSamples = AudioEngineSettings.BufferSize128Samples,
            ClockSyncMode = ClockSyncMode.Strict,
            AutoReconnectUsb = false,
            LaunchOnStartupMinimized = false,
            ShowLevelMeters = false,
            IsAdvancedMixerMode = true,
            AutoCheckForUpdates = false,
            GainBoostMode = GainBoostBackendMode.DspOnly,
        };

        // Act
        OperationResult saveResult = await store.SaveAsync(expected);
        OperationResult<AudioEngineSettings> loadResult = await store.LoadAsync();

        // Assert
        Assert.True(saveResult.IsSuccess);
        Assert.True(loadResult.IsSuccess);
        Assert.Equal(expected, loadResult.Value);
    }

    [Fact]
    public async Task LoadAsync_WhenLegacyFileOmitsAutoCheckForUpdates_DefaultsToTrue()
    {
        // Arrange
        const string legacyJson = """
            {
              "schemaVersion": 1,
              "sampleRateHz": 48000,
              "bufferSizeSamples": 256,
              "clockSyncMode": 0,
              "autoReconnectUsb": true,
              "launchOnStartupMinimized": true,
              "showLevelMeters": true,
              "isAdvancedMixerMode": false
            }
            """;
        Directory.CreateDirectory(_tempDirectory);
        await File.WriteAllTextAsync(_settingsFilePath, legacyJson);
        using JsonFileSettingsStore store = new(_settingsFilePath);

        // Act
        OperationResult<AudioEngineSettings> result = await store.LoadAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.True(result.Value.AutoCheckForUpdates);
        Assert.Equal(GainBoostBackendMode.Automatic, result.Value.GainBoostMode);
    }

    [Fact]
    public async Task LoadAsync_WhenFileContainsCorruptJson_ReturnsInvalidFormatFailure()
    {
        // Arrange
        Directory.CreateDirectory(_tempDirectory);
        await File.WriteAllTextAsync(_settingsFilePath, CorruptJsonContent);
        using JsonFileSettingsStore store = new(_settingsFilePath);

        // Act
        OperationResult<AudioEngineSettings> result = await store.LoadAsync();

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(AudioErrorCode.InvalidFormat, result.Error?.Code);
    }

    [Fact]
    public async Task SaveAsync_WhenSettingsInvalid_ReturnsInvalidFormatFailureWithoutWritingFile()
    {
        // Arrange
        using JsonFileSettingsStore store = new(_settingsFilePath);
        AudioEngineSettings invalid = new()
        {
            SampleRateHz = InvalidSampleRateHz,
            BufferSizeSamples = InvalidBufferSizeSamples,
        };

        // Act
        OperationResult result = await store.SaveAsync(invalid);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(AudioErrorCode.InvalidFormat, result.Error?.Code);
        Assert.False(File.Exists(_settingsFilePath));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }
}
