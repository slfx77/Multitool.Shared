// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact generated PCM blocks, borrowed ownership and staged failure preservation without a game decoder.</summary>
public sealed class Pcm16BlockWaveExporterTests
{
    /// <summary>
    ///     Consumes a reused sliced block before advancing its producer and patches a literal stereo header at the
    ///     original cursor.
    /// </summary>
    [Fact]
    public void ReusedBlocksPreserveLiteralStereoSamplesAndEmbeddedHeader()
    {
        short[] reused = [111, 0x1234, short.MinValue, -1, 0, -111];
        using var output = new MemoryStream();
        output.Write([0xA1, 0xB2, 0xC3]);
        var disposed = false;

        // <summary>Reuses the same storage only after the preceding block must have reached the destination.</summary>
        // <returns>Two stereo blocks with empty blocks between them, then releases producer ownership.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            try
            {
                yield return reused.AsMemory(1, 4);
                Assert.Equal(55, output.Length);
                Assert.Equal(Convert.FromHexString("34120080FFFF0000"), output.ToArray()[47..]);
                reused[1] = short.MaxValue;
                reused[2] = -0x1234;
                yield return ReadOnlyMemory<short>.Empty;
                yield return reused.AsMemory(1, 2);
            }
            finally
            {
                disposed = true;
            }
        }

        var frames = WaveExporter.WritePcm16Blocks(output, 48_000, 2, Blocks(),
            TestContext.Current.CancellationToken);

