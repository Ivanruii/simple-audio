using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;

namespace SimpleAudio.Audio.Windows;

internal static partial class AudioLog
{
    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Windows audio engine started with {OutputCount} outputs and {SourceCount} sources.")]
    public static partial void EngineStarted(ILogger logger, int outputCount, int sourceCount);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "Windows audio engine stopped cleanly.")]
    public static partial void EngineStopped(ILogger logger);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Information, Message = "Audio hardware notification received: {Reason} ({DeviceId}).")]
    public static partial void HardwareNotification(ILogger logger, string reason, string deviceId);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Warning, Message = "COM error while accessing audio endpoint '{DeviceId}': {ErrorMessage}")]
    public static partial void EndpointComWarning(ILogger logger, string deviceId, string errorMessage);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Warning, Message = "Audio stream bridge '{BridgeKey}' failed to start: {ErrorMessage}")]
    public static partial void BridgeStartFailed(ILogger logger, string bridgeKey, string errorMessage);

    [LoggerMessage(EventId = 1006, Level = LogLevel.Information, Message = "Detected {DriverCount} installed ASIO driver(s).")]
    public static partial void AsioDriversDetected(ILogger logger, int driverCount);

    [LoggerMessage(EventId = 1007, Level = LogLevel.Warning, Message = "Startup registry update failed: {ErrorMessage}")]
    public static partial void StartupRegistryWarning(ILogger logger, string errorMessage);

    [LoggerMessage(EventId = 1008, Level = LogLevel.Information, Message = "Audio endpoint state changed to {NewState} ({DeviceId}).")]
    public static partial void HardwareStateChanged(ILogger logger, DeviceState newState, string deviceId);

    [LoggerMessage(EventId = 1009, Level = LogLevel.Information, Message = "Default audio endpoint changed for {Flow}/{Role} ({DeviceId}).")]
    public static partial void DefaultHardwareDeviceChanged(ILogger logger, DataFlow flow, Role role, string deviceId);

    [LoggerMessage(EventId = 1010, Level = LogLevel.Information, Message = "Per-app audio router initialized using interface {InterfaceId}.")]
    public static partial void PerAppRouterInitialized(ILogger logger, Guid interfaceId);

    [LoggerMessage(EventId = 1011, Level = LogLevel.Warning, Message = "Per-app audio router unavailable on this OS build (HRESULT 0x{HResult:X8}).")]
    public static partial void PerAppRouterUnavailable(ILogger logger, int hResult);

    [LoggerMessage(EventId = 1012, Level = LogLevel.Warning, Message = "Failed to route process {ProcessId} to endpoint '{DeviceId}' (HRESULT 0x{HResult:X8}).")]
    public static partial void PerAppRouteFailed(ILogger logger, uint processId, string deviceId, int hResult);

    [LoggerMessage(EventId = 1013, Level = LogLevel.Information, Message = "Routed process {ProcessId} to audio endpoint '{DeviceId}'.")]
    public static partial void PerAppRouted(ILogger logger, uint processId, string deviceId);

    [LoggerMessage(EventId = 1014, Level = LogLevel.Information, Message = "Equalizer APO detected at '{ConfigDirectory}'.")]
    public static partial void EqualizerApoDetected(ILogger logger, string configDirectory);

    [LoggerMessage(EventId = 1015, Level = LogLevel.Information, Message = "Updated Equalizer APO boost config with {RuleCount} active rule(s).")]
    public static partial void EqualizerApoRulesUpdated(ILogger logger, int ruleCount);

    [LoggerMessage(EventId = 1016, Level = LogLevel.Warning, Message = "Failed to update Equalizer APO boost configuration: {ErrorMessage}")]
    public static partial void EqualizerApoWriteWarning(ILogger logger, string errorMessage);
}
