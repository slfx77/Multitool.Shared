// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Checks byte-exact LF framing, bounded incremental reads and borrowed stream lifetime through real enumeration.</summary>
public sealed class ByteLineReaderTests
{
    /// <summary>Short reads and chunk-spanning lines preserve exact data, including an independently emitted final empty line.</summary>
    /// <param name="chunkSize">The maximum number of bytes supplied by one source read.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(4096)]
    public void ShortReadsKeepLongLinesAndReturnedArraysIndependent(int chunkSize)
    {
        var first = Enumerable.Repeat((byte)'a', 10_017).ToArray();
        var second = Enumerable.Repeat((byte)'b', 20_029).ToArray();
        byte[] input = [.. first, 10, .. second, 10];
        using var stream = new ProbeStream(input.Length, index => input[checked((int)index)], chunkSize);
        using var lines = ByteLineReader.ReadLines(stream, TestContext.Current.CancellationToken).GetEnumerator();
        Assert.True(lines.MoveNext());
        var firstOutput = lines.Current;
        Assert.Equal(first, firstOutput);
        Assert.True(lines.MoveNext());
        var secondOutput = lines.Current;
        Assert.Equal(second, secondOutput);
        Assert.Equal(first, firstOutput);
        firstOutput[0] = (byte)'z';
        Assert.Equal((byte)'b', secondOutput[0]);
        Assert.True(lines.MoveNext());
        Assert.Empty(lines.Current);
        Assert.False(lines.MoveNext());
        Assert.Equal(second, secondOutput);
        Assert.False(stream.IsDisposed);
        Assert.InRange(stream.MaximumRequested, 1, 4096);
    }

    /// <summary>
    ///     Only LF terminates a line; empty inputs, adjacent delimiters, CR, NUL and byte-order marks retain exact
    ///     boundaries.
    /// </summary>
    [Fact]
    public void DelimiterBoundariesDoNotApplyTextNormalization()
    {
        (byte[] Input, byte[][] Expected)[] cases =
        [
            ([], [[]]),
            ([10], [[], []]),
            ([10, 10], [[], [], []]),
            ([65], [[65]]),
            ([65, 10], [[65], []]),
            ([65, 13, 10, 13, 0], [[65, 13], [13, 0]]),
            ([0xef, 0xbb, 0xbf, 0, 13, 10, 255], [[0xef, 0xbb, 0xbf, 0, 13], [255]])
        ];
        foreach (var (input, expected) in cases)
        {
            using var stream = new MemoryStream(input, false);
            var actual = ByteLineReader.ReadLines(stream, TestContext.Current.CancellationToken).ToArray();
            Assert.Equal(expected.Length, actual.Length);
            for (var index = 0; index < expected.Length; index++)
            {
                Assert.Equal(expected[index], actual[index]);
            }

            Assert.True(stream.CanRead);
        }
    }

    /// <summary>Every possible byte survives unchanged except the single separating LF, without applying an encoding.</summary>
    [Fact]
    public void EveryByteValueIsPreservedExceptSeparator()
    {
        var input = Enumerable.Range(0, 256).Select(static value => (byte)value).ToArray();
        using var stream = new ProbeStream(input.Length, index => input[checked((int)index)], 3);
        var lines = ByteLineReader.ReadLines(stream, TestContext.Current.CancellationToken).ToArray();
        Assert.Equal(2, lines.Length);
        Assert.Equal(input[..10], lines[0]);
        Assert.Equal(input[11..], lines[1]);
    }

