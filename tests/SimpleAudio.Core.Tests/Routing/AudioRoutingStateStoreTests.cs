using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;
using SimpleAudio.Core.Routing;
using Xunit;

namespace SimpleAudio.Core.Tests.Routing;

public sealed class AudioRoutingStateStoreTests
{
    private static readonly SourceId s_micId = new("mic-main");
    private static readonly SourceId s_discordId = new("app-discord");
    private static readonly SourceId s_spotifyId = new("app-spotify");

    private static AudioRoutingStateStore CreateSeededStore()
    {
        List<OutputBus> outputs =
        [
            new OutputBus
            {
                Id = OutputBusId.A1,
                DisplayName = "Headphones",
                HardwareDeviceName = "Focusrite Scarlett 2i2",
                Kind = OutputBusKind.PhysicalOutput,
                DriverKind = AudioDriverKind.Asio,
                Volume = VolumeLevel.FromPercent(80),
                IsMasterClock = true,
            },
            new OutputBus
            {
                Id = OutputBusId.A2,
                DisplayName = "Speakers",
                HardwareDeviceName = "Realtek Optical",
                Kind = OutputBusKind.PhysicalOutput,
                DriverKind = AudioDriverKind.WasapiShared,
                Volume = VolumeLevel.FromPercent(50),
                IsMuted = true,
            },
            new OutputBus
            {
                Id = OutputBusId.B1,
                DisplayName = "Virtual",
                HardwareDeviceName = "Virtual Mix Bus",
                Kind = OutputBusKind.VirtualOutput,
                DriverKind = AudioDriverKind.Virtual,
                Volume = VolumeLevel.FromPercent(100),
            },
        ];

        List<AudioSource> sources =
        [
            new AudioSource
            {
                Id = s_micId,
                DisplayName = "Microphone",
                Subtitle = "Shure MV7 · WASAPI",
                Kind = AudioSourceKind.PhysicalInput,
                DriverKind = AudioDriverKind.WasapiShared,
                Volume = VolumeLevel.FromPercent(100),
            },
            new AudioSource
            {
                Id = s_discordId,
                DisplayName = "Discord",
                Subtitle = "Application",
                Kind = AudioSourceKind.Application,
                ProcessName = "Discord",
                Volume = VolumeLevel.FromPercent(100),
            },
            new AudioSource
            {
                Id = s_spotifyId,
                DisplayName = "Spotify",
                Subtitle = "Application",
                Kind = AudioSourceKind.Application,
                ProcessName = "Spotify",
                Volume = VolumeLevel.FromPercent(50),
            },
        ];

        Dictionary<SourceId, IReadOnlySet<OutputBusId>> routes = new()
        {
            [s_micId] = new HashSet<OutputBusId> { OutputBusId.B1 },
            [s_discordId] = new HashSet<OutputBusId> { OutputBusId.A1 },
            [s_spotifyId] = new HashSet<OutputBusId> { OutputBusId.A1, OutputBusId.A2 },
        };

        return new AudioRoutingStateStore(new RoutingSnapshot(outputs, sources, routes));
    }

    [Fact]
    public void ToggleRoute_WhenToggledOnAndOff_UpdatesDirectDestinationWithoutMatrix()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        int notifications = 0;
        store.StateChanged += (_, _) => notifications++;

        // Act
        OperationResult addResult = store.ToggleRoute(s_micId, OutputBusId.A1);
        bool isRoutedAfterAdd = store.CurrentSnapshot.IsRouted(s_micId, OutputBusId.A1);
        OperationResult removeResult = store.ToggleRoute(s_micId, OutputBusId.A1);
        bool isRoutedAfterRemove = store.CurrentSnapshot.IsRouted(s_micId, OutputBusId.A1);

