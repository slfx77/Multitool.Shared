using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks display-only filtering, explicit coverage targets, hidden colors and borrowed-source cancellation.</summary>
public sealed class RgbaDisplayMipChainTests
{
    /// <summary>Opaque images preserve the established plain filter exactly, including both odd edges and sRGB decoding.</summary>
    /// <param name="srgb">Whether the established filter decodes color through sRGB.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpaqueOddImageEqualsPlainFilter(bool srgb)
    {
        var bytes = new byte[3 * 5 * 4];
        for (var texel = 0; texel < 15; texel++)
        {
            bytes[texel * 4] = (byte)(texel * 17);
            bytes[texel * 4 + 1] = (byte)(255 - texel * 13);
            bytes[texel * 4 + 2] = (byte)(texel * 7);
            bytes[texel * 4 + 3] = 255;
        }

        var source = new DecodedImage(3, 5, bytes);
        var plain = RgbaMipChain.Create(source, srgb, 12, TestContext.Current.CancellationToken);
        var weighted = RgbaDisplayMipChain.CreateAlphaWeighted(source, srgb, 12,
            TestContext.Current.CancellationToken);
        Assert.Same(source, weighted[0]);
        Assert.Equal(3, weighted.Count);
        for (var level = 0; level < plain.Count; level++)
        {
            Assert.Equal(plain[level].Width, weighted[level].Width);
            Assert.Equal(plain[level].Height, weighted[level].Height);
            Assert.Equal(plain[level].Pixels.ToArray(), weighted[level].Pixels.ToArray());
        }
    }

