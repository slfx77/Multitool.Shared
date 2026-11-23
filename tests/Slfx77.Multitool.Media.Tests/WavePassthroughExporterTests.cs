using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies exact ordinary-WAVE admission and single-pass staged copying through independent fixtures.</summary>
public sealed class WavePassthroughExporterTests
{
    /// <summary>Preserves PCM, compressed and extensible format bytes without requiring a decoder.</summary>
    /// <param name="tag">The positive ordinary-WAVE format tag.</param>
    /// <returns>Completion after exact output and borrowed lifetime checks.</returns>
    [Theory]
    [InlineData(1)]
    [InlineData(105)]
    [InlineData(65534)]
    [InlineData(65535)]
    public async Task PositiveFormatTagsPassThroughWithoutDecoding(int tag)
    {
        using var fixture = new WavePassthroughFixture();
        var format = WavePassthroughFixture.Format((ushort)tag);
        BinaryPrimitives.WriteInt32LittleEndian(format.AsSpan(16), -1);
        BinaryPrimitives.WriteUInt16LittleEndian(format.AsSpan(22), 0);
        var bytes = WavePassthroughFixture.Wave(format, [17, 33, 255]);
        using var source = new WavePassthroughTestStream(bytes, 3);

        var result = await WavePassthroughExporter.WriteAsync(source, fixture.Destination, bytes.Length,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(bytes, await File.ReadAllBytesAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(bytes.Length, result.BytesWritten);
        Assert.Null(result.Sha256);
        Assert.Equal(bytes.Length, source.BytesRead);
        Assert.Equal(1, source.EofReads);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Preserves large format extensions, unknown metadata, cue/loop chunks and opaque suffix bytes.</summary>
    /// <returns>Completion after exact output and bounded single-pass source observations.</returns>
    [Fact]
    public async Task LargeMetadataSamplesAndSuffixUseBoundedSinglePassReads()
    {
        using var fixture = new WavePassthroughFixture();
        var before = WavePassthroughFixture.Join(
            WavePassthroughFixture.Chunk("JUNK"u8, WavePassthroughFixture.Pattern(70003)),
            WavePassthroughFixture.Format(105, 65541),
            WavePassthroughFixture.Chunk("cue "u8, WavePassthroughFixture.Pattern(36)));
        var suffix = WavePassthroughFixture.Join(
            WavePassthroughFixture.Chunk("smpl"u8, WavePassthroughFixture.Pattern(60)),
            "truncated trailing chunk"u8.ToArray());
        var bytes = WavePassthroughFixture.Wave(before, WavePassthroughFixture.Pattern(131073), suffix);
        using var source = new WavePassthroughTestStream(bytes, 4093);

        await WavePassthroughExporter.WriteAsync(source, fixture.Destination,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(bytes, await File.ReadAllBytesAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(bytes.Length, source.BytesRead);
        Assert.InRange(source.MaximumRequested, 1, 65536);
        Assert.Equal(1, source.EofReads);
        Assert.Equal(0, source.Disposals);
        Assert.Single(Directory.GetFiles(fixture.DirectoryPath));
    }

    /// <summary>Uses the last format chunk before first data without rejecting an earlier overwritten declaration.</summary>
    /// <param name="lastInvalid">Whether the final declaration has a zero format tag.</param>
    /// <returns>Completion after admission or preserved-output rejection is observed.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LastFormatBeforeFirstDataControlsAdmission(bool lastInvalid)
    {
        using var fixture = new WavePassthroughFixture();
        var before = WavePassthroughFixture.Join(
            WavePassthroughFixture.Format(lastInvalid ? (ushort)1 : (ushort)0),
            WavePassthroughFixture.Format(lastInvalid ? (ushort)0 : (ushort)105));
        var bytes = WavePassthroughFixture.Wave(before, [1, 2]);
        using var source = new WavePassthroughTestStream(bytes, 1);
        if (lastInvalid)
        {
            await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WavePassthroughExporter.WriteAsync(
                source, fixture.Destination, cancellationToken: TestContext.Current.CancellationToken));
            Assert.False(File.Exists(fixture.Destination));
        }
        else
        {
            await WavePassthroughExporter.WriteAsync(source, fixture.Destination,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(bytes,
                await File.ReadAllBytesAsync(fixture.Destination, TestContext.Current.CancellationToken));
        }

        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Stops interpretation after first data and preserves missing data padding and malformed suffix.</summary>
    /// <returns>Completion after the independently constructed suffix is byte-verified.</returns>
    [Fact]
    public async Task FirstDataTerminatesInterpretationAndDoesNotRequireTrailingPadding()
    {
        using var fixture = new WavePassthroughFixture();
        var suffix = WavePassthroughFixture.Join(WavePassthroughFixture.Format(0), [0xFF, 0x31, 0x7A]);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2, 3], suffix);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 39);
        using var source = new WavePassthroughTestStream(bytes, 2);

        await WavePassthroughExporter.WriteAsync(source, fixture.Destination,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(bytes, await File.ReadAllBytesAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(bytes.Length, source.BytesRead);
    }

    /// <summary>Rejects independent malformed headers, metadata, pre-data chunk bounds and first-data extents.</summary>
    /// <param name="kind">The independently authored malformed-container case.</param>
    /// <returns>Completion after the original destination and borrowed source are preserved.</returns>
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
    public async Task MalformedContainersDoNotReplaceExistingDestination(string kind)
    {
        using var fixture = new WavePassthroughFixture();
        await File.WriteAllTextAsync(fixture.Destination, "keep", TestContext.Current.CancellationToken);
        var bytes = WavePassthroughFixture.Invalid(kind);
        using var source = new WavePassthroughTestStream(bytes, 3);
        var callback = false;

        await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WavePassthroughExporter.WriteAsync(
            source, fixture.Destination, bytes.Length, true, () => callback = true,
            TestContext.Current.CancellationToken));

        Assert.Equal("keep", await File.ReadAllTextAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.False(callback);
        Assert.Equal(0, source.Disposals);
        Assert.Single(Directory.GetFiles(fixture.DirectoryPath));
    }

    /// <summary>Reports captured-length changes as transport failures rather than malformed-format failures.</summary>
    /// <param name="delta">The difference between captured and actual total length.</param>
    /// <returns>Completion after the specific source-length failure and preserved destination are verified.</returns>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task CapturedLengthMismatchRemainsANonformatFailure(int delta)
    {
        using var fixture = new WavePassthroughFixture();
        await File.WriteAllTextAsync(fixture.Destination, "keep", TestContext.Current.CancellationToken);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new WavePassthroughTestStream(bytes, 5);
        if (delta > 0)
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => WavePassthroughExporter.WriteAsync(
                source, fixture.Destination, bytes.Length + delta, true,
                cancellationToken: TestContext.Current.CancellationToken));
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => WavePassthroughExporter.WriteAsync(
                source, fixture.Destination, bytes.Length + delta, true,
                cancellationToken: TestContext.Current.CancellationToken));
        }

        Assert.Equal("keep", await File.ReadAllTextAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Disposals);
        Assert.Single(Directory.GetFiles(fixture.DirectoryPath));
    }

    /// <summary>Gives pre-canceled callers their exact token before input validation or staging directories.</summary>
    /// <returns>Completion after cancellation leaves the fixture directory empty.</returns>
    [Fact]
    public async Task PreCancellationPrecedesInputAndFilesystemAdmission()
    {
        using var fixture = new WavePassthroughFixture();
        var token = new CancellationToken(true);

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WavePassthroughExporter.WriteAsync(
            null!, Path.Combine(fixture.DirectoryPath, "not-created", "result.wav"), cancellationToken: token));

        Assert.Equal(token, error.CancellationToken);
        Assert.Empty(Directory.GetFileSystemEntries(fixture.DirectoryPath));
    }

    /// <summary>Cancellation after a fragment preserves both the original output and the borrowed source.</summary>
    /// <returns>Completion after the caller token and temporary cleanup are verified.</returns>
    [Fact]
    public async Task MidReadCancellationPreservesExistingOutputAndCallerToken()
    {
        using var fixture = new WavePassthroughFixture();
        await File.WriteAllTextAsync(fixture.Destination, "keep", TestContext.Current.CancellationToken);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), new byte[20000]);
        using var source = new WavePassthroughTestStream(bytes, 127);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.AfterRead = () =>
        {
            if (source.BytesRead > 44)
            {
                cancellation.Cancel();
            }
        };

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WavePassthroughExporter.WriteAsync(
            source, fixture.Destination, bytes.Length, true, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal("keep", await File.ReadAllTextAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Disposals);
        Assert.Single(Directory.GetFiles(fixture.DirectoryPath));
    }

