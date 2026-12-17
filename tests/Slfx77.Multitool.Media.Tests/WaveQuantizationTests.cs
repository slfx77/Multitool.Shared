using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks explicit PCM16 compatibility policies and bounded known-length streaming through the shared exporter.</summary>
public sealed class WaveQuantizationTests
{
    /// <summary>The original overload retains its rounded asymmetric endpoints, clipping and nonfinite silence.</summary>
    [Fact]
    public async Task DefaultRetainsRoundedAsymmetricBytes()
    {
        float[] samples =
        [
            -2, -1, -.75f, -.5f, -.25f, 0, .25f, .5f, .75f, 1, 2,
            float.NaN, float.NegativeInfinity, float.PositiveInfinity
        ];
        short[] expected = [-32768, -32768, -24576, -16384, -8192, 0, 8192, 16384, 24575, 32767, 32767, 0, 0, 0];
        await using var defaultSource = new WaveQuantizationTestSource(samples);
        await using var explicitSource = new WaveQuantizationTestSource(samples);
        using var defaultOutput = new MemoryStream();
        using var explicitOutput = new MemoryStream();

        Assert.Equal(samples.Length,
            await WaveExporter.ExportAsync(defaultSource, defaultOutput, TestContext.Current.CancellationToken));
        await WaveExporter.ExportAsync(explicitSource, explicitOutput, Pcm16Quantization.RoundedAsymmetric,
            TestContext.Current.CancellationToken);

        Assert.Equal(defaultOutput.ToArray(), explicitOutput.ToArray());
        Assert.Equal(expected, ReadSamples(defaultOutput.ToArray()));
        Assert.False(defaultSource.Disposed);
        Assert.True(defaultOutput.CanWrite);
    }

    /// <summary>Both streaming entry points retain the renderer's truncation, scale and clipped endpoints.</summary>
    /// <param name="knownLength">Whether the header is declared up front on a forward-only destination.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitTruncationRetainsHistoricalSamples(bool knownLength)
    {
        float[] samples =
        [
            -2, -1, -.75f, -.5f, -.25f, 0, .25f, .5f, .75f, 1, 2,
            float.NegativeInfinity, float.PositiveInfinity
        ];
        short[] expected = [-32768, -32767, -24575, -16383, -8191, 0, 8191, 16383, 24575, 32767, 32767, -32768, 32767];
        await using var source = new WaveQuantizationTestSource(samples);
        using var forwardOnly = new WaveQuantizationTestStream();
        using var seekable = new MemoryStream();
        Stream output = knownLength ? forwardOnly : seekable;

        var frames = knownLength
            ? await WaveExporter.WritePcm16Async(source, output, samples.Length, Pcm16Quantization.Truncate32767,
                TestContext.Current.CancellationToken)
            : await WaveExporter.ExportAsync(source, output, Pcm16Quantization.Truncate32767,
                TestContext.Current.CancellationToken);

        Assert.Equal(samples.Length, frames);
        var bytes = knownLength ? forwardOnly.ToArray() : seekable.ToArray();
        Assert.Equal(expected, ReadSamples(bytes));
        Assert.Equal((uint)(bytes.Length - 8), BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)));
        Assert.Equal((uint)(samples.Length * 2), BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(40)));
    }

    /// <summary>Known-length stereo output requests exactly the declared frames in bounded blocks without an EOF probe.</summary>
    [Fact]
    public async Task KnownLengthForwardOnlyOutputBoundsEveryRead()
    {
        var samples = Enumerable.Range(0, 20008).Select(index => index % 2 == 0 ? 1f : -1f).ToArray();
        await using var source = new WaveQuantizationTestSource(samples, 2);
        using var output = new WaveQuantizationTestStream();

        Assert.Equal(10003, await WaveExporter.WritePcm16Async(source, output, 10003,
            Pcm16Quantization.Truncate32767, TestContext.Current.CancellationToken));

        Assert.Equal([4096, 4096, 1811], source.RequestedFrames);
        var bytes = output.ToArray();
        Assert.Equal(44 + 10003 * 4, bytes.Length);
        Assert.Equal(10003u * 4, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(40)));
        Assert.Equal((short)32767, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(44)));
        Assert.Equal((short)-32767, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(46)));
        Assert.Equal((short)-32767, BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(bytes.Length - 2)));
        Assert.False(source.Disposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>A declared oversized extent is rejected before writing a header or asking the source to render.</summary>
    [Fact]
    public async Task KnownLengthOverflowRejectsBeforeReadingOrWriting()
    {
        await using var source = new WaveQuantizationTestSource([], 2);
        using var output = new WaveQuantizationTestStream();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => WaveExporter.WritePcm16Async(source, output,
            uint.MaxValue, Pcm16Quantization.Truncate32767, TestContext.Current.CancellationToken));

        Assert.Empty(source.RequestedFrames);
        Assert.Empty(output.ToArray());
    }

    /// <summary>A short source cannot turn a declared extent into a successfully exported truncated WAVE.</summary>
    [Fact]
    public async Task KnownLengthPrematureEndRejectsTruncatedPayload()
    {
        await using var source = new WaveQuantizationTestSource([1, -1], 2);
        using var output = new WaveQuantizationTestStream();

        await Assert.ThrowsAsync<EndOfStreamException>(() => WaveExporter.WritePcm16Async(source, output, 2,
            Pcm16Quantization.Truncate32767, TestContext.Current.CancellationToken));

        Assert.Equal([2, 1], source.RequestedFrames);
        Assert.Equal(48, output.ToArray().Length);
        Assert.False(source.Disposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>Cancellation from rendering the first block prevents the exporter from requesting a second block.</summary>
    [Fact]
    public async Task CancellationDuringReadStopsBeforeNextBlock()
    {
        using var cancellation = new CancellationTokenSource();
        await using var source = new WaveQuantizationTestSource(new float[10000], 2)
            { AfterRead = cancellation.Cancel };
        using var output = new WaveQuantizationTestStream();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WaveExporter.WritePcm16Async(source, output, 5000,
            Pcm16Quantization.Truncate32767, cancellation.Token));

        Assert.Equal([4096], source.RequestedFrames);
        Assert.False(source.Disposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>Reads literal little-endian words from the independently asserted standard PCM header boundary.</summary>
    /// <param name="wave">The complete exported fixture WAVE.</param>
    /// <returns>The signed sample words without repeating any quantization expression.</returns>
    private static short[] ReadSamples(byte[] wave)
    {
        var samples = new short[(wave.Length - 44) / 2];
        for (var index = 0; index < samples.Length; index++)
        {
            samples[index] = BinaryPrimitives.ReadInt16LittleEndian(wave.AsSpan(44 + index * 2));
        }

        return samples;
    }
}
