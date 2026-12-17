// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Pins adapter-supplied ranges without requiring or relaxing any container parser.</summary>
public sealed class XboxImaAdpcmRangeSourceTests
{
    /// <summary>Absolute ranges exclude a hostile suffix and partial tail while preserving literal channel ramps.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task NonRiffRangeKeepsItsOwnBoundsMetadataAndExactFrameSeeks(int channels)
    {
        byte[] prefix = [0xD1, 0x7A, 0x00, 0x69, 0xF0, 0x11, 0x40];
        var block = XboxImaAdpcmFixtures.Block(channels);
        var payload = new byte[block.Length * 2 + 3];
        block.CopyTo(payload, 0);
        block.CopyTo(payload, block.Length);
        BinaryPrimitives.WriteInt16LittleEndian(payload.AsSpan(block.Length), 2000);
        if (channels == 2)
        {
            BinaryPrimitives.WriteInt16LittleEndian(payload.AsSpan(block.Length + 4), -3000);
        }

        payload.AsSpan(block.Length * 2).Fill(255);
        var bytes = new byte[prefix.Length + payload.Length + block.Length];
        prefix.CopyTo(bytes, 0);
        payload.CopyTo(bytes, prefix.Length);
        bytes.AsSpan(prefix.Length + payload.Length).Fill(255);
        using var stream = new RangeTestStream(bytes, prefix.Length, payload.Length);
        stream.Position = 3;

        await using var source = new XboxImaAdpcmAudioSource(stream, prefix.Length, payload.Length, channels,
            44100, true);

        Assert.Equal(3L, stream.Position);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(1, stream.LengthQueries);
        Assert.Equal(prefix.Length, source.Container.DataOffset);
        Assert.Equal(payload.Length, source.Container.DataLength);
        Assert.Equal(payload.Length, source.Container.DeclaredDataLength);
        Assert.Equal(bytes.Length, source.Container.TotalLength);
        Assert.Equal(0, source.Container.AvgBytesPerSecond);
        Assert.Null(source.Container.DeclaredRiffLength);
        Assert.Null(source.Container.FormatExtraSize);
        Assert.Null(source.Container.SamplesPerBlock);
        Assert.False(source.Container.IsDataTruncated);
        Assert.Equal(44100, source.SampleRate);
        Assert.Equal(channels, source.Channels);
        Assert.Equal(128L, source.FrameCount);
        Assert.Equal((long)block.Length * 2, source.CompleteDataBytes);
        Assert.Equal(3, source.DroppedPartialBlockBytes);
        var samples = Enumerable.Repeat(float.NaN, 70 * channels).ToArray();
        Assert.Equal(64 * channels, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        for (var frame = 0; frame < 64; frame++)
        {
            Assert.Equal((1000 + frame * 2) / 32768f, samples[frame * channels]);
            if (channels == 2)
            {
                Assert.Equal((-1000 - frame * 2) / 32768f, samples[frame * 2 + 1]);
            }
        }

        Assert.Equal(64 * channels, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        for (var frame = 0; frame < 64; frame++)
        {
            Assert.Equal((2000 + frame * 2) / 32768f, samples[frame * channels]);
            if (channels == 2)
            {
                Assert.Equal((-3000 - frame * 2) / 32768f, samples[frame * 2 + 1]);
            }
        }

        Assert.All(samples.Skip(64 * channels), sample => Assert.True(float.IsNaN(sample)));
        Assert.Equal(75L, await source.SeekAsync(75, TestContext.Current.CancellationToken));
        var sought = new float[3 * channels];
        Assert.Equal(sought.Length, await source.ReadAsync(sought, TestContext.Current.CancellationToken));
        Assert.Equal(2022 / 32768f, sought[0]);
        if (channels == 2)
        {
            Assert.Equal(-3022 / 32768f, sought[1]);
        }

        Assert.Equal(78L, source.FramePosition);
        Assert.Equal(128L, await source.SeekAsync(128, TestContext.Current.CancellationToken));
        var readsBeforeEof = stream.ReadCalls;
        Assert.Equal(0, await source.ReadAsync(sought, TestContext.Current.CancellationToken));
        Assert.Equal(readsBeforeEof, stream.ReadCalls);
        Assert.Equal(block.Length, stream.MaximumReadRequest);
        Assert.Equal((long)prefix.Length + block.Length * 2, stream.MaximumReadEnd);
    }

    /// <summary>Successful construction alone transfers disposal responsibility, with the existing leave-open option.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuccessfulRangeUsesRequestedStreamOwnership(bool leaveOpen)
    {
        var bytes = XboxImaAdpcmFixtures.Block(1);
        using var stream = new RangeTestStream(bytes, 0, bytes.Length);
        var source = new XboxImaAdpcmAudioSource(stream, 0, bytes.Length, 1, 22050, leaveOpen);

        await source.DisposeAsync();
        await source.DisposeAsync();

        Assert.Equal(leaveOpen ? 0 : 1, stream.DisposeCalls);
        Assert.Equal(leaveOpen, stream.CanRead);
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await source.ReadAsync(new float[1], TestContext.Current.CancellationToken));
    }

    /// <summary>Caller-supplied channel and rate errors do not consume or close the borrowed cursor.</summary>
    [Theory]
    [InlineData(0, 22050)]
    [InlineData(3, 22050)]
    [InlineData(-1, 22050)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void InvalidFormatArgumentsKeepStreamBorrowed(int channels, int sampleRate)
    {
        using var stream = new RangeTestStream(new byte[36], 0, 36);
        stream.Position = 3;

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new XboxImaAdpcmAudioSource(stream, 0, 36, channels, sampleRate));

        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(0, stream.LengthQueries);
        Assert.Equal(3L, stream.Position);
    }

    /// <summary>Capability admission occurs before querying length or claiming a cursor.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void MissingStreamCapabilitiesKeepStreamBorrowed(bool readable, bool seekable)
    {
        using var stream = new RangeTestStream(new byte[36], 0, 36, readable: readable, seekable: seekable);
        stream.Position = 3;

        Assert.Throws<ArgumentException>(() => new XboxImaAdpcmAudioSource(stream, 0, 36, 1, 22050));

        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(0, stream.LengthQueries);
        Assert.Equal(3L, stream.Position);
    }

    /// <summary>Negative, overflowing and physically unavailable ranges fail before ownership or cursor movement.</summary>
    [Theory]
    [InlineData(-1L, 36L, "dataOffset")]
    [InlineData(0L, -1L, "dataLength")]
    [InlineData(long.MaxValue, 1L, "dataLength")]
    [InlineData(37L, 0L, "dataOffset")]
    [InlineData(1L, 36L, "dataLength")]
    [InlineData(0L, 37L, "dataLength")]
    public void InvalidAbsoluteRangesKeepStreamBorrowed(long dataOffset, long dataLength, string parameter)
    {
        using var stream = new RangeTestStream(new byte[36], 0, 36);
        stream.Position = 3;

        var failure = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new XboxImaAdpcmAudioSource(stream, dataOffset, dataLength, 1, 22050));

        Assert.Equal(parameter, failure.ParamName);
        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(3L, stream.Position);
    }

