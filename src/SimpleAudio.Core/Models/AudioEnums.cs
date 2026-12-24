namespace SimpleAudio.Core.Models;

public enum AudioDriverKind
{
    WasapiShared = 0,
    WasapiExclusive = 1,
    Asio = 2,
    Virtual = 3,
}

public enum AudioSourceKind
{
    PhysicalInput = 0,
    Application = 1,
    VirtualChannel = 2,
}

public enum OutputBusKind
{
    PhysicalOutput = 0,
    VirtualOutput = 1,
}

public enum ClockSyncMode
{
    Soft = 0,
    Strict = 1,
}

public enum DeviceConnectionState
{
    Connected = 0,
    Disconnected = 1,
    Busy = 2,
    Faulted = 3,
}

public enum EngineHealthState
{
    Stopped = 0,
    Running = 1,
    Restarting = 2,
    Faulted = 3,
}

public enum SourceFilterKind
{
    All = 0,
    Applications = 1,
    Inputs = 2,
}

public enum DeviceFilterKind
{
    All = 0,
    Outputs = 1,
    Inputs = 2,
    VirtualChannels = 3,
}

public enum GainBoostBackendMode
{
    Automatic = 0,
    DspOnly = 1,
    EqualizerApoOnly = 2,
}
