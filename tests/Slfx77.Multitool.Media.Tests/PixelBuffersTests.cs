using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the compositor pixel contract independently of a Windows bitmap host.</summary>
public sealed class PixelBuffersTests
{
    /// <summary>Hidden source color cannot contribute to a fully transparent WinUI pixel.</summary>
    [Fact]
    public void TransparentPixelsLoseHiddenColorWithoutChangingInput()
    {
        byte[] rgba = [255, 17, 231, 0];
        Assert.Equal<byte>([0, 0, 0, 0], PixelBuffers.PremultiplyRgba(rgba));
        Assert.Equal<byte>([255, 17, 231, 0], rgba);
    }

    /// <summary>Alpha boundaries retain floor-rounded premultiplication and BGRA channel order.</summary>
    [Theory]
    [InlineData(1, 0, 0, 1)]
    [InlineData(127, 0, 31, 127)]
    [InlineData(128, 0, 32, 128)]
    [InlineData(254, 0, 63, 254)]
    [InlineData(255, 0, 64, 255)]
    public void SemiTransparentPixelsUsePremultipliedBgra(int alpha, int blue, int green, int red)
    {
        byte[] rgba = [255, 64, 0, (byte)alpha];
        Assert.Equal<byte>([(byte)blue, (byte)green, (byte)red, (byte)alpha], PixelBuffers.PremultiplyRgba(rgba));
    }

    /// <summary>Adjacent opaque and translucent pixels keep their original order and independent alpha.</summary>
    [Fact]
    public void MultiplePixelsDoNotBleedAcrossBoundaries()
    {
        byte[] rgba = [7, 31, 199, 255, 90, 180, 240, 85];
        Assert.Equal<byte>([199, 31, 7, 255, 80, 60, 30, 85], PixelBuffers.PremultiplyRgba(rgba));
        Assert.Equal<byte>([7, 31, 199, 255, 90, 180, 240, 85], rgba);
    }

    /// <summary>The cancellable native-map upload path preserves opaque, translucent, and hidden source colors correctly.</summary>
    [Fact]
    public void CancellableConversionPreservesPremultipliedAlphaContract()
    {
        byte[] rgba = [255, 17, 231, 0, 90, 180, 240, 85, 7, 31, 199, 255];
        var before = (byte[])rgba.Clone();
        using var cancellation = new CancellationTokenSource();
        var bgra = PixelBuffers.PremultiplyRgba(rgba, cancellation.Token);
        Assert.Equal<byte>([0, 0, 0, 0, 80, 60, 30, 85, 199, 31, 7, 255], bgra);
        Assert.Equal(before, rgba);
        Assert.NotSame(rgba, bgra);
    }

    /// <summary>A retired source cannot allocate or publish upload pixels, including an empty-image conversion.</summary>
    [Fact]
    public void CanceledConversionDoesNotPublishOrChangeSource()
    {
        byte[] rgba = [255, 17, 231, 128];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => PixelBuffers.PremultiplyRgba(rgba, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() => PixelBuffers.PremultiplyRgba([], cancellation.Token));
        Assert.Equal<byte>([255, 17, 231, 128], rgba);
    }

    /// <summary>NMT's RGB inputs acquire opaque alpha without modifying the original bytes.</summary>
    [Fact]
    public void OpaqueRgbRetainsChannelValuesAndInput()
    {
        byte[] rgb = [7, 31, 199, 240, 180, 90];
        Assert.Equal<byte>([199, 31, 7, 255, 90, 180, 240, 255], PixelBuffers.OpaqueRgb(rgb));
        Assert.Equal<byte>([7, 31, 199, 240, 180, 90], rgb);
    }

    /// <summary>Incomplete pixels fail explicitly instead of reading beyond the provided buffer.</summary>
    [Fact]
    public void IncompletePixelTailsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => PixelBuffers.PremultiplyRgba([1, 2, 3]));
        Assert.Throws<ArgumentException>(() => PixelBuffers.OpaqueRgb([1, 2]));
        Assert.Empty(PixelBuffers.PremultiplyRgba([]));
        Assert.Empty(PixelBuffers.OpaqueRgb([]));
    }
}