    /// <summary>A read failure keeps its original exception instance rather than being relabeled as malformed WAVE.</summary>
    /// <returns>Completion after exact failure identity and preserved output are verified.</returns>
    [Fact]
    public async Task OriginalReadFailurePropagatesWithoutRelabelingOrClosingInput()
    {
        using var fixture = new WavePassthroughFixture();
        await File.WriteAllTextAsync(fixture.Destination, "keep", TestContext.Current.CancellationToken);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), new byte[128]);
        var failure = new IOException("Independent synthetic read failure.");
        using var source = new WavePassthroughTestStream(bytes, 7)
        {
            ReadFailure = failure,
            FailureAfterBytes = 44
        };

        var error = await Assert.ThrowsAsync<IOException>(() => WavePassthroughExporter.WriteAsync(
            source, fixture.Destination, overwrite: true, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, error);
        Assert.Equal("keep", await File.ReadAllTextAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Disposals);
        Assert.Single(Directory.GetFiles(fixture.DirectoryPath));
    }

    /// <summary>Allows caller-owned input release only after complete validated suffix drain and before publication.</summary>
    /// <returns>Completion after callback order and exact output are verified.</returns>
    [Fact]
    public async Task FinalCallbackRunsAfterValidatedEofAndMayCloseOwnedInput()
    {
        using var fixture = new WavePassthroughFixture();
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2], [77, 88, 99]);
        using var source = new WavePassthroughTestStream(bytes, 3);
        var calls = 0;

        await WavePassthroughExporter.WriteAsync(source, fixture.Destination, bytes.Length,
            validateBeforePublish: () =>
            {
                Assert.Equal(bytes.Length, source.BytesRead);
                Assert.Equal(1, source.EofReads);
                Assert.False(File.Exists(fixture.Destination));
                calls++;
                source.Dispose();
            }, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, calls);
        Assert.Equal(1, source.Disposals);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(fixture.Destination, TestContext.Current.CancellationToken));
    }

    /// <summary>A final policy failure is preserved and prevents publication of an otherwise valid container.</summary>
    /// <returns>Completion after exact callback failure identity and old-output preservation.</returns>
    [Fact]
    public async Task FinalCallbackFailurePreservesExistingDestination()
    {
        using var fixture = new WavePassthroughFixture();
        await File.WriteAllTextAsync(fixture.Destination, "keep", TestContext.Current.CancellationToken);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new WavePassthroughTestStream(bytes);
        var failure = new IOException("Independent final publication policy failure.");

        var error = await Assert.ThrowsAsync<IOException>(() => WavePassthroughExporter.WriteAsync(
            source, fixture.Destination, overwrite: true, validateBeforePublish: () => throw failure,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, error);
        Assert.Equal("keep", await File.ReadAllTextAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Disposals);
        Assert.Single(Directory.GetFiles(fixture.DirectoryPath));
    }

    /// <summary>Preserves explicit overwrite refusal after a complete staged copy and retains source ownership.</summary>
    /// <returns>Completion after native publication refusal and temporary cleanup.</returns>
    [Fact]
    public async Task PublicationWriteFailurePreservesExistingDestination()
    {
        using var fixture = new WavePassthroughFixture();
        await File.WriteAllTextAsync(fixture.Destination, "keep", TestContext.Current.CancellationToken);
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new WavePassthroughTestStream(bytes);

        await Assert.ThrowsAsync<IOException>(() => WavePassthroughExporter.WriteAsync(
            source, fixture.Destination, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("keep", await File.ReadAllTextAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Disposals);
        Assert.Single(Directory.GetFiles(fixture.DirectoryPath));
    }

    /// <summary>Consumes from the caller's current cursor without querying or rewinding its original prefix.</summary>
    /// <returns>Completion after exact payload output and caller cursor preservation through EOF.</returns>
    [Fact]
    public async Task SeekableSourceStartsAtItsExistingCursor()
    {
        using var fixture = new WavePassthroughFixture();
        var bytes = WavePassthroughFixture.Wave(WavePassthroughFixture.Format(), [1, 2]);
        using var source = new MemoryStream(WavePassthroughFixture.Join([9, 8, 7], bytes)) { Position = 3 };

        await WavePassthroughExporter.WriteAsync(source, fixture.Destination, bytes.Length,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(bytes, await File.ReadAllBytesAsync(fixture.Destination, TestContext.Current.CancellationToken));
        Assert.Equal(bytes.Length + 3, source.Position);
        Assert.True(source.CanRead);
    }
}
