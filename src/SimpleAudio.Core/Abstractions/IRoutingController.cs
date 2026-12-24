using SimpleAudio.Core.Models;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Port for inspecting and mutating direct source-to-output destination routes (A1/A2/B1) without an NxM matrix.
/// </summary>
public interface IRoutingController
{
    RoutingSnapshot CurrentSnapshot { get; }

    event EventHandler<RoutingSnapshot>? StateChanged;

    OperationResult ToggleRoute(SourceId sourceId, OutputBusId outputId);

    OperationResult SetRoute(SourceId sourceId, OutputBusId outputId, bool isRouted);

    IReadOnlyList<AudioSource> GetSourcesForOutput(OutputBusId outputId);

    IReadOnlySet<OutputBusId> GetOutputsForSource(SourceId sourceId);
}
