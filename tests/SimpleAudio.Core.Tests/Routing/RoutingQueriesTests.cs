using SimpleAudio.Core.Models;
using SimpleAudio.Core.Routing;
using Xunit;

namespace SimpleAudio.Core.Tests.Routing;

public sealed class RoutingQueriesTests
{
    private static RoutingSnapshot CreateSnapshot()
    {
        List<OutputBus> outputs =
        [
            new OutputBus
            {
                Id = OutputBusId.A1,
                DisplayName = "Headphones",
                HardwareDeviceName = "Focusrite Scarlett",
                Kind = OutputBusKind.PhysicalOutput,
            },
            new OutputBus
            {
                Id = OutputBusId.B1,
                DisplayName = "Virtual",
                HardwareDeviceName = "Virtual Mix",
                Kind = OutputBusKind.VirtualOutput,
            },
        ];

        List<AudioSource> sources =
        [
            new AudioSource
            {
                Id = new SourceId("mic"),
                DisplayName = "Microphone",
                Subtitle = "Shure MV7 · WASAPI",
                Kind = AudioSourceKind.PhysicalInput,
            },
            new AudioSource
            {
                Id = new SourceId("discord"),
                DisplayName = "Discord",
                Subtitle = "Application",
                Kind = AudioSourceKind.Application,
            },
            new AudioSource
            {
                Id = new SourceId("vaio"),
                DisplayName = "System Virtual",
                Subtitle = "Virtual channel",
                Kind = AudioSourceKind.VirtualChannel,
            },
        ];

        return new RoutingSnapshot(outputs, sources, new Dictionary<SourceId, IReadOnlySet<OutputBusId>>());
    }

    [Fact]
    public void FilterSources_FiltersByCategoryAndCaseInsensitiveSearch()
    {
        // Arrange
        RoutingSnapshot snapshot = CreateSnapshot();

        // Act
        IReadOnlyList<AudioSource> inputsOnly = RoutingQueries.FilterSources(snapshot, SourceFilterKind.Inputs);
        IReadOnlyList<AudioSource> appsOnly = RoutingQueries.FilterSources(snapshot, SourceFilterKind.Applications);
        IReadOnlyList<AudioSource> searchShure = RoutingQueries.FilterSources(snapshot, SourceFilterKind.All, "shure");

        // Assert
        Assert.Single(inputsOnly);
        Assert.Equal("Microphone", inputsOnly[0].DisplayName);
        Assert.Equal(2, appsOnly.Count);
        Assert.Single(searchShure);
        Assert.Equal("Microphone", searchShure[0].DisplayName);
    }

    [Fact]
    public void FilterOutputsAndInputDevices_FiltersVirtualChannelsCleanly()
    {
        // Arrange
        RoutingSnapshot snapshot = CreateSnapshot();

        // Act
        IReadOnlyList<OutputBus> virtualOutputs = RoutingQueries.FilterOutputs(snapshot, DeviceFilterKind.VirtualChannels);
        IReadOnlyList<AudioSource> virtualInputs = RoutingQueries.FilterInputDevices(snapshot, DeviceFilterKind.VirtualChannels);

        // Assert
        Assert.Single(virtualOutputs);
        Assert.Equal(OutputBusId.B1, virtualOutputs[0].Id);
        Assert.Single(virtualInputs);
        Assert.Equal("System Virtual", virtualInputs[0].DisplayName);
    }
}