    /// <summary>The existing complete-block minimum is retained even when an empty or partial range fits physically.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(35)]
    public void RangesWithoutCompleteBlocksKeepStreamBorrowed(int dataLength)
    {
        using var stream = new RangeTestStream(new byte[36], 0, 36);
        stream.Position = 3;

        Assert.Throws<InvalidDataException>(() => new XboxImaAdpcmAudioSource(stream, 0, dataLength, 1, 22050));

        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(3L, stream.Position);
    }

    /// <summary>Late decoded-frame arithmetic failure in the reused constructor also preserves borrowing.</summary>
    [Fact]
    public void FrameCountOverflowKeepsStreamBorrowed()
    {
        using var stream = new RangeTestStream(new byte[36], 0, 36, reportedLength: long.MaxValue);
        stream.Position = 3;

        Assert.Throws<OverflowException>(() => new XboxImaAdpcmAudioSource(stream, 0, long.MaxValue, 1, 22050));

        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(3L, stream.Position);
    }

    /// <summary>A seekable cursor can still fail its length query without transferring ownership.</summary>
    [Fact]
    public void LengthFailureKeepsOriginalErrorAndStreamBorrowed()
    {
        using var stream = new RangeTestStream(new byte[36], 0, 36);
        var expected = new IOException("synthetic length failure");
        stream.LengthFailure = expected;
        stream.Position = 3;

        var actual = Assert.Throws<IOException>(() => new XboxImaAdpcmAudioSource(stream, 0, 36, 1, 22050));

        Assert.Same(expected, actual);
        Assert.Equal(1, stream.LengthQueries);
        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(3L, stream.Position);
    }

