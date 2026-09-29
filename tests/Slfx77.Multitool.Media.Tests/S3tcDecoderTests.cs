using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks independently authored S3TC blocks, cropped RGBA output and admission before allocation.</summary>
public sealed class S3tcDecoderTests
{
    private static readonly byte[] OpaqueRed = [255, 0, 0, 255];

    private static readonly byte[] ExplicitAlpha =
        [0, 17, 34, 51, 68, 85, 102, 119, 136, 153, 170, 187, 204, 221, 238, 255];

    /// <summary>
    ///     Literal palettes cover endpoint order, transparent equality, RGB565 bit expansion and floor-rounded
    ///     interpolation.
    /// </summary>
    /// <param name="format">The explicit BC1 color interpretation.</param>
    /// <param name="blockHex">Two little-endian RGB565 endpoints and repeated selectors zero through three.</param>
    /// <param name="rowHex">The independently expected four straight RGBA pixels in each row.</param>
    [Theory]
    [InlineData(S3tcFormat.Bc1FourColor, "1F0000F8E4E4E4E4", "0000FFFFFF0000FF5500AAFFAA0055FF")]
    [InlineData(S3tcFormat.Bc1PunchThroughAlpha, "1F0000F8E4E4E4E4", "0000FFFFFF0000FF7F007FFF00000000")]
    [InlineData(S3tcFormat.Bc1PunchThroughAlpha, "00F81F00E4E4E4E4", "FF0000FF0000FFFFAA0055FF5500AAFF")]
    [InlineData(S3tcFormat.Bc1FourColor, "1084A318E4E4E4E4", "848284FF181418FF605D60FF3C383CFF")]
    [InlineData(S3tcFormat.Bc1PunchThroughAlpha, "00F800F8E4E4E4E4", "FF0000FFFF0000FFFF0000FF00000000")]
    public void Bc1PalettesPreserveTheSelectedInterpretation(S3tcFormat format, string blockHex, string rowHex)
    {
        var source = Convert.FromHexString(blockHex);
        var row = Convert.FromHexString(rowHex);
        var image = S3tcDecoder.Decode(source, 4, 4, format, cancellationToken: TestContext.Current.CancellationToken);
        AssertImage(image, 4, 4, [.. row, .. row, .. row, .. row]);
        Assert.Equal(Convert.FromHexString(blockHex), source);
    }

    /// <summary>BC2 expands low-first alpha nibbles and forces four color entries without premultiplying translucent RGB.</summary>
    [Fact]
    public void Bc2PreservesEveryExplicitAlphaNibble()
    {
        var source = Convert.FromHexString("1032547698BADCFE1F0000F8FFFFFFFF");
        var image = S3tcDecoder.Decode(source, 4, 4, S3tcFormat.Bc2,
            cancellationToken: TestContext.Current.CancellationToken);
        AssertBlockAlpha(image, 170, 0, 85, ExplicitAlpha);
    }

    /// <summary>BC3 covers both interpolation branches and equal endpoints with packed selectors crossing byte boundaries.</summary>
    /// <param name="endpointsHex">The two alpha endpoints in their stored order.</param>
    /// <param name="alphaHex">The independently expected alpha entries for selectors zero through seven.</param>
    [Theory]
    [InlineData("C80A", "C80AAC91765B4025")]
    [InlineData("0AC8", "0AC830567CA200FF")]
    [InlineData("4D4D", "4D4D4D4D4D4D00FF")]
    public void Bc3InterpolatesAlphaWithoutChangingStraightColor(string endpointsHex, string alphaHex)
    {
        var source = Convert.FromHexString(endpointsHex + "88C6FA88C6FA1F0000F8FFFFFFFF");
        var image = S3tcDecoder.Decode(source, 4, 4, S3tcFormat.Bc3,
            cancellationToken: TestContext.Current.CancellationToken);
        var alpha = Convert.FromHexString(alphaHex);
        AssertBlockAlpha(image, 170, 0, 85, [.. alpha, .. alpha]);
    }

