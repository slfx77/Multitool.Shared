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
        if (channels == 2) BinaryPrimitives.WriteInt16LittleEndian(payload.AsSpan(block.Length + 4), -3000);
        payload.AsSpan(block.Length * 2).Fill(255);
        var bytes = new byte[prefix.Length + payload.Length + block.Length];
        prefix.CopyTo(bytes, 0);
        payload.CopyTo(bytes, prefix.Length);
        bytes.AsSpan(prefix.Length + payload.Length).Fill(255);
        using var stream = new RangeTestStream(bytes, prefix.Length, payload.Length);
        stream.Position = 3;

        await using var source = new XboxImaAdpcmAudioSource(stream, prefix.Length, payload.Length, channels,
            44100, leaveOpen: true);

        Assert.Equal(3L, stream.Position);
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(1, stream.LengthQueries);
        Assert.Equal((long)prefix.Length, source.Container.DataOffset);
        Assert.Equal((long)payload.Length, source.Container.DataLength);
        Assert.Equal((long)payload.Length, source.Container.DeclaredDataLength);
        Assert.Equal((long)bytes.Length, source.Container.TotalLength);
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
            if (channels == 2) Assert.Equal((-1000 - frame * 2) / 32768f, samples[frame * 2 + 1]);
        }
        Assert.Equal(64 * channels, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        for (var frame = 0; frame < 64; frame++)
        {
            Assert.Equal((2000 + frame * 2) / 32768f, samples[frame * channels]);
            if (channels == 2) Assert.Equal((-3000 - frame * 2) / 32768f, samples[frame * 2 + 1]);
        }
        Assert.All(samples.Skip(64 * channels), sample => Assert.True(float.IsNaN(sample)));
        Assert.Equal(75L, await source.SeekAsync(75, TestContext.Current.CancellationToken));
        var sought = new float[3 * channels];
        Assert.Equal(sought.Length, await source.ReadAsync(sought, TestContext.Current.CancellationToken));
        Assert.Equal(2022 / 32768f, sought[0]);
        if (channels == 2) Assert.Equal(-3022 / 32768f, sought[1]);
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
        using var stream = new RangeTestStream(bytes, origin, bytes.Length, mappedOrigin: origin);
        stream.Position = origin - 3;
        await using var source = new XboxImaAdpcmAudioSource(stream, origin, bytes.Length, 1, int.MaxValue,
            leaveOpen: true);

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
    private sealed class RangeTestStream(byte[] bytes, long dataOffset, long dataLength, long mappedOrigin = 0,
        bool readable = true, bool seekable = true, long? reportedLength = null) : Stream
    {
        private long _position;
        private bool _disposed;
        internal int DisposeCalls { get; private set; }
        internal int ReadCalls { get; private set; }
        internal int LengthQueries { get; private set; }
        internal int MaximumReadRequest { get; private set; }
        internal long MaximumReadEnd { get; private set; }
        internal IOException? LengthFailure { get; set; }
        public override bool CanRead => !_disposed && readable;
        public override bool CanSeek => !_disposed && seekable;
        public override bool CanWrite => false;
        public override long Length
        {
            get
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                LengthQueries++;
                if (LengthFailure is { } failure) throw failure;
                return reportedLength ?? checked(mappedOrigin + bytes.LongLength);
            }
        }
        public override long Position
        {
            get => _position;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                _position = value;
            }
        }
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!readable) throw new NotSupportedException();
            if (_position < dataOffset || _position > dataOffset + dataLength ||
                buffer.Length > dataOffset + dataLength - _position)
            {
                throw new IOException("Read escaped the caller-supplied data range.");
            }
            var relative = _position - mappedOrigin;
            if (relative < 0 || relative > bytes.LongLength) throw new IOException("Read escaped the mapped test bytes.");
            ReadCalls++;
            MaximumReadRequest = Math.Max(MaximumReadRequest, buffer.Length);
            var count = Math.Min(Math.Min(buffer.Length, 5), bytes.Length - (int)relative);
            bytes.AsSpan((int)relative, count).CopyTo(buffer);
            _position += count;
            MaximumReadEnd = Math.Max(MaximumReadEnd, _position);
            return count;
        }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Read(buffer.Span));
        }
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
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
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
