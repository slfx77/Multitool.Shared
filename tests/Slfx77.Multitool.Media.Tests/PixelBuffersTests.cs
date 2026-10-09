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
        Assert.Equal([(byte)blue, (byte)green, (byte)red, (byte)alpha], PixelBuffers.PremultiplyRgba(rgba));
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

    /// <summary>Normalized pixels retain source order and distinct colors with opaque alpha and independent storage.</summary>
    [Fact]
    public void OpaqueRgbaRetainsColorOrderAndInput()
    {
        byte[] rgb = [7, 31, 199, 240, 180, 90, 0, 255, 17];
        var rgba = PixelBuffers.OpaqueRgba(rgb, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([7, 31, 199, 255, 240, 180, 90, 255, 0, 255, 17, 255], rgba);
        Assert.Equal<byte>([7, 31, 199, 240, 180, 90, 0, 255, 17], rgb);
        Assert.NotSame(rgb, rgba);
    }

    /// <summary>Callers can select a complete pixel prefix without reading or modifying a trailing decoder suffix.</summary>
    [Fact]
    public void OpaqueRgbaConvertsOnlyTheSuppliedPrefix()
    {
        byte[] rgb = [7, 31, 199, 240, 180, 90, 99];
        Assert.Equal<byte>([7, 31, 199, 255, 240, 180, 90, 255],
            PixelBuffers.OpaqueRgba(rgb.AsSpan(0, 6), TestContext.Current.CancellationToken));
        Assert.Equal<byte>([7, 31, 199, 240, 180, 90, 99], rgb);
    }

    /// <summary>Malformed RGB keeps the existing argument failure precedence even when cancellation is already requested.</summary>
    /// <param name="length">A byte count that cannot describe complete RGB pixels.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void OpaqueRgbaRejectsIncompletePixelsBeforeCancellation(int length)
    {
        var rgb = new byte[length];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = Assert.Throws<ArgumentException>(() => PixelBuffers.OpaqueRgba(rgb, cancellation.Token));
        Assert.Equal("rgb", error.ParamName);
        Assert.Equal(new byte[length], rgb);
    }

    /// <summary>Retired work cannot return either a populated or empty normalized image or mutate borrowed input.</summary>
    [Fact]
    public void CanceledOpaqueRgbaDoesNotPublishOrChangeSource()
    {
        byte[] rgb = [7, 31, 199];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() => PixelBuffers.OpaqueRgba(rgb, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Throws<OperationCanceledException>(() => PixelBuffers.OpaqueRgba([], cancellation.Token));
        Assert.Equal<byte>([7, 31, 199], rgb);
    }

    /// <summary>Incomplete pixels fail explicitly instead of reading beyond the provided buffer.</summary>
    [Fact]
    public void IncompletePixelTailsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => PixelBuffers.PremultiplyRgba([1, 2, 3]));
        Assert.Throws<ArgumentException>(() => PixelBuffers.OpaqueRgb([1, 2]));
        Assert.Empty(PixelBuffers.PremultiplyRgba([]));
        Assert.Empty(PixelBuffers.OpaqueRgb([]));
        Assert.Empty(PixelBuffers.OpaqueRgba([], TestContext.Current.CancellationToken));
    }
}