    /// <summary>A five-by-five image consumes four complete blocks while excluding pixels beyond its right and bottom edges.</summary>
    /// <param name="format">The block format, including its distinct encoded stride.</param>
    /// <param name="alphaPrefix">Literal opaque alpha storage, empty for BC1.</param>
    [Theory]
    [InlineData(S3tcFormat.Bc1FourColor, "")]
    [InlineData(S3tcFormat.Bc1PunchThroughAlpha, "")]
    [InlineData(S3tcFormat.Bc2, "FFFFFFFFFFFFFFFF")]
    [InlineData(S3tcFormat.Bc3, "FF00000000000000")]
    public void MultipleBlockRowsCropToTheDeclaredImage(S3tcFormat format, string alphaPrefix)
    {
        var source = Convert.FromHexString(
            alphaPrefix + "00F8000000000000" + alphaPrefix + "E007000000000000" +
            alphaPrefix + "1F00000000000000" + alphaPrefix + "FFFF000000000000");
        byte[] upperRow =
        [
            255, 0, 0, 255, 255, 0, 0, 255, 255, 0, 0, 255, 255, 0, 0, 255, 0, 255, 0, 255
        ];
        byte[] bottomRow =
        [
            0, 0, 255, 255, 0, 0, 255, 255, 0, 0, 255, 255, 0, 0, 255, 255, 255, 255, 255, 255
        ];
        var image = S3tcDecoder.Decode(source, 5, 5, format, cancellationToken: TestContext.Current.CancellationToken);
        AssertImage(image, 5, 5, [.. upperRow, .. upperRow, .. upperRow, .. upperRow, .. bottomRow]);
    }

