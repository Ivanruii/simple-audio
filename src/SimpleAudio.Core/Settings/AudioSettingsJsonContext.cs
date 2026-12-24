using System.Text.Json.Serialization;
using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Settings;

internal sealed record AudioEngineSettingsDto(
    int SchemaVersion,
    int SampleRateHz,
    int BufferSizeSamples,
    ClockSyncMode ClockSyncMode,
    bool AutoReconnectUsb,
    bool LaunchOnStartupMinimized,
    bool ShowLevelMeters,
    bool IsAdvancedMixerMode,
    bool? AutoCheckForUpdates = null,
    GainBoostBackendMode? GainBoostMode = null);

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AudioEngineSettingsDto))]
internal sealed partial class AudioSettingsJsonContext : JsonSerializerContext;
