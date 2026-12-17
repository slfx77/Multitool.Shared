using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies independent ASF audio admission, literal timing and bounded borrowed-input inspection.</summary>
public sealed class AsfAudioContainerReaderTests
{
    /// <summary>Admits original audio declarations while video-only ASF remains unsupported.</summary>
    /// <param name="audio">Whether the original media-type GUID declares audio.</param>
    /// <returns>Completion after literal duration, nullable admission and lifetime checks.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AudioAndVideoDeclarationsRemainDistinct(bool audio)
    {
        var bytes = AsfAudioContainerTestStream.Build(
            [AsfAudioContainerTestStream.FileProperties(), AsfAudioContainerTestStream.StreamProperties(audio)]);
        using var source = new AsfAudioContainerTestStream(bytes);

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        if (audio)
        {
            Assert.NotNull(info);
            Assert.Equal(2d, info.DurationSeconds);
            Assert.Equal(bytes.Length, info.TotalLength);
        }
        else
        {
            Assert.Null(info);
        }

        Assert.Equal(0, source.Observations.Cursor);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>Unsigned rates above signed-int range, unknown bit widths and unused average rates remain admitted.</summary>
    /// <returns>Completion after the original non-PCM audio gate is preserved.</returns>
    [Fact]
    public async Task UnsignedAudioFieldsDoNotAcquirePcmRestrictions()
    {
        var stream = AsfAudioContainerTestStream.StreamProperties(sampleRate: uint.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(stream.AsSpan(78), ushort.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(stream.AsSpan(92), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(stream.AsSpan(86), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(stream.AsSpan(72), 0x8081);
        var bytes = AsfAudioContainerTestStream.Build([AsfAudioContainerTestStream.FileProperties(), stream]);
        using var source = new AsfAudioContainerTestStream(bytes);

        Assert.NotNull(await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>A data object above int.MaxValue and an opaque suffix are inspected with headers and one endpoint byte.</summary>
    /// <returns>Completion after sparse sample-body reads and large allocations are excluded.</returns>
    [Fact]
    public async Task SparseLargeDataObjectsUseVerifiedSkips()
    {
        var prefix = AsfAudioContainerTestStream.Build(payloadBytes: 0);
        const long payload = (long)int.MaxValue + 12345;
        const long suffix = 65541;
        var total = prefix.LongLength + payload + suffix;
        BinaryPrimitives.WriteUInt64LittleEndian(prefix.AsSpan(246), 50 + payload);
        using var source = new AsfAudioContainerTestStream(total, (0, prefix), (total - 1, [0x81]));

        var info = await AsfAudioContainerReader.ReadAsync(source, total, TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(2d, info.DurationSeconds);
        Assert.Equal(total, info.TotalLength);
        Assert.Equal(279, source.Observations.BytesRead);
        Assert.InRange(source.Observations.MaximumRequestedBytes, 1, 104);
        Assert.Equal(1, source.Observations.EofReads);
        Assert.Equal(0, source.Observations.Cursor);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>Fragmented forward-only input drains large unknown header bodies, data and opaque suffix bytes.</summary>
    /// <param name="fragment">Maximum actual source fragment size.</param>
    /// <returns>Completion after complete bounded consumption without geometry queries.</returns>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4093)]
    public async Task ForwardOnlySourcesDrainAllAdmittedBytes(int fragment)
    {
        var bytes = AsfAudioContainerTestStream.Build(
        [
            AsfAudioContainerTestStream.UnknownObject(70003), AsfAudioContainerTestStream.FileProperties(),
            AsfAudioContainerTestStream.StreamProperties()
        ], 131073, new byte[65541]);
        using var source = new AsfAudioContainerTestStream(bytes, false, fragment);

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(2d, info.DurationSeconds);
        Assert.Equal(bytes.Length, info.TotalLength);
        Assert.Equal(bytes.Length, source.Observations.BytesRead);
        Assert.InRange(source.Observations.MaximumRequestedBytes, 1, 65536);
        Assert.Equal(0, source.Observations.LengthQueries);
        Assert.Equal(0, source.Observations.PositionQueries);
        Assert.Equal(1, source.Observations.EofReads);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>Independently invalid GUIDs, bounds, audio fields, identities and counts return null in both read modes.</summary>
    /// <param name="kind">The literal original admission field being invalidated.</param>
    /// <returns>Completion after nullable malformed admission and borrowed lifetime checks.</returns>
    [Theory]
    [InlineData("header-guid")]
    [InlineData("header-reserved")]
    [InlineData("header-small")]
    [InlineData("header-large")]
    [InlineData("count-zero")]
    [InlineData("count-underfill")]
    [InlineData("count-excess")]
    [InlineData("object-small")]
    [InlineData("object-large")]
    [InlineData("object-overrun")]
    [InlineData("file-small")]
    [InlineData("missing-file")]
    [InlineData("stream-small")]
    [InlineData("type-overrun")]
    [InlineData("error-overrun")]
    [InlineData("audio-type-small")]
    [InlineData("zero-tag")]
    [InlineData("zero-channels")]
    [InlineData("zero-rate")]
    [InlineData("zero-align")]
    [InlineData("zero-stream")]
    [InlineData("video-only")]
    [InlineData("data-guid")]
    [InlineData("data-small")]
    [InlineData("data-truncated")]
    [InlineData("data-impossible-extent")]
    [InlineData("declared-count-zero")]
    [InlineData("data-count")]
    [InlineData("data-id")]
    [InlineData("data-reserved")]
    public async Task MalformedContainersReturnNullWithoutClosingInputs(string kind)
    {
        var bytes = AsfAudioContainerTestStream.Malformed(kind);
        foreach (var seekable in new[] { false, true })
        {
            using var source = new AsfAudioContainerTestStream(bytes, seekable, 3);
            Assert.Null(await AsfAudioContainerReader.ReadAsync(source,
                cancellationToken: TestContext.Current.CancellationToken));
            if (seekable)
            {
                Assert.Equal(0, source.Observations.Cursor);
            }

            Assert.Equal(0, source.Observations.Disposals);
        }
    }

    /// <summary>Missing headers, object fields and data bodies remain ordinary null-returning malformed input.</summary>
    /// <param name="length">The actual supplied fixture length.</param>
    /// <returns>Completion after truncation is rejected in both read modes.</returns>
    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    [InlineData(100)]
    [InlineData(270)]
    [InlineData(283)]
    public async Task TruncatedOriginalBytesReturnNull(int length)
    {
        var bytes = AsfAudioContainerTestStream.Build()[..length];
        foreach (var seekable in new[] { false, true })
        {
            using var source = new AsfAudioContainerTestStream(bytes, seekable);
            Assert.Null(await AsfAudioContainerReader.ReadAsync(source,
                cancellationToken: TestContext.Current.CancellationToken));
            if (seekable)
            {
                Assert.Equal(0, source.Observations.Cursor);
            }
        }
    }

    /// <summary>A reported Length cannot admit a seekable body whose actual endpoint is missing.</summary>
    /// <param name="captured">Whether the caller also captured the misleading complete length.</param>
    /// <returns>Completion after malformed or captured-length truncation and cursor restoration.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LyingLengthRequiresAnActualFinalByte(bool captured)
    {
        var bytes = AsfAudioContainerTestStream.Build();
        using var source = new AsfAudioContainerTestStream(bytes, actualEof: bytes.Length - 1);
        if (captured)
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => AsfAudioContainerReader.ReadAsync(
                source, bytes.Length, TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Null(await AsfAudioContainerReader.ReadAsync(source,
                cancellationToken: TestContext.Current.CancellationToken));
        }

        Assert.Equal(0, source.Observations.Cursor);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>Declared zero or nonpositive duration is unknown without invalidating the admitted audio container.</summary>
    /// <returns>Completion after unknown timing remains explicitly nullable.</returns>
    [Fact]
    public async Task UnknownDurationDoesNotInvalidateAudio()
    {
        var bytes = AsfAudioContainerTestStream.Build(
            [AsfAudioContainerTestStream.FileProperties(playTicks: 0), AsfAudioContainerTestStream.StreamProperties()]);
        using var source = new AsfAudioContainerTestStream(bytes);

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Null(info.DurationSeconds);
    }

    /// <summary>Later file properties replace identity/count but replace timing only when their computed duration is positive.</summary>
    /// <param name="laterPlay">The later play duration in ticks.</param>
    /// <param name="laterPreroll">The later preroll in milliseconds.</param>
    /// <param name="expected">The independently expected retained or replacement duration.</param>
    /// <returns>Completion after exact multiple-file-properties behavior is verified.</returns>
    [Theory]
    [InlineData(0UL, 1000UL, 2d)]
    [InlineData(70000000UL, 1000UL, 6d)]
    [InlineData(10000000UL, 2000UL, 2d)]
    public async Task MultipleFilePropertiesRetainTheirOriginalTimingSemantics(ulong laterPlay, ulong laterPreroll,
        double expected)
    {
        var bytes = AsfAudioContainerTestStream.Build(
        [
            AsfAudioContainerTestStream.FileProperties(0),
            AsfAudioContainerTestStream.FileProperties(3, laterPlay, laterPreroll, 42),
            AsfAudioContainerTestStream.StreamProperties()
        ]);
        using var source = new AsfAudioContainerTestStream(bytes);

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(expected, info.DurationSeconds);
    }

    /// <summary>The matching data declaration must use the last file identity and packet count rather than an earlier one.</summary>
    /// <param name="identity">Whether the data object is changed to the earlier identity instead of the earlier count.</param>
    /// <returns>Completion after the stale declaration is rejected.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LastFileIdentityAndCountApplyToData(bool identity)
    {
        var first = AsfAudioContainerTestStream.FileProperties();
        var bytes = AsfAudioContainerTestStream.Build(
        [
            first, AsfAudioContainerTestStream.FileProperties(3, identitySeed: 42),
            AsfAudioContainerTestStream.StreamProperties()
        ]);
        const int data = 334;
        if (identity)
        {
            first.AsSpan(24, 16).CopyTo(bytes.AsSpan(data + 24));
        }
        else
        {
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(data + 40), 1);
        }

        using var source = new AsfAudioContainerTestStream(bytes);

        Assert.Null(await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>All-zero identity bytes remain a present identity and matching opaque suffix bytes remain uninterpreted.</summary>
    /// <returns>Completion after the original permissive identity and suffix behavior is retained.</returns>
    [Fact]
    public async Task ZeroIdentityAndMalformedOpaqueSuffixRemainAdmitted()
    {
        var file = AsfAudioContainerTestStream.FileProperties();
        file.AsSpan(24, 16).Clear();
        var bytes = AsfAudioContainerTestStream.Build(
            [file, AsfAudioContainerTestStream.StreamProperties()], suffix: [255, 0, 1, 2, 3]);
        using var source = new AsfAudioContainerTestStream(bytes);

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(bytes.Length, info.TotalLength);
    }

    /// <summary>Embedded ASF origins are restored after both admission and ordinary malformed rejection.</summary>
    /// <param name="malformed">Whether the original header GUID is invalid.</param>
    /// <returns>Completion after exact original positioning and ownership checks.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmbeddedCursorsAreRestored(bool malformed)
    {
        var original = malformed
            ? AsfAudioContainerTestStream.Malformed("header-guid")
            : AsfAudioContainerTestStream.Build();
        var bytes = new byte[original.Length + 3];
        original.CopyTo(bytes, 3);
        using var source = new AsfAudioContainerTestStream(bytes) { Position = 3 };

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(malformed, info == null);
        if (info != null)
        {
            Assert.Equal(original.Length, info.TotalLength);
        }

        Assert.Equal(3, source.Observations.Cursor);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>Pre-cancellation wins before null-source admission with the original token.</summary>
    /// <returns>Completion after exact cancellation identity is verified.</returns>
    [Fact]
    public async Task PreCancellationPrecedesInputAdmission()
    {
        var token = new CancellationToken(true);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AsfAudioContainerReader.ReadAsync(
            null!, cancellationToken: token));
        Assert.Equal(token, error.CancellationToken);
    }

    /// <summary>Cancellation during a verified skip restores the seekable input without closing it.</summary>
    /// <returns>Completion after original-token and cursor checks.</returns>
    [Fact]
    public async Task SeekCancellationRestoresCursorAndInputOwnership()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var source = new AsfAudioContainerTestStream(AsfAudioContainerTestStream.Build());
        source.Observations.AfterPosition = () =>
        {
            if (source.Observations.Cursor > 0)
            {
                cancellation.Cancel();
            }
        };

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AsfAudioContainerReader.ReadAsync(
            source, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, source.Observations.Cursor);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>Forward-only cancellation during body reads or the final EOF read keeps its original token.</summary>
    /// <param name="atEof">Whether the source cancels when returning its final zero-byte read.</param>
    /// <returns>Completion after cancellation, no geometry queries and borrowed lifetime are verified.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForwardCancellationIncludesActualEof(bool atEof)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var bytes = AsfAudioContainerTestStream.Build(payloadBytes: 500, suffix: new byte[100]);
        using var source = new AsfAudioContainerTestStream(bytes, false, 3);
        source.Observations.AfterRead = () =>
        {
            if (atEof ? source.Observations.EofReads > 0 : source.Observations.BytesRead > 280)
            {
                cancellation.Cancel();
            }
        };

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AsfAudioContainerReader.ReadAsync(
            source, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, source.Observations.LengthQueries);
        Assert.Equal(0, source.Observations.PositionQueries);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>
    ///     Geometry changes during headers, skips, final-byte reads or EOF are transport failures rather than admitted
    ///     metadata.
    /// </summary>
    /// <param name="phase">The source operation that changes reported geometry.</param>
    /// <returns>Completion after original-cursor restoration and input-change rejection.</returns>
    [Theory]
    [InlineData("header")]
    [InlineData("position")]
    [InlineData("endpoint")]
    [InlineData("eof")]
    public async Task ChangedGeometryCannotProduceAdmittedMetadata(string phase)
    {
        using var source = new AsfAudioContainerTestStream(AsfAudioContainerTestStream.Build());
        var observations = source.Observations;
        var changed = false;
        observations.AfterRead = () =>
        {
            if (!changed && ((phase == "header" && observations.BytesRead >= 30)
                             || (phase == "endpoint" && observations.BytesRead >= 279)
                             || (phase == "eof" && observations.EofReads > 0)))
            {
                changed = true;
                observations.ReportedLength++;
            }
        };
        observations.AfterPosition = () =>
        {
            if (!changed && phase == "position" && observations.Cursor > 0)
            {
                changed = true;
                observations.ReportedLength--;
            }
        };

        await Assert.ThrowsAsync<IOException>(() => AsfAudioContainerReader.ReadAsync(
            source, cancellationToken: TestContext.Current.CancellationToken));

        Assert.True(changed);
        Assert.Equal(0, observations.Cursor);
        Assert.Equal(0, observations.Disposals);
    }

    /// <summary>Captured-length differences retain their transport classifications for both supported read modes.</summary>
    /// <param name="delta">The captured length minus actual length.</param>
    /// <returns>Completion after the specific length error and borrowed lifetime checks.</returns>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task CapturedLengthMismatchIsNotAMalformedContainer(int delta)
    {
        var bytes = AsfAudioContainerTestStream.Build();
        foreach (var seekable in new[] { false, true })
        {
            using var source = new AsfAudioContainerTestStream(bytes, seekable);
            if (delta > 0)
            {
                await Assert.ThrowsAsync<EndOfStreamException>(() => AsfAudioContainerReader.ReadAsync(
                    source, bytes.Length + delta, TestContext.Current.CancellationToken));
            }
            else
            {
                await Assert.ThrowsAsync<InvalidDataException>(() => AsfAudioContainerReader.ReadAsync(
                    source, bytes.Length + delta, TestContext.Current.CancellationToken));
            }

            if (seekable)
            {
                Assert.Equal(0, source.Observations.Cursor);
            }

            Assert.Equal(0, source.Observations.Disposals);
        }
    }

    /// <summary>Missing Length support uses bounded sequential reads while retaining seekable restoration.</summary>
    /// <returns>Completion after total consumption and original-cursor restoration.</returns>
    [Fact]
    public async Task UnsupportedLengthUsesBoundedDrain()
    {
        var bytes = AsfAudioContainerTestStream.Build(payloadBytes: 70001, suffix: new byte[100]);
        using var source = new AsfAudioContainerTestStream(bytes, fragment: 127, supportsLength: false);

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(bytes.Length, source.Observations.BytesRead);
        Assert.InRange(source.Observations.MaximumRequestedBytes, 1, 65536);
        Assert.Equal(0, source.Observations.Cursor);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>Original source I/O failures are not converted to null or relabeled as malformed containers.</summary>
    /// <param name="seekable">Whether restoration is available.</param>
    /// <returns>Completion after exact failure identity and borrowed ownership checks.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceIoFailuresRetainTheirOriginalIdentity(bool seekable)
    {
        using var source = new AsfAudioContainerTestStream(AsfAudioContainerTestStream.Build(), seekable);
        var failure = new IOException("Independent ASF input failure.");
        source.Observations.AfterRead = () => throw failure;

        var error = await Assert.ThrowsAsync<IOException>(() => AsfAudioContainerReader.ReadAsync(
            source, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, error);
        if (seekable)
        {
            Assert.Equal(0, source.Observations.Cursor);
        }

        Assert.Equal(0, source.Observations.Disposals);
    }
}
