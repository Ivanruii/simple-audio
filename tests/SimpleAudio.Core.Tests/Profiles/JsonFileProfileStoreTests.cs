using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;
using SimpleAudio.Core.Routing;
using Xunit;

namespace SimpleAudio.Core.Tests.Profiles;

public sealed class JsonFileProfileStoreTests : IDisposable
{
    private const string CustomIconGlyph = "\uE7F6";

    private readonly string _tempDirectory;
    private readonly string _profilesPath;

    public JsonFileProfileStoreTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), $"simple-audio-tests-{Guid.NewGuid():N}");
        _profilesPath = Path.Combine(_tempDirectory, "profiles.json");
    }

    [Fact]
    public async Task LoadAllAsync_WhenFileDoesNotExist_ReturnsEmptySuccess()
    {
        // Arrange
        using JsonFileProfileStore store = new(_profilesPath);

        // Act
        OperationResult<IReadOnlyList<AudioProfile>> result = await store.LoadAllAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task SaveAndLoadAllAsync_RoundTripsCapturedProfileAndIconAccurately()
    {
        // Arrange
        using JsonFileProfileStore store = new(_profilesPath);
        SourceId micId = new("mic");
        RoutingSnapshot snapshot = new(
            [
                new OutputBus
                {
                    Id = OutputBusId.A1,
                    DisplayName = "Headphones",
                    HardwareDeviceName = "Focusrite",
                    Volume = VolumeLevel.FromPercent(78),
                    GainBoost = GainBoost.FromDecibels(4.0f),
                    IsMasterClock = true,
                },
            ],
            [
                new AudioSource
                {
                    Id = micId,
                    DisplayName = "Mic",
                    Subtitle = "USB",
                    Volume = VolumeLevel.FromPercent(88),
                    GainBoost = GainBoost.FromDecibels(6.0f),
                    IsDirectMonitoringEnabled = true,
                },
            ],
            new Dictionary<SourceId, IReadOnlySet<OutputBusId>>
            {
                [micId] = new HashSet<OutputBusId> { OutputBusId.A1 },
            });

        AudioProfile profile = AudioProfile.CaptureFromSnapshot(
            new ProfileId("headphones"),
            "Headphones Mix",
            snapshot,
            description: "Custom headphones routing",
            iconGlyph: CustomIconGlyph,
            shortcut: "Ctrl+Alt+1");

        // Act
        OperationResult saveResult = await store.SaveAsync(profile);
        OperationResult<IReadOnlyList<AudioProfile>> loadResult = await store.LoadAllAsync();

        // Assert
        Assert.True(saveResult.IsSuccess);
        Assert.True(loadResult.IsSuccess);
        AudioProfile loaded = Assert.Single(loadResult.Value!);
        Assert.Equal(profile.Id, loaded.Id);
        Assert.Equal("Headphones Mix", loaded.Name);
        Assert.Equal(CustomIconGlyph, loaded.IconGlyph);
        Assert.Equal("Ctrl+Alt+1", loaded.Shortcut);
        Assert.Equal(OutputBusId.A1, loaded.MasterClockBusId);
        Assert.Equal(78, loaded.Outputs[0].VolumePercent);
        Assert.Equal(4.0f, loaded.Outputs[0].GainBoostDecibels);
        Assert.Equal(88, loaded.Sources[0].VolumePercent);
        Assert.Equal(6.0f, loaded.Sources[0].GainBoostDecibels);
        Assert.True(loaded.Sources[0].IsDirectMonitoringEnabled);
        Assert.Equal([OutputBusId.A1], loaded.Sources[0].RoutedOutputs);
    }

    [Fact]
    public async Task LoadAllAsync_WhenIconGlyphMissingInLegacyJson_FallsBackToDefaultIcon()
    {
        // Arrange
        Directory.CreateDirectory(_tempDirectory);
        const string legacyJson = """
            {
              "schemaVersion": 1,
              "profiles": [
                {
                  "id": "default",
                  "name": "Default",
                  "description": "Standard setup",
                  "outputs": [],
                  "sources": []
                }
              ]
            }
            """;
        await File.WriteAllTextAsync(_profilesPath, legacyJson);
        using JsonFileProfileStore store = new(_profilesPath);

        // Act
        OperationResult<IReadOnlyList<AudioProfile>> result = await store.LoadAllAsync();

        // Assert
        Assert.True(result.IsSuccess);
        AudioProfile loaded = Assert.Single(result.Value!);
        Assert.Equal(AudioProfile.DefaultIconGlyph, loaded.IconGlyph);
    }

    [Fact]
    public async Task LoadAllAsync_WhenJsonIsCorrupted_ReturnsProfileCorruptedFailure()
    {
        // Arrange
        Directory.CreateDirectory(_tempDirectory);
        await File.WriteAllTextAsync(_profilesPath, "{ invalid json !!!");
        using JsonFileProfileStore store = new(_profilesPath);

        // Act
        OperationResult<IReadOnlyList<AudioProfile>> result = await store.LoadAllAsync();

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(AudioErrorCode.ProfileCorrupted, result.Error?.Code);
    }

    [Fact]
    public async Task DeleteAsync_RemovesExistingProfileAndReportsMissingProfile()
    {
        // Arrange
        using JsonFileProfileStore store = new(_profilesPath);
        ProfileId profileId = new("night-mode");
        await store.SaveAsync(new AudioProfile { Id = profileId, Name = "Night Mode" });

        // Act
        OperationResult firstDelete = await store.DeleteAsync(profileId);
        OperationResult secondDelete = await store.DeleteAsync(profileId);
        OperationResult<IReadOnlyList<AudioProfile>> remaining = await store.LoadAllAsync();

        // Assert
        Assert.True(firstDelete.IsSuccess);
        Assert.True(secondDelete.IsFailure);
        Assert.Equal(AudioErrorCode.ProfileNotFound, secondDelete.Error?.Code);
        Assert.Empty(remaining.Value!);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }
}