    /// <summary>A zero-alpha green texel cannot tint the visible red, while alpha remains a plain area average.</summary>
    [Fact]
    public void WeightedColorIgnoresTransparentKeyColor()
    {
        byte[] bytes = [255, 0, 0, 255, 0, 255, 0, 0];
        var source = new DecodedImage(2, 1, bytes);
        var result = RgbaDisplayMipChain.CreateAlphaWeighted(source, false, 4,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([255, 0, 0, 128], result[1].Pixels.ToArray());
        Assert.Equal<byte>([255, 0, 0, 255, 0, 255, 0, 0], bytes);
    }

    /// <summary>A footprint with no visible alpha keeps its plain color average instead of inventing black.</summary>
    /// <param name="srgb">Whether color is averaged in linear light.</param>
    /// <param name="channel">The independently calculated encoded half-intensity value.</param>
    [Theory]
    [InlineData(false, 128)]
    [InlineData(true, 188)]
    public void TransparentFootprintKeepsPlainColor(bool srgb, byte channel)
    {
        var source = new DecodedImage(2, 1, new byte[] { 255, 0, 0, 0, 0, 0, 255, 0 });
        var result = RgbaDisplayMipChain.CreateAlphaWeighted(source, srgb, 4,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([channel, 0, channel, 0], result[1].Pixels.ToArray());
    }

    /// <summary>The final odd row or column contributes its complete area to the single destination texel.</summary>
    /// <param name="width">The source width.</param>
    /// <param name="height">The source height.</param>
    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 3)]
    public void OddEdgeContributesItsWholeArea(int width, int height)
    {
        var source = new DecodedImage(width, height,
            new byte[] { 0, 0, 0, 255, 0, 0, 0, 255, 255, 0, 0, 255 });
        var result = RgbaDisplayMipChain.CreateAlphaWeighted(source, false, 4,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([85, 0, 0, 255], result[1].Pixels.ToArray());
    }

    /// <summary>Equal unscaled alphas choose the two lowest dither ranks, preserving all RGB bytes.</summary>
    [Fact]
    public void CoverageTiesUseOrderedDitherRatherThanRasterBand()
    {
        var source = Uniform(4, 4, 128);
        var result = RgbaDisplayMipChain.CreateCoverage(source, false, 128, 1, 2, 20,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([30, 60, 90, 128, 30, 60, 90, 127, 30, 60, 90, 127, 30, 60, 90, 128],
            result[1].Pixels.ToArray());
        Assert.Equal<byte>([30, 60, 90, 128], result[2].Pixels.ToArray());
    }

    /// <summary>The second reduction uses unscaled alpha, even after the preceding level's coverage has changed.</summary>
    [Fact]
    public void CoverageScalingNeverCompoundsIntoFollowingLevel()
    {
        var bytes = new byte[64];
        byte[] blockAlpha = [200, 100, 50, 0];
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                var offset = (y * 4 + x) * 4;
                bytes[offset] = 30;
                bytes[offset + 3] = blockAlpha[(y / 2) * 2 + x / 2];
            }
        }

        var result = RgbaDisplayMipChain.CreateCoverage(new DecodedImage(4, 4, bytes), false, 128,
            1, 4, 20, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([30, 0, 0, 128, 30, 0, 0, 64, 30, 0, 0, 32, 30, 0, 0, 0],
            result[1].Pixels.ToArray());
        Assert.Equal<byte>([30, 0, 0, 88], result[2].Pixels.ToArray());
        Assert.Equal(200, bytes[3]);
    }

    /// <summary>An original-base target can disagree with the prepared source's passing fraction and still controls the tail.</summary>
    [Fact]
    public void ExplicitOriginalTargetOverridesPreparedSourceFraction()
    {
        var source = Uniform(2, 2, 200);
        var result = RgbaDisplayMipChain.CreateCoverage(source, false, 128, 1, 4, 4,
            TestContext.Current.CancellationToken);
        Assert.Same(source, result[0]);
        Assert.Equal<byte>([30, 60, 90, 127], result[1].Pixels.ToArray());
        Assert.Equal(200, source.Pixels.Span[3]);
    }

    /// <summary>Valid Int64 fractions immediately below and above one half do not overflow intermediate products.</summary>
    /// <param name="aboveHalf">Whether the target is just above one half.</param>
    /// <param name="expectedAlpha">The literal expected passing or failing alpha for one destination texel.</param>
    [Theory]
    [InlineData(false, 127)]
    [InlineData(true, 128)]
    public void Int64TargetUsesExactHalfUpRounding(bool aboveHalf, byte expectedAlpha)
    {
        var passing = long.MaxValue / 2 + (aboveHalf ? 1 : 0);
        var result = RgbaDisplayMipChain.CreateCoverage(Uniform(2, 2, 200), false, 128,
            passing, long.MaxValue, 4, TestContext.Current.CancellationToken);
        Assert.Equal<byte>([30, 60, 90, expectedAlpha], result[1].Pixels.ToArray());
    }

    /// <summary>The documented zero-unscaled-alpha exception preserves zero rather than fabricating visible coverage.</summary>
    [Fact]
    public void ZeroUnscaledAlphaRetainsDocumentedFallback()
    {
        var result = RgbaDisplayMipChain.CreateCoverage(Uniform(2, 2, 0), false, 128, 1, 2, 4,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([30, 60, 90, 0], result[1].Pixels.ToArray());
    }

    /// <summary>Thresholds passing all or no stored alpha preserve the ordinary weighted alpha average.</summary>
    /// <param name="threshold">An all-pass or no-pass threshold.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(256)]
    public void DegenerateThresholdKeepsUnscaledAlpha(int threshold)
    {
        var source = new DecodedImage(2, 1, new byte[] { 30, 60, 90, 0, 30, 60, 90, 255 });
        var result = RgbaDisplayMipChain.CreateCoverage(source, false, threshold, 4,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([30, 60, 90, 128], result[1].Pixels.ToArray());
    }

    /// <summary>Fully passing or failing base fractions preserve the averaged alpha instead of forcing opaque or zero.</summary>
    /// <param name="alpha">A uniformly failing or uniformly passing alpha.</param>
    [Theory]
    [InlineData(64)]
    [InlineData(200)]
    public void DegeneratePassingFractionKeepsUnscaledAlpha(byte alpha)
    {
        var result = RgbaDisplayMipChain.CreateCoverage(Uniform(2, 2, alpha), false, 128, 4,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([30, 60, 90, alpha], result[1].Pixels.ToArray());
    }

    /// <summary>A one-texel window clamps all four channels without changing the borrowed source.</summary>
    [Fact]
    public void WindowFillCopiesNearestAddressedTexelAndPreservesSource()
    {
        byte[] bytes = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        var source = new DecodedImage(2, 2, bytes);
        var result = RgbaDisplayMipChain.FillOutsideWindow(source, 1, 0, 1, 0,
            TestContext.Current.CancellationToken);
        Assert.NotSame(source, result);
        Assert.Equal<byte>([5, 6, 7, 8, 5, 6, 7, 8, 5, 6, 7, 8, 5, 6, 7, 8], result.Pixels.ToArray());
        Assert.Equal<byte>([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16], bytes);
        Assert.Same(source, RgbaDisplayMipChain.FillOutsideWindow(source, 0, 0, 1, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>A hidden center averages both shown neighbors in one ring; neither visitation order nor key color biases it.</summary>
    /// <param name="srgb">Whether color is averaged in linear light.</param>
    /// <param name="channel">The independent encoded half-intensity value.</param>
    [Theory]
    [InlineData(false, 128)]
    [InlineData(true, 188)]
    public void HiddenRingUsesBothNeighborsAndRetainsAlpha(bool srgb, byte channel)
    {
        byte[] bytes = [255, 0, 0, 255, 0, 255, 0, 0, 0, 0, 255, 255];
        var result = RgbaDisplayMipChain.FillHiddenColor(new DecodedImage(3, 1, bytes), 1, srgb,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([255, 0, 0, 255, channel, 0, channel, 0, 0, 0, 255, 255], result.Pixels.ToArray());
        Assert.Equal<byte>([255, 0, 0, 255, 0, 255, 0, 0, 0, 0, 255, 255], bytes);
    }

    /// <summary>A partly visible neighbor contributes its original alpha weight, not the same weight as an opaque one.</summary>
    [Fact]
    public void HiddenRingWeightsShownNeighborsByAlpha()
    {
        var source = new DecodedImage(3, 1, new byte[] { 255, 0, 0, 255, 0, 255, 0, 0, 0, 0, 255, 85 });
        var result = RgbaDisplayMipChain.FillHiddenColor(source, 1, false,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([255, 0, 0, 255, 191, 0, 64, 0, 0, 0, 255, 85], result.Pixels.ToArray());
    }

    /// <summary>No hidden or no shown texels need a private copy, including the two sentinel thresholds.</summary>
    /// <param name="threshold">An all-shown or all-hidden threshold.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(256)]
    public void HiddenFillNoOpRetainsBorrowedIdentity(int threshold)
    {
        var source = Uniform(2, 2, 128);
        Assert.Same(source, RgbaDisplayMipChain.FillHiddenColor(source, threshold, false,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Later rings inherit the nearest filled color while every originally hidden alpha stays zero.</summary>
    [Fact]
    public void HiddenFillPropagatesBeyondFirstRing()
    {
        var source = new DecodedImage(4, 1,
            new byte[] { 255, 0, 0, 255, 0, 255, 0, 0, 0, 0, 255, 0, 255, 255, 0, 0 });
        var result = RgbaDisplayMipChain.FillHiddenColor(source, 1, false,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([255, 0, 0, 255, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0], result.Pixels.ToArray());
    }

    /// <summary>The minimum declared mask threshold retains the lower-cutoff material's visible green texel.</summary>
    [Fact]
    public void HiddenFillPreservesEveryTexelAtMinimumShownThreshold()
    {
        var source = new DecodedImage(3, 1, new byte[] { 255, 0, 0, 128, 0, 255, 0, 64, 0, 0, 255, 0 });
        var result = RgbaDisplayMipChain.FillHiddenColor(source, 64, false,
            TestContext.Current.CancellationToken);
        Assert.Equal<byte>([255, 0, 0, 128, 0, 255, 0, 64, 0, 255, 0, 0], result.Pixels.ToArray());
    }

    /// <summary>Inclusive thresholds retain exact byte-boundary behavior, including the two sentinel thresholds.</summary>
    /// <param name="threshold">The inclusive passing threshold.</param>
    /// <param name="expected">The count independently read from the four literal alpha bytes.</param>
    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 3)]
    [InlineData(128, 2)]
    [InlineData(255, 1)]
    [InlineData(256, 0)]
    public void CountUsesInclusiveThreshold(int threshold, long expected)
    {
        var source = new DecodedImage(4, 1, new byte[] { 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 128, 0, 0, 0, 255 });
        Assert.Equal(expected, RgbaDisplayMipChain.CountTexelsAtOrAboveAlpha(source, threshold,
            TestContext.Current.CancellationToken));
    }

    /// <summary>All chain routes reject an insufficient complete-chain budget before touching borrowed pixels.</summary>
    /// <param name="route">Weighted, implicit coverage, or explicit coverage.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void BudgetRejectionReadsNoSourcePixels(int route)
    {
        using var memory = new RgbaMipChainTestMemory(new byte[64]);
        var source = new DecodedImage(4, 4, memory.Memory);
        var reads = memory.ReadCount;
        Assert.Throws<InvalidOperationException>(() => Chain(route, source, 19,
            TestContext.Current.CancellationToken));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
    }

    /// <summary>Pre-canceled fills, counting and filtering cannot read or dispose borrowed pixels.</summary>
    /// <param name="route">Count, hidden fill, window fill, weighted, or implicit coverage.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PreCanceledOperationReadsNoSourcePixels(int route)
    {
        using var memory = new RgbaMipChainTestMemory(new byte[16]);
        var source = new DecodedImage(2, 2, memory.Memory);
        var reads = memory.ReadCount;
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => Operate(route, source, cancellation.Token));
        Assert.Equal(reads, memory.ReadCount);
        Assert.False(memory.IsDisposed);
    }

    /// <summary>Cancellation during the source read cannot escape through the all-hidden no-op return or a tiny scan.</summary>
    /// <param name="route">Count, hidden fill, window fill, weighted, or implicit coverage.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void SourceReadCancellationReturnsNoResultAndKeepsOwner(int route)
    {
        using var memory = new RgbaMipChainTestMemory(new byte[16]);
        var source = new DecodedImage(2, 2, memory.Memory);
        using var cancellation = new CancellationTokenSource();
        memory.WhenRead = cancellation.Cancel;
        Assert.Throws<OperationCanceledException>(() => Operate(route, source, cancellation.Token));
        Assert.False(memory.IsDisposed);
    }

    /// <summary>Builds a uniform image without using the production filter as an expected-value oracle.</summary>
    /// <param name="width">The image width.</param>
    /// <param name="height">The image height.</param>
    /// <param name="alpha">Every source alpha.</param>
    /// <returns>A new image with RGB 30, 60, 90.</returns>
    private static DecodedImage Uniform(int width, int height, byte alpha)
    {
        var pixels = new byte[width * height * 4];
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            pixels[offset] = 30;
            pixels[offset + 1] = 60;
            pixels[offset + 2] = 90;
            pixels[offset + 3] = alpha;
        }

        return new DecodedImage(width, height, pixels);
    }

    /// <summary>Exercises the three independently admitted generation entry points.</summary>
    /// <param name="route">The selected entry point.</param>
    /// <param name="source">The borrowed image.</param>
    /// <param name="budget">The total additional pixel budget.</param>
    /// <param name="token">The caller's cancellation token.</param>
    private static void Chain(int route, DecodedImage source, long budget, CancellationToken token)
    {
        switch (route)
        {
            case 0: RgbaDisplayMipChain.CreateAlphaWeighted(source, false, budget, token); break;
            case 1: RgbaDisplayMipChain.CreateCoverage(source, false, 128, budget, token); break;
            default: RgbaDisplayMipChain.CreateCoverage(source, false, 128, 1, 2, budget, token); break;
        }
    }

    /// <summary>Exercises pixel-reading entry points using the same independently controlled memory owner.</summary>
    /// <param name="route">The selected operation.</param>
    /// <param name="source">The borrowed 2 by 2 image.</param>
    /// <param name="token">The caller's cancellation token.</param>
    private static void Operate(int route, DecodedImage source, CancellationToken token)
    {
        switch (route)
        {
            case 0: RgbaDisplayMipChain.CountTexelsAtOrAboveAlpha(source, 128, token); break;
            case 1: RgbaDisplayMipChain.FillHiddenColor(source, 1, false, token); break;
            case 2: RgbaDisplayMipChain.FillOutsideWindow(source, 0, 0, 0, 0, token); break;
            case 3: RgbaDisplayMipChain.CreateAlphaWeighted(source, false, 4, token); break;
            default: RgbaDisplayMipChain.CreateCoverage(source, false, 128, 4, token); break;
        }
    }
}
