using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Pins the whole-factor pixel replication the native video bridge applies before handing frames to the player.</summary>
public sealed class NearestNeighborUpscalerTests
{
    /// <summary>A canceled preparation leaves the caller's destination untouched, including the scale-one copy path.</summary>
    /// <param name="scale">The requested whole enlargement factor.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void CancellationBeforeWritingPreservesDestination(int scale)
    {
        byte[] source = [1, 2, 3, 4];
        var destination = Enumerable.Repeat((byte)37, 4 * scale * scale).ToArray();
        Assert.Throws<OperationCanceledException>(() => NearestNeighborUpscaler.Upscale(
            source, 1, 1, scale, destination, false, new CancellationToken(true)));
        Assert.All(destination, value => Assert.Equal(37, value));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, source);
    }

    /// <summary>Scale one is a plain copy, exchanging the first and third channels only when the caller asks.</summary>
    [Fact]
    public void ScaleOneCopiesPixelsAndSwapsRedBlueOnlyWhenAsked()
    {
        var source = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var copied = new byte[source.Length];
        NearestNeighborUpscaler.Upscale(source, 2, 1, 1, copied, swapRedBlue: false, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(source, copied);

        var swapped = new byte[source.Length];
        NearestNeighborUpscaler.Upscale(source, 2, 1, 1, swapped, swapRedBlue: true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 3, 2, 1, 4, 7, 6, 5, 8 }, swapped);
    }

    /// <summary>Every destination pixel of a 2x2 source enlarged three times equals the source pixel it came from, at the tightly packed row stride.</summary>
    /// <param name="swapRedBlue">Whether the replicated pixels also exchange their first and third channels.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScaleReplicatesEachSourcePixelIntoAKByKBlock(bool swapRedBlue)
    {
        const int width = 2;
        const int height = 2;
        const int scale = 3;
        var source = new byte[width * height * 4];
        for (var i = 0; i < source.Length; i++)
        {
            source[i] = (byte)(10 * i + 1);
        }

        var destination = new byte[NearestNeighborUpscaler.ScaledByteCount(width, height, scale)];
        NearestNeighborUpscaler.Upscale(source, width, height, scale, destination, swapRedBlue, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(6 * 6 * 4, destination.Length);
        var stride = scale * width * 4;
        for (var y = 0; y < height * scale; y++)
        {
            for (var x = 0; x < width * scale; x++)
            {
                var s = (y / scale * width + x / scale) * 4;
                var d = y * stride + x * 4;
                var expected = swapRedBlue
                    ? new[] { source[s + 2], source[s + 1], source[s], source[s + 3] }
                    : new[] { source[s], source[s + 1], source[s + 2], source[s + 3] };
                Assert.Equal(expected, destination.AsSpan(d, 4).ToArray());
            }
        }
    }

    /// <summary>A transparent and a half-transparent pixel keep their color bytes; nothing is premultiplied by alpha.</summary>
    [Fact]
    public void AlphaIsCopiedStraightWithoutPremultiply()
    {
        var source = new byte[] { 200, 100, 50, 0, 200, 100, 50, 128 };
        var destination = new byte[NearestNeighborUpscaler.ScaledByteCount(2, 1, 2)];
        NearestNeighborUpscaler.Upscale(source, 2, 1, 2, destination, swapRedBlue: true, cancellationToken: TestContext.Current.CancellationToken);

        var expectedRow = new byte[] { 50, 100, 200, 0, 50, 100, 200, 0, 50, 100, 200, 128, 50, 100, 200, 128 };
        Assert.Equal(expectedRow, destination.AsSpan(0, 16).ToArray());
        Assert.Equal(expectedRow, destination.AsSpan(16, 16).ToArray());
    }

    /// <summary>A source or destination whose length disagrees with the dimensions is refused before any byte is written.</summary>
    [Fact]
    public void MismatchedSourceOrDestinationLengthThrows()
    {
        var source = new byte[2 * 2 * 4];
        var destination = new byte[NearestNeighborUpscaler.ScaledByteCount(2, 2, 2)];

        var shortSource = Assert.Throws<ArgumentException>(() => NearestNeighborUpscaler.Upscale(new byte[15], 2, 2, 2, new byte[64], false, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("rgba", shortSource.ParamName);
        var shortDestination = Assert.Throws<ArgumentException>(() => NearestNeighborUpscaler.Upscale(source, 2, 2, 2, new byte[63], false, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("destination", shortDestination.ParamName);
        var longDestination = Assert.Throws<ArgumentException>(() => NearestNeighborUpscaler.Upscale(source, 2, 2, 2, new byte[65], false, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("destination", longDestination.ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => NearestNeighborUpscaler.Upscale(source, 2, 2, 0, destination, false, cancellationToken: TestContext.Current.CancellationToken));

        NearestNeighborUpscaler.Upscale(source, 2, 2, 2, destination, false, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>The scaled byte count is exact for a real canvas and refuses to wrap for an impossible one.</summary>
    [Fact]
    public void ScaledByteCountUsesCheckedArithmetic()
    {
        Assert.Equal(2_304_000L, NearestNeighborUpscaler.ScaledByteCount(320, 200, 3));
        Assert.Equal(256_000L, NearestNeighborUpscaler.ScaledByteCount(320, 200, 1));
        Assert.Throws<OverflowException>(() => NearestNeighborUpscaler.ScaledByteCount(int.MaxValue, int.MaxValue, 1));
        Assert.Throws<OverflowException>(() => NearestNeighborUpscaler.ScaledByteCount(65_536, 65_536, 32_768));
        Assert.Throws<ArgumentOutOfRangeException>(() => NearestNeighborUpscaler.ScaledByteCount(0, 200, 1));
    }
}
