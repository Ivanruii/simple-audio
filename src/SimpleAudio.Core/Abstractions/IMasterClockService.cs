using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Port for master clock selection, audio engine telemetry, quality settings, and engine lifecycle control.
/// </summary>
public interface IMasterClockService
{
    OperationResult SetMasterClock(OutputBusId outputId);

    AudioEngineTelemetry GetTelemetry();

    Task<OperationResult> UpdateSettingsAsync(
        AudioEngineSettings settings,
        CancellationToken cancellationToken = default);

    Task<OperationResult> RestartEngineAsync(CancellationToken cancellationToken = default);
}
