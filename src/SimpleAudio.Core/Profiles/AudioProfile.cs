using SimpleAudio.Core.Models;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.Core.Profiles;

/// <summary>
/// Memento snapshot capturing mixer volumes, mute states, direct destination routes, and presentation icon.
/// </summary>
public sealed record AudioProfile
{
    public const string DefaultIconGlyph = "\uE767";

    public required ProfileId Id { get; init; }
    public required string Name { get; init; }
    public string Description { get; init; } = string.Empty;
    public string IconGlyph { get; init; } = DefaultIconGlyph;
    public string? Shortcut { get; init; }
    public OutputBusId? MasterClockBusId { get; init; }
    public IReadOnlyList<OutputProfileEntry> Outputs { get; init; } = [];
    public IReadOnlyList<SourceProfileEntry> Sources { get; init; } = [];

    /// <summary>
    /// Captures a reusable profile snapshot from the current mixer routing state.
    /// </summary>
    public static AudioProfile CaptureFromSnapshot(
        ProfileId id,
        string name,
        RoutingSnapshot snapshot,
        string? description = null,
        string? iconGlyph = null,
        string? shortcut = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(snapshot);

        List<OutputProfileEntry> outputEntries = new(snapshot.Outputs.Count);
        foreach (OutputBus output in snapshot.Outputs)
        {
            outputEntries.Add(new OutputProfileEntry(
                output.Id,
                output.Volume.Percent,
                output.IsMuted,
                output.IsEnabled,
                output.GainBoost.Decibels));
        }

        List<SourceProfileEntry> sourceEntries = new(snapshot.Sources.Count);
        foreach (AudioSource source in snapshot.Sources)
        {
            List<OutputBusId> routedOutputs = [.. snapshot.GetOutputsForSource(source.Id)];
            sourceEntries.Add(new SourceProfileEntry(
                source.Id,
                source.Volume.Percent,
                source.IsMuted,
                source.IsDirectMonitoringEnabled,
                routedOutputs,
                source.GainBoost.Decibels));
        }

        string resolvedIcon = string.IsNullOrWhiteSpace(iconGlyph)
            ? DefaultIconGlyph
            : iconGlyph.Trim();

        return new AudioProfile
        {
            Id = id,
            Name = name.Trim(),
            Description = (description ?? string.Empty).Trim(),
            IconGlyph = resolvedIcon,
            Shortcut = string.IsNullOrWhiteSpace(shortcut) ? null : shortcut.Trim(),
            MasterClockBusId = snapshot.MasterClockBusId,
            Outputs = outputEntries,
            Sources = sourceEntries,
        };
    }
}

public sealed record OutputProfileEntry(
    OutputBusId BusId,
    int VolumePercent,
    bool IsMuted,
    bool IsEnabled,
    float GainBoostDecibels = GainBoost.MinDecibels);

public sealed record SourceProfileEntry(
    SourceId SourceId,
    int VolumePercent,
    bool IsMuted,
    bool IsDirectMonitoringEnabled,
    IReadOnlyList<OutputBusId> RoutedOutputs,
    float GainBoostDecibels = GainBoost.MinDecibels);
