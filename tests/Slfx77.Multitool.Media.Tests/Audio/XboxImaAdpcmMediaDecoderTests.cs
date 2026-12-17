// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies explicit container compatibility and the existing decoded-media ownership contract.</summary>
public sealed class XboxImaAdpcmMediaDecoderTests
{
    /// <summary>Public source admission rejects impossible metadata before taking ownership or moving the cursor.</summary>
    [Theory]
    [InlineData(-1, 72, 120)]
    [InlineData(48, -72, 120)]
    [InlineData(48, 73, 120)]
    [InlineData(48, 72, -1)]
    [InlineData(121, 0, 120)]
    [InlineData(48, 0, 120)]
    public void ImpossibleSourceBoundsKeepStreamBorrowed(long offset, long length, long total)
    {
        using var stream = new MemoryStream(new byte[120], false);
        stream.Position = 7;
        var info = new WaveContainerInfo(0x69, 2, 22050, 24806, 72, 4, (offset, length, total));

        Assert.Throws<InvalidDataException>(() => new XboxImaAdpcmAudioSource(stream, info));

        Assert.True(stream.CanRead);
        Assert.Equal(7L, stream.Position);
    }

    /// <summary>The complete absolute container extent is checked before an overflowing origin can be accepted.</summary>
    [Fact]
    public void OverflowingRiffOriginKeepsStreamBorrowed()
    {
        using var stream = new MemoryStream(new byte[120], false);
        var info = new WaveContainerInfo(0x69, 2, 22050, 24806, 72, 4, (48, 72, 120));
        Assert.Throws<ArgumentOutOfRangeException>(() => new XboxImaAdpcmAudioSource(stream, info, long.MaxValue));
        Assert.True(stream.CanRead);
        Assert.Equal(0L, stream.Position);
    }

    /// <summary>Only explicit Xbox admission accepts an EOF-short payload, retaining both source declarations.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShortDataRetainsDeclarationsAndDroppedTail(bool forwardOnly)
    {
        var payload = new byte[76];
        XboxImaAdpcmFixtures.Block().CopyTo(payload, 0);
        payload.AsSpan(72).Fill(255);
        var bytes = XboxImaAdpcmFixtures.Wave(payload, declaredData: 144, declaredRiffEnd: 192);
        using var strict = new MemoryStream(bytes, false);
        await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WaveContainerReader.ReadAsync(strict,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, strict.Position);
        using Stream stream = forwardOnly ? new XboxImaAdpcmForwardStream(bytes) : new MemoryStream(bytes, false);

        var info = await WaveContainerReader.ReadXboxAdpcmAsync(stream, true, bytes.Length,
            TestContext.Current.CancellationToken);

        Assert.Equal(76L, info.DataLength);
        Assert.Equal(144L, info.DeclaredDataLength);
        Assert.Equal(192L, info.DeclaredRiffLength);
        Assert.Equal(bytes.Length, info.TotalLength);
        Assert.True(info.IsDataTruncated);
        Assert.Equal((ushort)2, info.FormatExtraSize);
        Assert.Equal((ushort)64, info.SamplesPerBlock);
        if (stream is XboxImaAdpcmForwardStream forward)
        {
            Assert.InRange(forward.MaximumRequest, 1, 65536);
        }

        using var sourceStream = new MemoryStream(bytes, false);
        await using var source = new XboxImaAdpcmAudioSource(sourceStream, info, leaveOpen: true);
        Assert.Equal(72L, source.CompleteDataBytes);
        Assert.Equal(4, source.DroppedPartialBlockBytes);
        Assert.Equal(64L, source.FrameCount);
    }