    /// <summary>A broken negative length is rejected as a stream error before source ownership.</summary>
    [Fact]
    public void NegativeStreamLengthKeepsStreamBorrowed()
    {
        using var stream = new RangeTestStream(new byte[36], 0, 36, reportedLength: -1);
        stream.Position = 3;

        Assert.Throws<ArgumentException>(() => new XboxImaAdpcmAudioSource(stream, 0, 36, 1, 22050));

        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(3L, stream.Position);
    }

    /// <summary>Long absolute offsets and the maximum positive rate do not narrow or require average-rate arithmetic.</summary>
    [Fact]
    public async Task LargeAbsoluteOffsetAndPositiveRateRemainSupported()
    {
        var bytes = XboxImaAdpcmFixtures.Block(1);
        var origin = (long)int.MaxValue + 41;
        using var stream = new RangeTestStream(bytes, origin, bytes.Length, origin);
        stream.Position = origin - 3;
        await using var source = new XboxImaAdpcmAudioSource(stream, origin, bytes.Length, 1, int.MaxValue,
            true);

        Assert.Equal(origin - 3, stream.Position);
        Assert.Equal(origin, source.Container.DataOffset);
        Assert.Equal(origin + bytes.Length, source.Container.TotalLength);
        Assert.Equal(int.MaxValue, source.SampleRate);
        Assert.Equal(0, source.Container.AvgBytesPerSecond);
        Assert.Equal(63L, await source.SeekAsync(63, TestContext.Current.CancellationToken));
        var sample = new float[1];
        Assert.Equal(1, await source.ReadAsync(sample, TestContext.Current.CancellationToken));
        Assert.Equal(1126 / 32768f, sample[0]);
        Assert.Equal(origin + bytes.Length, stream.MaximumReadEnd);
        Assert.Equal(bytes.Length, stream.MaximumReadRequest);
    }

    /// <summary>A null cursor is rejected without attempting any container work.</summary>
    [Fact]
    public void NullStreamIsRejected()
    {
        var failure = Assert.Throws<ArgumentNullException>(() =>
            new XboxImaAdpcmAudioSource(null!, 0, 36, 1, 22050));
        Assert.Equal("stream", failure.ParamName);
    }

    /// <summary>Maps a small literal byte array at a long offset and observes fragmented bounded reads and ownership.</summary>
    private sealed class RangeTestStream(
        byte[] bytes,
        long dataOffset,
        long dataLength,
        long mappedOrigin = 0,
        bool readable = true,
        bool seekable = true,
        long? reportedLength = null) : Stream
    {
        private bool _disposed;
        private long _position;
        internal int DisposeCalls { get; private set; }
        internal int ReadCalls { get; private set; }
        internal int LengthQueries { get; private set; }
        internal int MaximumReadRequest { get; private set; }
        internal long MaximumReadEnd { get; private set; }
        internal IOException? LengthFailure { get; set; }

        /// <summary>Reports the configured read capability only while this range fixture has not been disposed.</summary>
        public override bool CanRead => !_disposed && readable;

        /// <summary>Reports the configured seek capability only while this range fixture has not been disposed.</summary>
        public override bool CanSeek => !_disposed && seekable;

        /// <summary>Reports no write capability for the fixed mapped test bytes.</summary>
        public override bool CanWrite => false;

        /// <summary>Counts live length queries, propagates an injected error, or returns the reported or checked mapped extent.</summary>
        /// <remarks>A supplied extent may deliberately be negative or exceed the backing array to exercise source admission.</remarks>
        /// <exception cref="ObjectDisposedException">The fixture has been disposed; this rejected query is not counted.</exception>
        public override long Length
        {
            get
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                LengthQueries++;
                if (LengthFailure is { } failure)
                {
                    throw failure;
                }

                return reportedLength ?? checked(mappedOrigin + bytes.LongLength);
            }
        }

