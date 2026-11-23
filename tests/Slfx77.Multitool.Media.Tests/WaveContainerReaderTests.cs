using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies literal ordinary-WAVE metadata, bounded inspection and borrowed cursor lifetime.</summary>
public sealed class WaveContainerReaderTests
{
    /// <summary>Retains compressed fields, signed byte rates and zero bit widths without imposing PCM packing.</summary>
    /// <param name="tag">The original compressed or extensible format tag.</param>
    /// <returns>Completion after literal fields and borrowed lifetime are verified.</returns>
    [Theory]
    [InlineData(105)]
    [InlineData(65534)]
    public async Task LiteralCompressedFieldsAreNotNormalized(int tag)
    {
        var format = WavePassthroughFixture.Format((ushort)tag);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(10), 2);
        BinaryPrimitives.WriteInt32LittleEndian(format.AsSpan(12), 12345);
        BinaryPrimitives.WriteInt32LittleEndian(format.AsSpan(16), -7);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(20), 3);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(22), 0);
        var bytes = WavePassthroughFixture.Wave(format, [4, 5, 6, 7, 8]);
        using var source = new WaveContainerReaderTestStream(bytes);

        var info = await WaveContainerReader.ReadAsync(source, bytes.Length, TestContext.Current.CancellationToken);

        Assert.Equal(tag, info.FormatTag);
        Assert.Equal(2, info.Channels);
        Assert.Equal(12345, info.SampleRate);
        Assert.Equal(-7, info.AvgBytesPerSecond);
        Assert.Equal(3, info.BlockAlign);
        Assert.Equal(0, info.BitsPerSample);
        Assert.Equal(44, info.DataOffset);
        Assert.Equal(5, info.DataLength);
        Assert.Equal(bytes.Length, info.TotalLength);
        Assert.Equal(0, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Inspects a large sparse source using only headers and the actual final byte.</summary>
    /// <returns>Completion after body reads, large buffers and ownership changes are excluded.</returns>
    [Fact]
    public async Task LargeSeekableBodiesAreSkippedWithinVerifiedBounds()
    {
        const uint samples = 512 * 1024 * 1024;
        const long suffix = 70003;
        var total = 44L + samples + suffix;
        var header = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(105), []);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4), (uint)(total - 8));
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(40), samples);
        using var source = new WaveContainerReaderTestStream(total, (0, header), (total - 1, [0xB7]));

        var info = await WaveContainerReader.ReadAsync(source, total, TestContext.Current.CancellationToken);

        Assert.Equal(44, info.DataOffset);
        Assert.Equal(samples, info.DataLength);
        Assert.Equal(total, info.TotalLength);
        Assert.Equal(45, source.BytesRead);
        Assert.InRange(source.MaximumRequestedBytes, 1, 16);
        Assert.Equal(1, source.EofReads);
        Assert.Equal(0, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Drains fragmented forward-only metadata, samples and suffix without Length or Position queries.</summary>
    /// <param name="fragment">The independent source's maximum actual read size.</param>
    /// <returns>Completion after literal extents and bounded whole-source consumption are verified.</returns>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4093)]
    public async Task ForwardOnlyInputDrainsEverySuffixByte(int fragment)
    {
        var before = WavePassthroughFixture.Join(
            WavePassthroughFixture.Chunk("JUNK"u8, WavePassthroughFixture.Pattern(70003)),
            WavePassthroughFixture.Format());
        var suffix = WavePassthroughFixture.Join(WavePassthroughFixture.Chunk("smpl"u8, new byte[60]), [255, 1, 9]);
        var bytes = WavePassthroughFixture.Wave(before, WavePassthroughFixture.Pattern(131073), suffix);
        using var source = new WaveContainerReaderTestStream(bytes)
            { SupportsSeek = false, MaximumReadBytes = fragment };

        var info = await WaveContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(70056, info.DataOffset);
        Assert.Equal(131073, info.DataLength);
        Assert.Equal(bytes.Length, info.TotalLength);
        Assert.Equal(bytes.Length, source.BytesRead);
        Assert.InRange(source.MaximumRequestedBytes, 1, 65536);
        Assert.Equal(0, source.LengthQueries);
        Assert.Equal(0, source.PositionQueries);
        Assert.Equal(1, source.EofReads);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>The last format declaration controls admission, including an invalid declaration replacing a valid one.</summary>
    /// <param name="invalidLast">Whether the final format tag is zero.</param>
    /// <returns>Completion after admission or format rejection and cursor restoration.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LastPreDataFormatControlsMetadata(bool invalidLast)
    {
        var formats = WavePassthroughFixture.Join(
            WavePassthroughFixture.Format(invalidLast ? (ushort)1 : (ushort)0),
            WavePassthroughFixture.Format(invalidLast ? (ushort)0 : (ushort)105));
        var bytes = WavePassthroughFixture.Wave(formats, [1, 2]);
        using var source = new WaveContainerReaderTestStream(bytes) { MaximumReadBytes = 1 };
        if (invalidLast)
        {
            await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WaveContainerReader.ReadAsync(
                source, cancellationToken: TestContext.Current.CancellationToken));
        }
        else
        {
            var info = await WaveContainerReader.ReadAsync(source,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(105, info.FormatTag);
            Assert.Equal(68, info.DataOffset);
        }

        Assert.Equal(0, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Both bounded inspection modes reject the independently authored ordinary-WAVE framing violations.</summary>
    /// <param name="kind">The independent malformed fixture identifier.</param>
    /// <returns>Completion after malformed classification and borrowed lifetime checks.</returns>
    [Theory]
    [InlineData("header")]
    [InlineData("no-format")]
    [InlineData("short-format")]
    [InlineData("missing-format-padding")]
    [InlineData("incomplete-unknown")]
    [InlineData("empty-data")]
    [InlineData("zero-tag")]
    [InlineData("zero-channels")]
    [InlineData("negative-rate")]
    [InlineData("zero-alignment")]
    [InlineData("short-data")]
    [InlineData("riff-before-data")]
    [InlineData("riff-after-eof")]
    public async Task MalformedFixturesAreRejectedInBothInspectionModes(string kind)
    {
        var bytes = WavePassthroughFixture.Invalid(kind);
        foreach (var seekable in new[] { false, true })
        {
            using var source = new WaveContainerReaderTestStream(bytes)
                { SupportsSeek = seekable, MaximumReadBytes = 3 };
            await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WaveContainerReader.ReadAsync(
                source, cancellationToken: TestContext.Current.CancellationToken));
            if (seekable)
            {
                Assert.Equal(0, source.Cursor);
            }

            Assert.Equal(0, source.Disposals);
        }
    }

    /// <summary>Ignores malformed post-data declarations and missing post-data padding while preserving actual total size.</summary>
    /// <returns>Completion after the first data extent remains authoritative.</returns>
    [Fact]
    public async Task FirstDataEndsInterpretationBeforeOpaqueSuffix()
    {
        var suffix = WavePassthroughFixture.Join(WavePassthroughFixture.Format(0), [255, 49, 122]);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2, 3], suffix);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 39);
        using var source = new WaveContainerReaderTestStream(bytes);

        var info = await WaveContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, info.FormatTag);
        Assert.Equal(3, info.DataLength);
        Assert.Equal(bytes.Length, info.TotalLength);
        Assert.Equal(0, source.Cursor);
    }

    /// <summary>Offsets are relative to the RIFF origin and the borrowed embedded-container cursor is restored.</summary>
    /// <returns>Completion after exact relative extent and original cursor checks.</returns>
    [Fact]
    public async Task EmbeddedOriginIsRestoredAfterSuccess()
    {
        var wave = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new WaveContainerReaderTestStream(WavePassthroughFixture.Join([9, 8, 7], wave))
            { Position = 3 };

        var info = await WaveContainerReader.ReadAsync(source, wave.Length, TestContext.Current.CancellationToken);

        Assert.Equal(44, info.DataOffset);
        Assert.Equal(wave.Length, info.TotalLength);
        Assert.Equal(3, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Malformed embedded headers restore the caller's nonzero cursor without closing the source.</summary>
    /// <returns>Completion after malformed rejection and exact cursor restoration.</returns>
    [Fact]
    public async Task EmbeddedOriginIsRestoredAfterMalformedHeader()
    {
        var wave = WavePassthroughFixture.Invalid("header");
        using var source = new WaveContainerReaderTestStream(WavePassthroughFixture.Join([9, 8], wave))
            { Position = 2 };

        await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WaveContainerReader.ReadAsync(
            source, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(2, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Pre-cancellation takes priority over input admission and retains the original token.</summary>
    /// <returns>Completion after exact cancellation identity is verified.</returns>
    [Fact]
    public async Task PreCancellationPrecedesInputAdmission()
    {
        var token = new CancellationToken(true);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WaveContainerReader.ReadAsync(
            null!, cancellationToken: token));
        Assert.Equal(token, error.CancellationToken);
    }

    /// <summary>Cancellation during a verified skip restores the seekable input and never disposes it.</summary>
    /// <returns>Completion after the original token and restored cursor are observed.</returns>
    [Fact]
    public async Task SeekCancellationRestoresOriginalCursor()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new WaveContainerReaderTestStream(bytes);
        source.AfterPosition = () =>
        {
            if (source.Cursor >= 44)
            {
                cancellation.Cancel();
            }
        };

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WaveContainerReader.ReadAsync(
            source, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Forward-only cancellation interrupts bounded reads or EOF without querying geometry or closing input.</summary>
    /// <param name="atEof">Whether cancellation is requested by the source's final zero-byte read.</param>
    /// <returns>Completion after original-token and borrowed-input checks.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForwardCancellationRetainsInputAndToken(bool atEof)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), new byte[200]);
        using var source = new WaveContainerReaderTestStream(bytes) { SupportsSeek = false, MaximumReadBytes = 5 };
        source.AfterRead = () =>
        {
            if (atEof ? source.EofReads > 0 : source.BytesRead > 44)
            {
                cancellation.Cancel();
            }
        };

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WaveContainerReader.ReadAsync(
            source, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, source.LengthQueries);
        Assert.Equal(0, source.PositionQueries);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Length changes before skipping, after positioning, after endpoint reading and at EOF are rejected.</summary>
    /// <param name="phase">The observed operation at which geometry changes.</param>
    /// <returns>Completion after external input-change rejection and cursor restoration.</returns>
    [Theory]
    [InlineData("header")]
    [InlineData("position")]
    [InlineData("endpoint")]
    [InlineData("eof")]
    public async Task ChangingSeekableLengthNeverProducesMetadata(string phase)
    {
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2], [3, 4]);
        using var source = new WaveContainerReaderTestStream(bytes);
        var changed = false;
        source.AfterRead = () =>
        {
            if (!changed && ((phase == "header" && source.BytesRead >= 12)
                             || (phase == "endpoint" && source.BytesRead >= 45)
                             || (phase == "eof" && source.EofReads > 0)))
            {
                changed = true;
                source.ReportedLength++;
            }
        };
        source.AfterPosition = () =>
        {
            if (!changed && phase == "position" && source.Cursor >= 44)
            {
                changed = true;
                source.ReportedLength--;
            }
        };

        await Assert.ThrowsAsync<IOException>(() => WaveContainerReader.ReadAsync(
            source, cancellationToken: TestContext.Current.CancellationToken));

        Assert.True(changed);
        Assert.Equal(0, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>A reported endpoint must supply its actual final byte rather than merely allowing a seek beyond EOF.</summary>
    /// <param name="captureLength">Whether the caller also captured the misleading length.</param>
    /// <returns>Completion after malformed or expected-length truncation and cursor restoration.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingActualEndpointCannotBeAdmitted(bool captureLength)
    {
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new WaveContainerReaderTestStream(bytes) { ActualEof = bytes.Length - 1 };
        if (captureLength)
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => WaveContainerReader.ReadAsync(
                source, bytes.Length, TestContext.Current.CancellationToken));
        }
        else
        {
            await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WaveContainerReader.ReadAsync(
                source, cancellationToken: TestContext.Current.CancellationToken));
        }

        Assert.Equal(0, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Captured-length differences stay nonformat failures for the seekable optimization.</summary>
    /// <param name="delta">The captured total minus the actual total.</param>
    /// <returns>Completion after the specific transport classification and cursor restoration.</returns>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task CapturedLengthMismatchRemainsNonformat(int delta)
    {
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new WaveContainerReaderTestStream(bytes);
        if (delta > 0)
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => WaveContainerReader.ReadAsync(
                source, bytes.Length + delta, TestContext.Current.CancellationToken));
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => WaveContainerReader.ReadAsync(
                source, bytes.Length + delta, TestContext.Current.CancellationToken));
        }

        Assert.Equal(0, source.Cursor);
    }

    /// <summary>Seekable input with unsupported Length drains in bounded buffers and still restores its original cursor.</summary>
    /// <returns>Completion after complete consumption without whole-source allocation.</returns>
    [Fact]
    public async Task UnsupportedSeekableLengthFallsBackToBoundedDrain()
    {
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), new byte[70001], [1, 2, 3]);
        using var source = new WaveContainerReaderTestStream(bytes) { SupportsLength = false, MaximumReadBytes = 127 };

        var info = await WaveContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(bytes.Length, info.TotalLength);
        Assert.Equal(bytes.Length, source.BytesRead);
        Assert.InRange(source.MaximumRequestedBytes, 1, 65536);
        Assert.Equal(0, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Transport exceptions keep their exact identity while the seekable input is restored.</summary>
    /// <returns>Completion after exact failure identity, restoration and ownership are verified.</returns>
    [Fact]
    public async Task OriginalReadFailureIsNotRelabeled()
    {
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new WaveContainerReaderTestStream(bytes);
        var failure = new IOException("Independent metadata read failure.");
        source.AfterRead = () => throw failure;

        var error = await Assert.ThrowsAsync<IOException>(() => WaveContainerReader.ReadAsync(
            source, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, error);
        Assert.Equal(0, source.Cursor);
        Assert.Equal(0, source.Disposals);
    }
}
