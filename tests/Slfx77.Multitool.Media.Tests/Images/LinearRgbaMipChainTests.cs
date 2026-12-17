using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Checks bounded high-precision conversion, linear area filtering and borrowed source lifetime.</summary>
public sealed class LinearRgbaMipChainTests
{
    private static readonly float[] HalfChannels = [0.5f, 0.5f, 0.5f, 0.5f];
    private static readonly float[] MixedVectorChannels = [0.75f, 0.75f, 0.5f, 1f];

    /// <summary>Adjacent 16-bit values sharing one high byte remain distinct for both color and data interpretations.</summary>
    /// <param name="srgb">Whether the input RGB channels use the sRGB transfer function.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LowSourceBitsRemainDistinct(bool srgb)
    {
        byte[] input = [0x00, 0x12, 0x01, 0x12, 0x00, 0x00, 0xff, 0xff];
        var image = LinearRgbaMipChain.FromRgba16(1, 1, input, srgb, 16, TestContext.Current.CancellationToken);
        var values = Channels(image);
        Assert.True(values[1] > values[0]);
        Assert.Equal(0f, values[2]);
        Assert.Equal(1f, values[3]);
        if (!srgb)
        {
            Assert.Equal((float)(0x1200 / 65535.0), values[0]);
            Assert.Equal((float)(0x1201 / 65535.0), values[1]);
        }

        Assert.Equal(new byte[] { 0, 0, 0x80, 0x3f }, image.Pixels.Span.Slice(12, 4).ToArray());
    }

    /// <summary>
    ///     All 65,536 unsigned channel values remain ordered and distinct after conversion to either float32
    ///     interpretation.
    /// </summary>
    /// <param name="srgb">Whether RGB is interpreted as color.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntireSixteenBitChannelRangeRetainsItsOrdering(bool srgb)
    {
        var input = new byte[65536 * 8];
        for (var value = 0; value < 65536; value++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(input.AsSpan(value * 8, 2), (ushort)value);
        }

        var image = LinearRgbaMipChain.FromRgba16(65536, 1, input, srgb, 65536 * 16,
            TestContext.Current.CancellationToken);
        var pixels = image.Pixels.Span;
        var previous = BinaryPrimitives.ReadSingleLittleEndian(pixels[..4]);
        Assert.Equal(0f, previous);
        for (var value = 1; value < 65536; value++)
        {
            var current = BinaryPrimitives.ReadSingleLittleEndian(pixels.Slice(value * 16, 4));
            Assert.True(current > previous);
            previous = current;
        }

        Assert.Equal(1f, previous);
    }

    /// <summary>The little-endian input order and independent alpha interpretation survive sRGB decoding.</summary>
    [Fact]
    public void SixteenBitColorDecodingLeavesAlphaLinear()
    {
        byte[] input = [0x00, 0x80, 0xff, 0xff, 0x00, 0x00, 0x01, 0x12];
        var image = LinearRgbaMipChain.FromRgba16(1, 1, input, true, 16, TestContext.Current.CancellationToken);
        var values = Channels(image);
        Assert.InRange(values[0], 0.214048f, 0.214049f);
        Assert.Equal(1f, values[1]);
        Assert.Equal(0f, values[2]);
        Assert.Equal((float)(0x1201 / 65535.0), values[3]);
    }

    /// <summary>RGBA8 conversion uses the same color rules, retains exact endpoints and owns its output independently.</summary>
    [Fact]
    public void EightBitConversionHasIndependentColorAndAlphaChannels()
    {
        byte[] input = [128, 255, 0, 128];
        var color = LinearRgbaMipChain.FromRgba8(1, 1, input, true, 16, TestContext.Current.CancellationToken);
        var data = LinearRgbaMipChain.FromRgba8(1, 1, input, false, 16, TestContext.Current.CancellationToken);
        input.AsSpan().Clear();
        var values = Channels(color);
        Assert.InRange(values[0], 0.2158604f, 0.2158606f);
        Assert.Equal(1f, values[1]);
        Assert.Equal(0f, values[2]);
        Assert.Equal((float)(128 / 255.0), values[3]);
        Assert.Equal(values[3], Channels(data)[0]);
    }

    /// <summary>Linear mips keep transparent RGB independent instead of premultiplying or alpha-weighting the colors.</summary>
    [Fact]
    public void FilteringDoesNotAssociateAlphaOrEncodeLinearResults()
    {
        var source = LinearRgbaMipChain.FromRgba8(2, 1,
            new byte[] { 255, 0, 0, 0, 0, 0, 255, 255 }, true, 32, TestContext.Current.CancellationToken);
        var levels = LinearRgbaMipChain.Create(source, 16, TestContext.Current.CancellationToken);
        var expected = new[] { 0.5f, 0f, 0.5f, 0.5f };
        Assert.Equal(expected, Channels(levels[1]));
    }