    /// <summary>Each result has independent output storage and retains its pixels after the borrowed compressed bytes change.</summary>
    [Fact]
    public void OutputDoesNotAliasInputOrAnotherDecode()
    {
        var source = Convert.FromHexString("00F8000000000000");
        var original = source.ToArray();
        var first = S3tcDecoder.Decode(source, 1, 1, S3tcFormat.Bc1FourColor,
            cancellationToken: TestContext.Current.CancellationToken);
        var second = S3tcDecoder.Decode(source, 1, 1, S3tcFormat.Bc1FourColor,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(original, source);
        Assert.False(first.Pixels.Equals(second.Pixels));
        source.AsSpan().Clear();
        AssertImage(first, 1, 1, OpaqueRed);
        AssertImage(second, 1, 1, OpaqueRed);
    }

    /// <summary>Encoded sizes retain complete edge blocks and support large dimensions without allocating payloads.</summary>
    /// <param name="width">The positive image width.</param>
    /// <param name="height">The positive image height.</param>
    /// <param name="format">The eight-byte or sixteen-byte block representation.</param>
    /// <param name="expectedBytes">The independently calculated exact block extent.</param>
    [Theory]
    [InlineData(1, 1, S3tcFormat.Bc1FourColor, 8L)]
    [InlineData(4, 4, S3tcFormat.Bc1PunchThroughAlpha, 8L)]
    [InlineData(5, 7, S3tcFormat.Bc1FourColor, 32L)]
    [InlineData(3, 9, S3tcFormat.Bc2, 48L)]
    [InlineData(5, 5, S3tcFormat.Bc3, 64L)]
    [InlineData(int.MaxValue, 1, S3tcFormat.Bc1FourColor, 4294967296L)]
    [InlineData(int.MaxValue, int.MaxValue, S3tcFormat.Bc3, 4611686018427387904L)]
    public void EncodedLengthUsesCompleteBlocksAndLongArithmetic(int width, int height, S3tcFormat format,
        long expectedBytes)
    {
        Assert.Equal(expectedBytes, S3tcDecoder.GetEncodedLength(width, height, format));
    }

    /// <summary>Neither incomplete final blocks nor unexplained trailing bytes can produce a decoded image.</summary>
    /// <param name="format">The selected format.</param>
    /// <param name="requiredBytes">The exact storage for a five-by-four image.</param>
    [Theory]
    [InlineData(S3tcFormat.Bc1FourColor, 16)]
    [InlineData(S3tcFormat.Bc1PunchThroughAlpha, 16)]
    [InlineData(S3tcFormat.Bc2, 32)]
    [InlineData(S3tcFormat.Bc3, 32)]
    public void PayloadLengthMustMatchEveryDeclaredBlock(S3tcFormat format, int requiredBytes)
    {
        Assert.Throws<InvalidDataException>(() => S3tcDecoder.Decode(new byte[requiredBytes - 1], 5, 4, format,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => S3tcDecoder.Decode(new byte[requiredBytes + 1], 5, 4, format,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => S3tcDecoder.Decode([], 5, 4, format,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Dimension validation is shared by encoded-length calculation and decode admission.</summary>
    /// <param name="width">An invalid width or a valid width paired with an invalid height.</param>
    /// <param name="height">An invalid height or a valid height paired with an invalid width.</param>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(4, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void NonpositiveDimensionsAreRejected(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            S3tcDecoder.GetEncodedLength(width, height, S3tcFormat.Bc1FourColor));
        Assert.Throws<ArgumentOutOfRangeException>(() => S3tcDecoder.Decode([], width, height, S3tcFormat.Bc1FourColor,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Unrecognized format values cannot select an assumed block size or decoding mode.</summary>
    /// <param name="value">An integer outside the public format enumeration.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void UnknownFormatsAreRejected(int value)
    {
        var format = (S3tcFormat)value;
        Assert.Throws<ArgumentOutOfRangeException>(() => S3tcDecoder.GetEncodedLength(1, 1, format));
        Assert.Throws<ArgumentOutOfRangeException>(() => S3tcDecoder.Decode([], 1, 1, format,
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>The decoded budget is positive and inclusive of exactly the image's RGBA storage.</summary>
    [Fact]
    public void DecodedBudgetIsValidatedBeforeAllocation()
    {
        var source = Convert.FromHexString("00F8000000000000");
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            S3tcDecoder.Decode(source, 1, 1, S3tcFormat.Bc1FourColor, 0, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            S3tcDecoder.Decode(source, 1, 1, S3tcFormat.Bc1FourColor, -1, token));
        Assert.Throws<InvalidDataException>(() => S3tcDecoder.Decode(source, 1, 1, S3tcFormat.Bc1FourColor, 3, token));
        AssertImage(S3tcDecoder.Decode(source, 1, 1, S3tcFormat.Bc1FourColor, 4, token), 1, 1, OpaqueRed);
    }

    /// <summary>Unrepresentable decoded images fail safely before requiring or allocating their compressed or pixel payloads.</summary>
    [Fact]
    public void ManagedArrayLimitRejectsHugeDimensionsWithoutPayloadAllocation()
    {
        Assert.Throws<InvalidDataException>(() => S3tcDecoder.Decode([], int.MaxValue, int.MaxValue,
            S3tcFormat.Bc3, long.MaxValue, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => S3tcDecoder.Decode([], Array.MaxLength / 4 + 1, 1,
            S3tcFormat.Bc1FourColor, long.MaxValue, TestContext.Current.CancellationToken));
    }

    /// <summary>Pre-cancellation preserves its token and prevents admission even when later arguments would be invalid.</summary>
    [Fact]
    public void PreCanceledDecodeCannotPublishPixelsOrReachAdmission()
    {
        var source = Convert.FromHexString("00F8000000000000");
        var original = source.ToArray();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() => S3tcDecoder.Decode(source, 1, 1,
            S3tcFormat.Bc1FourColor, cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Throws<OperationCanceledException>(() =>
            S3tcDecoder.Decode([], 0, 0, (S3tcFormat)(-1), 0, cancellation.Token));
        Assert.Equal(original, source);
    }

    /// <summary>Compares complete normalized dimensions and pixel storage against a literal fixture oracle.</summary>
    /// <param name="image">The decoded result.</param>
    /// <param name="width">The expected cropped width.</param>
    /// <param name="height">The expected cropped height.</param>
    /// <param name="expected">Every expected RGBA byte in top-left row order.</param>
    private static void AssertImage(DecodedImage image, int width, int height, byte[] expected)
    {
        Assert.Equal((width, height), (image.Width, image.Height));
        Assert.Equal(expected, image.Pixels.ToArray());
    }

    /// <summary>Interleaves independently supplied alpha values with a known constant, unpremultiplied block color.</summary>
    /// <param name="image">The decoded four-by-four result.</param>
    /// <param name="red">The expected red channel of every pixel.</param>
    /// <param name="green">The expected green channel of every pixel.</param>
    /// <param name="blue">The expected blue channel of every pixel.</param>
    /// <param name="alpha">Sixteen literal alpha values in pixel order.</param>
    private static void AssertBlockAlpha(DecodedImage image, byte red, byte green, byte blue, byte[] alpha)
    {
        Assert.Equal(16, alpha.Length);
        var expected = new byte[64];
        for (var index = 0; index < alpha.Length; index++)
        {
            expected[index * 4] = red;
            expected[index * 4 + 1] = green;
            expected[index * 4 + 2] = blue;
            expected[index * 4 + 3] = alpha[index];
        }

        AssertImage(image, 4, 4, expected);
    }
}
