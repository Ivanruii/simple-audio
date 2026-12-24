using SimpleAudio.Core.Audio;
using Xunit;

namespace SimpleAudio.Core.Tests.Audio;

public sealed class LockFreeAudioRingBufferTests
{
    [Fact]
    public void Constructor_RoundsUpToPowerOfTwoCapacity()
    {
        // Act
        LockFreeAudioRingBuffer buffer = new(100);

        // Assert
        Assert.Equal(128, buffer.Capacity);
        Assert.Equal(0, buffer.AvailableToRead);
        Assert.Equal(127, buffer.AvailableToWrite);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-16)]
    [InlineData(63)]
    public void Constructor_WhenCapacityBelowMinimum_ThrowsArgumentOutOfRange(int invalidCapacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LockFreeAudioRingBuffer(invalidCapacity));
    }

    [Fact]
    public void WriteAndRead_AcrossWrapAroundBoundary_PreservesExactSampleOrder()
    {
        // Arrange
        LockFreeAudioRingBuffer buffer = new(64);
        float[] firstBlock = new float[48];
        for (int i = 0; i < firstBlock.Length; i++)
        {
            firstBlock[i] = i + 1;
        }

        // Advance read/write cursors near end of ring
        Assert.Equal(48, buffer.Write(firstBlock));
        float[] discard = new float[40];
        Assert.Equal(40, buffer.Read(discard));
        Assert.Equal(8, buffer.AvailableToRead);

        // Write a second block that wraps past index 64 back to index 0
        float[] wrapBlock = new float[40];
        for (int i = 0; i < wrapBlock.Length; i++)
        {
            wrapBlock[i] = 100 + i;
        }

        // Act
        int written = buffer.Write(wrapBlock);
        float[] output = new float[48];
        int read = buffer.Read(output);

        // Assert
        Assert.Equal(40, written);
        Assert.Equal(48, read);
        Assert.Equal(0, buffer.AvailableToRead);

        // First 8 samples are tail of firstBlock (41..48), next 40 are wrapBlock (100..139)
        for (int i = 0; i < 8; i++)
        {
            Assert.Equal(41 + i, output[i]);
        }

        for (int i = 0; i < 40; i++)
        {
            Assert.Equal(100 + i, output[8 + i]);
        }
    }

    [Fact]
    public void Write_WhenFull_DropsExcessSamplesWithoutBlocking()
    {
        // Arrange
        LockFreeAudioRingBuffer buffer = new(64);
        float[] oversized = new float[100];
        Array.Fill(oversized, 0.5f);

        // Act
        int written = buffer.Write(oversized);

        // Assert: usable capacity is Capacity - 1 (63)
        Assert.Equal(63, written);
        Assert.Equal(63, buffer.AvailableToRead);
        Assert.Equal(0, buffer.AvailableToWrite);
    }

    [Fact]
    public void Read_OnUnderrun_ZeroFillsRemainingDestinationSamples()
    {
        // Arrange
        LockFreeAudioRingBuffer buffer = new(64);
        buffer.Write([0.25f, 0.5f, 0.75f]);
        float[] destination = [9.0f, 9.0f, 9.0f, 9.0f, 9.0f, 9.0f];

        // Act
        int read = buffer.Read(destination);

        // Assert
        Assert.Equal(3, read);
        Assert.Equal([0.25f, 0.5f, 0.75f, 0.0f, 0.0f, 0.0f], destination);
    }

    [Fact]
    public void Clear_DropsUnreadSamplesImmediately()
    {
        // Arrange
        LockFreeAudioRingBuffer buffer = new(64);
        buffer.Write([1.0f, 2.0f, 3.0f, 4.0f]);

        // Act
        buffer.Clear();

        // Assert
        Assert.Equal(0, buffer.AvailableToRead);
        Assert.Equal(63, buffer.AvailableToWrite);
    }
}
