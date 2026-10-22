// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies original ASF base fields without another header walk or tighter codec admission.</summary>
public sealed class AsfAudioStreamFormatTests
{
    /// <summary>Unsigned and unknown non-PCM fields survive both inspection paths with unchanged read bounds.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OriginalUnsignedFieldsAreCapturedWithoutExtraReads(bool seekable)
    {
        var declaration = AsfAudioContainerTestStream.StreamProperties(sampleRate: uint.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(declaration.AsSpan(72), 0x8081);
        BinaryPrimitives.WriteUInt16LittleEndian(declaration.AsSpan(78), ushort.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(declaration.AsSpan(80), ushort.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(declaration.AsSpan(86), uint.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(declaration.AsSpan(90), ushort.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(declaration.AsSpan(92), 0);
        var bytes = AsfAudioContainerTestStream.Build([AsfAudioContainerTestStream.FileProperties(), declaration]);
        using var source = new AsfAudioContainerTestStream(bytes, seekable: seekable, fragment: 3);

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(new AsfAudioStreamFormat(0x8081, ushort.MaxValue, ushort.MaxValue,
            uint.MaxValue, uint.MaxValue, ushort.MaxValue, 0), info.FirstAudioStream);
        Assert.Equal((byte)1, info.FirstAudioStream.StreamNumber);
        Assert.Equal(2d, info.DurationSeconds);
        Assert.Equal(bytes.Length, info.TotalLength);
        Assert.Equal(seekable ? 279L : bytes.LongLength, source.Observations.BytesRead);
        Assert.Equal(seekable ? 0L : bytes.LongLength, source.Observations.Cursor);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>The first audio declaration survives later audio, duplicate numbers and reused metadata buffers.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HeaderOrderAndDuplicateStreamIdentityArePreserved(bool seekable)
    {
        var first = AsfAudioContainerTestStream.StreamProperties(sampleRate: 44100);
        BinaryPrimitives.WriteUInt16LittleEndian(first.AsSpan(72), 0x8009);
        BinaryPrimitives.WriteUInt16LittleEndian(first.AsSpan(78), 0x0161);
        BinaryPrimitives.WriteUInt16LittleEndian(first.AsSpan(80), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(first.AsSpan(86), 12000);
        BinaryPrimitives.WriteUInt16LittleEndian(first.AsSpan(90), 4096);
        BinaryPrimitives.WriteUInt16LittleEndian(first.AsSpan(92), 16);
        var later = AsfAudioContainerTestStream.StreamProperties(sampleRate: 22050);
        BinaryPrimitives.WriteUInt16LittleEndian(later.AsSpan(72), 9);
        BinaryPrimitives.WriteUInt16LittleEndian(later.AsSpan(78), 0x0160);
        var bytes = AsfAudioContainerTestStream.Build([
            AsfAudioContainerTestStream.FileProperties(),
            AsfAudioContainerTestStream.StreamProperties(audio: false), first, later,
            AsfAudioContainerTestStream.FileProperties()]);
        using var source = new AsfAudioContainerTestStream(bytes, seekable: seekable, fragment: 3);

        var info = await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(new AsfAudioStreamFormat(0x8009, 0x0161, 2, 44100, 12000, 4096, 16), info.FirstAudioStream);
        Assert.Equal((byte)9, info.FirstAudioStream.StreamNumber);
        Assert.Equal(seekable ? 0L : bytes.LongLength, source.Observations.Cursor);
        Assert.Equal(0, source.Observations.Disposals);
    }

    /// <summary>Capturing an earlier format does not skip validation of a later malformed audio declaration.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LaterMalformedAudioStillRejectsTheContainer(bool seekable)
    {
        var bytes = AsfAudioContainerTestStream.Build([
            AsfAudioContainerTestStream.FileProperties(), AsfAudioContainerTestStream.StreamProperties(),
            AsfAudioContainerTestStream.StreamProperties(sampleRate: 0)]);
        using var source = new AsfAudioContainerTestStream(bytes, seekable: seekable, fragment: 3);

        Assert.Null(await AsfAudioContainerReader.ReadAsync(source,
            cancellationToken: TestContext.Current.CancellationToken));

        if (seekable)
        {
            Assert.Equal(0, source.Observations.Cursor);
        }
        Assert.Equal(0, source.Observations.Disposals);
    }
}
