using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies strict single-stream Vorbis metadata admission without treating framing as audio decoding.</summary>
public sealed class OggVorbisContainerReaderTests
{
    private const string LiteralCarrier =
        "4F6767530002000000000000000078563412000000005AB4B2DB011E01766F726269730000000002C05D0000000000000000000000000000B801" +
        "4F67675300000000000000000000785634120100000070B6181802070703766F7262697305766F72626973" +
        "4F676753000480BB0000000000007856341202000000FB9B0534010111";

    /// <summary>A frozen byte carrier establishes literal timing and identity independently of fixture construction.</summary>
    [Fact]
    public void LiteralCarrierHasExactMetadataAndRemainsUnchanged()
    {
        var bytes = Convert.FromHexString(LiteralCarrier);
        var original = bytes.ToArray();

        var info = OggVorbisContainerReader.Read(bytes, cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(24000, info.SampleRate);
        Assert.Equal(2, info.Channels);
        Assert.Equal(48000L, info.SampleFrames);
        Assert.Equal(130L, info.EncodedBytes);
        Assert.Equal(original, bytes);
        Assert.Equal(bytes, OggVorbisContainerFixtures.Join(OggVorbisContainerFixtures.ValidPages()));
    }

    /// <summary>The checksum matches a fixed polynomial test vector and ignores the stored Ogg checksum bytes.</summary>
    [Fact]
    public void ChecksumsMatchIndependentKnownRemaindersWithoutMutatingInput()
    {
        Assert.Equal(0x89a1897fU, OggVorbisContainerReader.ComputePageChecksum("123456789"u8));
        Assert.Equal(0x89a1897fU, OggVorbisContainerFixtures.ReferenceChecksum("123456789"u8));
        var bytes = Convert.FromHexString(LiteralCarrier)[..58];
        bytes.AsSpan(22, 4).Fill(0xff);
        var original = bytes.ToArray();

        Assert.Equal(0xdbb2b45aU, OggVorbisContainerReader.ComputePageChecksum(bytes));
        Assert.Equal(0xdbb2b45aU, OggVorbisContainerFixtures.ReferenceChecksum(bytes));
        Assert.Equal(original, bytes);
    }

    /// <summary>Every allowed captured-header prefix is replayed once while arbitrarily short forward reads preserve metadata.</summary>
    /// <param name="fragment">The maximum successful source read.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4093)]
    public void ForwardOnlyReadsAndAllCapturedPrefixesMatchLiteralCarrier(int fragment)
    {
        var bytes = Convert.FromHexString(LiteralCarrier);
        for (var prefixLength = 0; prefixLength <= 27; prefixLength++)
        {
            using var source = new SourceReadForwardTestStream(bytes, fragment);
            var prefix = new byte[prefixLength];
            source.ReadExactly(prefix);

            var info = OggVorbisContainerReader.Read(source, prefix, bytes.Length,
                TestContext.Current.CancellationToken);

            Assert.NotNull(info);
            Assert.Equal(24000, info.SampleRate);
            Assert.Equal(2, info.Channels);
            Assert.Equal(48000L, info.SampleFrames);
            Assert.Equal(130L, info.EncodedBytes);
            Assert.Equal(bytes.Length, source.BytesRead);
            Assert.InRange(source.MaximumRequest, 1, 65536);
            Assert.False(source.IsDisposed);
        }
    }

    /// <summary>Inspection starts at the borrowed cursor and consumes forward without rewinding or closing it.</summary>
    [Fact]
    public void BorrowedSeekableInputUsesItsCurrentPosition()
    {
        var bytes = OggVorbisContainerFixtures.Join(new byte[17], Convert.FromHexString(LiteralCarrier));
        using var source = new MemoryStream(bytes);
        source.Position = 17;

        var info = OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(130L, info.EncodedBytes);
        Assert.Equal(bytes.Length, source.Position);
        Assert.True(source.CanRead);
    }

    /// <summary>Original strict framing and header failures return null for spans and fragmented borrowed streams.</summary>
    /// <param name="kind">The independent literal rule violation.</param>
    [Theory]
    [InlineData("magic")]
    [InlineData("version")]
    [InlineData("reserved-flags")]
    [InlineData("missing-bos")]
    [InlineData("repeated-bos")]
    [InlineData("initial-continuation")]
    [InlineData("unexpected-continuation")]
    [InlineData("serial")]
    [InlineData("initial-sequence")]
    [InlineData("sequence-gap")]
    [InlineData("sequence-repeat")]
    [InlineData("crc")]
    [InlineData("missing-eos")]
    [InlineData("premature-eos")]
    [InlineData("chained")]
    [InlineData("trailing")]
    [InlineData("truncated-header")]
    [InlineData("truncated-lacing")]
    [InlineData("truncated-payload")]
    [InlineData("negative-granule")]
    [InlineData("decreasing-granule")]
    [InlineData("eos-unknown-granule")]
    [InlineData("zero-final-granule")]
    [InlineData("only-three-packets")]
    [InlineData("unfinished-eos")]
    [InlineData("missing-continuation")]
    [InlineData("continued-identification")]
    [InlineData("identification-type")]
    [InlineData("identification-signature")]
    [InlineData("identification-short")]
    [InlineData("identification-long")]
    [InlineData("identification-version")]
    [InlineData("identification-framing")]
    [InlineData("comment-type")]
    [InlineData("comment-signature")]
    [InlineData("comment-short")]
    [InlineData("setup-type")]
    [InlineData("setup-signature")]
    [InlineData("setup-short")]
    public void MalformedFramingAndVorbisDeclarationsReturnNull(string kind)
    {
        var bytes = OggVorbisContainerFixtures.Malformed(kind);
        using var source = new SourceReadForwardTestStream(bytes, 3);

        Assert.Null(OggVorbisContainerReader.Read(bytes, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Null(OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(source.IsDisposed);
    }

    /// <summary>Identification admission retains the original rate, channel and ordered block-size bounds.</summary>
    /// <param name="rate">The literal sample rate.</param>
    /// <param name="channels">The literal channel count.</param>
    /// <param name="blocks">The literal block exponents.</param>
    /// <param name="admitted">Whether the original container contract admits this declaration.</param>
    [Theory]
    [InlineData(1, 1, 0x66, true)]
    [InlineData(384000, 8, 0xdd, true)]
    [InlineData(44100, 2, 0xb8, true)]
    [InlineData(0, 2, 0xb8, false)]
    [InlineData(-1, 2, 0xb8, false)]
    [InlineData(384001, 2, 0xb8, false)]
    [InlineData(24000, 0, 0xb8, false)]
    [InlineData(24000, 9, 0xb8, false)]
    [InlineData(24000, 2, 0x65, false)]
    [InlineData(24000, 2, 0x68, false)]
    [InlineData(24000, 2, 0xe6, false)]
    public void IdentificationFieldBoundariesRemainExact(int rate, byte channels, byte blocks, bool admitted)
    {
        var pages = OggVorbisContainerFixtures.ValidPages();
        pages[0] = OggVorbisContainerFixtures.Packets(2, 0, 0,
            OggVorbisContainerFixtures.Identification(rate, channels, blocks));
        var bytes = OggVorbisContainerFixtures.Join(pages);
        using var source = new SourceReadForwardTestStream(bytes, 7);
        var spanInfo = OggVorbisContainerReader.Read(bytes, cancellationToken: TestContext.Current.CancellationToken);
        var streamInfo =
            OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken);

        if (admitted)
        {
            Assert.NotNull(spanInfo);
            Assert.NotNull(streamInfo);
            Assert.Equal(rate, spanInfo.SampleRate);
            Assert.Equal(channels, spanInfo.Channels);
            Assert.Equal(48000L, spanInfo.SampleFrames);
            Assert.Equal(rate, streamInfo.SampleRate);
            Assert.Equal(channels, streamInfo.Channels);
        }
        else
        {
            Assert.Null(spanInfo);
            Assert.Null(streamInfo);
        }
    }

    /// <summary>Comment, setup and audio packets may cross pages, including a zero-segment page inside a continued packet.</summary>
    /// <param name="packetIndex">The packet continued across page boundaries.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ContinuationsPreserveHeaderIdentityAndFinalGranule(int packetIndex)
    {
        var packets = new[]
        {
            OggVorbisContainerFixtures.Identification(),
            OggVorbisContainerFixtures.Header(3),
            OggVorbisContainerFixtures.Header(5),
            new byte[] { 0x11 }
        };
        var continued = packetIndex < 3
            ? OggVorbisContainerFixtures.Header((byte)(packetIndex * 2 + 1), 511)
            : new byte[511];
        var first = OggVorbisContainerFixtures.Packets(2, 0, 0, packets[..packetIndex]);
        var middle = OggVorbisContainerFixtures.Page(0, 1, -1, [255], continued[..255]);
        var empty = OggVorbisContainerFixtures.Page(1, 2, -1, [], []);
        var tailPackets = new[] { continued[255..] }.Concat(packets[(packetIndex + 1)..]).ToArray();
        var last = OggVorbisContainerFixtures.Packets(5, 3, 48000, tailPackets);
        var bytes = OggVorbisContainerFixtures.Join(first, middle, empty, last);
        using var source = new SourceReadForwardTestStream(bytes, 1);

        var spanInfo = OggVorbisContainerReader.Read(bytes, cancellationToken: TestContext.Current.CancellationToken);
        var streamInfo =
            OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(spanInfo);
        Assert.NotNull(streamInfo);
        Assert.Equal(48000L, spanInfo.SampleFrames);
        Assert.Equal(bytes.Length, streamInfo.EncodedBytes);
    }

    /// <summary>
    ///     Zero-segment pages, empty later packets and opaque codec contents do not acquire invented decoder
    ///     restrictions.
    /// </summary>
    /// <param name="kind">The valid framing arrangement outside codec-level validation.</param>
    [Theory]
    [InlineData("single-page")]
    [InlineData("zero-first-page")]
    [InlineData("zero-eos-page")]
    [InlineData("empty-audio")]
    [InlineData("opaque-codec")]
    [InlineData("unknown-intermediate-granule")]
    [InlineData("equal-granules")]
    [InlineData("maximum-granule")]
    public void PermittedFramingDoesNotPretendToValidateCodecPackets(string kind)
    {
        var pages = OggVorbisContainerFixtures.ValidPages();
        byte[] bytes;
        switch (kind)
        {
            case "single-page":
                bytes = OggVorbisContainerFixtures.Packets(6, 0, 48000,
                    OggVorbisContainerFixtures.Identification(), OggVorbisContainerFixtures.Header(3),
                    OggVorbisContainerFixtures.Header(5), [0x11]);
                break;
            case "zero-first-page":
                bytes = OggVorbisContainerFixtures.Join(OggVorbisContainerFixtures.Page(2, 0, 0, [], []),
                    OggVorbisContainerFixtures.Packets(4, 1, 48000, OggVorbisContainerFixtures.Identification(),
                        OggVorbisContainerFixtures.Header(3), OggVorbisContainerFixtures.Header(5), [0x11]));
                break;
            case "zero-eos-page":
                pages[2][5] = 0;
                OggVorbisContainerFixtures.Seal(pages[2]);
                bytes = OggVorbisContainerFixtures.Join(OggVorbisContainerFixtures.Join(pages),
                    OggVorbisContainerFixtures.Page(4, 3, 48000, [], []));
                break;
            case "empty-audio":
                pages[2] = OggVorbisContainerFixtures.Packets(4, 2, 48000, Array.Empty<byte>());
                bytes = OggVorbisContainerFixtures.Join(pages);
                break;
            case "opaque-codec":
                pages[1] = OggVorbisContainerFixtures.Packets(0, 1, 0,
                    OggVorbisContainerFixtures.Header(3, 255), OggVorbisContainerFixtures.Header(5, 256));
                pages[2] = OggVorbisContainerFixtures.Packets(4, 2, 48000, [0xff, 0, 0x80, 0x7f]);
                bytes = OggVorbisContainerFixtures.Join(pages);
                break;
            case "unknown-intermediate-granule":
                BinaryPrimitives.WriteInt64LittleEndian(pages[1].AsSpan(6), -1);
                OggVorbisContainerFixtures.Seal(pages[1]);
                bytes = OggVorbisContainerFixtures.Join(pages);
                break;
            case "equal-granules":
                BinaryPrimitives.WriteInt64LittleEndian(pages[1].AsSpan(6), 48000);
                OggVorbisContainerFixtures.Seal(pages[1]);
                bytes = OggVorbisContainerFixtures.Join(pages);
                break;
            case "maximum-granule":
                BinaryPrimitives.WriteInt64LittleEndian(pages[2].AsSpan(6), long.MaxValue);
                OggVorbisContainerFixtures.Seal(pages[2]);
                bytes = OggVorbisContainerFixtures.Join(pages);
                break;
            default: throw new ArgumentException("Unknown permitted Ogg fixture.", nameof(kind));
        }

        using var source = new SourceReadForwardTestStream(bytes, 3);

        var spanInfo = OggVorbisContainerReader.Read(bytes, cancellationToken: TestContext.Current.CancellationToken);
        var streamInfo =
            OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(spanInfo);
        Assert.NotNull(streamInfo);
        Assert.Equal(kind == "maximum-granule" ? long.MaxValue : 48000L, spanInfo.SampleFrames);
        Assert.Equal(spanInfo.SampleFrames, streamInfo.SampleFrames);
        Assert.Equal(bytes.Length, streamInfo.EncodedBytes);
    }

    /// <summary>Empty and partial prefixes never become a complete admitted stream.</summary>
    /// <param name="length">The exact retained carrier prefix length.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(26)]
    [InlineData(27)]
    [InlineData(28)]
    [InlineData(57)]
    [InlineData(129)]
    public void TruncatedCarriersReturnNull(int length)
    {
        var bytes = Convert.FromHexString(LiteralCarrier)[..length];
        using var source = new SourceReadForwardTestStream(bytes, 3);
        Assert.Null(OggVorbisContainerReader.Read(bytes, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Null(OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken));
        Assert.False(source.IsDisposed);
    }

    /// <summary>Every reserved header-type bit is rejected independently even with a valid page checksum.</summary>
    /// <param name="reservedBit">The exact unsupported header-type bit.</param>
    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    [InlineData(128)]
    public void ReservedFlagBitsAreAllRejected(byte reservedBit)
    {
        var pages = OggVorbisContainerFixtures.ValidPages();
        pages[0][5] |= reservedBit;
        OggVorbisContainerFixtures.Seal(pages[0]);
        var bytes = OggVorbisContainerFixtures.Join(pages);
        using var source = new SourceReadForwardTestStream(bytes, 3);

        Assert.Null(OggVorbisContainerReader.Read(bytes, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Null(OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The byte cap counts captured prefix bytes once and permits at most one beyond-cap EOF sentinel byte.</summary>
    /// <param name="maximumBytes">The original complete-input cap.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(26)]
    [InlineData(27)]
    [InlineData(58)]
    [InlineData(129)]
    [InlineData(130)]
    [InlineData(131)]
    public void ByteCapsBoundReadsAndKeepExactEofAdmission(long maximumBytes)
    {
        var bytes = Convert.FromHexString(LiteralCarrier);
        using var source = new SourceReadForwardTestStream(bytes, 7);
        var spanInfo = OggVorbisContainerReader.Read(bytes, maximumBytes, TestContext.Current.CancellationToken);
        var streamInfo = OggVorbisContainerReader.Read(source, maximumBytes, TestContext.Current.CancellationToken);

        Assert.Equal(maximumBytes >= bytes.Length, spanInfo is not null);
        Assert.Equal(maximumBytes >= bytes.Length, streamInfo is not null);
        Assert.InRange(source.BytesRead, 0, (int)Math.Min(bytes.Length, maximumBytes + 1));
        Assert.False(source.IsDisposed);

        using var extra = new SourceReadForwardTestStream(OggVorbisContainerFixtures.Join(bytes, [0xaa]), 1);
        Assert.Null(OggVorbisContainerReader.Read(extra, maximumBytes, TestContext.Current.CancellationToken));
        Assert.InRange(extra.BytesRead, 0, (int)Math.Min(bytes.Length + 1, maximumBytes + 1));
    }

    /// <summary>A caller-supplied prefix consumes the same byte budget as bytes read through the borrowed source.</summary>
    [Fact]
    public void CapturedPrefixesCannotBypassTheCompleteInputLimit()
    {
        var bytes = Convert.FromHexString(LiteralCarrier);
        using var source = new SourceReadForwardTestStream(bytes, 3);
        var prefix = new byte[27];
        source.ReadExactly(prefix);

        Assert.Null(OggVorbisContainerReader.Read(source, prefix, 26, TestContext.Current.CancellationToken));
        Assert.Equal(27, source.BytesRead);
        Assert.False(source.IsDisposed);
    }

    /// <summary>Invalid caller caps and oversized captured prefixes fail before reading borrowed input.</summary>
    [Fact]
    public void CallerContractFailuresDoNotReadOrCloseInput()
    {
        var bytes = Convert.FromHexString(LiteralCarrier);
        using var source = new SourceReadForwardTestStream(bytes);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OggVorbisContainerReader.Read(bytes, -1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OggVorbisContainerReader.Read(source, -1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OggVorbisContainerReader.Read(source, bytes.AsSpan(0, 4), -1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => OggVorbisContainerReader.Read(source, bytes.AsSpan(0, 28),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, source.BytesRead);
        Assert.False(source.IsDisposed);
    }

    /// <summary>The original token is retained for cancellation before work or during fragmented input.</summary>
    /// <param name="duringRead">Whether cancellation begins after the first actual read.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationPropagatesWithoutOwningBorrowedInput(bool duringRead)
    {
        var bytes = Convert.FromHexString(LiteralCarrier);
        using var cancellation = new CancellationTokenSource();
        using var source = new SourceReadForwardTestStream(bytes, 1,
            duringRead ? cancellation.Cancel : null);
        if (!duringRead)
        {
            cancellation.Cancel();
            var spanFailure = Assert.Throws<OperationCanceledException>(() =>
                OggVorbisContainerReader.Read(bytes, cancellationToken: cancellation.Token));
            Assert.Equal(cancellation.Token, spanFailure.CancellationToken);
        }

        var failure = Assert.Throws<OperationCanceledException>(() =>
            OggVorbisContainerReader.Read(source, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(duringRead ? 1 : 0, source.BytesRead);
        Assert.False(source.IsDisposed);
    }

    /// <summary>Original source failures propagate as the same exception rather than masquerading as malformed media.</summary>
    [Fact]
    public void SourceIoFailuresRemainOriginalAndDoNotCloseInput()
    {
        var expected = new IOException("Original fixture read failure.");
        using var source = new SourceReadForwardTestStream(Convert.FromHexString(LiteralCarrier), 3,
            () => throw expected);

        var failure = Assert.Throws<IOException>(() =>
            OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(expected, failure);
        Assert.False(source.IsDisposed);
    }

    /// <summary>Span inspection does not copy a multi-megabyte encoded body and streaming uses bounded working requests.</summary>
    [Fact]
    public void LargeOpaqueBodiesAvoidEncodedLengthHeapCopies()
    {
        var pages = new List<byte[]> { OggVorbisContainerFixtures.ValidPages()[0] };
        pages.Add(OggVorbisContainerFixtures.Packets(0, 1, 0,
            OggVorbisContainerFixtures.Header(3), OggVorbisContainerFixtures.Header(5)));
        for (uint sequence = 2; sequence < 66; sequence++)
        {
            pages.Add(OggVorbisContainerFixtures.Packets(sequence == 65 ? (byte)4 : (byte)0,
                sequence, (sequence - 1) * 48000L, new byte[32768]));
        }

        var bytes = OggVorbisContainerFixtures.Join(pages.ToArray());
        Assert.True(bytes.Length > 2 * 1024 * 1024);
        Assert.NotNull(OggVorbisContainerReader.Read(Convert.FromHexString(LiteralCarrier),
            cancellationToken: TestContext.Current.CancellationToken));
        var before = GC.GetAllocatedBytesForCurrentThread();

        var info = OggVorbisContainerReader.Read(bytes, cancellationToken: TestContext.Current.CancellationToken);

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.NotNull(info);
        Assert.Equal(64 * 48000L, info.SampleFrames);
        Assert.Equal(bytes.Length, info.EncodedBytes);
        Assert.InRange(allocated, 0, 256 * 1024);
        using var source = new SourceReadForwardTestStream(bytes, 4093);
        var streamed = OggVorbisContainerReader.Read(source, cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(streamed);
        Assert.Equal(info.SampleFrames, streamed.SampleFrames);
        Assert.Equal(bytes.Length, source.BytesRead);
        Assert.InRange(source.MaximumRequest, 1, 65536);
        Assert.False(source.IsDisposed);
    }
}
