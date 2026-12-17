using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks color interpretation, complete odd-sized footprints, admitted allocation and borrowed source ownership.</summary>
public sealed class RgbaMipChainTests
{
    /// <summary>Black and white average in linear light for sRGB while alpha remains a separate linear channel.</summary>
    [Fact]
    public void SrgbAveragesColorInLinearLightAndKeepsAlphaLinear()
    {
        var source = new DecodedImage(2, 1, new byte[] { 0, 0, 0, 0, 255, 255, 255, 255 });
        var color = RgbaMipChain.Create(source, true, 4, TestContext.Current.CancellationToken);
        var data = RgbaMipChain.Create(source, false, 4, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 188, 188, 188, 128 }, color[1].Pixels.ToArray());
        Assert.Equal(new byte[] { 128, 128, 128, 128 }, data[1].Pixels.ToArray());
    }

    /// <summary>Data-channel averaging leaves encoded normal vectors unnormalized for the consuming shader.</summary>
    [Fact]
    public void DataChannelsAreNotRenormalized()
    {
        var source = new DecodedImage(2, 1, new byte[] { 255, 128, 128, 64, 128, 255, 128, 192 });
        var levels = RgbaMipChain.Create(source, false, 4, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 192, 192, 128, 128 }, levels[1].Pixels.ToArray());
    }

    /// <summary>Three-to-one reduction includes the final source column instead of dropping its light and alpha.</summary>
    [Fact]
    public void OddWidthIncludesTheLastColumn()
    {
        var source = new DecodedImage(3, 1, new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 255, 255, 255, 255 });
        var levels = RgbaMipChain.Create(source, false, 4, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 85, 85, 85, 85 }, levels[1].Pixels.ToArray());
    }

    /// <summary>Both final edges of a three-by-three image contribute, including their common corner exactly once.</summary>
    [Fact]
    public void OddWidthAndHeightIncludeCompleteEdgeArea()
    {
        var pixels = new byte[3 * 3 * 4];
        for (var y = 0; y < 3; y++)
        for (var x = 0; x < 3; x++)
        {
            if (x == 2 || y == 2)
            {
                pixels.AsSpan((y * 3 + x) * 4, 4).Fill(255);
            }
        }

        var levels = RgbaMipChain.Create(new DecodedImage(3, 3, pixels), false, 4,
            TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 142, 142, 142, 142 }, levels[1].Pixels.ToArray());
    }

    /// <summary>A source pixel crossing two destination footprints contributes only its area to each.</summary>
    [Fact]
    public void FractionalFootprintsSplitTheMiddlePixel()
    {
        var pixels = new byte[5 * 4];
        pixels.AsSpan(2 * 4, 4).Fill(255);
        var levels = RgbaMipChain.Create(new DecodedImage(5, 1, pixels), false, 12,
            TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 51, 51, 51, 51, 51, 51, 51, 51 }, levels[1].Pixels.ToArray());
        Assert.Equal(new byte[] { 51, 51, 51, 51 }, levels[2].Pixels.ToArray());
    }

    /// <summary>Counting and generation use the same full floor-halved dimensions, including one-dimensional chains.</summary>
    /// <param name="width">The source width.</param>
    /// <param name="height">The source height.</param>
    /// <param name="additionalBytes">The exact sum below the source.</param>
    /// <param name="levelCount">The full count including the borrowed source.</param>
    [Theory]
    [InlineData(1, 1, 0, 1)]
    [InlineData(3, 3, 4, 2)]
    [InlineData(8, 4, 44, 4)]
    [InlineData(1, 9, 28, 4)]
    [InlineData(9, 1, 28, 4)]
    public void CompleteChainFitsItsExactBudget(int width, int height, long additionalBytes, int levelCount)
    {
        var source = new DecodedImage(width, height, new byte[width * height * 4]);
        Assert.Equal(additionalBytes, RgbaMipChain.GetAdditionalByteCount(width, height));
        var levels = RgbaMipChain.Create(source, false, additionalBytes, TestContext.Current.CancellationToken);
        Assert.Same(source, levels[0]);
        Assert.Equal(levelCount, levels.Count);
        Assert.Equal(1, levels[^1].Width);
        Assert.Equal(1, levels[^1].Height);
        Assert.Equal(additionalBytes, levels.Skip(1).Sum(static level => (long)level.Pixels.Length));
        for (var index = 1; index < levels.Count; index++)
        {
            Assert.Equal(Math.Max(1, levels[index - 1].Width / 2), levels[index].Width);
            Assert.Equal(Math.Max(1, levels[index - 1].Height / 2), levels[index].Height);
        }
    }

    /// <summary>Budget admission precedes pixel access, and insufficient budget never produces a partial chain.</summary>
    [Fact]
    public void InsufficientBudgetIsRefusedBeforeSourcePixelAccess()
    {
        using var memory = new RgbaMipChainTestMemory(new byte[8 * 4 * 4]);
        var source = new DecodedImage(8, 4, memory.Memory);
        var reads = memory.ReadCount;
        memory.WhenRead = () => throw new InvalidDataException("Source pixels must not be read before admission.");
        Assert.Throws<InvalidOperationException>(() => RgbaMipChain.Create(source, true, 43,
            TestContext.Current.CancellationToken));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
    }

    /// <summary>A one-pixel source needs no budget or pixel access and remains the exact borrowed image.</summary>
    [Fact]
    public void SinglePixelChainRetainsSourceWithoutReadingItsBuffer()
    {
        using var memory = new RgbaMipChainTestMemory(new byte[] { 1, 2, 3, 4 });
        var source = new DecodedImage(1, 1, memory.Memory);
        var reads = memory.ReadCount;
        memory.WhenRead = () => throw new InvalidDataException("No filtering is needed.");
        Assert.Same(source, Assert.Single(RgbaMipChain.Create(source, true, 0, TestContext.Current.CancellationToken)));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
    }

    /// <summary>Generating mips leaves source bytes unchanged and generated levels do not alias the borrowed base.</summary>
    [Fact]
    public void SourceIsUnchangedAndOnlyLevelZeroIsBorrowed()
    {
        byte[] pixels = [10, 20, 30, 40, 30, 40, 50, 60];
        var original = pixels.ToArray();
        var source = new DecodedImage(2, 1, pixels);
        var levels = RgbaMipChain.Create(source, false, 4, TestContext.Current.CancellationToken);
        Assert.Same(source, levels[0]);
        Assert.Equal(original, pixels);
        Assert.Equal(new byte[] { 20, 30, 40, 50 }, levels[1].Pixels.ToArray());
        pixels.AsSpan().Clear();
        Assert.Equal(new byte[] { 20, 30, 40, 50 }, levels[1].Pixels.ToArray());
        var collection = Assert.IsAssignableFrom<IList<DecodedImage>>(levels);
        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection[0] = levels[1]);
    }

    /// <summary>The sRGB transfer function preserves constant encoded pixels on both sides of its linear threshold.</summary>
    /// <param name="value">An encoded channel value near a transfer boundary or endpoint.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(128)]
    [InlineData(254)]
    [InlineData(255)]
    public void ConstantSrgbPixelsRemainExact(byte value)
    {
        var pixels = Enumerable.Repeat(value, 16).ToArray();
        var levels = RgbaMipChain.Create(new DecodedImage(2, 2, pixels), true, 4,
            TestContext.Current.CancellationToken);
        Assert.Equal(new[] { value, value, value, value }, levels[1].Pixels.ToArray());
    }

    /// <summary>Pre-cancellation is observed before source pixel access and leaves borrowed memory open.</summary>
    [Fact]
    public void PreCancellationDoesNotReadOrDisposeTheSource()
    {
        using var memory = new RgbaMipChainTestMemory(new byte[16]);
        var source = new DecodedImage(2, 2, memory.Memory);
        var reads = memory.ReadCount;
        var token = new CancellationToken(true);
        var error = Assert.Throws<OperationCanceledException>(() => RgbaMipChain.Create(source, true, 4, token));
        Assert.Equal(token, error.CancellationToken);
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
    }

    /// <summary>Cancellation raised during borrowed-buffer acquisition prevents returning partially prepared levels.</summary>
    [Fact]
    public void CancellationDuringSourceAccessPreservesBorrowedOwnership()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var memory = new RgbaMipChainTestMemory(new byte[16]);
        var source = new DecodedImage(2, 2, memory.Memory);
        var reads = memory.ReadCount;
        memory.WhenRead = cancellation.Cancel;
        var error = Assert.Throws<OperationCanceledException>(() =>
            RgbaMipChain.Create(source, false, 4, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(reads + 1, memory.ReadCount);
        Assert.False(memory.IsDisposed);
    }

    /// <summary>Dimension counts reject invalid domains before arithmetic or allocation.</summary>
    /// <param name="width">A valid or malformed width.</param>
    /// <param name="height">A valid or malformed height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 2)]
    [InlineData(2, -1)]
    public void InvalidDimensionsAreRejected(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RgbaMipChain.GetAdditionalByteCount(width, height));
    }

    /// <summary>Byte counts retain the full 64-bit result even when no corresponding managed source buffer can exist.</summary>
    [Fact]
    public void LargeDimensionsUseCheckedLongAccounting()
    {
        Assert.Equal(6_148_914_674_056_648_152L, RgbaMipChain.GetAdditionalByteCount(int.MaxValue, int.MaxValue));
        Assert.Equal(8_589_934_464L, RgbaMipChain.GetAdditionalByteCount(1, int.MaxValue));
    }

    /// <summary>The existing decoded-image boundary rejects short, oversized and overflowing source payloads.</summary>
    [Fact]
    public void MalformedImagesCannotEnterTheChain()
    {
        Assert.Throws<ArgumentException>(() => new DecodedImage(2, 2, new byte[15]));
        Assert.Throws<ArgumentException>(() => new DecodedImage(2, 2, new byte[17]));
        Assert.Throws<OverflowException>(() =>
            new DecodedImage(int.MaxValue, int.MaxValue, ReadOnlyMemory<byte>.Empty));
        Assert.Throws<ArgumentNullException>(() =>
            RgbaMipChain.Create(null!, false, 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => RgbaMipChain.Create(new DecodedImage(1, 1, new byte[4]),
            false, -1, TestContext.Current.CancellationToken));
    }
}
