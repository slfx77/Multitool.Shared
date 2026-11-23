// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact PCM16 bytes, borrowed-stream behavior and RIFF limits independently of normalized export.</summary>
public sealed class ExactPcm16WaveExporterTests
{
    /// <summary>An offset source span appends a literal stereo RIFF without changing the prefix or any source sample.</summary>
    [Fact]
    public void AppendsExactSignedSamplesFromTheSelectedSpan()
    {
        short[] samples = [111, 0x1234, short.MinValue, -1, 0, short.MaxValue, -0x1234, -111];
        var original = samples.ToArray();
        using var output = new MemoryStream();
        output.Write([0xA1, 0xB2, 0xC3]);

        WaveExporter.WritePcm16(output, 48_000, 2, samples.AsSpan(1, 6));

        var expected = Convert.FromHexString(
            "A1B2C3" +
            "524946463000000057415645666D7420100000000100020080BB000000EE020004001000646174610C000000" +
            "34120080FFFF0000FF7FCCED");
        Assert.Equal(expected, output.ToArray());
        Assert.Equal(expected.Length, output.Position);
        Assert.Equal(original, samples);
        Assert.True(output.CanWrite);
    }

    /// <summary>Sampler metadata uses inclusive frame indices, an explicit play count and nearest-integer nanoseconds.</summary>
    /// <param name="sampleRate">The rate whose sampler period exercises ordinary or exact-half rounding.</param>
    /// <param name="expectedPeriod">The independently calculated rounded sampler period in nanoseconds.</param>
    [Theory]
    [InlineData(44_100, 22_676u)]
    [InlineData(1_024, 976_563u)]
    public void WritesExactSamplerChunkAndRoundedPeriod(int sampleRate, uint expectedPeriod)
    {
        using var output = new MemoryStream();
        WaveExporter.WritePcm16(output, sampleRate, 2, [1, -1, 2, -2], new Pcm16WaveLoop(0, 1, 3));
        var bytes = output.ToArray();
        Assert.Equal(120, bytes.Length);
        Assert.Equal(112u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)));
        Assert.Equal(8u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(40)));
        Assert.Equal(Convert.FromHexString("0100FFFF0200FEFF"), bytes[44..52]);
        var sampler = Convert.FromHexString(
            "736D706C3C0000000000000000000000000000003C000000000000000000000000000000" +
            "0100000000000000000000000000000000000000010000000000000003000000");
        BinaryPrimitives.WriteUInt32LittleEndian(sampler.AsSpan(16), expectedPeriod);
        Assert.Equal(sampler, bytes[52..]);
    }

    /// <summary>Large input writes through a forward-only borrowed stream in bounded requests and flushes once.</summary>
    [Fact]
    public void ForwardOnlyOutputUsesBoundedWritesAndRetainsOwnership()
    {
        var samples = new short[70_001];
        for (var index = 0; index < samples.Length; index++)
        {
            samples[index] = unchecked((short)(index * 257));
        }

        using var output = new ForwardOnlyOutput();

        WaveExporter.WritePcm16(output, 22_050, 1, samples);

        var bytes = output.ToArray();
        Assert.Equal(44 + samples.Length * 2, bytes.Length);
        Assert.InRange(output.MaximumWrite, 1, 64 * 1024);
        Assert.Equal(1, output.FlushCount);
        Assert.True(output.CanWrite);
        for (var index = 0; index < samples.Length; index++)
        {
            Assert.Equal(samples[index], BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(44 + index * 2)));
        }

        output.WriteByte(0xA5);
        Assert.Equal((byte)0xA5, output.ToArray()[^1]);
    }

    /// <summary>An output error preserves the original exception, partial header and caller ownership.</summary>
    [Fact]
    public void WriteFailureLeavesTheBorrowedStreamAndPartialOutputAvailable()
    {
        var failure = new IOException("Synthetic PCM destination failure.");
        using var output = new ForwardOnlyOutput { FailureAfterBytes = 44, WriteFailure = failure };
        short[] samples = [short.MinValue, short.MaxValue];

        var actual = Assert.Throws<IOException>(() => WaveExporter.WritePcm16(output, 8_000, 1, samples));

        Assert.Same(failure, actual);
        Assert.Equal(44, output.ToArray().Length);
        Assert.Equal(1, output.FlushCount);
        Assert.True(output.CanWrite);
        Assert.Equal(short.MinValue, samples[0]);
        Assert.Equal(short.MaxValue, samples[1]);
        output.FailureAfterBytes = null;
        output.WriteByte(0x5A);
        Assert.Equal((byte)0x5A, output.ToArray()[^1]);
    }

    /// <summary>Header-only output supports the maximum RIFF frame count without allocating audio or seeking.</summary>
    [Fact]
    public void HeaderSupportsLargeFrameCountsAndRejectsOverflowBeforeWriting()
    {
        const long maximumMonoFrames = 2_147_483_629;
        using var output = new ForwardOnlyOutput();
        WaveExporter.WritePcm16Header(output, 1, 1, maximumMonoFrames);
        var expected = Convert.FromHexString(
            "52494646FEFFFFFF57415645666D7420100000000100010001000000020000000200100064617461DAFFFFFF");
        Assert.Equal(expected, output.ToArray());
        Assert.Equal(1, output.FlushCount);
        var overflow = Assert.Throws<ArgumentOutOfRangeException>(() =>
            WaveExporter.WritePcm16Header(output, 1, 1, maximumMonoFrames + 1));
        Assert.Equal("sampleFrames", overflow.ParamName);
        Assert.StartsWith("PCM payload exceeds the WAV RIFF size limit.", overflow.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WaveExporter.WritePcm16Header(output, 1, 1, long.MaxValue));
        var byteRate = Assert.Throws<ArgumentOutOfRangeException>(() =>
            WaveExporter.WritePcm16Header(output, int.MaxValue, 2, 0));
        Assert.Equal("channels", byteRate.ParamName);
        Assert.StartsWith("PCM format exceeds WAV header field limits.", byteRate.Message);
        Assert.Equal(expected, output.ToArray());
        Assert.Equal(1, output.FlushCount);
        Assert.True(output.CanWrite);
    }

    /// <summary>Full PCM validation precedes output, while the largest legal channel count accepts an empty payload.</summary>
    [Fact]
    public void FormatValidationDoesNotWriteAndMaximumChannelCountRemainsSupported()
    {
        using var output = new ForwardOnlyOutput();
        Assert.Equal("destination", Assert.Throws<ArgumentNullException>(() =>
            WaveExporter.WritePcm16(null!, 0, 0, [])).ParamName);
        Assert.Equal("sampleRate", Assert.Throws<ArgumentOutOfRangeException>(() =>
            WaveExporter.WritePcm16(output, 0, 0, [])).ParamName);
        var channels = Assert.Throws<ArgumentOutOfRangeException>(() =>
            WaveExporter.WritePcm16(output, 1, 32_768, []));
        Assert.Equal("channels", channels.ParamName);
        var byteRate = Assert.Throws<ArgumentOutOfRangeException>(() =>
            WaveExporter.WritePcm16(output, int.MaxValue, 2, []));
        Assert.Equal("sampleRate", byteRate.ParamName);
        var incomplete = Assert.Throws<ArgumentException>(() =>
            WaveExporter.WritePcm16(output, 44_100, 2, [1], new Pcm16WaveLoop(3, 2, 0)));
        Assert.Equal("samples", incomplete.ParamName);
        Assert.StartsWith("Sample count 1 does not contain whole 2-channel PCM frames.", incomplete.Message);
        Assert.Empty(output.ToArray());
        Assert.Equal(0, output.FlushCount);

        WaveExporter.WritePcm16(output, 1, 32_767, []);

        var bytes = output.ToArray();
        Assert.Equal(44, bytes.Length);
        Assert.Equal((ushort)32_767, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(22)));
        Assert.Equal(65_534u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(28)));
        Assert.Equal((ushort)65_534, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(32)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(40)));
        Assert.Equal(1, output.FlushCount);
    }

    /// <summary>A small writable-only probe rejects all seek, position, length and read dependencies.</summary>
    private sealed class ForwardOnlyOutput : Stream
    {
        private readonly MemoryStream _bytes = new();
        private bool _disposed;

        /// <summary>Gets or sets the first output offset beyond which a write fails before accepting bytes.</summary>
        internal long? FailureAfterBytes { get; set; }

        /// <summary>Gets or sets the exact exception returned by the configured write failure.</summary>
        internal IOException? WriteFailure { get; set; }

        /// <summary>Gets the largest write request presented to this destination.</summary>
        internal int MaximumWrite { get; private set; }

        /// <summary>Gets the number of explicit flush calls made by the exporter.</summary>
        internal int FlushCount { get; private set; }

        /// <summary>Reading is unsupported even though the probe retains bytes for later assertions.</summary>
        public override bool CanRead => false;

        /// <summary>Seeking is unsupported.</summary>
        public override bool CanSeek => false;

        /// <summary>Writing stays available until the test owner disposes the probe.</summary>
        public override bool CanWrite => !_disposed;

        /// <summary>The exporter cannot inspect the destination length.</summary>
        public override long Length => throw new NotSupportedException();

        /// <summary>The exporter cannot inspect or change the destination position.</summary>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>Copies accepted bytes for assertions without exposing stream positioning.</summary>
        /// <returns>The bytes accepted before any injected output failure.</returns>
        internal byte[] ToArray()
        {
            return _bytes.ToArray();
        }

        /// <summary>Records the leave-open writer's flush without retiring the underlying destination.</summary>
        public override void Flush()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            FlushCount++;
        }

        /// <summary>Forwards an array write through the same bounded-request observation as a span write.</summary>
        /// <param name="buffer">The caller's output bytes.</param>
        /// <param name="offset">The start of the requested byte range.</param>
        /// <param name="count">The requested byte count.</param>
        public override void Write(byte[] buffer, int offset, int count)
        {
            Write(buffer.AsSpan(offset, count));
        }

        /// <summary>Accepts a forward write or raises the original configured error before changing the output.</summary>
        /// <param name="buffer">The bytes requested by the production writer.</param>
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            MaximumWrite = Math.Max(MaximumWrite, buffer.Length);
            if (FailureAfterBytes is { } limit && _bytes.Length + buffer.Length > limit)
            {
                throw WriteFailure ?? new IOException("Configured output boundary exceeded.");
            }

            _bytes.Write(buffer);
        }

        /// <summary>Rejects reads so only write-only export can pass this probe.</summary>
        /// <param name="buffer">Unused read buffer.</param>
        /// <param name="offset">Unused buffer offset.</param>
        /// <param name="count">Unused byte count.</param>
        /// <returns>No result because reads are unsupported.</returns>
        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects seeking, including attempts to patch RIFF lengths after writing samples.</summary>
        /// <param name="offset">Unused seek offset.</param>
        /// <param name="origin">Unused seek origin.</param>
        /// <returns>No result because seeking is unsupported.</returns>
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects attempts to resize the caller's output.</summary>
        /// <param name="value">Unused requested length.</param>
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <summary>Retires managed capture storage only when the test owner explicitly disposes this stream.</summary>
        /// <param name="disposing">Whether owned managed storage should be released.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                _bytes.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
