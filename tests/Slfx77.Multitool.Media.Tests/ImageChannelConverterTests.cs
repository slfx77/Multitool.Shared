// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks channel presentation independently of WinUI, preserving hidden color and source ownership.</summary>
public sealed class ImageChannelConverterTests
{
    /// <summary>Provides independently specified BGRA pixels for each mode, including hidden and fractional-alpha colors.</summary>
    public static TheoryData<ImageChannel, byte[]> DisplayCases => new()
    {
        { ImageChannel.Rgba, [0, 0, 0, 0, 80, 60, 30, 85, 199, 31, 7, 255] },
        { ImageChannel.Rgb, [231, 17, 255, 255, 240, 180, 90, 255, 199, 31, 7, 255] },
        { ImageChannel.Red, [255, 255, 255, 255, 90, 90, 90, 255, 7, 7, 7, 255] },
        { ImageChannel.Green, [17, 17, 17, 255, 180, 180, 180, 255, 31, 31, 31, 255] },
        { ImageChannel.Blue, [231, 231, 231, 255, 240, 240, 240, 255, 199, 199, 199, 255] },
        { ImageChannel.Alpha, [0, 0, 0, 255, 85, 85, 85, 255, 255, 255, 255, 255] }
    };

    /// <summary>Each mode preserves exact component values and creates an independent presentation buffer.</summary>
    /// <param name="channel">The requested source interpretation.</param>
    /// <param name="expected">Independently specified premultiplied BGRA display bytes.</param>
    [Theory]
    [MemberData(nameof(DisplayCases))]
    public void KnownPixelsPreserveSourceAndRevealHiddenColor(ImageChannel channel, byte[] expected)
    {
        byte[] source = [255, 17, 231, 0, 90, 180, 240, 85, 7, 31, 199, 255];
        var before = source.ToArray();
        var displayed =
            ImageChannelConverter.ToPremultipliedBgra(source, channel, TestContext.Current.CancellationToken);
        Assert.Equal(expected, displayed);
        Assert.Equal(before, source);
        Assert.NotSame(source, displayed);
        displayed[0] = 123;
        Assert.Equal(before, source);
    }

    /// <summary>
    ///     RGBA keeps floor-rounded premultiplication at alpha boundaries rather than rounding or treating pixels as
    ///     premultiplied input.
    /// </summary>
    /// <param name="alpha">The original straight alpha value.</param>
    /// <param name="green">The independently expected premultiplied green value.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(127, 31)]
    [InlineData(128, 32)]
    [InlineData(254, 63)]
    [InlineData(255, 64)]
    public void RgbaRetainsExistingAlphaArithmetic(byte alpha, byte green)
    {
        byte[] source = [255, 64, 0, alpha];
        Assert.Equal<byte>([0, green, alpha, alpha], ImageChannelConverter.ToPremultipliedBgra(
            source, ImageChannel.Rgba, TestContext.Current.CancellationToken));
    }

    /// <summary>Repeated mode changes always read original pixels, so inspection never accumulates premultiplication loss.</summary>
    [Fact]
    public void SwitchingModesDoesNotAccumulateColorLoss()
    {
        byte[] source = [201, 103, 55, 1];
        var token = TestContext.Current.CancellationToken;
        var first = ImageChannelConverter.ToPremultipliedBgra(source, ImageChannel.Rgba, token);
        for (var iteration = 0; iteration < 4; iteration++)
        {
            Assert.Equal<byte>([55, 103, 201, 255],
                ImageChannelConverter.ToPremultipliedBgra(source, ImageChannel.Rgb, token));
            Assert.Equal<byte>([201, 201, 201, 255],
                ImageChannelConverter.ToPremultipliedBgra(source, ImageChannel.Red, token));
            Assert.Equal(first, ImageChannelConverter.ToPremultipliedBgra(source, ImageChannel.Rgba, token));
        }

        Assert.Equal<byte>([201, 103, 55, 1], source);
    }

    /// <summary>A canceled source returns no display buffer for any channel, including empty sources.</summary>
    /// <param name="channel">The selected display interpretation.</param>
    [Theory]
    [InlineData(ImageChannel.Rgba)]
    [InlineData(ImageChannel.Rgb)]
    [InlineData(ImageChannel.Red)]
    [InlineData(ImageChannel.Green)]
    [InlineData(ImageChannel.Blue)]
    [InlineData(ImageChannel.Alpha)]
    public void CancellationKeepsOriginalPixels(ImageChannel channel)
    {
        byte[] source = [255, 17, 231, 128];
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            ImageChannelConverter.ToPremultipliedBgra(source, channel, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Throws<OperationCanceledException>(() =>
            ImageChannelConverter.ToPremultipliedBgra([], channel, cancellation.Token));
        Assert.Equal<byte>([255, 17, 231, 128], source);
    }

    /// <summary>Incomplete pixels and undefined channel identities fail explicitly before publication.</summary>
    [Fact]
    public void InvalidInputIsRejectedWithoutChangingSource()
    {
        byte[] incomplete = [1, 2, 3];
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() =>
            ImageChannelConverter.ToPremultipliedBgra(incomplete, ImageChannel.Alpha, token));
        Assert.Throws<ArgumentException>(() =>
            ImageChannelConverter.ToPremultipliedBgra(incomplete, ImageChannel.Rgba, token));
        var failure = Assert.Throws<ArgumentOutOfRangeException>(() =>
            ImageChannelConverter.ToPremultipliedBgra([], (ImageChannel)99, token));
        Assert.Equal("channel", failure.ParamName);
        Assert.Equal<byte>([1, 2, 3], incomplete);
        Assert.Empty(ImageChannelConverter.ToPremultipliedBgra([], ImageChannel.Rgb, token));
        Assert.Empty(ImageChannelConverter.ToPremultipliedBgra([], ImageChannel.Rgba, token));
    }
}
