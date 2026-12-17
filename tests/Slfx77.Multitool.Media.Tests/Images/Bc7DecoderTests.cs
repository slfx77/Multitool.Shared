// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks BC7 pixels against independently packed blocks and literal Direct3D interpolation results.</summary>
public sealed class Bc7DecoderTests
{
    /// <summary>All mode prefixes decode zero endpoints while retaining their distinct implicit or explicit alpha.</summary>
    /// <param name="mode">The first set-bit position selecting one of the eight modes.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void EveryModePreservesItsAlphaDefinition(int mode)
    {
        var block = new byte[16];
        block[0] = (byte)(1 << mode);
        var expected = new byte[64];
        if (mode < 4)
        {
            for (var pixel = 0; pixel < 16; pixel++)
            {
                expected[pixel * 4 + 3] = 255;
            }
        }

        var image = Bc7Decoder.Decode(block, 4, 4, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(expected, image.Pixels.ToArray());
    }

    /// <summary>
    ///     Mode 6 exercises unequal RGBA endpoints, separate p-bits, the anchor fix-up and all sixteen interpolation
    ///     weights.
    /// </summary>
    [Fact]
    public void ModeSixUsesExactPublishedIntegerInterpolation()
    {
        var encoded = Convert.FromHexString(Bc7TestInputs.Ramp);
        var original = encoded.ToArray();

        var image = Bc7Decoder.Decode(encoded, 4, 4, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal((4, 4), (image.Width, image.Height));
        Assert.Equal(Convert.FromHexString(Bc7TestInputs.RampPixels), image.Pixels.ToArray());
        Assert.Equal(original, encoded);
    }

    /// <summary>Partial edge blocks crop rows without compacting stored selectors or moving neighboring blocks.</summary>
    [Fact]
    public void MultipleBlocksAndPartialEdgesRetainRasterPlacement()
    {
        var encoded = Convert.FromHexString(Bc7TestInputs.First + Bc7TestInputs.Second +
                                            Bc7TestInputs.Third + Bc7TestInputs.Fourth);
        var image = Bc7Decoder.Decode(encoded, 5, 5, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal((5, 5), (image.Width, image.Height));
        for (var y = 0; y < 5; y++)
        for (var x = 0; x < 5; x++)
        {
            var offset = (y < 4 ? 0 : 80) + (x < 4 ? 0 : 40);
            Assert.Equal([(byte)(10 + offset), (byte)(20 + offset), (byte)(30 + offset), (byte)(40 + offset)],
                image.Pixels.Slice((y * 5 + x) * 4, 4).ToArray());
        }

        var cropped = Bc7Decoder.Decode(Convert.FromHexString(Bc7TestInputs.Ramp), 3, 2,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(Convert.FromHexString("004080C0104880B8245280AE4462809E546A80966874808C"),
            cropped.Pixels.ToArray());
    }

    /// <summary>
    ///     Transparent texels retain their hidden RGB and returned storage is independent of the source and other
    ///     results.
    /// </summary>
    [Fact]
    public void StraightPixelsRemainOwnedAfterSourceMutation()
    {
        var source = Convert.FromHexString("40080404020201000000000000000000");
        var first = Bc7Decoder.Decode(source, 1, 1, cancellationToken: TestContext.Current.CancellationToken);
        var second = Bc7Decoder.Decode(source, 1, 1, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(first.Pixels.Equals(second.Pixels));
        source.AsSpan().Clear();
        Assert.Equal<byte>([32, 64, 128, 0], first.Pixels.ToArray());
        Assert.Equal<byte>([32, 64, 128, 0], second.Pixels.ToArray());
    }

    /// <summary>
    ///     A reserved no-mode prefix produces Direct3D's zero block, not the codec's magenta diagnostic or previous
    ///     scratch pixels.
    /// </summary>
    /// <param name="nonzeroRemainder">Whether all bits after the reserved zero prefix are set and must be ignored.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReservedPrefixProducesTransparentZeroAfterAnotherBlock(bool nonzeroRemainder)
    {
        byte[] encoded = [.. Convert.FromHexString(Bc7TestInputs.First), .. new byte[16]];
        if (nonzeroRemainder)
        {
            encoded.AsSpan(17).Fill(255);
        }

        var image = Bc7Decoder.Decode(encoded, 5, 4, cancellationToken: TestContext.Current.CancellationToken);

        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                Assert.Equal<byte>([10, 20, 30, 40], image.Pixels.Slice((y * 5 + x) * 4, 4).ToArray());
            }

            Assert.Equal<byte>([0, 0, 0, 0], image.Pixels.Slice((y * 5 + 4) * 4, 4).ToArray());
        }
    }

    /// <summary>Complete 16-byte blocks are required even when only one edge texel is visible.</summary>
    /// <param name="length">A truncated or overlong encoded extent.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(17)]
    public void EncodedExtentMustMatchExactly(int length)
    {
        Assert.Throws<InvalidDataException>(() => Bc7Decoder.Decode(new byte[length], 1, 1,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The inclusive output budget counts all four bytes, and huge dimensions fail before allocation.</summary>
    [Fact]
    public void OutputBudgetIsCheckedBeforePublication()
    {
        var block = Convert.FromHexString(Bc7TestInputs.First);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentOutOfRangeException>(() => Bc7Decoder.Decode(block, 1, 1, 0, token));
        Assert.Throws<InvalidDataException>(() => Bc7Decoder.Decode(block, 1, 1, 3, token));
        Assert.Equal<byte>([10, 20, 30, 40], Bc7Decoder.Decode(block, 1, 1, 4, token).Pixels.ToArray());
        Assert.Throws<InvalidDataException>(() =>
            Bc7Decoder.Decode([], int.MaxValue, int.MaxValue, long.MaxValue, token));
    }

    /// <summary>Invalid dimensions cannot be interpreted as empty images or reach pixel allocation.</summary>
    /// <param name="width">The requested width.</param>
    /// <param name="height">The requested height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 4)]
    [InlineData(4, -1)]
    public void NonpositiveDimensionsAreRejected(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Bc7Decoder.Decode([], width, height,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>A pre-canceled request publishes no pixels and preserves both the cancellation identity and borrowed bytes.</summary>
    [Fact]
    public void CanceledDecodeRetainsSourceAndToken()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var block = Convert.FromHexString(Bc7TestInputs.First);
        var original = block.ToArray();

        var failure = Assert.Throws<OperationCanceledException>(() => Bc7Decoder.Decode(block, 1, 1,
            cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(original, block);
    }
}