        // Assert
        Assert.True(addResult.IsSuccess);
        Assert.True(removeResult.IsSuccess);
        Assert.True(isRoutedAfterAdd);
        Assert.False(isRoutedAfterRemove);
        Assert.Equal(2, notifications);
    }

    [Fact]
    public void SetRoute_WhenSourceOrOutputMissing_ReturnsDeviceNotFoundFailure()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act
        OperationResult unknownSource = store.SetRoute(new SourceId("missing"), OutputBusId.A1, true);
        OperationResult unknownOutput = store.SetRoute(s_micId, new OutputBusId("Z9"), true);

        // Assert
        Assert.True(unknownSource.IsFailure);
        Assert.Equal(AudioErrorCode.DeviceNotFound, unknownSource.Error?.Code);
        Assert.True(unknownOutput.IsFailure);
        Assert.Equal(AudioErrorCode.DeviceNotFound, unknownOutput.Error?.Code);
    }

    [Fact]
    public void GetSourcesForOutput_ReturnsOnlySourcesRoutedToTargetBus()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act
        IReadOnlyList<AudioSource> a1Sources = store.GetSourcesForOutput(OutputBusId.A1);
        IReadOnlyList<AudioSource> b1Sources = store.GetSourcesForOutput(OutputBusId.B1);

        // Assert
        Assert.Equal(2, a1Sources.Count);
        Assert.Contains(a1Sources, s => s.Id == s_discordId);
        Assert.Contains(a1Sources, s => s.Id == s_spotifyId);
        Assert.Single(b1Sources);
        Assert.Equal(s_micId, b1Sources[0].Id);
    }

    [Fact]
    public void ToggleOutputSolo_EffectivelyMutesAllOtherOutputsAndTogglesOffCleanly()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act
        OperationResult soloOn = store.ToggleOutputSolo(OutputBusId.A1);
        RoutingSnapshot duringSolo = store.CurrentSnapshot;
        OperationResult soloOff = store.ToggleOutputSolo(OutputBusId.A1);
        RoutingSnapshot afterSolo = store.CurrentSnapshot;

        // Assert
        Assert.True(soloOn.IsSuccess);
        Assert.True(soloOff.IsSuccess);
        Assert.False(duringSolo.IsOutputEffectivelyMuted(OutputBusId.A1));
        Assert.True(duringSolo.IsOutputEffectivelyMuted(OutputBusId.B1));
        Assert.Equal(0.0f, duringSolo.GetEffectiveGainLinear(s_micId, OutputBusId.B1));
        Assert.False(afterSolo.IsOutputEffectivelyMuted(OutputBusId.B1));
        Assert.Equal(1.0f, afterSolo.GetEffectiveGainLinear(s_micId, OutputBusId.B1));
    }

    [Fact]
    public void SetGlobalMuted_ZeroesEffectiveGainAcrossAllRoutes()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act
        store.SetGlobalMuted(true);

        // Assert
        Assert.Equal(0.0f, store.CurrentSnapshot.GetEffectiveGainLinear(s_discordId, OutputBusId.A1));
        Assert.Equal(0.0f, store.CurrentSnapshot.GetEffectiveGainLinear(s_micId, OutputBusId.B1));
    }

    [Fact]
    public void GetEffectiveGainLinear_MultipliesSourceAndOutputLinearGains()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act: Spotify (50% = 0.25) -> A1 (80% = 0.64) => 0.16
        float gain = store.CurrentSnapshot.GetEffectiveGainLinear(s_spotifyId, OutputBusId.A1);

        // Assert
        Assert.Equal(0.16f, gain, precision: 5);
        // Spotify -> A2 is routed, but A2 is muted so effective gain must be 0
        Assert.Equal(0.0f, store.CurrentSnapshot.GetEffectiveGainLinear(s_spotifyId, OutputBusId.A2));
    }

    [Fact]
    public void SetMasterClock_ClearsPreviousMasterAndEnforcesSingleOwnerInvariant()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act
        OperationResult result = store.SetMasterClock(OutputBusId.A2);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(OutputBusId.A2, store.CurrentSnapshot.MasterClockBusId);
        Assert.Equal(1, store.CurrentSnapshot.Outputs.Count(o => o.IsMasterClock));
    }

    [Fact]
    public void SetOutputEnabled_WhenCurrentMasterDisabled_AutomaticallyPromotesHealthyFallback()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act
        OperationResult result = store.SetOutputEnabled(OutputBusId.A1, false);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(OutputBusId.A2, store.CurrentSnapshot.MasterClockBusId);
        Assert.Equal(0.0f, store.CurrentSnapshot.GetEffectiveGainLinear(s_discordId, OutputBusId.A1));
    }

    [Fact]
    public void SetOutputConnectionState_WhenUsbDisconnectedAndReconnected_PreservesRoutesAndRestoresSignal()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act
        store.SetOutputConnectionState(OutputBusId.A1, DeviceConnectionState.Disconnected);
        bool stillRoutedWhileUnplugged = store.CurrentSnapshot.IsRouted(s_discordId, OutputBusId.A1);
        float gainWhileUnplugged = store.CurrentSnapshot.GetEffectiveGainLinear(s_discordId, OutputBusId.A1);
        OutputBusId? fallbackMaster = store.CurrentSnapshot.MasterClockBusId;

        store.SetOutputConnectionState(OutputBusId.A1, DeviceConnectionState.Connected);
        float gainAfterReconnect = store.CurrentSnapshot.GetEffectiveGainLinear(s_discordId, OutputBusId.A1);

        // Assert
        Assert.True(stillRoutedWhileUnplugged);
        Assert.Equal(0.0f, gainWhileUnplugged);
        Assert.Equal(OutputBusId.A2, fallbackMaster);
        Assert.Equal(0.64f, gainAfterReconnect, precision: 5);
    }

    [Fact]
    public void ApplyProfile_RestoresCapturedStateAndIgnoresMissingDevicesGracefully()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        ProfileId profileId = new("work-meeting");
        AudioProfile profile = new()
        {
            Id = profileId,
            Name = "Work Meeting",
            MasterClockBusId = OutputBusId.A1,
            Outputs =
            [
                new OutputProfileEntry(OutputBusId.A1, 90, false, true),
                new OutputProfileEntry(OutputBusId.A2, 20, true, true),
                new OutputProfileEntry(new OutputBusId("Z9"), 50, false, true), // Absent device
            ],
            Sources =
            [
                new SourceProfileEntry(s_micId, 95, false, true, [OutputBusId.B1]),
                new SourceProfileEntry(s_spotifyId, 0, true, false, []),
                new SourceProfileEntry(new SourceId("removed-app"), 50, false, false, [OutputBusId.A1]), // Absent source
            ],
        };

        // Act
        OperationResult result = store.ApplyProfile(profile);
        RoutingSnapshot snapshot = store.CurrentSnapshot;

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(profileId, snapshot.ActiveProfileId);
        Assert.True(snapshot.TryGetOutput(OutputBusId.A1, out OutputBus? a1));
        Assert.Equal(90, a1?.Volume.Percent);
        Assert.True(snapshot.TryGetSource(s_micId, out AudioSource? mic));
        Assert.Equal(95, mic?.Volume.Percent);
        Assert.True(mic?.IsDirectMonitoringEnabled);
        Assert.True(snapshot.TryGetSource(s_spotifyId, out AudioSource? spotify));
        Assert.True(spotify?.IsMuted);
        Assert.Empty(snapshot.GetOutputsForSource(s_spotifyId));
    }

    [Fact]
    public void ResetSourceVolume_RestoresFullVolumeAndUnmutes()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        store.SetSourceMuted(s_spotifyId, true);

        // Act
        OperationResult result = store.ResetSourceVolume(s_spotifyId);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(store.CurrentSnapshot.TryGetSource(s_spotifyId, out AudioSource? spotify));
        Assert.Equal(VolumeLevel.Full, spotify?.Volume);
        Assert.False(spotify?.IsMuted);
    }

    [Fact]
    public void RemoveSource_WhenExistingSourceRemoved_DeletesSourceAndRoutes()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        int notifications = 0;
        store.StateChanged += (_, _) => notifications++;

        // Act
        OperationResult removeExisting = store.RemoveSource(s_spotifyId);
        OperationResult removeMissing = store.RemoveSource(new SourceId("non-existent"));

        // Assert
        Assert.True(removeExisting.IsSuccess);
        Assert.True(removeMissing.IsSuccess);
        Assert.False(store.CurrentSnapshot.TryGetSource(s_spotifyId, out _));
        Assert.Empty(store.GetOutputsForSource(s_spotifyId));
        Assert.Equal(1, notifications);
    }

    [Fact]
    public void ToggleSourceSolo_EffectivelyMutesAllOtherSourcesAndTogglesOffCleanly()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();

        // Act
        OperationResult soloOn = store.ToggleSourceSolo(s_discordId);
        RoutingSnapshot duringSolo = store.CurrentSnapshot;
        OperationResult soloOff = store.ToggleSourceSolo(s_discordId);
        RoutingSnapshot afterSolo = store.CurrentSnapshot;

        // Assert
        Assert.True(soloOn.IsSuccess);
        Assert.True(soloOff.IsSuccess);
        Assert.False(duringSolo.IsSourceEffectivelyMuted(s_discordId));
        Assert.True(duringSolo.IsSourceEffectivelyMuted(s_spotifyId));
        Assert.True(duringSolo.IsSourceEffectivelyMuted(s_micId));
        Assert.Equal(0.0f, duringSolo.GetEffectiveGainLinear(s_spotifyId, OutputBusId.A1));
        Assert.False(afterSolo.IsSourceEffectivelyMuted(s_spotifyId));
        Assert.Equal(0.16f, afterSolo.GetEffectiveGainLinear(s_spotifyId, OutputBusId.A1), precision: 5);
    }

    [Fact]
    public void ToggleSourceSolo_WhenSourceDisconnected_ReturnsDeviceDisconnectedFailure()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        store.SetSourceConnectionState(s_micId, DeviceConnectionState.Disconnected);

        // Act
        OperationResult result = store.ToggleSourceSolo(s_micId);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(AudioErrorCode.DeviceDisconnected, result.Error?.Code);
    }

    [Fact]
    public void SetSourceEnabled_WhenSoloedSourceDisabled_ClearsSoloFlag()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        store.ToggleSourceSolo(s_discordId);

        // Act
        OperationResult result = store.SetSourceEnabled(s_discordId, false);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(store.CurrentSnapshot.TryGetSource(s_discordId, out AudioSource? discord));
        Assert.False(discord?.IsSolo);
        Assert.False(store.CurrentSnapshot.IsSourceEffectivelyMuted(s_micId));
    }

    [Fact]
    public void ApplyProfile_ClearsActiveSourceSoloFlags()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        store.ToggleSourceSolo(s_discordId);
        AudioProfile profile = AudioProfile.CaptureFromSnapshot(
            new ProfileId("default"),
            "Default",
            store.CurrentSnapshot);

        // Act
        OperationResult result = store.ApplyProfile(profile);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(store.CurrentSnapshot.TryGetSource(s_discordId, out AudioSource? discord));
        Assert.False(discord?.IsSolo);
        Assert.False(store.CurrentSnapshot.IsSourceEffectivelyMuted(s_spotifyId));
    }

    [Fact]
    public void SetGainBoost_AppliesPositiveMultiplierToEffectiveGainAndResetsCleanly()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        store.SetOutputVolume(OutputBusId.A1, VolumeLevel.Full);

        // Act
        OperationResult sourceBoostResult = store.SetSourceGainBoost(s_discordId, GainBoost.FromDecibels(6.0f));
        OperationResult outputBoostResult = store.SetOutputGainBoost(OutputBusId.A1, GainBoost.FromDecibels(3.0f));
        float combinedGain = store.CurrentSnapshot.GetEffectiveGainLinear(s_discordId, OutputBusId.A1);

        OperationResult resetSource = store.ResetSourceVolume(s_discordId);
        OperationResult resetOutput = store.ResetOutputVolume(OutputBusId.A1);
        float resetGain = store.CurrentSnapshot.GetEffectiveGainLinear(s_discordId, OutputBusId.A1);

        // Assert
        Assert.True(sourceBoostResult.IsSuccess);
        Assert.True(outputBoostResult.IsSuccess);
        Assert.InRange(combinedGain, 2.81f, 2.83f); // +9 dB combined
        Assert.True(resetSource.IsSuccess);
        Assert.True(resetOutput.IsSuccess);
        Assert.Equal(1.0f, resetGain, precision: 5);
    }

    [Fact]
    public void SetVolumeAndBoost_UpdatesBothAtomicallyWithSingleNotification()
    {
        // Arrange
        AudioRoutingStateStore store = CreateSeededStore();
        int notifications = 0;
        store.StateChanged += (_, _) => notifications++;

        // Act
        OperationResult result = store.SetSourceVolumeAndBoost(s_discordId, VolumeLevel.Full, GainBoost.FromDecibels(4.5f));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(1, notifications);
        Assert.True(store.CurrentSnapshot.TryGetSource(s_discordId, out AudioSource? discord));
        Assert.Equal(VolumeLevel.Full, discord?.Volume);
        Assert.Equal(4.5f, discord?.GainBoost.Decibels);
    }
}