        /// <summary>Gets or sets the synthetic absolute cursor, rejecting negative positions without enforcing the mapped range.</summary>
        /// <remarks>
        ///     Position access does not check disposal or the advertised seek capability; bounded reads perform their own
        ///     admission.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">The assigned position is negative.</exception>
        public override long Position
        {
            get => _position;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                _position = value;
            }
        }

        /// <summary>Passes the requested array segment to the same fragmented range-checked read used by span callers.</summary>
        /// <param name="buffer">The caller-owned destination array.</param>
        /// <param name="offset">The first destination byte to fill.</param>
        /// <param name="count">The requested destination length, checked in full against the declared data range.</param>
        /// <returns>The copied byte count, at most five; segment and range failures propagate.</returns>
        public override int Read(byte[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }

        /// <summary>
        ///     Admits the whole request against the declared range, then copies at most five mapped bytes and records the
        ///     observed extent.
        /// </summary>
        /// <param name="buffer">Caller-owned writable storage; bytes after the returned count remain untouched.</param>
        /// <returns>The copied byte count, or zero for an admitted request at mapped EOF.</returns>
        /// <exception cref="IOException">The request escapes the declared range or the cursor lies outside the mapped test bytes.</exception>
        /// <remarks>Disposed or unreadable fixtures reject reads before counters change. Admitted calls count even at EOF.</remarks>
        public override int Read(Span<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!readable)
            {
                throw new NotSupportedException();
            }

            if (_position < dataOffset || _position > dataOffset + dataLength ||
                buffer.Length > dataOffset + dataLength - _position)
            {
                throw new IOException("Read escaped the caller-supplied data range.");
            }

            var relative = _position - mappedOrigin;
            if (relative < 0 || relative > bytes.LongLength)
            {
                throw new IOException("Read escaped the mapped test bytes.");
            }

            ReadCalls++;
            MaximumReadRequest = Math.Max(MaximumReadRequest, buffer.Length);
            var count = Math.Min(Math.Min(buffer.Length, 5), bytes.Length - (int)relative);
            bytes.AsSpan((int)relative, count).CopyTo(buffer);
            _position += count;
            MaximumReadEnd = Math.Max(MaximumReadEnd, _position);
            return count;
        }

        /// <summary>Checks cancellation before executing the fixture's synchronous fragmented read.</summary>
        /// <param name="buffer">Caller-owned writable storage used only during this call.</param>
        /// <param name="cancellationToken">Cancellation checked before range admission, reads or counter updates.</param>
        /// <returns>An already completed operation containing the copied byte count; synchronous read failures propagate directly.</returns>
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Read(buffer.Span));
        }

        /// <summary>Computes a checked absolute position from the requested origin without constraining it to the mapped range.</summary>
        /// <param name="offset">The signed displacement from the selected origin.</param>
        /// <param name="origin">Beginning, current position or the observable Length property; other values are rejected.</param>
        /// <returns>The assigned nonnegative position; overflow, invalid origin and length-query failures propagate.</returns>
        /// <remarks>
        ///     The method does not enforce the advertised seek capability; only end-relative seeks check disposal through
        ///     Length.
        /// </remarks>
        public override long Seek(long offset, SeekOrigin origin)
        {
            var start = origin switch
            {
                SeekOrigin.Begin => 0,
                SeekOrigin.Current => Position,
                SeekOrigin.End => Length,
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };
            Position = checked(start + offset);
            return Position;
        }

        /// <summary>Does nothing because the fixture exposes fixed read-only bytes and has no buffered output.</summary>
        public override void Flush()
        {
        }

        /// <summary>Rejects every resize request without changing mapped bytes or reported length.</summary>
        /// <param name="value">The requested length, ignored.</param>
        /// <exception cref="NotSupportedException">The fixture does not support resizing.</exception>
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects every write without inspecting or retaining the supplied buffer.</summary>
        /// <param name="buffer">The unused caller-owned source array.</param>
        /// <param name="offset">The unused source offset.</param>
        /// <param name="count">The unused source count.</param>
        /// <exception cref="NotSupportedException">The fixture exposes read-only mapped bytes.</exception>
        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        /// <summary>Counts each explicit disposal and marks the fixture closed before delegating to Stream cleanup.</summary>
        /// <param name="disposing">Whether to count this call and close read and seek capability.</param>
        /// <remarks>Repeated explicit calls remain counted, allowing tests to detect duplicate ownership release.</remarks>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCalls++;
                _disposed = true;
            }

            base.Dispose(disposing);
        }
    }
}