    /// <summary>The compatibility flag cannot excuse complete-data RIFF overflow or unrelated declared suffix loss.</summary>
    [Theory]
    [InlineData(72, 122)]
    [InlineData(144, 194)]
    public async Task CompatibilityRejectsUnrelatedRiffOverflow(int declaredData, int declaredRiffEnd)
    {
        var bytes = XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block(), declaredData: declaredData,
            declaredRiffEnd: declaredRiffEnd);
        using var stream = new MemoryStream(bytes, false);
        await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WaveContainerReader.ReadXboxAdpcmAsync(stream,
            true, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Non-Xbox WAVE is an explicit unsupported codec, even when it has a short data declaration.</summary>
    [Fact]
    public async Task CompatibilityDoesNotClampOtherCodecs()
    {
        var bytes = XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block(), declaredData: 144,
            declaredRiffEnd: 192);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(20), 1);
        using var stream = new MemoryStream(bytes, false);
        await Assert.ThrowsAsync<NotSupportedException>(() => WaveContainerReader.ReadXboxAdpcmAsync(stream,
            true, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Format extension corruption stays an error rather than becoming a shortened data payload.</summary>
    [Fact]
    public async Task CompatibilityKeepsPreDataFramingStrict()
    {
        var bytes = XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block());
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(36), 99);
        using var stream = new MemoryStream(bytes, false);
        await Assert.ThrowsAsync<InvalidWaveContainerException>(() => WaveContainerReader.ReadXboxAdpcmAsync(stream,
            true, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Forward-only cancellation is observed after bounded fragmented reads with the caller's token.</summary>
    [Fact]
    public async Task ContainerCancellationRetainsOriginalToken()
    {
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new XboxImaAdpcmForwardStream(XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block()),
            canceled.Cancel);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            WaveContainerReader.ReadXboxAdpcmAsync(stream, true, cancellationToken: canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
    }

    /// <summary>Arbitrary frame seeks reconstruct exactly one block and preserve channel-specific normalized samples.</summary>
    [Fact]
    public async Task SourceReadsAndSeeksWithoutWholePayloadBuffers()
    {
        var bytes = XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block());
        using var stream = new MemoryStream(bytes, false);
        var info = await WaveContainerReader.ReadXboxAdpcmAsync(stream,
            cancellationToken: TestContext.Current.CancellationToken);
        await using var source = new XboxImaAdpcmAudioSource(stream, info, leaveOpen: true);
        var samples = new float[6];
        Assert.Equal(6, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(1000 / 32768f, samples[0]);
        Assert.Equal(-1000 / 32768f, samples[1]);
        Assert.Equal(3L, source.FramePosition);
        Assert.Equal(11L, await source.SeekAsync(11, TestContext.Current.CancellationToken));
        Assert.Equal(6, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(1022 / 32768f, samples[0]);
        Assert.Equal(-1022 / 32768f, samples[1]);
        await source.SeekAsync(64, TestContext.Current.CancellationToken);
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
    }

    /// <summary>A malformed later block faults reads until an explicit successful seek recovers an earlier block.</summary>
    [Fact]
    public async Task MalformedBlockRetainsAbsoluteIdentityAndSeekRecovery()
    {
        var payload = new byte[144];
        XboxImaAdpcmFixtures.Block().CopyTo(payload, 0);
        XboxImaAdpcmFixtures.Block().CopyTo(payload, 72);
        payload[78] = 89;
        using var stream = new MemoryStream(XboxImaAdpcmFixtures.Wave(payload), false);
        var info = await WaveContainerReader.ReadXboxAdpcmAsync(stream,
            cancellationToken: TestContext.Current.CancellationToken);
        await using var source = new XboxImaAdpcmAudioSource(stream, info, leaveOpen: true);
        var samples = new float[128];
        Assert.Equal(128, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        var failure = await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Contains("block 1, channel 1", failure.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        await source.SeekAsync(0, TestContext.Current.CancellationToken);
        Assert.Equal(128, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
    }

    /// <summary>A canceled read that consumed source bytes does not publish a new frame position and can be sought again.</summary>
    [Fact]
    public async Task CanceledBlockReadNeedsSeekAndRetainsToken()
    {
        using var stream = new XboxImaAdpcmObservedStream(XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block()));
        var info = await WaveContainerReader.ReadXboxAdpcmAsync(stream,
            cancellationToken: TestContext.Current.CancellationToken);
        await using var source = new XboxImaAdpcmAudioSource(stream, info, leaveOpen: true);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        stream.AfterRead = canceled.Cancel;
        var samples = new float[2];

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await source.ReadAsync(samples, canceled.Token));

        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Equal(0L, source.FramePosition);
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        stream.AfterRead = null;
        await source.SeekAsync(0, TestContext.Current.CancellationToken);
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(1000 / 32768f, samples[0]);
    }

    /// <summary>Failed stream disposal closes read admission while leaving the owned prerequisite available for retry.</summary>
    [Fact]
    public async Task SourceRetirementCanRetryFailedClose()
    {
        var stream = new XboxImaAdpcmCloseRetryStream(XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block()));
        var info = await WaveContainerReader.ReadXboxAdpcmAsync(stream,
            cancellationToken: TestContext.Current.CancellationToken);
        var source = new XboxImaAdpcmAudioSource(stream, info);
        await Assert.ThrowsAsync<IOException>(async () => await source.DisposeAsync());
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await source.ReadAsync(new float[2], TestContext.Current.CancellationToken));
        Assert.True(stream.CanRead);
        await source.DisposeAsync();
        await source.DisposeAsync();
        Assert.Equal(2, stream.CloseAttempts);
        Assert.False(stream.CanRead);
    }

    /// <summary>The public provider produces the existing PCM decoder; source name and extension do not decide admission.</summary>
    [Fact]
    public async Task ProviderUsesExistingDecodedMediaContractAndReleasesFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"shared-xbox-adpcm-{Guid.NewGuid():N}.bin");
        try
        {
            await File.WriteAllBytesAsync(path, XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block()),
                TestContext.Current.CancellationToken);
            var provider = new XboxImaAdpcmMediaDecoderProvider();
            var opened = await provider.TryOpenAsync(new MediaDecoderInput(path, "original.pcm"),
                TestContext.Current.CancellationToken);
            await using (var decoder = Assert.IsType<PcmDecodedMediaDecoder>(opened))
            {
                var samples = new float[6];
                var result = await decoder.ReadAudioAsync(samples, TestContext.Current.CancellationToken);
                Assert.Equal(3, result.FrameCount);
                Assert.Equal(1000 / 32768f, samples[0]);
                Assert.Equal(-1000 / 32768f, samples[1]);
                Assert.Null(await decoder.ReadVideoAsync(TestContext.Current.CancellationToken));
            }

            using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Assert.True(exclusive.CanRead);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Provider decline for another WAVE codec is distinct from recognized Xbox geometry corruption.</summary>
    [Fact]
    public async Task ProviderDistinguishesUnsupportedCodecFromCorruptXbox()
    {
        var path = Path.Combine(Path.GetTempPath(), $"shared-xbox-adpcm-{Guid.NewGuid():N}.bin");
        try
        {
            var bytes = XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block());
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(20), 1);
            await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
            var provider = new XboxImaAdpcmMediaDecoderProvider();
            var input = new MediaDecoderInput(path, "sound.wav");
            Assert.Null(await provider.TryOpenAsync(input, TestContext.Current.CancellationToken));
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(20), 0x69);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(38), 65);
            await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidDataException>(async () =>
                await provider.TryOpenAsync(input, TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>The provider requires its explicit short-data option before creating a decoder for the paired overdeclaration.</summary>
    [Fact]
    public async Task ProviderShortDataCompatibilityMustBeExplicit()
    {
        var path = Path.Combine(Path.GetTempPath(), $"shared-xbox-adpcm-{Guid.NewGuid():N}.bin");
        try
        {
            var bytes = XboxImaAdpcmFixtures.Wave(XboxImaAdpcmFixtures.Block(), declaredData: 144,
                declaredRiffEnd: 192);
            await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
            var input = new MediaDecoderInput(path, "short.wav");
            var strict = new XboxImaAdpcmMediaDecoderProvider();
            await Assert.ThrowsAsync<InvalidWaveContainerException>(async () =>
                await strict.TryOpenAsync(input, TestContext.Current.CancellationToken));

            var compatible = new XboxImaAdpcmMediaDecoderProvider(true);
            await using var decoder = await compatible.TryOpenAsync(input, TestContext.Current.CancellationToken);
            Assert.NotNull(decoder);
            var samples = new float[128];
            Assert.Equal(64, (await decoder.ReadAudioAsync(samples, TestContext.Current.CancellationToken)).FrameCount);
            Assert.Equal(0, (await decoder.ReadAudioAsync(samples, TestContext.Current.CancellationToken)).FrameCount);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
