using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using SimpleAudio.Core.Audio;
using SimpleAudio.Core.Models;

namespace SimpleAudio.Audio.Windows.Wasapi;

/// <summary>
/// Real-time, zero-allocation WASAPI audio bridge supporting:
/// 1) Physical input direct monitoring (microphone/line-in -> playback output), and
/// 2) Windows 11 per-process loopback mirroring (isolated app PID -> secondary playback output).
/// </summary>
public sealed class WasapiAudioStreamBridge : IDisposable
{
    private const int MinChannelCount = AudioEngineSettings.MonoChannelCount;
    private const int MonoChannelCount = AudioEngineSettings.MonoChannelCount;
    private const int StereoChannelCount = AudioEngineSettings.StereoChannelCount;
    private const int RightChannelOffset = 1;
    private const int IeeeFloatBitsPerSample = 32;
    private const double ReferenceSampleRateHz = AudioEngineSettings.DefaultSampleRateHz;
    private const double MillisecondsPerSecond = 1000.0;
    private const int MinRequestedLatencyMs = 10;
    private const int MaxRequestedLatencyMs = 50;
    private const int MinRingBufferSamples = 4096;
    private const int MinScratchBufferSamples = 4096;
    private const int BufferBlockMultiplier = 8;
    private const int StartIndex = 0;
    private const int EmptyCount = 0;
    private const string MmcssProAudioTaskName = "Pro Audio";

    private readonly WasapiRecorder _recorder;
    private readonly WasapiPlayer _player;
    private readonly MMDevice? _sourceDevice;
    private readonly MMDevice _targetDevice;
    private readonly LockFreeAudioRingBuffer _ringBuffer;
    private readonly SmoothGainRamp _gainRamp;
    private readonly int _sourceChannels;
    private readonly int _targetChannels;
    private readonly float[] _conversionScratch;
    private long _dropoutCount;
    private bool _disposed;

    private WasapiAudioStreamBridge(
        WasapiRecorder recorder,
        MMDevice? sourceDevice,
        MMDevice targetDevice,
        int targetChannels,
        int requestedMs,
        int bufferSizeSamples)
    {
        _recorder = recorder;
        _sourceDevice = sourceDevice;
        _targetDevice = targetDevice;

        WaveFormat captureFormat = _recorder.WaveFormat;
        if (!IsIeeeFloat32(captureFormat))
        {
            _recorder.Dispose();
            throw new NotSupportedException(
                $"Unsupported WASAPI capture format: {captureFormat.Encoding} ({captureFormat.BitsPerSample}-bit).");
        }

        _sourceChannels = Math.Max(MinChannelCount, captureFormat.Channels);
        _targetChannels = _sourceChannels == MonoChannelCount && targetChannels >= StereoChannelCount
            ? StereoChannelCount
            : _sourceChannels;

        WaveFormat renderFormat = WaveFormat.CreateIeeeFloatWaveFormat(captureFormat.SampleRate, _targetChannels);

        // Pre-allocate generous lock-free ring buffer (8x block size) & scratch buffer outside real-time callbacks.
        int minRingSamples = Math.Max(MinRingBufferSamples, bufferSizeSamples * _targetChannels * BufferBlockMultiplier);
        int scratchSamples = Math.Max(MinScratchBufferSamples, bufferSizeSamples * _targetChannels * BufferBlockMultiplier);
        _ringBuffer = new LockFreeAudioRingBuffer(minRingSamples);
        _gainRamp = new SmoothGainRamp(captureFormat.SampleRate, SmoothGainRamp.DefaultRampMilliseconds, SmoothGainRamp.UnityGain);
        _conversionScratch = new float[scratchSamples];

        _player = new WasapiPlayerBuilder()
            .WithDevice(_targetDevice)
            .WithSharedMode()
            .WithEventSync()
            .WithLatency(requestedMs)
            .WithLowLatency()
            .WithMmcssThreadPriority(MmcssProAudioTaskName)
            .Build();

        RingBufferWaveProvider provider = new(renderFormat, _ringBuffer, _gainRamp, OnUnderrun);
        _player.Init(provider);

        _recorder.DataAvailable += OnCaptureDataAvailable;
    }

    public long DropoutCount => Interlocked.Read(ref _dropoutCount);

