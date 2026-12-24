using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using SimpleAudio.Audio.Windows.Wasapi;
using SimpleAudio.Core.Abstractions;
using SimpleAudio.Core.Models;
using SimpleAudio.Core.Routing;

namespace SimpleAudio.Audio.Windows.Metering;

/// <summary>
/// Samples real Windows CoreAudio hardware and per-application peak meters on a background worker thread
/// and publishes immutable <see cref="MeterSnapshot"/> instances for lock-free 30-60 FPS UI consumption.
/// </summary>
public sealed class WindowsAudioMeterFeed : IAudioMeterFeed, IDisposable
{
    private const int SampleIntervalMilliseconds = 33;
    private const int StereoChannelCount = AudioEngineSettings.StereoChannelCount;
    private const int LeftChannelIndex = 0;
    private const int RightChannelIndex = 1;

    private static readonly TimeSpan s_sampleInterval = TimeSpan.FromMilliseconds(SampleIntervalMilliseconds);

    private readonly AudioRoutingStateStore _stateStore;
    private readonly WasapiDeviceDiscoveryService _deviceDiscovery;
    private readonly WasapiAudioSessionService _sessionService;
    private MeterSnapshot _latestSnapshot = MeterSnapshot.Empty;
    private CancellationTokenSource? _cts;
    private Task? _workerTask;
    private volatile bool _isEnabled = true;
    private bool _disposed;

    public WindowsAudioMeterFeed(
        AudioRoutingStateStore stateStore,
        WasapiDeviceDiscoveryService deviceDiscovery,
        WasapiAudioSessionService sessionService)
    {
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(deviceDiscovery);
        ArgumentNullException.ThrowIfNull(sessionService);

        _stateStore = stateStore;
        _deviceDiscovery = deviceDiscovery;
        _sessionService = sessionService;
    }

    public MeterSnapshot GetLatestSnapshot() =>
        _isEnabled ? Volatile.Read(ref _latestSnapshot) : MeterSnapshot.Empty;

    public void SetEnabled(bool isEnabled)
    {
        _isEnabled = isEnabled;
        if (!isEnabled)
        {
            Volatile.Write(ref _latestSnapshot, MeterSnapshot.Empty);
        }
    }

    public void Start()
    {
        if (_disposed || _workerTask is not null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _workerTask = Task.Run(() => SampleLoopAsync(_cts.Token));
    }

    public async Task StopAsync()
    {
        if (_cts is null)
        {
            return;
        }

        await _cts.CancelAsync().ConfigureAwait(false);
        if (_workerTask is not null)
        {
            try
            {
                await _workerTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown.
            }
        }

        _cts.Dispose();
        _cts = null;
        _workerTask = null;
        Volatile.Write(ref _latestSnapshot, MeterSnapshot.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private async Task SampleLoopAsync(CancellationToken cancellationToken)
    {
        using PeriodicTimer timer = new(s_sampleInterval);
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!_isEnabled)
            {
                continue;
            }

            MeterSnapshot snapshot = SampleOnce();
            Volatile.Write(ref _latestSnapshot, snapshot);
        }
    }

    private MeterSnapshot SampleOnce()
    {
        RoutingSnapshot routing = _stateStore.CurrentSnapshot;
        Dictionary<OutputBusId, MeterReading> outputLevels = new(routing.Outputs.Count);
        Dictionary<SourceId, MeterReading> sourceLevels = new(routing.Sources.Count);

        // 1. Sample physical hardware render outputs
        foreach (OutputBus output in routing.Outputs)
        {
            if (routing.IsOutputEffectivelyMuted(output.Id) || string.IsNullOrWhiteSpace(output.HardwareDeviceId))
            {
                outputLevels[output.Id] = MeterReading.Silent;
                continue;
            }

            outputLevels[output.Id] = SampleEndpointPeak(output.HardwareDeviceId);
        }

        // 2. Sample active Windows application sessions
        Dictionary<SourceId, MeterReading> sessionPeaks = _sessionService.SampleSessionPeaks();

        foreach (AudioSource source in routing.Sources)
        {
            if (routing.IsSourceEffectivelyMuted(source.Id))
            {
                sourceLevels[source.Id] = MeterReading.Silent;
                continue;
            }

            if (source.Kind == AudioSourceKind.PhysicalInput && !string.IsNullOrWhiteSpace(source.HardwareDeviceId))
            {
                sourceLevels[source.Id] = SampleEndpointPeak(source.HardwareDeviceId);
            }
            else if (sessionPeaks.TryGetValue(source.Id, out MeterReading appPeak))
            {
                sourceLevels[source.Id] = appPeak;
            }
            else
            {
                sourceLevels[source.Id] = MeterReading.Silent;
            }
        }

        // 3. Compute synthesized meter peak for virtual buses without hardware device IDs (e.g., B1 Virtual)
        foreach (OutputBus output in routing.Outputs)
        {
            if (!string.IsNullOrWhiteSpace(output.HardwareDeviceId) || routing.IsOutputEffectivelyMuted(output.Id))
            {
                continue;
            }

            float combinedLeft = MeterReading.MinPeakLevel;
            float combinedRight = MeterReading.MinPeakLevel;
            float outputScalar = MathF.Sqrt(output.Volume.LinearGain) * output.GainBoost.LinearMultiplier;

            foreach (AudioSource source in routing.Sources)
            {
                if (!routing.IsRouted(source.Id, output.Id))
                {
                    continue;
                }

                MeterReading sourcePeak = sourceLevels[source.Id];
                float totalScalar = outputScalar * source.GainBoost.LinearMultiplier;
                combinedLeft = MathF.Max(combinedLeft, sourcePeak.PeakLeft * totalScalar);
                combinedRight = MathF.Max(combinedRight, sourcePeak.PeakRight * totalScalar);
            }

            outputLevels[output.Id] = new MeterReading(combinedLeft, combinedRight);
        }

        return new MeterSnapshot(sourceLevels, outputLevels);
    }

    private MeterReading SampleEndpointPeak(string hardwareDeviceId)
    {
        using MMDevice? device = _deviceDiscovery.TryGetDeviceById(hardwareDeviceId);
        if (device is null)
        {
            return MeterReading.Silent;
        }

        try
        {
            AudioMeterInformation meter = device.AudioMeterInformation;
            if (meter.PeakValues.Count >= StereoChannelCount)
            {
                return new MeterReading(meter.PeakValues[LeftChannelIndex], meter.PeakValues[RightChannelIndex]);
            }

            float master = meter.MasterPeakValue;
            return new MeterReading(master, master);
        }
        catch (COMException)
        {
            return MeterReading.Silent;
        }
        catch (NotSupportedException)
        {
            return MeterReading.Silent;
        }
    }
}