        var expected = Convert.FromHexString(
            "A1B2C3" +
            "524946463000000057415645666D7420100000000100020080BB000000EE020004001000646174610C000000" +
            "34120080FFFF0000FF7FCCED");
        Assert.Equal(3, frames);
        Assert.Equal(expected, output.ToArray());
        Assert.Equal(expected.Length, output.Position);
        Assert.True(disposed);
        Assert.Equal((short)111, reused[0]);
        Assert.Equal((short)-111, reused[^1]);
        Assert.True(output.CanWrite);
        output.WriteByte(0x5A);
        Assert.Equal((byte)0x5A, output.ToArray()[^1]);
    }

    /// <summary>An empty producer returns zero frames and a complete literal PCM header while leaving output open.</summary>
    [Fact]
    public void EmptyBlocksProduceHeaderOnlyWave()
    {
        using var output = new MemoryStream();

        var frames = WaveExporter.WritePcm16Blocks(output, 8_000, 1,
            Array.Empty<ReadOnlyMemory<short>>(), TestContext.Current.CancellationToken);

        Assert.Equal(0, frames);
        Assert.Equal(Convert.FromHexString(
                "524946462400000057415645666D74201000000001000100401F0000803E0000020010006461746100000000"),
            output.ToArray());
        Assert.Equal(44, output.Position);
        Assert.True(output.CanWrite);
    }

    /// <summary>A block larger than the writer workspace is emitted in bounded writes without changing its signed samples.</summary>
    [Fact]
    public void LargeBlockUsesBoundedWritesAndLeavesSampleStorageUnchanged()
    {
        var samples = new short[32_769];
        samples[0] = short.MinValue;
        samples[16_384] = 0x1234;
        samples[^1] = short.MaxValue;
        using var output = new ModelReportTestStream();

        var frames = WaveExporter.WritePcm16Blocks(output, 22_050, 1,
            new ReadOnlyMemory<short>[] { samples }, TestContext.Current.CancellationToken);

        var bytes = output.ToArray();
        Assert.Equal(samples.Length, frames);
        Assert.Equal(44 + samples.Length * 2, bytes.Length);
        Assert.Equal((uint)(36 + samples.Length * 2), BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)));
        Assert.Equal((uint)(samples.Length * 2), BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(40)));
        Assert.InRange(output.MaximumWriteBytes, 1, 64 * 1024);
        Assert.Equal(short.MinValue, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(44)));
        Assert.Equal((short)0x1234, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(44 + 16_384 * 2)));
        Assert.Equal(short.MaxValue, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(bytes.Length - 2)));
        Assert.Equal(short.MinValue, samples[0]);
        Assert.Equal((short)0x1234, samples[16_384]);
        Assert.Equal(short.MaxValue, samples[^1]);
        Assert.True(output.CanWrite);
    }

    /// <summary>Invalid format fields fail before the producer starts or any output bytes are written.</summary>
    /// <param name="sampleRate">The requested rate, including an unrepresentable byte-rate case.</param>
    /// <param name="channels">The requested alignment, including the maximum-width failure case.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 32_768)]
    [InlineData(int.MaxValue, 2)]
    public void InvalidFormatPrecedesProducerAndOutput(int sampleRate, int channels)
    {
        using var output = new MemoryStream();
        var started = false;

        // <summary>Records whether format validation accidentally starts PCM generation.</summary>
        // <returns>One complete sample block only if admission incorrectly reaches this iterator.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            started = true;
            yield return new short[] { 1, -1 };
        }

        Assert.ThrowsAny<ArgumentException>(() => WaveExporter.WritePcm16Blocks(output, sampleRate, channels,
            Blocks(), TestContext.Current.CancellationToken));

        Assert.False(started);
        Assert.Empty(output.ToArray());
        Assert.True(output.CanWrite);
    }

    /// <summary>Null inputs and destinations lacking writable random access are rejected without consuming a producer.</summary>
    [Fact]
    public void InvalidDestinationOrNullBlocksFailBeforeOutput()
    {
        using var output = new MemoryStream();
        using var readOnly = new MemoryStream(new byte[44], false);
        using var forwardOnly = new WaveLoopOutputTestStream();
        var started = false;

        // <summary>Observes forbidden production while destination validation is still incomplete.</summary>
        // <returns>One sample if a rejected destination incorrectly reaches source enumeration.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            started = true;
            yield return new short[] { 1 };
        }

        Assert.Equal("destination", Assert.Throws<ArgumentNullException>(() =>
            WaveExporter.WritePcm16Blocks(null!, 8_000, 1, Blocks(), TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("blocks", Assert.Throws<ArgumentNullException>(() =>
            WaveExporter.WritePcm16Blocks(output, 8_000, 1, null!, TestContext.Current.CancellationToken)).ParamName);
        Assert.Equal("destination", Assert.Throws<ArgumentException>(() =>
                WaveExporter.WritePcm16Blocks(readOnly, 8_000, 1, Blocks(), TestContext.Current.CancellationToken))
            .ParamName);
        Assert.Equal("destination", Assert.Throws<ArgumentException>(() =>
                WaveExporter.WritePcm16Blocks(forwardOnly, 8_000, 1, Blocks(), TestContext.Current.CancellationToken))
            .ParamName);

        Assert.False(started);
        Assert.Empty(output.ToArray());
        Assert.Equal(0, forwardOnly.WriteCalls);
        Assert.True(forwardOnly.CanWrite);
    }

    /// <summary>A partial stereo block fails before its samples are written and disposes the original producer.</summary>
    [Fact]
    public void IncompleteFrameDisposesProducerAndPreservesEarlierBlock()
    {
        using var output = new MemoryStream();
        var disposed = false;

        // <summary>Supplies one complete stereo frame followed by one invalid unpaired sample.</summary>
        // <returns>Original sample blocks until the writer rejects their frame boundary.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            try
            {
                yield return new[] { short.MinValue, short.MaxValue };
                yield return new short[] { 1 };
            }
            finally
            {
                disposed = true;
            }
        }

        Assert.Throws<InvalidDataException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 2, Blocks(),
            TestContext.Current.CancellationToken));

        Assert.True(disposed);
        Assert.Equal(48, output.Length);
        Assert.Equal(Convert.FromHexString("0080FF7F"), output.ToArray()[44..]);
        Assert.True(output.CanWrite);
    }

    /// <summary>An already canceled token wins before PCM production or output begins.</summary>
    [Fact]
    public async Task PreCancellationRetainsTokenAndDoesNotStartProducer()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        using var output = new MemoryStream();
        var started = false;

        // <summary>Records forbidden source access after pre-cancellation.</summary>
        // <returns>A sample block only when cancellation admission is broken.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            started = true;
            yield return new short[] { 1 };
        }

        var failure = Assert.ThrowsAny<OperationCanceledException>(() =>
            WaveExporter.WritePcm16Blocks(output, 8_000, 1, Blocks(), cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.False(started);
        Assert.Empty(output.ToArray());
        Assert.True(output.CanWrite);
    }

    /// <summary>Cancellation raised while advancing a producer wins over another block or end-of-stream finalization.</summary>
    /// <param name="ending">Whether cancellation accompanies end-of-stream rather than another produced block.</param>
    /// <returns>Completion after cancellation dispatch and producer disposal are observed.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProducerCancellationStopsBeforeMoreOutputOrFinalization(bool ending)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var output = new MemoryStream();
        var disposed = false;
        Task? canceled = null;

        // <summary>Cancels after the first consumed block, optionally returning one further block.</summary>
        // <returns>The first frame and, when requested, an obsolete frame that must never be written.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            try
            {
                yield return new[] { short.MinValue, short.MaxValue };
                canceled = cancellation.CancelAsync();
                if (!ending)
                {
                    yield return new short[] { 1, -1 };
                }
            }
            finally
            {
                disposed = true;
            }
        }

        var failure = Assert.ThrowsAny<OperationCanceledException>(() =>
            WaveExporter.WritePcm16Blocks(output, 8_000, 2, Blocks(), cancellation.Token));

        Assert.NotNull(canceled);
        await canceled;
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.True(disposed);
        Assert.Equal(48, output.Length);
        Assert.Equal(Convert.FromHexString("0080FF7F"), output.ToArray()[44..]);
        Assert.True(output.CanWrite);
    }

    /// <summary>A producer's original exception survives partial generation and its iterator always releases.</summary>
    [Fact]
    public void ProducerFailurePropagatesUnchangedAndDisposesEnumerator()
    {
        using var output = new MemoryStream();
        var expected = new IOException("Original PCM producer failure.");
        var disposed = false;

        // <summary>Produces one complete block and then fails with the exact original source error.</summary>
        // <returns>Only the completed first block before source failure.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            try
            {
                yield return new short[] { 1, -1 };
                throw expected;
            }
            finally
            {
                disposed = true;
            }
        }

        var actual = Assert.Throws<IOException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 1, Blocks(),
            TestContext.Current.CancellationToken));

        Assert.Same(expected, actual);
        Assert.True(disposed);
        Assert.Equal(Convert.FromHexString("0100FFFF"), output.ToArray()[44..]);
        Assert.True(output.CanWrite);
    }

    /// <summary>A payload-write error disposes generation and leaves the caller's destination and completed block available.</summary>
    [Fact]
    public void WriterFailureDisposesProducerAndRetainsBorrowedOutput()
    {
        using var output = new ModelReportTestStream();
        var disposed = false;

        // <summary>Enables the existing stream fixture's failure only after the first block has been accepted.</summary>
        // <returns>One accepted block and one block whose output write must fail.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            try
            {
                yield return new short[] { 1, -1 };
                output.FailWrites = true;
                yield return new short[] { 2, -2 };
            }
            finally
            {
                disposed = true;
            }
        }

        var failure = Assert.Throws<IOException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 1, Blocks(),
            TestContext.Current.CancellationToken));

        Assert.Equal("The report destination failed.", failure.Message);
        Assert.True(disposed);
        Assert.Equal(48, output.Length);
        Assert.Equal(Convert.FromHexString("0100FFFF"), output.ToArray()[44..]);
        Assert.True(output.CanWrite);
        output.FailWrites = false;
        output.WriteByte(0xA5);
        Assert.Equal((byte)0xA5, output.ToArray()[^1]);
    }

    /// <summary>
    ///     Actual staged publication preserves an existing destination after source failure or mid-generation
    ///     cancellation.
    /// </summary>
    /// <param name="cancel">Whether the producer cancels instead of throwing its original I/O exception.</param>
    /// <returns>Completion after original failure identity, iterator disposal and temporary cleanup are checked.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StagedFailurePreservesPreviousDestinationAndRemovesScratch(bool cancel)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.wav");
        var token = TestContext.Current.CancellationToken;
        byte[] original = [0xA1, 0xB2, 0xC3];
        await File.WriteAllBytesAsync(destination, original, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var expected = new IOException("Original staged PCM generation failure.");
        var disposed = false;
        Task? canceled = null;

        // <summary>Fails or cancels after a real PCM block has reached the owned temporary output.</summary>
        // <returns>The completed first block, with no later output allowed to publish.</returns>
        IEnumerable<ReadOnlyMemory<short>> Blocks()
        {
            try
            {
                yield return new short[] { 1, -1 };
                if (!cancel)
                {
                    throw expected;
                }

                canceled = cancellation.CancelAsync();
            }
            finally
            {
                disposed = true;
            }
        }

        var operation = StagedStreamExport.WriteGeneratedAsync(destination, (output, currentToken) =>
        {
            WaveExporter.WritePcm16Blocks(output, 8_000, 1, Blocks(), currentToken);
            return Task.CompletedTask;
        }, true, cancellationToken: cancellation.Token);
        if (cancel)
        {
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.NotNull(canceled);
            await canceled;
        }
        else
        {
            Assert.Same(expected, await Assert.ThrowsAsync<IOException>(() => operation));
        }

        Assert.True(disposed);
        Assert.Equal(original, await File.ReadAllBytesAsync(destination, token));
        Assert.Equal(destination, Assert.Single(Directory.GetFiles(folder.Output)));
    }
}
