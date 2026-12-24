namespace SimpleAudio.Core.Audio;

/// <summary>
/// Single-producer, single-consumer lock-free ring buffer for real-time PCM float samples.
/// Performs zero heap allocations and zero locks inside <see cref="Write"/> and <see cref="Read"/>.
/// </summary>
public sealed class LockFreeAudioRingBuffer
{
    public const int MinimumCapacitySamples = 64;

    private const int MaxPowerOfTwoShift = 28;
    private const int MaxCapacitySamples = 1 << MaxPowerOfTwoShift;
    private const int PowerOfTwoShiftStep = 1;
    private const int ReservedSentinelSlotCount = 1;
    private const int EmptyCount = 0;
    private const int BufferStartIndex = 0;

    private readonly float[] _buffer;
    private readonly int _capacityMask;
    private int _writeIndex;
    private int _readIndex;

    public int Capacity { get; }

    /// <summary>
    /// Creates a ring buffer whose capacity is rounded up to the next power of two for bitmask indexing.
    /// </summary>
    public LockFreeAudioRingBuffer(int minimumCapacitySamples)
    {
        if (minimumCapacitySamples < MinimumCapacitySamples)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumCapacitySamples),
                minimumCapacitySamples,
                $"Ring buffer capacity must be at least {MinimumCapacitySamples} samples.");
        }

        int powerOfTwo = MinimumCapacitySamples;
        while (powerOfTwo < minimumCapacitySamples && powerOfTwo < MaxCapacitySamples)
        {
            powerOfTwo <<= PowerOfTwoShiftStep;
        }

        Capacity = powerOfTwo;
        _capacityMask = powerOfTwo - ReservedSentinelSlotCount;
        _buffer = new float[powerOfTwo];
    }

    public int AvailableToRead
    {
        get
        {
            int write = Volatile.Read(ref _writeIndex);
            int read = Volatile.Read(ref _readIndex);
            return (write - read) & _capacityMask;
        }
    }

    public int AvailableToWrite => (Capacity - ReservedSentinelSlotCount) - AvailableToRead;

    /// <summary>
    /// Writes samples into the ring buffer from the producer (capture) thread without blocking.
    /// Returns the number of samples actually written (remaining samples are dropped if full).
    /// </summary>
    public int Write(ReadOnlySpan<float> source)
    {
        if (source.IsEmpty)
        {
            return EmptyCount;
        }

        int write = Volatile.Read(ref _writeIndex);
        int read = Volatile.Read(ref _readIndex);
        int free = (Capacity - ReservedSentinelSlotCount) - ((write - read) & _capacityMask);
        int count = Math.Min(source.Length, free);

        if (count <= EmptyCount)
        {
            return EmptyCount;
        }

        int firstChunk = Math.Min(count, Capacity - write);
        source[..firstChunk].CopyTo(_buffer.AsSpan(write, firstChunk));

        int remaining = count - firstChunk;
        if (remaining > EmptyCount)
        {
            source.Slice(firstChunk, remaining).CopyTo(_buffer.AsSpan(BufferStartIndex, remaining));
        }

        Volatile.Write(ref _writeIndex, (write + count) & _capacityMask);
        return count;
    }

    /// <summary>
    /// Reads samples from the ring buffer on the consumer (render) thread without blocking.
    /// Any shortfall on underrun is zero-filled to prevent stale noise bursts.
    /// </summary>
    public int Read(Span<float> destination)
    {
        if (destination.IsEmpty)
        {
            return EmptyCount;
        }

        int write = Volatile.Read(ref _writeIndex);
        int read = Volatile.Read(ref _readIndex);
        int available = (write - read) & _capacityMask;
        int count = Math.Min(destination.Length, available);

        if (count > EmptyCount)
        {
            int firstChunk = Math.Min(count, Capacity - read);
            _buffer.AsSpan(read, firstChunk).CopyTo(destination[..firstChunk]);

            int remaining = count - firstChunk;
            if (remaining > EmptyCount)
            {
                _buffer.AsSpan(BufferStartIndex, remaining).CopyTo(destination.Slice(firstChunk, remaining));
            }

            Volatile.Write(ref _readIndex, (read + count) & _capacityMask);
        }

        if (count < destination.Length)
        {
            destination[count..].Clear();
        }

        return count;
    }

    public void Clear()
    {
        Volatile.Write(ref _readIndex, Volatile.Read(ref _writeIndex));
    }
}