    /// <summary>Data filtering leaves stored vector components at their weighted mean rather than normalizing the vector.</summary>
    [Fact]
    public void FilteringDoesNotRenormalizeDataVectors()
    {
        var source = LinearImage(2, 1, [1f, 0.5f, 0.5f, 1f, 0.5f, 1f, 0.5f, 1f]);
        var levels = LinearRgbaMipChain.Create(source, 16, TestContext.Current.CancellationToken);
        Assert.Equal(MixedVectorChannels, Channels(levels[1]));
    }

    /// <summary>Fractional destination footprints divide the middle pixel equally and retain both odd edges.</summary>
    [Fact]
    public void OddFootprintsSplitTheMiddlePixel()
    {
        var pixels = new float[5 * 4];
        pixels.AsSpan(2 * 4, 4).Fill(1f);
        var levels = LinearRgbaMipChain.Create(LinearImage(5, 1, pixels), 48, TestContext.Current.CancellationToken);
        Assert.Equal(Enumerable.Repeat(0.2f, 8), Channels(levels[1]));
        Assert.Equal(Enumerable.Repeat(0.2f, 4), Channels(levels[2]));
    }

    /// <summary>The last row and column of an odd-sized image each contribute their area, with one shared corner.</summary>
    [Fact]
    public void OddEdgesContributeTheirCompleteArea()
    {
        var pixels = new float[3 * 3 * 4];
        for (var y = 0; y < 3; y++)
        for (var x = 0; x < 3; x++)
        {
            if (x == 2 || y == 2)
            {
                pixels.AsSpan((y * 3 + x) * 4, 4).Fill(1f);
            }
        }

        var levels = LinearRgbaMipChain.Create(LinearImage(3, 3, pixels), 16, TestContext.Current.CancellationToken);
        Assert.Equal(Enumerable.Repeat((float)(5.0 / 9), 4), Channels(levels[1]));
    }

    /// <summary>Full-chain budgeting counts 16 bytes per pixel through the final one-pixel level.</summary>
    /// <param name="width">The base width.</param>
    /// <param name="height">The base height.</param>
    /// <param name="bytes">The exact additional byte budget.</param>
    /// <param name="count">The complete number of levels including the borrowed base.</param>
    [Theory]
    [InlineData(1, 1, 0, 1)]
    [InlineData(3, 3, 16, 2)]
    [InlineData(8, 4, 176, 4)]
    [InlineData(9, 1, 112, 4)]
    [InlineData(1, 9, 112, 4)]
    public void ExactBudgetAdmitsTheWholeChain(int width, int height, long bytes, int count)
    {
        var source = new LinearRgbaImage(width, height, new byte[width * height * 16]);
        Assert.Equal(bytes, LinearRgbaMipChain.GetAdditionalByteCount(width, height));
        var levels = LinearRgbaMipChain.Create(source, bytes, TestContext.Current.CancellationToken);
        Assert.Same(source, levels[0]);
        Assert.Equal(count, levels.Count);
        Assert.Equal(1, levels[^1].Width);
        Assert.Equal(1, levels[^1].Height);
        Assert.Equal(bytes, levels.Skip(1).Sum(static level => (long)level.Pixels.Length));
        Assert.True(Assert.IsAssignableFrom<IList<LinearRgbaImage>>(levels).IsReadOnly);
    }

    /// <summary>
    ///     Budget rejection precedes source access, and an unchanged one-pixel base needs neither reads nor pixel
    ///     allocations.
    /// </summary>
    [Fact]
    public void BudgetPreflightAndSinglePixelRetainBorrowedOwnership()
    {
        using var memory = new RgbaMipChainTestMemory(new byte[32]);
        var source = new LinearRgbaImage(2, 1, memory.Memory);
        var single = new LinearRgbaImage(1, 1, memory.Memory[..16]);
        var reads = memory.ReadCount;
        memory.WhenRead = () => throw new InvalidDataException("Pixels must not be read before admission.");
        Assert.Throws<InvalidOperationException>(() =>
            LinearRgbaMipChain.Create(source, 15, TestContext.Current.CancellationToken));
        Assert.Same(single, Assert.Single(LinearRgbaMipChain.Create(single, 0, TestContext.Current.CancellationToken)));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
    }