    /// <summary>
    /// Starts a WASAPI bridge between a source MMDevice (physical input or loopback endpoint) and a target playback device.
    /// </summary>
    public static WasapiAudioStreamBridge? TryStart(
        string bridgeKey,
        MMDevice sourceDevice,
        MMDevice targetDevice,
        bool useLoopbackCapture,
        int bufferSizeSamples,
        float initialGain,
        ILogger logger)
    {
        try
        {
            (int _, int targetChannels) = QueryTargetMixFormat(targetDevice);
            int requestedMs = ComputeRequestedLatencyMs(bufferSizeSamples);

            WasapiRecorderBuilder recorderBuilder = new WasapiRecorderBuilder()
                .WithDevice(sourceDevice)
                .WithSharedMode()
                .WithEventSync()
                .WithBufferLength(requestedMs)
                .WithMmcssThreadPriority(MmcssProAudioTaskName);

            if (useLoopbackCapture)
            {
                recorderBuilder = recorderBuilder.WithLoopbackCapture();
            }

            WasapiRecorder recorder = recorderBuilder.Build();
            WasapiAudioStreamBridge bridge = new(
                recorder,
                sourceDevice,
                targetDevice,
                targetChannels,
                requestedMs,
                bufferSizeSamples);

            bridge.SetGain(initialGain);
            bridge.Start();
            return bridge;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or NotSupportedException or ArgumentException)
        {
            AudioLog.BridgeStartFailed(logger, bridgeKey, ex.Message);
            sourceDevice.Dispose();
            targetDevice.Dispose();
            return null;
        }
    }

