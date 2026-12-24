using System.Text.Json.Serialization;

namespace SimpleAudio.Core.Profiles;

internal sealed record ProfileDocumentDto(
    int SchemaVersion,
    IReadOnlyList<AudioProfileDto> Profiles);

internal sealed record AudioProfileDto(
    string Id,
    string Name,
    string Description,
    string? IconGlyph,
    string? Shortcut,
    string? MasterClockBusId,
    IReadOnlyList<OutputProfileEntryDto> Outputs,
    IReadOnlyList<SourceProfileEntryDto> Sources);

internal sealed record OutputProfileEntryDto(
    string BusId,
    int VolumePercent,
    bool IsMuted,
    bool IsEnabled,
    float? GainBoostDecibels = null);

internal sealed record SourceProfileEntryDto(
    string SourceId,
    int VolumePercent,
    bool IsMuted,
    bool IsDirectMonitoringEnabled,
    IReadOnlyList<string> RoutedOutputs,
    float? GainBoostDecibels = null);

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ProfileDocumentDto))]
internal sealed partial class AudioProfileJsonContext : JsonSerializerContext;
