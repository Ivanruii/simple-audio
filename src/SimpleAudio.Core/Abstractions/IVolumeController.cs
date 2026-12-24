using SimpleAudio.Core.Models;

namespace SimpleAudio.Core.Abstractions;

/// <summary>
/// Port for managing source/output volumes, mute flags, direct input monitoring, Solo mode, and global mute.
/// </summary>
public interface IVolumeController
{
    OperationResult SetSourceVolume(SourceId sourceId, VolumeLevel volume);

    OperationResult SetSourceMuted(SourceId sourceId, bool isMuted);

    OperationResult ToggleSourceSolo(SourceId sourceId);

    OperationResult SetSourceDirectMonitoring(SourceId sourceId, bool isEnabled);

    OperationResult ResetSourceVolume(SourceId sourceId);

    OperationResult SetOutputVolume(OutputBusId outputId, VolumeLevel volume);

    OperationResult SetOutputMuted(OutputBusId outputId, bool isMuted);

    OperationResult ToggleOutputSolo(OutputBusId outputId);

    OperationResult SetGlobalMuted(bool isMuted);
}
