using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;

namespace SimpleAudio.Audio.Windows.Wasapi;

/// <summary>
/// Routes individual Windows 11 application processes to specific playback endpoints using
/// the internal WinRT <c>Windows.Media.Internal.AudioPolicyConfig</c> factory (the same mechanism
/// used by Windows 11 Settings → Volume Mixer). All COM activation and calls execute under a lock on MTA.
/// </summary>
public sealed partial class WindowsPerAppAudioRouter : IDisposable
{
    private const string RuntimeClassName = "Windows.Media.Internal.AudioPolicyConfig";
    private const string RenderInterfaceGuid = "{e6327cad-dcec-4949-ae8a-991e976a79d2}";
    private const string SwdEndpointPrefix = @"\\?\SWD#MMDEVAPI#";
    private const char EndpointSegmentSeparator = '#';
    private const int SuccessHResultThreshold = 0;

    // IUnknown (3) + IInspectable (3) + 19 preceding factory methods = slot 25 / 26.
    private const int SetPersistedEndpointVTableSlot = 25;
    private const int GetPersistedEndpointVTableSlot = 26;

    private static readonly Guid s_win11PolicyFactoryIid = new("ab3d4648-e242-459f-b02f-541c70306324");
    private static readonly Guid s_win10DownlevelPolicyFactoryIid = new("2a59116d-6c4f-45e0-a74f-707e3fef9258");
    private static readonly Role[] s_targetPlaybackRoles = [Role.Console, Role.Multimedia];

    private readonly ILogger<WindowsPerAppAudioRouter> _logger;
    private readonly Lock _routerGate = new();
    private readonly Dictionary<uint, string> _lastRoutedDeviceByPid = [];

    private nint _factoryPtr;
    private SetPersistedDefaultAudioEndpointDelegate? _setPersistedEndpoint;
    private bool _initializationAttempted;
    private bool _disposed;

    public WindowsPerAppAudioRouter(ILogger<WindowsPerAppAudioRouter> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    /// <summary>
    /// Formats a CoreAudio MMDevice ID into the SWD device interface path expected by AudioPolicyConfig.
    /// </summary>
    public static string FormatRenderEndpointPath(string mmDeviceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mmDeviceId);
        return $"{SwdEndpointPrefix}{mmDeviceId.Trim()}{EndpointSegmentSeparator}{RenderInterfaceGuid}";
    }

