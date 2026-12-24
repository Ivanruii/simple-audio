using System.Collections.Frozen;
using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Routing;

/// <summary>
/// Immutable, lock-free-readable snapshot of all outputs, sources, direct destination routes, and mute/solo state.
/// </summary>
public sealed class RoutingSnapshot
{
    private readonly FrozenDictionary<OutputBusId, OutputBus> _outputsById;
    private readonly FrozenDictionary<SourceId, AudioSource> _sourcesById;
    private readonly FrozenDictionary<SourceId, FrozenSet<OutputBusId>> _routesBySource;
    private readonly bool _hasAnySoloOutput;
    private readonly bool _hasAnySoloSource;

    public IReadOnlyList<OutputBus> Outputs { get; }
    public IReadOnlyList<AudioSource> Sources { get; }
    public bool IsGlobalMuted { get; }
    public ProfileId? ActiveProfileId { get; }
    public OutputBusId? MasterClockBusId { get; }

    public RoutingSnapshot(
        IReadOnlyList<OutputBus> outputs,
        IReadOnlyList<AudioSource> sources,
        IReadOnlyDictionary<SourceId, IReadOnlySet<OutputBusId>> routes,
        bool isGlobalMuted = false,
        ProfileId? activeProfileId = null)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(routes);

        Outputs = [.. outputs];
        Sources = [.. sources];
        IsGlobalMuted = isGlobalMuted;
        ActiveProfileId = activeProfileId;

        _outputsById = Outputs.ToFrozenDictionary(static output => output.Id);
        _sourcesById = Sources.ToFrozenDictionary(static source => source.Id);
        _hasAnySoloOutput = Outputs.Any(static output => output.IsSolo && output.CanReceiveAudio);
        _hasAnySoloSource = Sources.Any(static source => source.IsSolo && source.CanEmitAudio);

        OutputBus? master = Outputs.FirstOrDefault(static output => output.IsMasterClock && output.IsEnabled);
        MasterClockBusId = master?.Id;

        Dictionary<SourceId, FrozenSet<OutputBusId>> routeMap = new(Sources.Count);
        foreach (AudioSource source in Sources)
        {
            if (routes.TryGetValue(source.Id, out IReadOnlySet<OutputBusId>? assignedOutputs))
            {
                FrozenSet<OutputBusId> validOutputs = assignedOutputs
                    .Where(outputId => _outputsById.ContainsKey(outputId))
                    .ToFrozenSet();
                routeMap[source.Id] = validOutputs;
            }
            else
            {
                routeMap[source.Id] = FrozenSet<OutputBusId>.Empty;
            }
        }

        _routesBySource = routeMap.ToFrozenDictionary();
    }

    public static RoutingSnapshot Empty { get; } = new(
        [],
        [],
        new Dictionary<SourceId, IReadOnlySet<OutputBusId>>());

    public bool TryGetOutput(OutputBusId outputId, out OutputBus? output) =>
        _outputsById.TryGetValue(outputId, out output);

    public bool TryGetSource(SourceId sourceId, out AudioSource? source) =>
        _sourcesById.TryGetValue(sourceId, out source);

    public bool IsRouted(SourceId sourceId, OutputBusId outputId) =>
        _routesBySource.TryGetValue(sourceId, out FrozenSet<OutputBusId>? targets) &&
        targets.Contains(outputId);

    public IReadOnlySet<OutputBusId> GetOutputsForSource(SourceId sourceId) =>
        _routesBySource.TryGetValue(sourceId, out FrozenSet<OutputBusId>? targets)
            ? targets
            : FrozenSet<OutputBusId>.Empty;

    public IReadOnlyList<AudioSource> GetSourcesRoutedTo(OutputBusId outputId)
    {
        List<AudioSource> matched = [];
        foreach (AudioSource source in Sources)
        {
            if (IsRouted(source.Id, outputId))
            {
                matched.Add(source);
            }
        }

        return matched;
    }

    public bool IsOutputEffectivelyMuted(OutputBusId outputId)
    {
        if (!_outputsById.TryGetValue(outputId, out OutputBus? output))
        {
            return true;
        }

        if (IsGlobalMuted || !output.CanReceiveAudio || output.IsMuted)
        {
            return true;
        }

        return _hasAnySoloOutput && !output.IsSolo;
    }

    public bool IsSourceEffectivelyMuted(SourceId sourceId)
    {
        if (!_sourcesById.TryGetValue(sourceId, out AudioSource? source))
        {
            return true;
        }

        if (IsGlobalMuted || !source.CanEmitAudio || source.IsMuted)
        {
            return true;
        }

        return _hasAnySoloSource && !source.IsSolo;
    }

    /// <summary>
    /// Computes the lock-free combined linear gain for a source-to-output pair on the real-time audio path.
    /// Returns 0.0f when unrouted, disabled, disconnected, muted, or muted by Solo.
    /// </summary>
    public float GetEffectiveGainLinear(SourceId sourceId, OutputBusId outputId)
    {
        if (!IsRouted(sourceId, outputId))
        {
            return VolumeLevel.SilentLinearGain;
        }

        if (IsSourceEffectivelyMuted(sourceId) || IsOutputEffectivelyMuted(outputId))
        {
            return VolumeLevel.SilentLinearGain;
        }

        AudioSource source = _sourcesById[sourceId];
        OutputBus output = _outputsById[outputId];
        return ChannelGainMath.ComputeEffectiveLinearGain(source.Volume, source.GainBoost) *
            ChannelGainMath.ComputeEffectiveLinearGain(output.Volume, output.GainBoost);
    }
}
