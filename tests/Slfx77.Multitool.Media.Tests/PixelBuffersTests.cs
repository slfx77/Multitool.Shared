using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the compositor pixel contract independently of a Windows bitmap host.</summary>
public sealed class PixelBuffersTests
{
    /// <summary>A dirty reusable destination is fully overwritten, including all four bytes of transparent pixels.</summary>
    [Fact]
    public void SpanConversionOverwritesDirtyTransparentOpaqueAndPartialPixels()
    {
        byte[] source = [255, 17, 231, 0, 90, 180, 240, 85, 7, 31, 199, 255];
        var before = (byte[])source.Clone();
        var destination = Enumerable.Repeat((byte)213, source.Length).ToArray();
        PixelBuffers.PremultiplyRgba(source, destination, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([0, 0, 0, 0, 80, 60, 30, 85, 199, 31, 7, 255], destination);
        Assert.Equal(before, source);
    }

    /// <summary>Source/destination slices bound conversion and leave sentinels outside the destination untouched.</summary>
    [Fact]
    public void SpanConversionRespectsExactSlicesAndAdjacentNonoverlappingMemory()
    {
        byte[] storage = [77, 7, 31, 199, 255, 211, 212, 213, 214, 88];
        PixelBuffers.PremultiplyRgba(storage.AsSpan(1, 4), storage.AsSpan(5, 4), TestContext.Current.CancellationToken);
        Assert.Equal<byte>([77, 7, 31, 199, 255, 199, 31, 7, 255, 88], storage);
    }

    /// <summary>Both overlap directions and exact aliasing are refused before any producer byte can change.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void SpanConversionRejectsEveryOverlapBeforeWrites(int sourceOffset, int destinationOffset)
    {
        byte[] storage = [7, 31, 199, 255, 55];
        var before = (byte[])storage.Clone();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failure = Assert.Throws<ArgumentException>(() => PixelBuffers.PremultiplyRgba(
            storage.AsSpan(sourceOffset, 4), storage.AsSpan(destinationOffset, 4), canceled.Token));
        Assert.Equal("bgra", failure.ParamName);
        Assert.Equal(before, storage);
    }

    /// <summary>Short and oversized destinations fail, rather than silently publishing a prefix or stale suffix.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    public void SpanConversionRequiresExactDestinationLengthBeforeCancellation(int length)
    {
        byte[] source = [7, 31, 199, 255];
        var destination = Enumerable.Repeat((byte)213, length).ToArray();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<ArgumentException>(() => PixelBuffers.PremultiplyRgba(source, destination, canceled.Token));
        Assert.All(destination, value => Assert.Equal((byte)213, value));
        Assert.Equal<byte>([7, 31, 199, 255], source);
    }

    /// <summary>Malformed pixels and a canceled valid operation cannot partially overwrite reusable output.</summary>
    [Fact]
    public void SpanConversionValidatesIncompletePixelsThenObservesCancellationBeforeWrites()
    {
        byte[] incomplete = [1, 2, 3];
        byte[] shortOutput = [211, 212, 213];
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var invalid =
            Assert.Throws<ArgumentException>(() =>
                PixelBuffers.PremultiplyRgba(incomplete, shortOutput, canceled.Token));
        Assert.Equal("rgba", invalid.ParamName);
        Assert.Equal<byte>([211, 212, 213], shortOutput);
        byte[] valid = [7, 31, 199, 255];
        byte[] output = [211, 212, 213, 214];
        var failure =
            Assert.Throws<OperationCanceledException>(() =>
                PixelBuffers.PremultiplyRgba(valid, output, canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.Equal<byte>([211, 212, 213, 214], output);
        Assert.Equal<byte>([7, 31, 199, 255], valid);
        Assert.Throws<OperationCanceledException>(() => PixelBuffers.PremultiplyRgba([], [], canceled.Token));
        PixelBuffers.PremultiplyRgba([], [], TestContext.Current.CancellationToken);
    }

    /// <summary>A complete long destination crosses several cancellation checkpoints with independently pinned pixels.</summary>
    [Fact]
    public void SpanConversionWritesEveryPixelAcrossCheckpointBoundaries()
    {
        var source = new byte[2051 * 4];
        var destination = Enumerable.Repeat((byte)213, source.Length).ToArray();
        for (var index = 0; index < source.Length; index += 4)
        {
            source[index] = 90;
            source[index + 1] = 180;
            source[index + 2] = 240;
            source[index + 3] = index % 8 == 0 ? (byte)85 : (byte)0;
        }

        var before = (byte[])source.Clone();
        PixelBuffers.PremultiplyRgba(source, destination, TestContext.Current.CancellationToken);
        for (var pixel = 0; pixel < 2051; pixel++)
        {
            Assert.Equal(pixel % 2 == 0 ? [80, 60, 30, 85] : [0, 0, 0, 0], destination[(pixel * 4)..(pixel * 4 + 4)]);
        }

        Assert.Equal(before, source);
    }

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

    /// <summary>Palette expansion keeps straight RGBA, including hidden RGB and partial alpha, without changing either input.</summary>
    [Fact]
    public void IndexedExpansionPreservesEveryRgbaComponent()
    {
        byte[] indices = [2, 0, 1, 2];
        byte[] palette = [255, 17, 231, 0, 90, 180, 240, 85, 7, 31, 199, 255];
        var originalIndices = (byte[])indices.Clone();
        var originalPalette = (byte[])palette.Clone();
        var destination = Enumerable.Repeat((byte)213, 16).ToArray();
        PixelBuffers.ExpandIndexedRgba(indices, palette, destination, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([7, 31, 199, 255, 255, 17, 231, 0, 90, 180, 240, 85, 7, 31, 199, 255], destination);
        Assert.Equal(originalIndices, indices);
        Assert.Equal(originalPalette, palette);
    }

    /// <summary>Unsigned index 255 reaches the last palette entry, while offset destinations retain their sentinels.</summary>
    [Fact]
    public void IndexedExpansionUsesAllByteValuesAndExactDestinationSlice()
    {
        var palette = new byte[256 * 4];
        byte[] first = [11, 22, 33, 0];
        byte[] last = [44, 55, 66, 127];
        first.CopyTo(palette, 0);
        last.CopyTo(palette, 255 * 4);
        byte[] storage = [77, 213, 213, 213, 213, 213, 213, 213, 213, 88];
        PixelBuffers.ExpandIndexedRgba([255, 0], palette, storage.AsSpan(1, 8), TestContext.Current.CancellationToken);
        Assert.Equal<byte>([77, 44, 55, 66, 127, 11, 22, 33, 0, 88], storage);
    }

    /// <summary>Adjacent slices of one allocation are valid when neither input overlaps the output.</summary>
    [Fact]
    public void IndexedExpansionSupportsAdjacentNonoverlappingSlices()
    {
        byte[] storage = [1, 0, 1, 2, 3, 0, 5, 6, 7, 128, 213, 213, 213, 213, 213, 213, 213, 213];
        PixelBuffers.ExpandIndexedRgba(storage.AsSpan(0, 2), storage.AsSpan(2, 8), storage.AsSpan(10, 8),
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([1, 0, 1, 2, 3, 0, 5, 6, 7, 128, 5, 6, 7, 128, 1, 2, 3, 0], storage);
    }

    /// <summary>An incomplete palette is a shape error before cancellation and before any output changes.</summary>
    /// <param name="length">A palette byte count that cannot contain complete RGBA entries.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void IndexedExpansionRejectsIncompletePaletteBeforeCancellation(int length)
    {
        byte[] destination = [211, 212, 213, 214];
        var palette = new byte[length];
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = Assert.Throws<ArgumentException>(() =>
            PixelBuffers.ExpandIndexedRgba([0], palette, destination, cancellation.Token));
        Assert.Equal("paletteRgba", failure.ParamName);
        Assert.Equal<byte>([211, 212, 213, 214], destination);
    }

    /// <summary>Short and oversized output spans cannot publish a prefix or retain an unwritten suffix.</summary>
    /// <param name="length">A destination byte count unequal to the required four bytes.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(8)]
    public void IndexedExpansionRequiresExactOutputLengthBeforeCancellation(int length)
    {
        var destination = Enumerable.Repeat((byte)213, length).ToArray();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = Assert.Throws<ArgumentException>(() =>
            PixelBuffers.ExpandIndexedRgba([0], [1, 2, 3, 4], destination, cancellation.Token));
        Assert.Equal("destinationRgba", failure.ParamName);
        Assert.All(destination, value => Assert.Equal((byte)213, value));
    }

    /// <summary>Even an invalid final index is rejected before the valid prefix can overwrite output.</summary>
    /// <param name="invalidPosition">The source position whose value has no corresponding palette entry.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void IndexedExpansionValidatesAllReferencesBeforeWrites(int invalidPosition)
    {
        byte[] indices = [0, 1, 0];
        indices[invalidPosition] = 2;
        byte[] palette = [11, 22, 33, 0, 44, 55, 66, 127];
        var destination = Enumerable.Repeat((byte)213, 12).ToArray();
        var failure = Assert.Throws<ArgumentException>(() => PixelBuffers.ExpandIndexedRgba(
            indices, palette, destination, TestContext.Current.CancellationToken));
        Assert.Equal("indices", failure.ParamName);
        Assert.All(destination, value => Assert.Equal((byte)213, value));
        Assert.Equal((byte)2, indices[invalidPosition]);
        Assert.Equal<byte>([11, 22, 33, 0, 44, 55, 66, 127], palette);
    }

    /// <summary>Input indices cannot alias any destination byte, including a different overlapping slice.</summary>
    /// <param name="offset">The one-byte index slice within the four-byte destination.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void IndexedExpansionRejectsIndexOutputOverlapBeforeCancellation(int offset)
    {
        byte[] storage = [0, 0, 0, 0];
        var before = (byte[])storage.Clone();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = Assert.Throws<ArgumentException>(() =>
            PixelBuffers.ExpandIndexedRgba(storage.AsSpan(offset, 1), [11, 22, 33, 44], storage, cancellation.Token));
        Assert.Equal("destinationRgba", failure.ParamName);
        Assert.Equal(before, storage);
    }

    /// <summary>Exact and directional palette/output overlap is rejected before the palette can be corrupted.</summary>
    /// <param name="paletteOffset">The first palette byte within shared storage.</param>
    /// <param name="outputOffset">The first output byte within shared storage.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void IndexedExpansionRejectsPaletteOutputOverlapBeforeCancellation(int paletteOffset, int outputOffset)
    {
        byte[] storage = [11, 22, 33, 44, 55];
        var before = (byte[])storage.Clone();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = Assert.Throws<ArgumentException>(() => PixelBuffers.ExpandIndexedRgba([0],
            storage.AsSpan(paletteOffset, 4), storage.AsSpan(outputOffset, 4), cancellation.Token));
        Assert.Equal("destinationRgba", failure.ParamName);
        Assert.Equal(before, storage);
    }

    /// <summary>No implicit black or transparent fallback is applied when a nonempty source has no palette.</summary>
    [Fact]
    public void IndexedExpansionRejectsMissingPaletteBeforeWrites()
    {
        byte[] destination = [211, 212, 213, 214];
        var failure = Assert.Throws<ArgumentException>(() => PixelBuffers.ExpandIndexedRgba(
            [0], [], destination, TestContext.Current.CancellationToken));
        Assert.Equal("indices", failure.ParamName);
        Assert.Equal<byte>([211, 212, 213, 214], destination);
    }

    /// <summary>Empty images remain valid while pre-canceling either empty or populated work preserves the exact token.</summary>
    [Fact]
    public void IndexedExpansionSupportsEmptyInputAndPreCancellation()
    {
        PixelBuffers.ExpandIndexedRgba([], [], [], TestContext.Current.CancellationToken);
        PixelBuffers.ExpandIndexedRgba([], [11, 22, 33, 44], [], TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        byte[] destination = [211, 212, 213, 214];
        var failure = Assert.Throws<OperationCanceledException>(() =>
            PixelBuffers.ExpandIndexedRgba([0], [11, 22, 33, 44], destination, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal<byte>([211, 212, 213, 214], destination);
        var empty = Assert.Throws<OperationCanceledException>(() =>
            PixelBuffers.ExpandIndexedRgba([], [], [], cancellation.Token));
        Assert.Equal(cancellation.Token, empty.CancellationToken);
    }

    /// <summary>Palette expansion crosses cancellation-checkpoint boundaries without changing straight-alpha values.</summary>
    [Fact]
    public void IndexedExpansionWritesEveryPixelAcrossCheckpointBoundaries()
    {
        var indices = new byte[2051];
        var destination = Enumerable.Repeat((byte)213, indices.Length * 4).ToArray();
        for (var pixel = 0; pixel < indices.Length; pixel++)
        {
            indices[pixel] = pixel % 2 == 0 ? (byte)0 : (byte)1;
        }

        PixelBuffers.ExpandIndexedRgba(indices, [255, 17, 231, 0, 90, 180, 240, 85], destination,
            TestContext.Current.CancellationToken);
        for (var pixel = 0; pixel < indices.Length; pixel++)
        {
            Assert.Equal(pixel % 2 == 0 ? [255, 17, 231, 0] : [90, 180, 240, 85],
                destination.AsSpan(pixel * 4, 4).ToArray());
        }
    }

    /// <summary>The reusable span path performs no per-call managed allocation after warmup.</summary>
    [Fact]
    public void IndexedExpansionDoesNotAllocateASecondImageOrWorkingBuffer()
    {
        byte[] indices = [0, 1, 0, 1];
        byte[] palette = [11, 22, 33, 0, 44, 55, 66, 127];
        var destination = new byte[16];
        var token = TestContext.Current.CancellationToken;
        PixelBuffers.ExpandIndexedRgba(indices, palette, destination, token);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < 32; iteration++)
        {
            PixelBuffers.ExpandIndexedRgba(indices, palette, destination, token);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
        Assert.Equal<byte>([11, 22, 33, 0, 44, 55, 66, 127, 11, 22, 33, 0, 44, 55, 66, 127], destination);
    }
}