    /// <summary>
    /// Routes a running process to the specified render MMDevice ID (or resets to Windows default when null).
    /// Skips redundant COM writes when the process is already routed to the same endpoint.
    /// </summary>
    public bool SetProcessOutputEndpoint(uint processId, string? mmDeviceId)
    {
        string normalizedDeviceId = string.IsNullOrWhiteSpace(mmDeviceId)
            ? string.Empty
            : mmDeviceId.Trim();

        lock (_routerGate)
        {
            if (_disposed)
            {
                return false;
            }

            if (_lastRoutedDeviceByPid.TryGetValue(processId, out string? previousDeviceId) &&
                string.Equals(previousDeviceId, normalizedDeviceId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!EnsureInitializedLocked() || _setPersistedEndpoint is null)
            {
                return false;
            }

            string? persistedPath = string.IsNullOrEmpty(normalizedDeviceId)
                ? null
                : FormatRenderEndpointPath(normalizedDeviceId);

            nint deviceHString = nint.Zero;
            try
            {
                if (persistedPath is not null)
                {
                    int createHr = WindowsCreateString(persistedPath, (uint)persistedPath.Length, out deviceHString);
                    if (createHr < SuccessHResultThreshold)
                    {
                        AudioLog.PerAppRouteFailed(_logger, processId, normalizedDeviceId, createHr);
                        return false;
                    }
                }

                foreach (Role role in s_targetPlaybackRoles)
                {
                    int hr = _setPersistedEndpoint(_factoryPtr, processId, (int)DataFlow.Render, (int)role, deviceHString);
                    if (hr < SuccessHResultThreshold)
                    {
                        AudioLog.PerAppRouteFailed(_logger, processId, normalizedDeviceId, hr);
                        return false;
                    }
                }

                _lastRoutedDeviceByPid[processId] = normalizedDeviceId;
                AudioLog.PerAppRouted(_logger, processId, normalizedDeviceId);
                return true;
            }
            catch (COMException ex)
            {
                AudioLog.PerAppRouteFailed(_logger, processId, normalizedDeviceId, ex.HResult);
                return false;
            }
            finally
            {
                if (deviceHString != nint.Zero)
                {
                    _ = WindowsDeleteString(deviceHString);
                }
            }
        }
    }

    public void PruneInactiveProcesses(IReadOnlySet<uint> activeProcessIds)
    {
        ArgumentNullException.ThrowIfNull(activeProcessIds);

        lock (_routerGate)
        {
            List<uint> stale = [];
            foreach (uint pid in _lastRoutedDeviceByPid.Keys)
            {
                if (!activeProcessIds.Contains(pid))
                {
                    stale.Add(pid);
                }
            }

            foreach (uint pid in stale)
            {
                _lastRoutedDeviceByPid.Remove(pid);
            }
        }
    }

    public void Dispose()
    {
        lock (_routerGate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _setPersistedEndpoint = null;
            _lastRoutedDeviceByPid.Clear();

            if (_factoryPtr != nint.Zero)
            {
                Marshal.Release(_factoryPtr);
                _factoryPtr = nint.Zero;
            }
        }
    }

    private bool EnsureInitializedLocked()
    {
        if (_initializationAttempted)
        {
            return _factoryPtr != nint.Zero && _setPersistedEndpoint is not null;
        }

        _initializationAttempted = true;

        nint classHString = nint.Zero;
        try
        {
            int hr = WindowsCreateString(RuntimeClassName, (uint)RuntimeClassName.Length, out classHString);
            if (hr < SuccessHResultThreshold)
            {
                AudioLog.PerAppRouterUnavailable(_logger, hr);
                return false;
            }

            Guid[] candidateIids = [s_win11PolicyFactoryIid, s_win10DownlevelPolicyFactoryIid];
            foreach (Guid candidateIid in candidateIids)
            {
                Guid iid = candidateIid;
                hr = RoGetActivationFactory(classHString, ref iid, out nint factoryPtr);
                if (hr < SuccessHResultThreshold || factoryPtr == nint.Zero)
                {
                    continue;
                }

                nint vtable = Marshal.ReadIntPtr(factoryPtr);
                nint setSlotPtr = Marshal.ReadIntPtr(vtable, SetPersistedEndpointVTableSlot * nint.Size);
                nint getSlotPtr = Marshal.ReadIntPtr(vtable, GetPersistedEndpointVTableSlot * nint.Size);

                if (setSlotPtr == nint.Zero || getSlotPtr == nint.Zero)
                {
                    Marshal.Release(factoryPtr);
                    continue;
                }

                GetPersistedDefaultAudioEndpointDelegate getDelegate =
                    Marshal.GetDelegateForFunctionPointer<GetPersistedDefaultAudioEndpointDelegate>(getSlotPtr);

                // Safe read-only self-check on our own PID to verify vtable alignment on this OS build.
                nint probeHString = nint.Zero;
                int probeHr = getDelegate(
                    factoryPtr,
                    (uint)Environment.ProcessId,
                    (int)DataFlow.Render,
                    (int)Role.Multimedia,
                    out probeHString);

                if (probeHString != nint.Zero)
                {
                    _ = WindowsDeleteString(probeHString);
                }

                if (probeHr < SuccessHResultThreshold)
                {
                    Marshal.Release(factoryPtr);
                    continue;
                }

                _factoryPtr = factoryPtr;
                _setPersistedEndpoint =
                    Marshal.GetDelegateForFunctionPointer<SetPersistedDefaultAudioEndpointDelegate>(setSlotPtr);

                AudioLog.PerAppRouterInitialized(_logger, candidateIid);
                return true;
            }

            AudioLog.PerAppRouterUnavailable(_logger, hr);
            return false;
        }
        catch (Exception ex) when (ex is COMException or EntryPointNotFoundException or DllNotFoundException)
        {
            AudioLog.PerAppRouterUnavailable(_logger, ex.HResult);
            return false;
        }
        finally
        {
            if (classHString != nint.Zero)
            {
                _ = WindowsDeleteString(classHString);
            }
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetPersistedDefaultAudioEndpointDelegate(
        nint factory,
        uint processId,
        int dataFlow,
        int role,
        nint deviceIdHString);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetPersistedDefaultAudioEndpointDelegate(
        nint factory,
        uint processId,
        int dataFlow,
        int role,
        out nint deviceIdHString);

    [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WindowsCreateString(string sourceString, uint length, out nint hString);

    [LibraryImport("combase.dll")]
    private static partial int WindowsDeleteString(nint hString);

    [LibraryImport("combase.dll")]
    private static partial int RoGetActivationFactory(nint activatableClassId, ref Guid iid, out nint factory);
}