    /// <summary>Cancellation before and during memory acquisition returns no chain and does not release the producer's memory.</summary>
    [Fact]
    public void CancellationPreservesSourceOwnership()
    {
        using var memory = new RgbaMipChainTestMemory(new byte[32]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var source = new LinearRgbaImage(2, 1, memory.Memory);
        var reads = memory.ReadCount;
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => LinearRgbaMipChain.Create(source, 16, canceled));
        Assert.Equal(reads, memory.ReadCount);
        memory.WhenRead = cancellation.Cancel;
        var error = Assert.Throws<OperationCanceledException>(() =>
            LinearRgbaMipChain.Create(source, 16, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(reads + 1, memory.ReadCount);
        Assert.False(memory.IsDisposed);
    }

    /// <summary>Generated levels own their data and never modify or alias the borrowed base.</summary>
    [Fact]
    public void FilteredLevelsOwnTheirPixelMemory()
    {
        var bytes = LinearImage(2, 1, [0f, 0f, 0f, 0f, 1f, 1f, 1f, 1f]).Pixels.ToArray();
        var original = bytes.ToArray();
        var source = new LinearRgbaImage(2, 1, bytes);
        var levels = LinearRgbaMipChain.Create(source, 16, TestContext.Current.CancellationToken);
        Assert.Equal(original, bytes);
        bytes.AsSpan().Clear();
        Assert.Equal(HalfChannels, Channels(levels[1]));
    }

    /// <summary>Both integer widths reject short/long payloads, negative budgets, insufficient budgets and pre-cancellation.</summary>
    [Fact]
    public void ConversionsRejectMalformedOrUnadmittedRequests()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => LinearRgbaMipChain.FromRgba16(1, 1, new byte[7], false, 16, token));
        Assert.Throws<ArgumentException>(() => LinearRgbaMipChain.FromRgba16(1, 1, new byte[9], false, 16, token));
        Assert.Throws<ArgumentException>(() => LinearRgbaMipChain.FromRgba8(1, 1, new byte[3], false, 16, token));
        Assert.Throws<ArgumentException>(() => LinearRgbaMipChain.FromRgba8(1, 1, new byte[5], false, 16, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LinearRgbaMipChain.FromRgba16(1, 1, new byte[8], false, -1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LinearRgbaMipChain.FromRgba8(1, 1, new byte[4], false, -1, token));
        Assert.Throws<InvalidOperationException>(() =>
            LinearRgbaMipChain.FromRgba16(1, 1, new byte[8], false, 15, token));
        Assert.Throws<InvalidOperationException>(() =>
            LinearRgbaMipChain.FromRgba8(1, 1, new byte[4], false, 15, token));
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() =>
            LinearRgbaMipChain.FromRgba16(1, 1, new byte[8], false, 16, canceled));
        Assert.Throws<OperationCanceledException>(() =>
            LinearRgbaMipChain.FromRgba8(1, 1, new byte[4], false, 16, canceled));
    }

    /// <summary>Dimension validation and byte arithmetic reject invalid sizes without creating a pixel buffer.</summary>
    [Fact]
    public void InvalidDimensionsLengthsAndOverflowAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LinearRgbaImage(0, 1, ReadOnlyMemory<byte>.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LinearRgbaImage(1, -1, ReadOnlyMemory<byte>.Empty));
        Assert.Throws<ArgumentException>(() => new LinearRgbaImage(1, 1, new byte[15]));
        Assert.Throws<ArgumentException>(() => new LinearRgbaImage(1, 1, new byte[17]));
        Assert.Throws<OverflowException>(() =>
            new LinearRgbaImage(int.MaxValue, int.MaxValue, ReadOnlyMemory<byte>.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => LinearRgbaMipChain.GetAdditionalByteCount(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => LinearRgbaMipChain.GetAdditionalByteCount(1, -1));
        Assert.Throws<OverflowException>(() => LinearRgbaMipChain.GetAdditionalByteCount(int.MaxValue, int.MaxValue));
        Assert.Equal(34_359_737_856L, LinearRgbaMipChain.GetAdditionalByteCount(1, int.MaxValue));
        Assert.Throws<ArgumentNullException>(() =>
            LinearRgbaMipChain.Create(null!, 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => LinearRgbaMipChain.Create(
            new LinearRgbaImage(1, 1, new byte[16]), -1, TestContext.Current.CancellationToken));
    }

    /// <summary>Reads float channels using the public little-endian contract instead of the host's byte order.</summary>
    /// <param name="image">The complete normalized image.</param>
    /// <returns>One float per channel in stored order.</returns>
    private static float[] Channels(LinearRgbaImage image)
    {
        var result = new float[image.Pixels.Length / 4];
        for (var index = 0; index < result.Length; index++)
        {
            result[index] = BinaryPrimitives.ReadSingleLittleEndian(image.Pixels.Span.Slice(index * 4, 4));
        }

        return result;
    }

    /// <summary>Creates an explicit linear source for testing filtering independently of integer conversion.</summary>
    /// <param name="width">The source pixel width.</param>
    /// <param name="height">The source pixel height.</param>
    /// <param name="values">Four float channels per pixel.</param>
    /// <returns>The independently owned little-endian image.</returns>
    private static LinearRgbaImage LinearImage(int width, int height, float[] values)
    {
        var pixels = new byte[values.Length * 4];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(pixels.AsSpan(index * 4, 4), values[index]);
        }

        return new LinearRgbaImage(width, height, pixels);
    }
}
