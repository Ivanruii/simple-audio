using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Profiles;

namespace SimpleAudio.Core.Routing;

/// <summary>
/// Thread-safe domain state store for direct destination routing, volume/mute/solo semantics, and master clock invariants.
/// Control-plane writes are serialized and publish immutable <see cref="RoutingSnapshot"/> instances for lock-free audio-thread reads.
/// </summary>
public sealed class AudioRoutingStateStore : IRoutingController, IVolumeController
{
    private const int EmptyCount = 0;
    private const int SingleSlotOffset = 1;

    private readonly Lock _mutationGate = new();
    private RoutingSnapshot _currentSnapshot;

    public AudioRoutingStateStore(RoutingSnapshot? initialSnapshot = null)
    {
        RoutingSnapshot seed = initialSnapshot ?? RoutingSnapshot.Empty;
        _currentSnapshot = NormalizeSnapshot(seed);
    }

    /// <summary>
    /// Lock-free read of the current immutable routing snapshot (safe for high-priority audio callbacks).
    /// </summary>
    public RoutingSnapshot CurrentSnapshot => Volatile.Read(ref _currentSnapshot);

    public event EventHandler<RoutingSnapshot>? StateChanged;

    public OperationResult ToggleRoute(SourceId sourceId, OutputBusId outputId)
    {
        bool currentlyRouted = CurrentSnapshot.IsRouted(sourceId, outputId);
        return SetRoute(sourceId, outputId, !currentlyRouted);
    }