    /// <summary>
    /// Starts a Windows 11 per-process loopback bridge capturing ONLY the target application process tree
    /// and mirroring its audio to a secondary playback endpoint.
    /// </summary>
    public static async Task<WasapiAudioStreamBridge?> TryStartProcessLoopbackAsync(
        string bridgeKey,
        uint processId,
        MMDevice targetDevice,
        int bufferSizeSamples,
        float initialGain,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        try
        {
            (int targetSampleRate, int targetChannels) = QueryTargetMixFormat(targetDevice);
            int requestedMs = ComputeRequestedLatencyMs(bufferSizeSamples);
            WaveFormat captureFormat = WaveFormat.CreateIeeeFloatWaveFormat(targetSampleRate, StereoChannelCount);

            WasapiRecorder recorder = await new WasapiRecorderBuilder()
                .WithProcessLoopback(processId, ProcessLoopbackMode.IncludeTargetProcessTree)
                .WithSharedMode()
                .WithEventSync()
                .WithFormat(captureFormat)
                .WithBufferLength(requestedMs)
                .WithMmcssThreadPriority(MmcssProAudioTaskName)
                .BuildAsync()
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);

            WasapiAudioStreamBridge bridge = new(
                recorder,
                sourceDevice: null,
                targetDevice,
                targetChannels,
                requestedMs,
                bufferSizeSamples);

            bridge.SetGain(initialGain);
            bridge.Start();
            return bridge;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or NotSupportedException or ArgumentException or OperationCanceledException)
        {
            AudioLog.BridgeStartFailed(logger, bridgeKey, ex.Message);
            targetDevice.Dispose();
            return null;
        }
    }

    public void SetGain(float linearGain)
    {
        _gainRamp.SetTarget(linearGain);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _recorder.DataAvailable -= OnCaptureDataAvailable;

        try
        {
            _recorder.StopRecording();
        }
        catch (COMException)
        {
            // Device may already be unplugged.
        }

        try
        {
            _player.Stop();
        }
        catch (COMException)
        {
            // Device may already be unplugged.
        }

        _recorder.Dispose();
        _player.Dispose();
        _sourceDevice?.Dispose();
        _targetDevice.Dispose();
    }

    private void Start()
    {
        _recorder.StartRecording();
        _player.Play();
    }

    private static (int SampleRate, int Channels) QueryTargetMixFormat(MMDevice targetDevice)
    {
        int sampleRate = AudioEngineSettings.DefaultSampleRateHz;
        int channels = StereoChannelCount;

        using AudioClient targetClient = targetDevice.CreateAudioClient();
        if (targetClient.MixFormat is not null)
        {
            sampleRate = targetClient.MixFormat.SampleRate;
            channels = Math.Max(MinChannelCount, targetClient.MixFormat.Channels);
        }

        return (sampleRate, channels);
    }

    private static int ComputeRequestedLatencyMs(int bufferSizeSamples) =>
        Math.Clamp(
            (int)Math.Ceiling(bufferSizeSamples * MillisecondsPerSecond / ReferenceSampleRateHz),
            MinRequestedLatencyMs,
            MaxRequestedLatencyMs);

    private static bool IsIeeeFloat32(WaveFormat format)
    {
        WaveFormat standard = format is WaveFormatExtensible extensible
            ? extensible.ToStandardWaveFormat()
            : format;

        return standard.Encoding == WaveFormatEncoding.IeeeFloat && standard.BitsPerSample == IeeeFloatBitsPerSample;
    }

    // Real-time audio callback: ZERO heap allocations, ZERO locks, ZERO UI calls.
    private void OnCaptureDataAvailable(
        ReadOnlySpan<byte> buffer,
        AudioClientBufferFlags flags,
        long devicePosition,
        long qpcPosition)
    {
        if (_disposed || buffer.IsEmpty)
        {
            return;
        }

        ReadOnlySpan<float> floatSamples = MemoryMarshal.Cast<byte, float>(buffer);
        if (floatSamples.IsEmpty)
        {
            return;
        }

        bool isMonoToStereo = _sourceChannels == MonoChannelCount && _targetChannels == StereoChannelCount;

        if ((flags & AudioClientBufferFlags.Silent) != AudioClientBufferFlags.None)
        {
            int targetSamples = isMonoToStereo
                ? floatSamples.Length * StereoChannelCount
                : floatSamples.Length;
            int silentSamples = Math.Min(targetSamples, _conversionScratch.Length);
            Span<float> zeros = _conversionScratch.AsSpan(StartIndex, silentSamples);
            zeros.Clear();
            _ringBuffer.Write(zeros);
            return;
        }

        if (isMonoToStereo)
        {
            int frames = Math.Min(floatSamples.Length, _conversionScratch.Length / StereoChannelCount);
            Span<float> stereo = _conversionScratch.AsSpan(StartIndex, frames * StereoChannelCount);
            for (int index = StartIndex; index < frames; index++)
            {
                float sample = floatSamples[index];
                int destination = index * StereoChannelCount;
                stereo[destination] = sample;
                stereo[destination + RightChannelOffset] = sample;
            }

            int stereoWritten = _ringBuffer.Write(stereo);
            if (stereoWritten < stereo.Length)
            {
                Interlocked.Increment(ref _dropoutCount);
            }

            return;
        }

        int written = _ringBuffer.Write(floatSamples);
        if (written < floatSamples.Length)
        {
            Interlocked.Increment(ref _dropoutCount);
        }
    }

    private void OnUnderrun()
    {
        Interlocked.Increment(ref _dropoutCount);
    }

    private sealed class RingBufferWaveProvider : IWaveProvider
    {
        private readonly LockFreeAudioRingBuffer _ringBuffer;
        private readonly SmoothGainRamp _gainRamp;
        private readonly Action _onUnderrun;

        public WaveFormat WaveFormat { get; }

        public RingBufferWaveProvider(
            WaveFormat waveFormat,
            LockFreeAudioRingBuffer ringBuffer,
            SmoothGainRamp gainRamp,
            Action onUnderrun)
        {
            WaveFormat = waveFormat;
            _ringBuffer = ringBuffer;
            _gainRamp = gainRamp;
            _onUnderrun = onUnderrun;
        }

        // Real-time render callback: ZERO heap allocations, ZERO locks.
        public int Read(Span<byte> buffer)
        {
            Span<float> floatBuffer = MemoryMarshal.Cast<byte, float>(buffer);
            int readSamples = _ringBuffer.Read(floatBuffer);
            if (readSamples < floatBuffer.Length &&
                _ringBuffer.AvailableToRead == EmptyCount &&
                readSamples > EmptyCount)
            {
                _onUnderrun();
            }

            _gainRamp.ApplyInPlace(floatBuffer, WaveFormat.Channels);
            return floatBuffer.Length * sizeof(float);
        }
    }
}