    /// <summary>Enumeration starts at the caller's current position and leaves the borrowed stream available after exhaustion.</summary>
    [Fact]
    public void CurrentPositionIsRespectedWithoutRewinding()
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes("ignored\nkept\r\nlast"));
        stream.Position = 8;
        var lines = ByteLineReader.ReadLines(stream, TestContext.Current.CancellationToken).ToArray();
        Assert.Equal(2, lines.Length);
        Assert.Equal("kept\r"u8.ToArray(), lines[0]);
        Assert.Equal("last"u8.ToArray(), lines[1]);
        Assert.Equal(stream.Length, stream.Position);
        stream.Position = 0;
        Assert.Equal('i', stream.ReadByte());
    }

    /// <summary>Neither creating the sequence nor creating its enumerator reads or takes ownership of the stream.</summary>
    [Fact]
    public void EnumerationIsLazyAndEarlyDisposalStopsReads()
    {
        using var stream = new ProbeStream(100_000, static index => index % 2 == 0 ? (byte)'a' : (byte)10);
        var sequence = ByteLineReader.ReadLines(stream, TestContext.Current.CancellationToken);
        Assert.Equal(0, stream.ReadCalls);
        byte[] first;
        using (var lines = sequence.GetEnumerator())
        {
            Assert.Equal(0, stream.ReadCalls);
            Assert.True(lines.MoveNext());
            first = lines.Current;
            Assert.Equal(new[] { (byte)'a' }, first);
            Assert.Equal(1, stream.ReadCalls);
            Assert.Equal(4096, stream.BytesRead);
        }

        Assert.Equal(1, stream.ReadCalls);
        Assert.False(stream.IsDisposed);
        Assert.Equal('a', stream.ReadByte());
        Assert.Equal(new[] { (byte)'a' }, first);
    }

    /// <summary>
    ///     Cancellation before a first read, after a read, between buffered yields or during a long line prevents further
    ///     publication.
    /// </summary>
    /// <param name="stage">The independent cancellation boundary being exercised.</param>
    [Theory]
    [InlineData("before-call")]
    [InlineData("before-move")]
    [InlineData("after-read")]
    [InlineData("between-yields")]
    [InlineData("long-line")]
    public void CancellationPreservesBorrowedLifetimeAndOriginalToken(string stage)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream =
            new ProbeStream(50_000, index => stage == "long-line" || index % 2 == 0 ? (byte)'a' : (byte)10);
        if (stage == "before-call")
        {
            cancellation.Cancel();
            var failure =
                Assert.Throws<OperationCanceledException>(() => ByteLineReader.ReadLines(stream, cancellation.Token));
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Equal(0, stream.ReadCalls);
            Assert.False(stream.IsDisposed);
            return;
        }

        var sequence = ByteLineReader.ReadLines(stream, cancellation.Token);
        if (stage == "before-move")
        {
            cancellation.Cancel();
        }

        if (stage is "after-read" or "long-line")
        {
            stream.AfterRead = count =>
            {
                if (count == (stage == "long-line" ? 3 : 1))
                {
                    cancellation.Cancel();
                }
            };
        }

        using var lines = sequence.GetEnumerator();
        if (stage == "between-yields")
        {
            Assert.True(lines.MoveNext());
            cancellation.Cancel();
        }

        var actual = Assert.Throws<OperationCanceledException>(() => lines.MoveNext());
        Assert.Equal(cancellation.Token, actual.CancellationToken);
        var expectedReads = stage switch { "before-move" => 0, "long-line" => 3, _ => 1 };
        Assert.Equal(expectedReads, stream.ReadCalls);
        Assert.False(stream.IsDisposed);
        stream.AfterRead = null;
        Assert.Equal('a', stream.ReadByte());
    }

    /// <summary>An I/O error during accumulation is propagated unchanged without closing the caller's stream.</summary>
    [Fact]
    public void ReadFailurePropagatesWithoutPublishingPartialLineOrClosingSource()
    {
        var failure = new IOException("fixture read failure");
        using var stream = new ProbeStream(20_000, static _ => (byte)'x')
        {
            AfterRead = count =>
            {
                if (count == 2)
                {
                    throw failure;
                }
            }
        };
        using var lines = ByteLineReader.ReadLines(stream, TestContext.Current.CancellationToken).GetEnumerator();
        Assert.Same(failure, Assert.Throws<IOException>(() => lines.MoveNext()));
        Assert.Equal(2, stream.ReadCalls);
        Assert.False(stream.IsDisposed);
        stream.AfterRead = null;
        Assert.Equal('x', stream.ReadByte());
    }

    /// <summary>A generated multi-line source is consumed with fixed-size requests and no length, position or seek support.</summary>
    [Fact]
    public void ManyGeneratedLinesUseBoundedReadsWithoutWholeInputStorage()
    {
        const int lineCount = 20_000;
        using var stream = new ProbeStream(lineCount * 17L, static index => index % 17 == 16 ? (byte)10 : (byte)'q');
        var count = 0;
        foreach (var line in ByteLineReader.ReadLines(stream, TestContext.Current.CancellationToken))
        {
            Assert.Equal(count == lineCount ? 0 : 16, line.Length);
            for (var index = 0; index < line.Length; index++)
            {
                Assert.Equal((byte)'q', line[index]);
            }

            count++;
        }

        Assert.Equal(lineCount + 1, count);
        Assert.Equal(lineCount * 17L, stream.BytesRead);
        Assert.Equal(4096, stream.MaximumRequested);
        Assert.False(stream.IsDisposed);
    }

    /// <summary>Null input is rejected at API entry without waiting for enumeration.</summary>
    [Fact]
    public void NullSourceIsRejectedImmediately()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ByteLineReader.ReadLines(null!, TestContext.Current.CancellationToken));
    }

    /// <summary>Generates bytes without backing storage and rejects every position/length/seek request.</summary>
    /// <param name="length">The generated byte count.</param>
    /// <param name="value">Computes one byte from its stream ordinal.</param>
    /// <param name="maximumChunk">The largest successful short read.</param>
    private sealed class ProbeStream(long length, Func<long, byte> value, int maximumChunk = int.MaxValue) : Stream
    {
        /// <summary>Gets total consumed bytes independently of Stream.Position, which is deliberately unavailable.</summary>
        internal long BytesRead { get; private set; }

        /// <summary>Gets every attempted read, including end-of-stream and failing reads.</summary>
        internal int ReadCalls { get; private set; }

        /// <summary>Gets the largest caller-requested read count.</summary>
        internal int MaximumRequested { get; private set; }

        /// <summary>Gets whether the caller has disposed this borrowed stream.</summary>
        internal bool IsDisposed { get; private set; }

        /// <summary>Gets or sets a callback invoked after bytes are consumed and before the read returns.</summary>
        internal Action<int>? AfterRead { get; set; }

        /// <summary>Reports synchronous read support while the stream remains open.</summary>
        public override bool CanRead => !IsDisposed;

        /// <summary>Reports that seeking is unsupported.</summary>
        public override bool CanSeek => false;

        /// <summary>Reports that writing is unsupported.</summary>
        public override bool CanWrite => false;

        /// <summary>Rejects attempts to measure the generated stream through the Stream interface.</summary>
        public override long Length => throw new NotSupportedException();

        /// <summary>Rejects both reading and setting a seek position.</summary>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>Produces a bounded short read and invokes the configured cancellation/error boundary.</summary>
        /// <param name="buffer">The caller's read buffer.</param>
        /// <param name="offset">The destination offset.</param>
        /// <param name="count">The caller's maximum requested byte count.</param>
        /// <returns>The generated count, including zero at EOF.</returns>
        public override int Read(byte[] buffer, int offset, int count)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            ReadCalls++;
            MaximumRequested = Math.Max(MaximumRequested, count);
            var copied = checked((int)Math.Min(Math.Min(count, maximumChunk), length - BytesRead));
            for (var index = 0; index < copied; index++)
            {
                buffer[offset + index] = value(BytesRead + index);
            }

            BytesRead += copied;
            AfterRead?.Invoke(ReadCalls);
            return copied;
        }

        /// <summary>Marks ownership retirement so tests detect accidental reader disposal.</summary>
        /// <param name="disposing">Whether managed resources are being disposed.</param>
        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }

        /// <summary>Has no buffered writes to flush.</summary>
        public override void Flush()
        {
        }

        /// <summary>Rejects seeking regardless of offset or origin.</summary>
        /// <param name="offset">The rejected seek offset.</param>
        /// <param name="origin">The rejected seek origin.</param>
        /// <returns>No value because seeking is unsupported.</returns>
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects modification of the generated input length.</summary>
        /// <param name="value">The rejected new length.</param>
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects writes to the read-only generated source.</summary>
        /// <param name="buffer">The rejected input buffer.</param>
        /// <param name="offset">The rejected input offset.</param>
        /// <param name="count">The rejected input count.</param>
        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
