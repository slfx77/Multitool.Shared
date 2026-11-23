using System.Buffers.Binary;
using System.Text;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies metadata framing, independent sample oracles, bounded sparse reads and stream ownership.</summary>
public sealed class PcmWaveReaderTests
{
    /// <summary>Every admitted sample representation reaches the existing decoder without changing channel order.</summary>
    [Theory]
    [InlineData(1, 8, PcmSampleEncoding.Unsigned8, "0080C040")]
    [InlineData(1, 16, PcmSampleEncoding.Signed16LittleEndian, "00800000004000C0")]
    [InlineData(1, 24, PcmSampleEncoding.Signed24LittleEndian, "0000800000000000400000C0")]
    [InlineData(1, 32, PcmSampleEncoding.Signed32LittleEndian, "000000800000000000000040000000C0")]
    [InlineData(3, 32, PcmSampleEncoding.Float32LittleEndian, "000080BF000000000000003F000000BF")]
    [InlineData(3, 64, PcmSampleEncoding.Float64LittleEndian,
        "000000000000F0BF0000000000000000000000000000E03F000000000000E0BF")]
    public async Task SupportedFormatsRetainMetadataAndDecodeSamples(ushort tag, ushort bits,
        PcmSampleEncoding encoding, string hex)
    {
        var samples = Convert.FromHexString(hex);
        var bytes = PcmWaveFixture.Container(PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format(tag, bits, 2)),
            PcmWaveFixture.Chunk("data", samples));
        using var stream = new PcmWaveTestStream(bytes) { MaximumReadBytes = 1 };
        var info = await PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken);
        Assert.Equal((8000, 2, encoding), (info.SampleRate, info.Channels, info.Encoding));
        Assert.Equal(44, info.DataOffset);
        Assert.Equal(samples.Length, info.DataLength);
        Assert.Equal(2, info.FrameCount);
        Assert.Equal(TimeSpan.FromTicks(2500), info.Duration);
        Assert.Equal(0, stream.Position);
        Assert.Equal(44, stream.BytesRead);
        Assert.Equal(0, stream.DisposeCalls);
        await using var source = await PcmWaveReader.OpenAsync(stream, true, TestContext.Current.CancellationToken);
        var decoded = new float[4];
        Assert.Equal(4, await source.ReadAsync(decoded, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f, 0f, 0.5f, -0.5f }, decoded);
        Assert.Equal(0, await source.ReadAsync(decoded, TestContext.Current.CancellationToken));
    }

    /// <summary>Chunk order, odd padding, extended fact metadata and an embedded start offset do not expose non-sample bytes.</summary>
    [Fact]
    public async Task EmbeddedOddDataAndUnknownChunksPreserveAbsoluteOffsets()
    {
        var body = PcmWaveFixture.Container(PcmWaveFixture.Chunk("JUNK", [9, 8, 7]),
            PcmWaveFixture.Chunk("data", [0, 128, 255]), PcmWaveFixture.Fact(3, 3),
            PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format(bits: 8, rate: 3, length: 18)));
        byte[] prefix = [10, 20, 30, 40, 50];
        byte[] suffix = [1, 2, 3, 4];
        using var stream = new PcmWaveTestStream([.. prefix, .. body, .. suffix]);
        stream.Position = prefix.Length;
        var info = await PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken);
        Assert.Equal(37, info.DataOffset);
        Assert.Equal(3, info.DataLength);
        Assert.Equal(TimeSpan.FromSeconds(1), info.Duration);
        Assert.Equal(prefix.Length, stream.Position);
        await using var source = await PcmWaveReader.OpenAsync(stream, true, TestContext.Current.CancellationToken);
        var samples = new float[8];
        Assert.Equal(3, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(info.DataOffset + info.DataLength, stream.Position);
        Assert.Equal(new[] { -1f, 0f, 127 / 128f }, samples[..3]);
    }

    /// <summary>A multi-gigabyte sparse data range is skipped without reading or allocating its body.</summary>
    [Fact]
    public async Task SparseLargeDataAndUnknownBodyUseOnlyFixedMetadataReads()
    {
        const uint dataLength = 0x80000001;
        const uint unknownLength = 0x40000001;
        var dataEnd = 20L + dataLength + 1;
        var formatOffset = dataEnd + 8 + unknownLength + 1;
        var format = PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format(bits: 8, rate: 1));
        var length = formatOffset + format.Length;
        using var stream = new PcmWaveTestStream(length,
            (0, PcmWaveFixture.Header((uint)(length - 8))), (12, PcmWaveFixture.ChunkHeader("data", dataLength)),
            (dataEnd, PcmWaveFixture.ChunkHeader("JUNK", unknownLength)), (formatOffset, format));
        var info = await PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken);
        Assert.Equal(20, info.DataOffset);
        Assert.Equal(dataLength, info.DataLength);
        Assert.Equal(dataLength, info.FrameCount);
        Assert.Equal(dataLength * TimeSpan.TicksPerSecond, info.Duration.Ticks);
        Assert.Equal(52, stream.BytesRead);
        Assert.InRange(stream.MaximumRequestedBytes, 1, 16);
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Exactly the chunk limit succeeds; one more empty chunk is rejected without unbounded scanning.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task ChunkCountHasAnInclusiveFixedLimit(int excess, bool accepted)
    {
        var chunks = Enumerable.Repeat(PcmWaveFixture.Chunk("JUNK", []), PcmWaveReader.MaximumChunks - 2 + excess)
            .Concat([PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format()), PcmWaveFixture.Chunk("data", [])])
            .ToArray();
        using var stream = new PcmWaveTestStream(PcmWaveFixture.Container(chunks));
        if (accepted)
        {
            var info = await PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken);
            Assert.Equal(0, info.FrameCount);
            Assert.Equal(TimeSpan.Zero, info.Duration);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken).AsTask());
        }

        Assert.Equal(0, stream.Position);
        Assert.InRange(stream.MaximumRequestedBytes, 1, 16);
    }

    /// <summary>Duplicate recognized chunks and inconsistent fact frame counts cannot silently select another data identity.</summary>
    [Theory]
    [InlineData("fmt")]
    [InlineData("data")]
    [InlineData("fact")]
    [InlineData("fact-count")]
    [InlineData("fact-short")]
    [InlineData("missing-fmt")]
    [InlineData("missing-data")]
    public async Task RequiredChunksAreUniqueAndFactMatchesFrames(string invalid)
    {
        var chunks = new List<byte[]>();
        if (invalid != "missing-fmt")
        {
            chunks.Add(PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format()));
        }

        if (invalid != "missing-data")
        {
            chunks.Add(PcmWaveFixture.Chunk("data", [0, 0]));
        }

        chunks.Add(invalid switch
        {
            "fmt" => PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format()),
            "data" => PcmWaveFixture.Chunk("data", []),
            "fact-count" => PcmWaveFixture.Fact(2),
            "fact-short" => PcmWaveFixture.Chunk("fact", [1, 0, 0]),
            _ => PcmWaveFixture.Fact(1)
        });
        if (invalid == "fact")
        {
            chunks.Add(PcmWaveFixture.Fact(1));
        }

        using var stream = new PcmWaveTestStream(PcmWaveFixture.Container(chunks.ToArray()));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, stream.Position);
        Assert.Equal(0, stream.DisposeCalls);
    }

    /// <summary>Unsupported sample tags, widths and extended fmt chunks are explicit adapter requirements.</summary>
    [Theory]
    [InlineData(2, 4, 16)]
    [InlineData(0xFFFE, 16, 40)]
    [InlineData(1, 12, 16)]
    [InlineData(3, 16, 16)]
    [InlineData(1, 16, 20)]
    public async Task UnsupportedRepresentationsAreNotGuessed(ushort tag, ushort bits, int formatLength)
    {
        using var stream = new PcmWaveTestStream(PcmWaveFixture.Container(
            PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format(tag, bits, length: formatLength)),
            PcmWaveFixture.Chunk("data", [])));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Invalid rates, alignment, fmt lengths and incomplete data frames cannot reach the decoder.</summary>
    [Theory]
    [InlineData("zero-rate")]
    [InlineData("large-rate")]
    [InlineData("zero-channels")]
    [InlineData("too-many-channels")]
    [InlineData("block-align")]
    [InlineData("byte-rate")]
    [InlineData("rate-overflow")]
    [InlineData("fmt-short")]
    [InlineData("fmt-seventeen")]
    [InlineData("extension-length")]
    [InlineData("partial-frame")]
    public async Task FormatFieldsMustDescribeCompleteConsistentFrames(string invalid)
    {
        var format = PcmWaveFixture.Format(length: 18);
        switch (invalid)
        {
            case "zero-rate": BinaryPrimitives.WriteUInt32LittleEndian(format.AsSpan(4), 0); break;
            case "large-rate": BinaryPrimitives.WriteUInt32LittleEndian(format.AsSpan(4), uint.MaxValue); break;
            case "zero-channels": BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(2), 0); break;
            case "too-many-channels": BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(2), 33); break;
            case "block-align": BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(12), 3); break;
            case "byte-rate": BinaryPrimitives.WriteUInt32LittleEndian(format.AsSpan(8), 8000); break;
            case "rate-overflow": format = PcmWaveFixture.Format(channels: 32, rate: int.MaxValue); break;
            case "fmt-short": format = format[..15]; break;
            case "fmt-seventeen": format = format[..17]; break;
            case "extension-length": format[16] = 1; break;
        }

        using var stream = new PcmWaveTestStream(PcmWaveFixture.Container(PcmWaveFixture.Chunk("fmt ", format),
            PcmWaveFixture.Chunk("data", invalid == "partial-frame" ? [0] : [])));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            PcmWaveReader.OpenAsync(stream, cancellationToken: TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, stream.Position);
        Assert.Equal(0, stream.DisposeCalls);
    }

    /// <summary>Declared RIFF and chunk bounds include required odd padding and exclude trailing caller bytes.</summary>
    [Theory]
    [InlineData("riff-short")]
    [InlineData("riff-too-small")]
    [InlineData("riff-too-large")]
    [InlineData("partial-header")]
    [InlineData("chunk-overflow")]
    [InlineData("missing-pad")]
    [InlineData("actual-eof")]
    [InlineData("wrong-magic")]
    [InlineData("wrong-form")]
    public async Task MalformedBoundsAndTruncationRestoreTheCallerCursor(string invalid)
    {
        var bytes = PcmWaveFixture.Container(PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format(bits: 8)),
            PcmWaveFixture.Chunk("data", [128]));
        switch (invalid)
        {
            case "riff-short": bytes = bytes[..11]; break;
            case "riff-too-small": BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 3); break;
            case "riff-too-large": BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), uint.MaxValue); break;
            case "partial-header": bytes = PcmWaveFixture.Container(new byte[] { 1, 2, 3 }); break;
            case "chunk-overflow": BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(40), uint.MaxValue); break;
            case "missing-pad":
                bytes = bytes[..^1];
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), (uint)(bytes.Length - 8));
                break;
            case "wrong-magic": bytes[0] = 0; break;
            case "wrong-form": bytes[8] = 0; break;
        }

        using var stream = new PcmWaveTestStream(bytes) { EarlyEofPosition = invalid == "actual-eof" ? 24 : null };
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, stream.Position);
        Assert.Equal(0, stream.DisposeCalls);
    }

    /// <summary>Extended-size and big-endian forms remain explicit unsupported containers.</summary>
    [Theory]
    [InlineData("RF64")]
    [InlineData("BW64")]
    [InlineData("RIFX")]
    public async Task OtherContainerKindsAreRejected(string kind)
    {
        var bytes = PcmWaveFixture.Header(4);
        Encoding.ASCII.GetBytes(kind).CopyTo(bytes, 0);
        using var stream = new PcmWaveTestStream(bytes);
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, stream.Position);
    }

    /// <summary>A near-Int64-limit embedded RIFF extent is validated without overflowing absolute offsets.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbsoluteExtentChecksDoNotOverflow(bool malformed)
    {
        var bytes = PcmWaveFixture.Container(PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format()),
            PcmWaveFixture.Chunk("data", []));
        if (malformed)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), uint.MaxValue);
        }

        var start = long.MaxValue - bytes.Length;
        using var stream = new PcmWaveTestStream(long.MaxValue, (start, bytes));
        stream.Position = start;
        if (malformed)
        {
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken).AsTask());
        }
        else
        {
            Assert.Equal(long.MaxValue,
                (await PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken)).DataOffset);
        }

        Assert.Equal(start, stream.Position);
    }

    /// <summary>
    ///     Cancellation before reading, mid-header and after final data positioning remains cancellation without
    ///     ownership transfer.
    /// </summary>
    [Theory]
    [InlineData("before")]
    [InlineData("read")]
    [InlineData("position")]
    public async Task CancellationRestoresPositionAndLeavesStreamOwnedByCaller(string stage)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new PcmWaveTestStream(PcmWaveFixture.Container(
            PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format()), PcmWaveFixture.Chunk("data", [0, 0])))
        {
            Cancellation = cancellation, CancelOnRead = stage == "read" ? 2 : null,
            CancelOnPosition = stage == "position" ? 44 : null, MaximumReadBytes = 1
        };
        if (stage == "before")
        {
            cancellation.Cancel();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PcmWaveReader.OpenAsync(stream, cancellationToken: cancellation.Token).AsTask());
        Assert.Equal(0, stream.Position);
        Assert.Equal(0, stream.DisposeCalls);
        if (stage == "before")
        {
            Assert.Equal(0, stream.BytesRead);
        }
    }

    /// <summary>Successful opening transfers only explicitly owned streams; failed preconditions never dispose input.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DecoderDisposalHonorsBorrowedAndOwnedStreams(bool leaveOpen)
    {
        using var stream = new PcmWaveTestStream(PcmWaveFixture.Container(
            PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format()), PcmWaveFixture.Chunk("data", [])));
        var source = await PcmWaveReader.OpenAsync(stream, leaveOpen, TestContext.Current.CancellationToken);
        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, await source.ReadAsync(new float[1], TestContext.Current.CancellationToken));
        await source.DisposeAsync();
        await source.DisposeAsync();
        Assert.Equal(leaveOpen ? 0 : 1, stream.DisposeCalls);
    }

    /// <summary>Unusable stream capabilities fail before metadata consumption or disposal.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task RequiredStreamCapabilitiesAreCheckedBeforeReading(bool readable, bool seekable)
    {
        using var stream = new PcmWaveTestStream(PcmWaveFixture.Header(4))
            { SupportsRead = readable, SupportsSeek = seekable };
        await Assert.ThrowsAsync<ArgumentException>(() =>
            PcmWaveReader.OpenAsync(stream, cancellationToken: TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(0, stream.DisposeCalls);
    }

    /// <summary>Maximum supported channel count and integer frame rate remain inclusive when byte rate fits.</summary>
    [Theory]
    [InlineData(32, 8000)]
    [InlineData(1, int.MaxValue)]
    public async Task SupportedMetadataBoundariesRemainInclusive(ushort channels, uint rate)
    {
        using var stream = new PcmWaveTestStream(PcmWaveFixture.Container(
            PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format(bits: 8, channels: channels, rate: rate)),
            PcmWaveFixture.Chunk("data", []), PcmWaveFixture.Fact(0)));
        var info = await PcmWaveReader.ReadAsync(stream, TestContext.Current.CancellationToken);
        Assert.Equal(channels, info.Channels);
        Assert.Equal((int)rate, info.SampleRate);
        Assert.Equal(0, info.FrameCount);
        Assert.Equal(TimeSpan.Zero, info.Duration);
    }
}