    public OperationResult SetRoute(SourceId sourceId, OutputBusId outputId, bool isRouted)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetSource(sourceId, out _))
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.SourceNotFound,
                    $"Source '{sourceId}' was not found."), null);
            }

            if (!snapshot.TryGetOutput(outputId, out _))
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.OutputNotFound,
                    $"Output '{outputId}' was not found."), null);
            }

            bool existing = snapshot.IsRouted(sourceId, outputId);
            if (existing == isRouted)
            {
                return (OperationResult.Success(), null);
            }

            Dictionary<SourceId, IReadOnlySet<OutputBusId>> nextRoutes = CloneRoutes(snapshot);
            HashSet<OutputBusId> sourceTargets = [.. nextRoutes[sourceId]];

            if (isRouted)
            {
                sourceTargets.Add(outputId);
            }
            else
            {
                sourceTargets.Remove(outputId);
            }

            nextRoutes[sourceId] = sourceTargets;
            RoutingSnapshot next = new(
                snapshot.Outputs,
                snapshot.Sources,
                nextRoutes,
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    public IReadOnlyList<AudioSource> GetSourcesForOutput(OutputBusId outputId) =>
        CurrentSnapshot.GetSourcesRoutedTo(outputId);

    public IReadOnlySet<OutputBusId> GetOutputsForSource(SourceId sourceId) =>
        CurrentSnapshot.GetOutputsForSource(sourceId);

    public OperationResult SetSourceVolume(SourceId sourceId, VolumeLevel volume) =>
        UpdateSource(sourceId, source => source.Volume == volume ? source : source with { Volume = volume });

    public OperationResult SetSourceGainBoost(SourceId sourceId, GainBoost gainBoost) =>
        UpdateSource(sourceId, source => source.GainBoost == gainBoost ? source : source with { GainBoost = gainBoost });

    public OperationResult SetSourceVolumeAndBoost(SourceId sourceId, VolumeLevel volume, GainBoost gainBoost) =>
        UpdateSource(
            sourceId,
            source => source.Volume == volume && source.GainBoost == gainBoost
                ? source
                : source with { Volume = volume, GainBoost = gainBoost });

    public OperationResult SetSourceMuted(SourceId sourceId, bool isMuted) =>
        UpdateSource(sourceId, source => source.IsMuted == isMuted ? source : source with { IsMuted = isMuted });

    public OperationResult SetSourceDirectMonitoring(SourceId sourceId, bool isEnabled) =>
        UpdateSource(
            sourceId,
            source => source.IsDirectMonitoringEnabled == isEnabled
                ? source
                : source with { IsDirectMonitoringEnabled = isEnabled });

    public OperationResult ResetSourceVolume(SourceId sourceId) =>
        UpdateSource(
            sourceId,
            source => source.Volume == VolumeLevel.Full && source.GainBoost == GainBoost.None && !source.IsMuted
                ? source
                : source with { Volume = VolumeLevel.Full, GainBoost = GainBoost.None, IsMuted = false });

    public OperationResult SetSourceEnabled(SourceId sourceId, bool isEnabled) =>
        UpdateSource(
            sourceId,
            source => source.IsEnabled == isEnabled
                ? source
                : source with { IsEnabled = isEnabled, IsSolo = isEnabled && source.IsSolo });

    public OperationResult SetSourceConnectionState(SourceId sourceId, DeviceConnectionState connectionState) =>
        UpdateSource(
            sourceId,
            source =>
            {
                if (source.ConnectionState == connectionState)
                {
                    return source;
                }

                bool isConnected = connectionState == DeviceConnectionState.Connected;
                return source with { ConnectionState = connectionState, IsSolo = isConnected && source.IsSolo };
            });

    public OperationResult ToggleSourceSolo(SourceId sourceId)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetSource(sourceId, out AudioSource? target) || target is null)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.SourceNotFound,
                    $"Source '{sourceId}' was not found."), null);
            }

            if (!target.CanEmitAudio)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceDisconnected,
                    AudioErrorKeys.SourceUnavailable,
                    $"Source '{sourceId}' is disabled or disconnected."), null);
            }

            bool enableSolo = !target.IsSolo;
            List<AudioSource> nextSources = new(snapshot.Sources.Count);
            foreach (AudioSource source in snapshot.Sources)
            {
                bool shouldBeSolo = enableSolo && source.Id == sourceId;
                nextSources.Add(source.IsSolo == shouldBeSolo ? source : source with { IsSolo = shouldBeSolo });
            }

            RoutingSnapshot next = new(
                snapshot.Outputs,
                nextSources,
                CloneRoutes(snapshot),
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    public OperationResult SetOutputVolume(OutputBusId outputId, VolumeLevel volume) =>
        UpdateOutput(outputId, output => output.Volume == volume ? output : output with { Volume = volume });

    public OperationResult SetOutputGainBoost(OutputBusId outputId, GainBoost gainBoost) =>
        UpdateOutput(outputId, output => output.GainBoost == gainBoost ? output : output with { GainBoost = gainBoost });

    public OperationResult SetOutputVolumeAndBoost(OutputBusId outputId, VolumeLevel volume, GainBoost gainBoost) =>
        UpdateOutput(
            outputId,
            output => output.Volume == volume && output.GainBoost == gainBoost
                ? output
                : output with { Volume = volume, GainBoost = gainBoost });

    public OperationResult ResetOutputVolume(OutputBusId outputId) =>
        UpdateOutput(
            outputId,
            output => output.Volume == VolumeLevel.Full && output.GainBoost == GainBoost.None && !output.IsMuted
                ? output
                : output with { Volume = VolumeLevel.Full, GainBoost = GainBoost.None, IsMuted = false });

    public OperationResult SetOutputMuted(OutputBusId outputId, bool isMuted) =>
        UpdateOutput(outputId, output => output.IsMuted == isMuted ? output : output with { IsMuted = isMuted });

    public OperationResult SetOutputEnabled(OutputBusId outputId, bool isEnabled)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetOutput(outputId, out OutputBus? target) || target is null)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.OutputNotFound,
                    $"Output '{outputId}' was not found."), null);
            }

            if (target.IsEnabled == isEnabled)
            {
                return (OperationResult.Success(), null);
            }

            List<OutputBus> nextOutputs = ReplaceOutput(
                snapshot.Outputs,
                target with
                {
                    IsEnabled = isEnabled,
                    IsSolo = isEnabled && target.IsSolo,
                    IsMasterClock = isEnabled && target.IsMasterClock,
                });

            RoutingSnapshot next = NormalizeSnapshot(new RoutingSnapshot(
                nextOutputs,
                snapshot.Sources,
                CloneRoutes(snapshot),
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId));

            return (OperationResult.Success(), next);
        });
    }

    public OperationResult SetOutputConnectionState(OutputBusId outputId, DeviceConnectionState connectionState)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetOutput(outputId, out OutputBus? target) || target is null)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.OutputNotFound,
                    $"Output '{outputId}' was not found."), null);
            }

            if (target.ConnectionState == connectionState)
            {
                return (OperationResult.Success(), null);
            }

            bool isConnected = connectionState == DeviceConnectionState.Connected;
            List<OutputBus> nextOutputs = ReplaceOutput(
                snapshot.Outputs,
                target with
                {
                    ConnectionState = connectionState,
                    IsSolo = isConnected && target.IsSolo,
                    IsMasterClock = isConnected && target.IsMasterClock,
                });

            RoutingSnapshot next = NormalizeSnapshot(new RoutingSnapshot(
                nextOutputs,
                snapshot.Sources,
                CloneRoutes(snapshot),
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId));

            return (OperationResult.Success(), next);
        });
    }

    public OperationResult ToggleOutputSolo(OutputBusId outputId)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetOutput(outputId, out OutputBus? target) || target is null)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.OutputNotFound,
                    $"Output '{outputId}' was not found."), null);
            }

            if (!target.CanReceiveAudio)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceDisconnected,
                    AudioErrorKeys.OutputUnavailable,
                    $"Output '{outputId}' is disabled or disconnected."), null);
            }

            bool enableSolo = !target.IsSolo;
            List<OutputBus> nextOutputs = new(snapshot.Outputs.Count);
            foreach (OutputBus output in snapshot.Outputs)
            {
                bool shouldBeSolo = enableSolo && output.Id == outputId;
                nextOutputs.Add(output.IsSolo == shouldBeSolo ? output : output with { IsSolo = shouldBeSolo });
            }

            RoutingSnapshot next = new(
                nextOutputs,
                snapshot.Sources,
                CloneRoutes(snapshot),
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    public OperationResult SetGlobalMuted(bool isMuted)
    {
        return Mutate(snapshot =>
        {
            if (snapshot.IsGlobalMuted == isMuted)
            {
                return (OperationResult.Success(), null);
            }

            RoutingSnapshot next = new(
                snapshot.Outputs,
                snapshot.Sources,
                CloneRoutes(snapshot),
                isMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    /// <summary>
    /// Promotes the specified output bus to be the sole master clock, clearing the previous master.
    /// </summary>
    public OperationResult SetMasterClock(OutputBusId outputId)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetOutput(outputId, out OutputBus? target) || target is null)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.OutputNotFound,
                    $"Output '{outputId}' was not found."), null);
            }

            if (!target.CanReceiveAudio)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceDisconnected,
                    AudioErrorKeys.OutputUnavailable,
                    $"Cannot promote disabled or disconnected output '{outputId}' to master clock."), null);
            }

            if (target.IsMasterClock && snapshot.MasterClockBusId == outputId)
            {
                return (OperationResult.Success(), null);
            }

            List<OutputBus> nextOutputs = new(snapshot.Outputs.Count);
            foreach (OutputBus output in snapshot.Outputs)
            {
                bool isMaster = output.Id == outputId;
                nextOutputs.Add(output.IsMasterClock == isMaster ? output : output with { IsMasterClock = isMaster });
            }

            RoutingSnapshot next = new(
                nextOutputs,
                snapshot.Sources,
                CloneRoutes(snapshot),
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    public OperationResult UpsertOutput(OutputBus output)
    {
        ArgumentNullException.ThrowIfNull(output);

        return Mutate(snapshot =>
        {
            List<OutputBus> nextOutputs = new(snapshot.Outputs.Count + SingleSlotOffset);
            bool replaced = false;
            foreach (OutputBus existing in snapshot.Outputs)
            {
                if (existing.Id == output.Id)
                {
                    nextOutputs.Add(output);
                    replaced = true;
                }
                else
                {
                    nextOutputs.Add(output.IsMasterClock ? existing with { IsMasterClock = false } : existing);
                }
            }

            if (!replaced)
            {
                nextOutputs.Add(output);
            }

            RoutingSnapshot next = NormalizeSnapshot(new RoutingSnapshot(
                nextOutputs,
                snapshot.Sources,
                CloneRoutes(snapshot),
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId));

            return (OperationResult.Success(), next);
        });
    }

    public OperationResult UpsertSource(AudioSource source, IEnumerable<OutputBusId>? defaultRoutes = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        return Mutate(snapshot =>
        {
            List<AudioSource> nextSources = new(snapshot.Sources.Count + SingleSlotOffset);
            bool replaced = false;
            foreach (AudioSource existing in snapshot.Sources)
            {
                if (existing.Id == source.Id)
                {
                    nextSources.Add(source);
                    replaced = true;
                }
                else
                {
                    nextSources.Add(existing);
                }
            }

            if (!replaced)
            {
                nextSources.Add(source);
            }

            Dictionary<SourceId, IReadOnlySet<OutputBusId>> nextRoutes = CloneRoutes(snapshot);
            if (!replaced && defaultRoutes is not null)
            {
                nextRoutes[source.Id] = new HashSet<OutputBusId>(defaultRoutes);
            }

            RoutingSnapshot next = new(
                snapshot.Outputs,
                nextSources,
                nextRoutes,
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    public OperationResult RemoveSource(SourceId sourceId)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetSource(sourceId, out _))
            {
                return (OperationResult.Success(), null);
            }

            List<AudioSource> nextSources = new(snapshot.Sources.Count - SingleSlotOffset);
            foreach (AudioSource existing in snapshot.Sources)
            {
                if (existing.Id != sourceId)
                {
                    nextSources.Add(existing);
                }
            }

            Dictionary<SourceId, IReadOnlySet<OutputBusId>> nextRoutes = CloneRoutes(snapshot);
            nextRoutes.Remove(sourceId);

            RoutingSnapshot next = new(
                snapshot.Outputs,
                nextSources,
                nextRoutes,
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    /// <summary>
    /// Atomically applies a saved profile snapshot to matching outputs and sources, tolerating absent devices gracefully.
    /// </summary>
    public OperationResult ApplyProfile(AudioProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return Mutate(snapshot =>
        {
            Dictionary<OutputBusId, OutputProfileEntry> outputLookup = new(profile.Outputs.Count);
            foreach (OutputProfileEntry entry in profile.Outputs)
            {
                outputLookup[entry.BusId] = entry;
            }

            Dictionary<SourceId, SourceProfileEntry> sourceLookup = new(profile.Sources.Count);
            foreach (SourceProfileEntry entry in profile.Sources)
            {
                sourceLookup[entry.SourceId] = entry;
            }

            List<OutputBus> nextOutputs = new(snapshot.Outputs.Count);
            foreach (OutputBus output in snapshot.Outputs)
            {
                OutputBus updated = output with { IsSolo = false };
                if (outputLookup.TryGetValue(output.Id, out OutputProfileEntry? entry))
                {
                    updated = updated with
                    {
                        Volume = VolumeLevel.FromPercent(entry.VolumePercent),
                        GainBoost = GainBoost.FromDecibels(entry.GainBoostDecibels),
                        IsMuted = entry.IsMuted,
                        IsEnabled = entry.IsEnabled,
                    };
                }

                if (profile.MasterClockBusId.HasValue)
                {
                    updated = updated with
                    {
                        IsMasterClock = updated.Id == profile.MasterClockBusId.Value && updated.CanReceiveAudio,
                    };
                }

                nextOutputs.Add(updated);
            }

            Dictionary<SourceId, IReadOnlySet<OutputBusId>> nextRoutes = CloneRoutes(snapshot);
            List<AudioSource> nextSources = new(snapshot.Sources.Count);
            foreach (AudioSource source in snapshot.Sources)
            {
                if (sourceLookup.TryGetValue(source.Id, out SourceProfileEntry? entry))
                {
                    nextSources.Add(source with
                    {
                        Volume = VolumeLevel.FromPercent(entry.VolumePercent),
                        GainBoost = GainBoost.FromDecibels(entry.GainBoostDecibels),
                        IsMuted = entry.IsMuted,
                        IsSolo = false,
                        IsDirectMonitoringEnabled = entry.IsDirectMonitoringEnabled,
                    });
                    nextRoutes[source.Id] = new HashSet<OutputBusId>(entry.RoutedOutputs);
                }
                else
                {
                    nextSources.Add(source.IsSolo ? source with { IsSolo = false } : source);
                }
            }

            RoutingSnapshot next = NormalizeSnapshot(new RoutingSnapshot(
                nextOutputs,
                nextSources,
                nextRoutes,
                isGlobalMuted: false,
                activeProfileId: profile.Id));

            return (OperationResult.Success(), next);
        });
    }

    private OperationResult UpdateSource(SourceId sourceId, Func<AudioSource, AudioSource> transform)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetSource(sourceId, out AudioSource? existing) || existing is null)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.SourceNotFound,
                    $"Source '{sourceId}' was not found."), null);
            }

            AudioSource updated = transform(existing);
            if (updated == existing)
            {
                return (OperationResult.Success(), null);
            }

            List<AudioSource> nextSources = new(snapshot.Sources.Count);
            foreach (AudioSource source in snapshot.Sources)
            {
                nextSources.Add(source.Id == sourceId ? updated : source);
            }

            RoutingSnapshot next = new(
                snapshot.Outputs,
                nextSources,
                CloneRoutes(snapshot),
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    private OperationResult UpdateOutput(OutputBusId outputId, Func<OutputBus, OutputBus> transform)
    {
        return Mutate(snapshot =>
        {
            if (!snapshot.TryGetOutput(outputId, out OutputBus? existing) || existing is null)
            {
                return (OperationResult.Failure(
                    AudioErrorCode.DeviceNotFound,
                    AudioErrorKeys.OutputNotFound,
                    $"Output '{outputId}' was not found."), null);
            }

            OutputBus updated = transform(existing);
            if (updated == existing)
            {
                return (OperationResult.Success(), null);
            }

            RoutingSnapshot next = new(
                ReplaceOutput(snapshot.Outputs, updated),
                snapshot.Sources,
                CloneRoutes(snapshot),
                snapshot.IsGlobalMuted,
                snapshot.ActiveProfileId);

            return (OperationResult.Success(), next);
        });
    }

    private OperationResult Mutate(Func<RoutingSnapshot, (OperationResult Result, RoutingSnapshot? NextSnapshot)> action)
    {
        OperationResult result;
        RoutingSnapshot? published = null;

        lock (_mutationGate)
        {
            (result, RoutingSnapshot? nextSnapshot) = action(_currentSnapshot);
            if (result.IsSuccess && nextSnapshot is not null)
            {
                Volatile.Write(ref _currentSnapshot, nextSnapshot);
                published = nextSnapshot;
            }
        }

        if (published is not null)
        {
            StateChanged?.Invoke(this, published);
        }

        return result;
    }

    private static List<OutputBus> ReplaceOutput(IReadOnlyList<OutputBus> outputs, OutputBus updated)
    {
        List<OutputBus> list = new(outputs.Count);
        foreach (OutputBus output in outputs)
        {
            list.Add(output.Id == updated.Id ? updated : output);
        }

        return list;
    }

    private static Dictionary<SourceId, IReadOnlySet<OutputBusId>> CloneRoutes(RoutingSnapshot snapshot)
    {
        Dictionary<SourceId, IReadOnlySet<OutputBusId>> copy = new(snapshot.Sources.Count);
        foreach (AudioSource source in snapshot.Sources)
        {
            copy[source.Id] = new HashSet<OutputBusId>(snapshot.GetOutputsForSource(source.Id));
        }

        return copy;
    }

    /// <summary>
    /// Enforces the single-master-clock invariant: if the current master is missing, disabled, or disconnected,
    /// automatically promotes the best available enabled output bus.
    /// </summary>
    private static RoutingSnapshot NormalizeSnapshot(RoutingSnapshot snapshot)
    {
        bool needsChange = false;
        List<OutputBus> normalizedOutputs = new(snapshot.Outputs.Count);

        if (snapshot.Outputs.Count > EmptyCount)
        {
            OutputBus? chosenMaster = snapshot.Outputs.FirstOrDefault(static o => o.IsMasterClock && o.CanReceiveAudio)
                ?? snapshot.Outputs.FirstOrDefault(static o => o.Kind == OutputBusKind.PhysicalOutput && o.CanReceiveAudio)
                ?? snapshot.Outputs.FirstOrDefault(static o => o.CanReceiveAudio);

            foreach (OutputBus output in snapshot.Outputs)
            {
                bool shouldBeMaster = chosenMaster is not null && output.Id == chosenMaster.Id;
                bool shouldBeSolo = output.IsSolo && output.CanReceiveAudio;
                if (output.IsMasterClock != shouldBeMaster || output.IsSolo != shouldBeSolo)
                {
                    needsChange = true;
                    normalizedOutputs.Add(output with { IsMasterClock = shouldBeMaster, IsSolo = shouldBeSolo });
                }
                else
                {
                    normalizedOutputs.Add(output);
                }
            }
        }

        List<AudioSource> normalizedSources = new(snapshot.Sources.Count);
        foreach (AudioSource source in snapshot.Sources)
        {
            bool shouldBeSolo = source.IsSolo && source.CanEmitAudio;
            if (source.IsSolo != shouldBeSolo)
            {
                needsChange = true;
                normalizedSources.Add(source with { IsSolo = shouldBeSolo });
            }
            else
            {
                normalizedSources.Add(source);
            }
        }

        if (!needsChange)
        {
            return snapshot;
        }

        return new RoutingSnapshot(
            normalizedOutputs,
            normalizedSources,
            CloneRoutes(snapshot),
            snapshot.IsGlobalMuted,
            snapshot.ActiveProfileId);
    }
}
