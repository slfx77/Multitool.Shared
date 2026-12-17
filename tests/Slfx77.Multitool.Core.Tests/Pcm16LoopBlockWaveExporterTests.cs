// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Collections;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks declared-count loop metadata without collecting generated PCM or adding a new publication owner.</summary>
public sealed class Pcm16LoopBlockWaveExporterTests
{
    /// <summary>Literal RIFF/smpl bytes pin frame units, inclusive endpoints and period rounding while storage is reused.</summary>
    [Fact]
    public void ReusedBlocksAppendLiteralSamplerAfterExactPayloadAndRestoreEndPosition()
    {
        short[] reused = [111, 0x1234, short.MinValue, -1, 0, -111];
        using var output = new MemoryStream();
        output.Write([0xA1, 0xB2, 0xC3]);
        var disposed = false;

        // <summary>Yields reused PCM slices while checking that each prior payload was written before the storage changes.</summary>
        // <returns>Borrowed slices of the captured array, including an empty block; later advances mutate that same array.</returns>
        // <remarks>Checks that sampler metadata has not yet been appended and records iterator retirement in finally.</remarks>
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
                Assert.Equal(59, output.Length); // No sampler metadata is published before actual EOF.
            }
            finally
            {
                disposed = true;
            }
        }

        var frames = WaveExporter.WritePcm16Blocks(output, 1024, 2, 3, Blocks(),
            new Pcm16WaveLoop(1, 2, 3), TestContext.Current.CancellationToken);

        var headerAndSamples = Convert.FromHexString(
            "A1B2C3" +
            "524946467400000057415645666D74201000000001000200000400000010000004001000646174610C000000" +
            "34120080FFFF0000FF7FCCED");
        var sampler = Convert.FromHexString(
            "736D706C3C0000000000000000000000000000003C000000000000000000000000000000" +
            "0100000000000000000000000000000001000000020000000000000003000000");
        BinaryPrimitives.WriteUInt32LittleEndian(sampler.AsSpan(16), 976_563);
        var actual = output.ToArray();
        Assert.Equal(headerAndSamples, actual[..59]);
        Assert.Equal(sampler, actual[59..]);
        Assert.Equal(3, frames);
        Assert.Equal(127, output.Position);
        Assert.True(disposed);
        Assert.Equal((short)111, reused[0]);
        Assert.Equal((short)-111, reused[^1]);
        Assert.True(output.CanWrite);
        output.WriteByte(0xA5);
        Assert.Equal((byte)0xA5, output.ToArray()[^1]);
    }

    /// <summary>Both metadata choices preserve the existing array writer's exact signed samples and chunk placement.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclaredBlocksMatchArrayWriterAndRetainOnePassBoundedWrites(bool withLoop)
    {
        var samples = Enumerable.Range(0, 70_002).Select(index => unchecked((short)(index * 257))).ToArray();
        var original = samples.ToArray();
        Pcm16WaveLoop? loop = withLoop ? new Pcm16WaveLoop(4096, 35_000, 0) : null;
        using var reference = new MemoryStream();
        WaveExporter.WritePcm16(reference, 44_100, 2, samples, loop);
        var blocks = new ObservedBlocks([
            samples.AsMemory(0, 32_768), ReadOnlyMemory<short>.Empty, samples.AsMemory(32_768)
        ]);
        using var actual = new ModelReportTestStream();

        var frames = WaveExporter.WritePcm16Blocks(actual, 44_100, 2, samples.Length / 2, blocks, loop,
            TestContext.Current.CancellationToken);

        Assert.Equal(35_001, frames);
        Assert.Equal(reference.ToArray(), actual.ToArray());
        Assert.Equal(original, samples);
        Assert.Equal(1, blocks.Enumerations);
        Assert.Equal(4, blocks.Moves);
        Assert.True(blocks.Disposed);
        Assert.InRange(actual.MaximumWriteBytes, 1, 64 * 1024);
        Assert.True(actual.CanWrite);
    }

    /// <summary>Declared count, inclusive loop and RIFF validation happen before even obtaining an enumerator.</summary>
    [Theory]
    [InlineData(-1L, 0u, 0u, false)]
    [InlineData(0L, 0u, 0u, true)]
    [InlineData(2L, 1u, 0u, true)]
    [InlineData(2L, 0u, 2u, true)]
    [InlineData(2_147_483_596L, 0u, 0u, true)]
    [InlineData(long.MaxValue, 0u, 0u, false)]
    public void InvalidDeclaredExtentOrLoopPrecedesEnumerationAndOutput(long frames, uint start, uint end,
        bool withLoop)
    {
        using var output = new MemoryStream();
        var blocks = new ObservedBlocks([]);
        Pcm16WaveLoop? loop = withLoop ? new Pcm16WaveLoop(start, end, 0) : null;

        Assert.ThrowsAny<ArgumentException>(() => WaveExporter.WritePcm16Blocks(output, 1, 1,
            frames, blocks, loop, TestContext.Current.CancellationToken));

        Assert.Equal(0, blocks.Enumerations);
        Assert.Empty(output.ToArray());
        Assert.True(output.CanWrite);
    }

    /// <summary>An excess block is never partly written; short EOF leaves only the successfully consumed complete blocks.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclaredShortOrLongProducerLeavesUnfinalizedPayloadWithoutSampler(bool excess)
    {
        short[] first = [1, -1];
        short[] second = excess ? [2, -2, 3, -3] : [2, -2];
        var blocks = new ObservedBlocks([first, second]);
        using var output = new MemoryStream();

        var failure = Assert.Throws<InvalidDataException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 2,
            excess ? 2 : 3, blocks, new Pcm16WaveLoop(0, 1, 0), TestContext.Current.CancellationToken));

        Assert.Equal(excess
            ? "The PCM16 producer exceeded the declared frame count."
            : "The PCM16 producer ended before supplying the declared frame count.", failure.Message);
        Assert.Equal(excess ? 48 : 52, output.Length);
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(output.ToArray().AsSpan(4)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(output.ToArray().AsSpan(40)));
        Assert.Equal(1, blocks.Enumerations);
        Assert.True(blocks.Disposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>
    ///     The new overload preserves the old complete-frame-per-block policy even if a later block could complete a
    ///     frame.
    /// </summary>
    [Fact]
    public void LatePartialFrameFailsBeforeItsWriteAndBeforeSamplerFinalization()
    {
        short[] complete = [short.MinValue, short.MaxValue];
        short[] partial = [1];
        var blocks = new ObservedBlocks([complete, partial, partial]);
        using var output = new MemoryStream();

        var failure = Assert.Throws<InvalidDataException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 2,
            2, blocks, new Pcm16WaveLoop(0, 1, 0), TestContext.Current.CancellationToken));

        Assert.Equal("The PCM16 producer returned a block containing partial frames.", failure.Message);
        Assert.Equal(48, output.Length);
        Assert.Equal(Convert.FromHexString("0080FF7F"), output.ToArray()[44..]);
        Assert.Equal(2, blocks.Moves);
        Assert.True(blocks.Disposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>The first producer failure survives both independent enumerator and writer-flush failures.</summary>
    [Fact]
    public void OriginalProducerFailureSurvivesBothCleanupFailures()
    {
        var original = new IOException("Original block production failure.");
        short[] first = [1, -1];
        var blocks = new ObservedBlocks([first])
        {
            FailureOnMove = original,
            FailureMove = 2,
            DisposeFailure = new IOException("Independent enumerator retirement failure.")
        };
        using var output = new FailedFlushStream();

        var actual = Assert.Throws<IOException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 2,
            2, blocks, new Pcm16WaveLoop(0, 1, 0), TestContext.Current.CancellationToken));

        Assert.Same(original, actual);
        Assert.True(blocks.Disposed);
        Assert.Equal(1, output.Flushes);
        Assert.Equal(48, output.Length);
        Assert.True(output.CanWrite);
    }

    /// <summary>Cancellation during MoveNext wins over another block or EOF and never appends sampler metadata.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProducerCancellationPreventsSamplerOrFurtherPayload(bool ending)
    {
        short[] words = [1, -1];
        var blocks = new ObservedBlocks(ending ? [words] : [words, words]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        blocks.BeforeMove = move =>
        {
            if (move == 2)
            {
                cancellation.Cancel();
            }
        };
        using var output = new MemoryStream();

        var failure = Assert.ThrowsAny<OperationCanceledException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 2,
            2, blocks, new Pcm16WaveLoop(0, 1, 0), cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.True(blocks.Disposed);
        Assert.Equal(48, output.Length);
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(output.ToArray().AsSpan(4)));
        Assert.True(output.CanWrite);
    }

    /// <summary>Pre-cancellation preserves its exact token and cannot acquire the producer or mutate output.</summary>
    [Fact]
    public void PreCancellationDoesNotObtainEnumeratorOrWriteHeader()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var blocks = new ObservedBlocks([]);
        using var output = new MemoryStream();

        var failure = Assert.ThrowsAny<OperationCanceledException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 1,
            1, blocks, new Pcm16WaveLoop(0, 0, 0), cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(0, blocks.Enumerations);
        Assert.Empty(output.ToArray());
    }

    /// <summary>Write failure after the first accepted block disposes the producer and leaves caller-owned output available.</summary>
    [Fact]
    public void DestinationFailureRetainsBorrowedStreamAndStopsProducer()
    {
        short[] words = [1, -1];
        using var output = new ModelReportTestStream();
        var blocks = new ObservedBlocks([words, words])
        {
            BeforeMove = move =>
            {
                if (move == 2)
                {
                    output.FailWrites = true;
                }
            }
        };

        var failure = Assert.Throws<IOException>(() => WaveExporter.WritePcm16Blocks(output, 8_000, 2,
            2, blocks, new Pcm16WaveLoop(0, 1, 0), TestContext.Current.CancellationToken));

        Assert.Equal("The report destination failed.", failure.Message);
        Assert.Equal(48, output.Length);
        Assert.True(blocks.Disposed);
        Assert.True(output.CanWrite);
        output.FailWrites = false;
        output.WriteByte(0xA5);
        Assert.Equal((byte)0xA5, output.ToArray()[^1]);
    }

    /// <summary>The old five-argument default call remains unambiguous and agrees with a declared empty nonloop stream.</summary>
    [Fact]
    public void EmptyDeclaredNonloopPreservesLegacyDefaultCallAndBytes()
    {
        using var oldOutput = new MemoryStream();
        using var declaredOutput = new MemoryStream();
        var blocks = Array.Empty<ReadOnlyMemory<short>>();

        Assert.Equal(0, WaveExporter.WritePcm16Blocks(oldOutput, 8_000, 1, blocks));
        Assert.Equal(0, WaveExporter.WritePcm16Blocks(declaredOutput, 8_000, 1, 0, blocks, null,
            TestContext.Current.CancellationToken));

        Assert.Equal(oldOutput.ToArray(), declaredOutput.ToArray());
        Assert.Equal(44, declaredOutput.Position);
        Assert.True(declaredOutput.CanWrite);
    }

    /// <summary>The existing staged writer discards a real unfinalized loop WAV after count failure or cancellation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingStagedOwnerPreservesPreviousDestinationAfterLoopFailure(bool cancel)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var path = Path.Combine(folder.Output, "previous.wav");
        byte[] original = [0xA1, 0xB2, 0xC3];
        var token = TestContext.Current.CancellationToken;
        await File.WriteAllBytesAsync(path, original, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        short[] words = [1, -1];
        var blocks = new ObservedBlocks([words]);
        Task? canceled = null;
        blocks.BeforeMove = move =>
        {
            if (cancel && move == 2)
            {
                canceled = cancellation.CancelAsync();
            }
        };

        var operation = StagedStreamExport.WriteGeneratedAsync(path, (output, currentToken) =>
        {
            WaveExporter.WritePcm16Blocks(output, 8_000, 2, 2, blocks, new Pcm16WaveLoop(0, 1, 0), currentToken);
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
            await Assert.ThrowsAsync<InvalidDataException>(() => operation);
        }

        Assert.True(blocks.Disposed);
        Assert.Equal(original, await File.ReadAllBytesAsync(path, token));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.Output)));
    }

    /// <summary>
    ///     Retains PCM blocks for a single-enumeration fixture with observable moves and injectable production or
    ///     disposal failures.
    /// </summary>
    /// <param name="blocks">The borrowed block list and sample storage, retained without copying.</param>
    private sealed class ObservedBlocks(IReadOnlyList<ReadOnlyMemory<short>> blocks)
        : IEnumerable<ReadOnlyMemory<short>>
    {
        internal int Enumerations { get; private set; }
        internal int Moves { get; private set; }
        internal bool Disposed { get; private set; }
        internal Action<int>? BeforeMove { get; set; }
        internal int FailureMove { get; init; }
        internal IOException? FailureOnMove { get; init; }
        internal IOException? DisposeFailure { get; init; }

        /// <summary>Counts enumeration attempts and creates the fixture's only admitted cursor.</summary>
        /// <returns>A new cursor borrowing this fixture and its block list.</returns>
        /// <exception cref="InvalidOperationException">
        ///     An earlier enumeration was already requested, even if its cursor has
        ///     retired.
        /// </exception>
        public IEnumerator<ReadOnlyMemory<short>> GetEnumerator()
        {
            Enumerations++;
            if (Enumerations != 1)
            {
                throw new InvalidOperationException("The producer was enumerated twice.");
            }

            return new Cursor(this, blocks);
        }

        /// <summary>Uses the same single-enumeration guard for a nongeneric enumeration request.</summary>
        /// <returns>The newly admitted generic cursor exposed as a nongeneric enumerator.</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <summary>Walks the retained block list while reporting advances and retirement to its fixture owner.</summary>
        /// <param name="owner">The borrowed fixture carrying counters, callbacks and injected failures.</param>
        /// <param name="blocks">The borrowed block list; neither it nor its sample storage is copied or disposed.</param>
        private sealed class Cursor(ObservedBlocks owner, IReadOnlyList<ReadOnlyMemory<short>> blocks)
            : IEnumerator<ReadOnlyMemory<short>>
        {
            private int _index = -1;

            /// <summary>Gets the current borrowed block directly by index, requiring a successful advance and no subsequent EOF.</summary>
            public ReadOnlyMemory<short> Current => blocks[_index];

            /// <summary>Boxes the current memory view for nongeneric enumeration without copying its sample storage.</summary>
            object IEnumerator.Current => Current;

            /// <summary>
            ///     Counts the attempt, invokes the move callback and injects any configured failure before advancing the block
            ///     index.
            /// </summary>
            /// <returns>Whether the advanced index names a block; callbacks and configured failures propagate unchanged.</returns>
            public bool MoveNext()
            {
                owner.Moves++;
                owner.BeforeMove?.Invoke(owner.Moves);
                if (owner.Moves == owner.FailureMove && owner.FailureOnMove is { } failure)
                {
                    throw failure;
                }

                return ++_index < blocks.Count;
            }

            /// <summary>Records retirement before throwing any configured disposal exception, leaving borrowed blocks untouched.</summary>
            /// <remarks>
            ///     The exact injected exception is propagated so the enclosing test can verify preservation of an earlier
            ///     producer failure.
            /// </remarks>
            public void Dispose()
            {
                owner.Disposed = true;
                if (owner.DisposeFailure is { } failure)
                {
                    throw failure;
                }
            }

            /// <summary>Rejects rewinding the fixture cursor so consumers must remain single pass.</summary>
            /// <exception cref="NotSupportedException">Every reset request is unsupported.</exception>
            public void Reset()
            {
                throw new NotSupportedException();
            }
        }
    }

    private sealed class FailedFlushStream : MemoryStream
    {
        internal int Flushes { get; private set; }

        /// <summary>Counts the flush attempt and throws a synthetic destination failure without flushing the base stream.</summary>
        /// <exception cref="IOException">Every attempt injects the independent cleanup failure used by the preservation test.</exception>
        public override void Flush()
        {
            Flushes++;
            throw new IOException("Independent destination flush failure.");
        }
    }
}
