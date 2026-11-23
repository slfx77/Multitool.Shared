using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>
///     Generates display-only RGBA8 mip chains for a renderer's distance filtering: color averaged in linear light and
///     weighted by alpha, cutout coverage kept at the material's alpha test, and texels outside the window the texture
///     coordinates address replaced by their nearest addressed texel before filtering, so a texel the engine never shows
///     cannot tint one it does.
/// </summary>
/// <remarks>
///     <para>
///         Every chain uses <see cref="RgbaMipChain" />'s area filter: floor-halved levels down to 1 by 1, exact integer
///         footprints in which odd source edges contribute their whole area, RGB through the sRGB transfer function when
///         requested, and the same byte rounding. <see cref="CreatePlain" /> is <see cref="RgbaMipChain.Create" />.
///         <see cref="CreateAlphaWeighted" /> weights each texel's color by its alpha (a footprint without alpha takes its
///         plain average) and averages alpha plainly, which is the premultiplied average blending displays; an all-opaque
///         image gives <see cref="RgbaMipChain.Create" />'s bytes exactly.
///         <see cref="CreateCoverage(DecodedImage, bool, int, long, CancellationToken)" /> weights color the same way,
///         filters each level from the previous level's unscaled alpha (so scaling never compounds) and stores an alpha
///         scaled so that the fraction of texels passing a cutout's test stays the base level's.
///     </para>
///     <para>
///         Base-level preparation is separate and explicit: <see cref="FillOutsideWindow" /> and
///         <see cref="FillHiddenColor" /> return the source itself when no texel changes, so a caller retains a copy only
///         when one is made. Nothing here changes the source, and neither fill changes a texel the engine shows. Work is
///         linear in the source pixels, plus one histogram selection per coverage level.
///     </para>
/// </remarks>
public static class RgbaDisplayMipChain
{
    /// <summary>An alpha threshold no stored byte reaches: with it every texel fails the test.</summary>
    public const int NoPassingAlpha = 256;

    /// <summary>The 4 x 4 ordered-dither ranks that break coverage ties, row by row; lower ranks pass first.</summary>
    private static readonly byte[] DitherRanks = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    /// <summary>Counts the complete RGBA8 payload below a base level, exactly as <see cref="RgbaMipChain" /> counts it.</summary>
    /// <param name="width">The positive base width.</param>
    /// <param name="height">The positive base height.</param>
    /// <returns>The checked byte count of the floor-halved levels down to 1 by 1, excluding the base level.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="OverflowException">The payload cannot be represented by a signed 64-bit count.</exception>
    public static long GetAdditionalByteCount(int width, int height)
    {
        return RgbaMipChain.GetAdditionalByteCount(width, height);
    }

    /// <summary>Counts the texels whose alpha byte is at least a threshold.</summary>
    /// <param name="source">The image.</param>
    /// <param name="minimumAlpha">0 to <see cref="NoPassingAlpha" />: zero counts every texel and 256 none.</param>
    /// <param name="cancellationToken">Checked before pixel access and at most every 1024 texels.</param>
    /// <returns>The count.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The source does not hold exactly its RGBA8 payload.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The threshold is outside 0 to 256.</exception>
    /// <exception cref="OperationCanceledException">Counting was canceled; no count is returned.</exception>
    public static long CountTexelsAtOrAboveAlpha(DecodedImage source, int minimumAlpha,
        CancellationToken cancellationToken = default)
    {
        RequirePixels(source);
        RequireThreshold(minimumAlpha, nameof(minimumAlpha));
        cancellationToken.ThrowIfCancellationRequested();
        var pixels = source.Pixels.Span;
        long count = 0;
        for (var offset = 3; offset < pixels.Length; offset += 4)
        {
            CheckCancellation(offset / 4, cancellationToken);
            if (pixels[offset] >= minimumAlpha)
            {
                count++;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return count;
    }

    /// <summary>
    ///     Replaces every texel outside an inclusive window by its nearest texel inside it, all four channels, so a filter
    ///     that reaches past the window reads what the engine shows beside it.
    /// </summary>
    /// <param name="source">The borrowed image; its pixels are only read.</param>
    /// <param name="left">The window's first column.</param>
    /// <param name="top">The window's first row.</param>
    /// <param name="right">The window's last column, inclusive.</param>
    /// <param name="bottom">The window's last row, inclusive.</param>
    /// <param name="cancellationToken">Checked on every row and at most every 1024 texels.</param>
    /// <returns>The source itself when the window is the whole image, else a new image whose window texels are the source's.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The source does not hold exactly its RGBA8 payload.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The window is empty or reaches outside the image.</exception>
    /// <exception cref="OperationCanceledException">The fill was canceled; no image is returned.</exception>
    public static DecodedImage FillOutsideWindow(DecodedImage source, int left, int top, int right, int bottom,
        CancellationToken cancellationToken = default)
    {
        RequirePixels(source);
        ArgumentOutOfRangeException.ThrowIfNegative(left);
        ArgumentOutOfRangeException.ThrowIfNegative(top);
        ArgumentOutOfRangeException.ThrowIfLessThan(right, left);
        ArgumentOutOfRangeException.ThrowIfLessThan(bottom, top);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(right, source.Width);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bottom, source.Height);
        cancellationToken.ThrowIfCancellationRequested();
        if (left == 0 && top == 0 && right == source.Width - 1 && bottom == source.Height - 1)
        {
            return source;
        }

        var pixels = source.Pixels.Span;
        var stride = source.Width * 4;
        var filled = new byte[pixels.Length];
        for (var y = 0; y < source.Height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = Math.Clamp(y, top, bottom) * stride;
            var target = filled.AsSpan(y * stride, stride);
            for (var x = 0; x < source.Width; x++)
            {
                CheckCancellation(x, cancellationToken);
                pixels.Slice(row + Math.Clamp(x, left, right) * 4, 4).CopyTo(target.Slice(x * 4, 4));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(source.Width, source.Height, filled);
    }

    /// <summary>
    ///     Replaces the color of every texel the engine does not show (alpha below <paramref name="shownAlpha" />) by the
    ///     alpha-weighted average of its nearest shown texels, keeping every alpha and every shown texel exactly.
    /// </summary>
    /// <param name="source">The borrowed image; its pixels are only read.</param>
    /// <param name="shownAlpha">The lowest alpha byte the engine shows: 1 for blending, a cutout's passing alpha for a mask.</param>
    /// <param name="srgb">Whether colors are averaged in linear light through the sRGB transfer function.</param>
    /// <param name="cancellationToken">Checked on every ring and at most every 1024 scanned or filled texels.</param>
    /// <returns>The source itself when no texel is hidden or none is shown, else a new image.</returns>
    /// <remarks>
    ///     A dilation in rings over the eight neighbors: every hidden texel next to a shown one takes the average of those
    ///     shown neighbors weighted by their alpha, then each following ring the average of its already shown or filled
    ///     neighbors (a filled one weighs one), so each hidden texel takes the colors nearest it and no key color is left to
    ///     bleed into a filtered level. The result does not depend on the order texels are visited.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The source does not hold exactly its RGBA8 payload.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The threshold is outside 0 to 256.</exception>
    /// <exception cref="OperationCanceledException">The fill was canceled; no image is returned.</exception>
    public static DecodedImage FillHiddenColor(DecodedImage source, int shownAlpha, bool srgb,
        CancellationToken cancellationToken = default)
    {
        RequirePixels(source);
        RequireThreshold(shownAlpha, nameof(shownAlpha));
        cancellationToken.ThrowIfCancellationRequested();
        var count = source.Width * source.Height;
        var shown = CountTexelsAtOrAboveAlpha(source, shownAlpha, cancellationToken);
        if (shown == 0 || shown == count)
        {
            return source;
        }

        var filled = source.Pixels.ToArray();
        var assigned = new bool[count];
        var frontier = new List<int>((int)shown);
        for (var texel = 0; texel < count; texel++)
        {
            CheckCancellation(texel, cancellationToken);
            if (filled[texel * 4 + 3] < shownAlpha)
            {
                continue;
            }

            assigned[texel] = true;
            frontier.Add(texel);
        }

        var fill = new HiddenFill(filled, assigned, source.Width, source.Height, shownAlpha,
            srgb ? CreateColorLookup() : null);
        var queued = new bool[count];
        while (frontier.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var ring = fill.NextRing(frontier, queued, cancellationToken);
            // Every color of a ring is computed before any of them counts as assigned, so the order is immaterial.
            for (var index = 0; index < ring.Count; index++)
            {
                CheckCancellation(index, cancellationToken);
                fill.Fill(ring[index]);
            }

            for (var index = 0; index < ring.Count; index++)
            {
                CheckCancellation(index, cancellationToken);
                assigned[ring[index]] = true;
            }

            frontier = ring;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(source.Width, source.Height, filled);
    }

    /// <summary>Builds the plain chain: <see cref="RgbaMipChain.Create" /> unchanged.</summary>
    /// <param name="source">The borrowed base level.</param>
    /// <param name="srgb">Whether RGB is averaged in linear light.</param>
    /// <param name="maximumAdditionalBytes">The inclusive budget for every generated level.</param>
    /// <param name="cancellationToken">Cancellation observed before allocation and while filtering.</param>
    /// <returns>The source at index zero, then the generated levels.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is negative.</exception>
    /// <exception cref="ArgumentException">The source does not hold exactly its RGBA8 payload.</exception>
    /// <exception cref="InvalidOperationException">The chain exceeds the budget; no source pixel is read.</exception>
    /// <exception cref="OperationCanceledException">Generation was canceled; no partial chain is returned.</exception>
    public static IReadOnlyList<DecodedImage> CreatePlain(DecodedImage source, bool srgb, long maximumAdditionalBytes,
        CancellationToken cancellationToken = default)
    {
        return RgbaMipChain.Create(source, srgb, maximumAdditionalBytes, cancellationToken);
    }

    /// <summary>Builds a chain whose color is weighted by alpha and whose alpha is averaged plainly, for blended images.</summary>
    /// <param name="source">The borrowed base level.</param>
    /// <param name="srgb">Whether RGB is averaged in linear light.</param>
    /// <param name="maximumAdditionalBytes">The inclusive budget for every generated level.</param>
    /// <param name="cancellationToken">Cancellation observed before allocation and while filtering.</param>
    /// <returns>The source at index zero, then the generated levels.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is negative.</exception>
    /// <exception cref="ArgumentException">The source does not hold exactly its RGBA8 payload.</exception>
    /// <exception cref="InvalidOperationException">The chain exceeds the budget; no source pixel is read.</exception>
    /// <exception cref="OperationCanceledException">Generation was canceled; no partial chain is returned.</exception>
    public static IReadOnlyList<DecodedImage> CreateAlphaWeighted(DecodedImage source, bool srgb,
        long maximumAdditionalBytes, CancellationToken cancellationToken = default)
    {
        var additionalBytes = Admit(source, maximumAdditionalBytes, cancellationToken);
        return CreateWeighted(source, srgb, null, additionalBytes, cancellationToken);
    }

    /// <summary>
    ///     Builds a chain for a cutout: color weighted by alpha, and alpha that keeps the base level's fraction of texels
    ///     passing the test.
    /// </summary>
    /// <param name="source">The borrowed base level, whose passing fraction is the target.</param>
    /// <param name="srgb">Whether RGB is averaged in linear light.</param>
    /// <param name="passingAlpha">The lowest alpha byte the test passes, 0 to <see cref="NoPassingAlpha" />.</param>
    /// <param name="maximumAdditionalBytes">The inclusive budget for every generated level.</param>
    /// <param name="cancellationToken">Cancellation observed before allocation and while filtering.</param>
    /// <returns>The source at index zero, then the generated levels.</returns>
    /// <remarks>
    ///     For each level of n texels, m = round(p x n) texels pass, p the base level's fraction: the m with the highest
    ///     unscaled alpha, ties broken by a 4 x 4 ordered dither and then raster order, so a uniform level passes an evenly
    ///     spread pattern rather than a band. With v the lowest unscaled alpha among them, each texel stores
    ///     round(u x passingAlpha / v), raised to passingAlpha when it passes and held below it when it does not. A level
    ///     keeps its unscaled alpha when p is 0 or 1, the threshold passes every byte or none, or v is 0; when m is 0 its
    ///     alpha is scaled to stay below the threshold.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The threshold or the budget is invalid.</exception>
    /// <exception cref="ArgumentException">The source does not hold exactly its RGBA8 payload.</exception>
    /// <exception cref="InvalidOperationException">The chain exceeds the budget; no source pixel is read.</exception>
    /// <exception cref="OperationCanceledException">Generation was canceled; no partial chain is returned.</exception>
    public static IReadOnlyList<DecodedImage> CreateCoverage(DecodedImage source, bool srgb, int passingAlpha,
        long maximumAdditionalBytes, CancellationToken cancellationToken = default)
    {
        RequireThreshold(passingAlpha, nameof(passingAlpha));
        var additionalBytes = Admit(source, maximumAdditionalBytes, cancellationToken);
        var passing = CountTexelsAtOrAboveAlpha(source, passingAlpha, cancellationToken);
        return CreateWeighted(source, srgb,
            new CoverageTarget(passingAlpha, passing, (long)source.Width * source.Height), additionalBytes,
            cancellationToken);
    }

    /// <summary>
    ///     Builds a cutout chain toward an explicit passing fraction, for completing a chain from its last authored level:
    ///     the target is the image's base level, not the level the chain continues from.
    /// </summary>
    /// <param name="source">The borrowed level the chain continues from; it is returned unchanged at index zero.</param>
    /// <param name="srgb">Whether RGB is averaged in linear light.</param>
    /// <param name="passingAlpha">The lowest alpha byte the test passes, 0 to <see cref="NoPassingAlpha" />.</param>
    /// <param name="passingTexels">The base level's texels that pass, at most <paramref name="texels" />.</param>
    /// <param name="texels">The base level's texels, positive.</param>
    /// <param name="maximumAdditionalBytes">The inclusive budget for every generated level.</param>
    /// <param name="cancellationToken">Cancellation observed before allocation and while filtering.</param>
    /// <returns>The source at index zero, then the generated levels.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The threshold, the target or the budget is invalid.</exception>
    /// <exception cref="ArgumentException">The source does not hold exactly its RGBA8 payload.</exception>
    /// <exception cref="InvalidOperationException">The chain exceeds the budget; no source pixel is read.</exception>
    /// <exception cref="OperationCanceledException">Generation was canceled; no partial chain is returned.</exception>
    public static IReadOnlyList<DecodedImage> CreateCoverage(DecodedImage source, bool srgb, int passingAlpha,
        long passingTexels, long texels, long maximumAdditionalBytes, CancellationToken cancellationToken = default)
    {
        RequireThreshold(passingAlpha, nameof(passingAlpha));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(texels);
        ArgumentOutOfRangeException.ThrowIfNegative(passingTexels);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(passingTexels, texels);
        var additionalBytes = Admit(source, maximumAdditionalBytes, cancellationToken);
        return CreateWeighted(source, srgb, new CoverageTarget(passingAlpha, passingTexels, texels), additionalBytes,
            cancellationToken);
    }

    /// <summary>Admits a complete chain's payload before any source pixel is read, as <see cref="RgbaMipChain" /> does.</summary>
    /// <param name="source">The base level.</param>
    /// <param name="maximumAdditionalBytes">The inclusive budget.</param>
    /// <param name="cancellationToken">Checked first.</param>
    /// <returns>The chain's additional bytes.</returns>
    private static long Admit(DecodedImage source, long maximumAdditionalBytes, CancellationToken cancellationToken)
    {
        RequirePixels(source);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumAdditionalBytes);
        cancellationToken.ThrowIfCancellationRequested();
        var additionalBytes = GetAdditionalByteCount(source.Width, source.Height);
        if (additionalBytes > maximumAdditionalBytes)
        {
            throw new InvalidOperationException("The complete display mip chain exceeds the additional pixel budget.");
        }

        return additionalBytes;
    }

    /// <summary>Filters every level from the previous one with alpha-weighted color and, for a cutout, scaled alpha.</summary>
    /// <param name="source">The admitted base level.</param>
    /// <param name="srgb">Whether RGB is averaged in linear light.</param>
    /// <param name="coverage">The cutout's target, or null for plainly averaged alpha.</param>
    /// <param name="additionalBytes">The admitted payload, zero for a 1 x 1 base.</param>
    /// <param name="cancellationToken">Checked on every level, row and group of 128 texels.</param>
    /// <returns>The read-only chain.</returns>
    private static ReadOnlyCollection<DecodedImage> CreateWeighted(DecodedImage source, bool srgb,
        CoverageTarget? coverage,
        long additionalBytes, CancellationToken cancellationToken)
    {
        var levels = new List<DecodedImage> { source };
        var colorLookup = srgb && additionalBytes != 0 ? CreateColorLookup() : null;
        var previous = source;
        // The previous level's unscaled alpha, or null while it equals the alpha the level stores.
        byte[]? previousAlpha = null;
        while (previous.Width > 1 || previous.Height > 1)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var width = Math.Max(1, previous.Width / 2);
            var height = Math.Max(1, previous.Height / 2);
            var pixels = new byte[checked(width * height * 4)];
            var alpha = coverage is null ? null : new byte[width * height];
            FilterWeighted(new WeightedLevel(previous, previousAlpha, colorLookup), width, height, pixels, alpha,
                cancellationToken);
            if (coverage is { } target)
            {
                ApplyCoverage(pixels, alpha!, width, target, cancellationToken);
            }

            previous = new DecodedImage(width, height, pixels);
            previousAlpha = alpha;
            levels.Add(previous);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return levels.AsReadOnly();
    }

    /// <summary>Integrates each destination footprint as <see cref="RgbaMipChain" /> does, with alpha-weighted color.</summary>
    /// <param name="source">The previous level, its unscaled alpha and the color lookup.</param>
    /// <param name="width">The floor-halved destination width.</param>
    /// <param name="height">The floor-halved destination height.</param>
    /// <param name="destination">The owned RGBA8 destination.</param>
    /// <param name="destinationAlpha">Receives the unscaled alpha, or null when it is not kept apart.</param>
    /// <param name="cancellationToken">Checked on every row and each group of at most 128 destination texels.</param>
    private static void FilterWeighted(WeightedLevel source, int width, int height, Span<byte> destination,
        byte[]? destinationAlpha, CancellationToken cancellationToken)
    {
        var area = (double)source.Width * source.Height;
        var srgb = source.ColorLookup is not null;
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var x = 0; x < width; x++)
            {
                if ((x & 127) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var sum = source.Sum(x, y, width, height);
                var target = (y * width + x) * 4;
                // A footprint without alpha keeps its plain average: there is no shown color to weight toward.
                var weighted = sum.Coverage > 0;
                destination[target] = Encode(weighted ? sum.Red / sum.Coverage : sum.PlainRed / area, srgb);
                destination[target + 1] = Encode(weighted ? sum.Green / sum.Coverage : sum.PlainGreen / area, srgb);
                destination[target + 2] = Encode(weighted ? sum.Blue / sum.Coverage : sum.PlainBlue / area, srgb);
                var alpha = Encode(sum.Coverage / area, false);
                destination[target + 3] = alpha;
                if (destinationAlpha is not null)
                {
                    destinationAlpha[y * width + x] = alpha;
                }
            }
        }
    }

    /// <summary>Stores a cutout level's alpha so that the target fraction of its texels passes the test.</summary>
    /// <param name="pixels">The level, whose alpha channel holds the unscaled alpha and is rewritten.</param>
    /// <param name="unscaled">The level's unscaled alpha, row by row.</param>
    /// <param name="width">The level width.</param>
    /// <param name="target">The cutout's threshold and base-level passing fraction.</param>
    /// <param name="cancellationToken">Checked at most every 1024 texels in each scan.</param>
    private static void ApplyCoverage(Span<byte> pixels, byte[] unscaled, int width, CoverageTarget target,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var threshold = target.PassingAlpha;
        if (threshold is <= 0 or > byte.MaxValue || target.PassingTexels == 0 ||
            target.PassingTexels == target.Texels)
        {
            return;
        }

        var count = unscaled.Length;
        // Round half up, exactly: m = floor((2 p n + N) / 2N).
        // An explicit base fraction may use any positive Int64 denominator; widen before every multiplication.
        var passing = (long)((2 * (Int128)target.PassingTexels * count + target.Texels) /
                             (2 * (Int128)target.Texels));
        var histogram = new int[byte.MaxValue + 1];
        for (var texel = 0; texel < count; texel++)
        {
            CheckCancellation(texel, cancellationToken);
            histogram[unscaled[texel]]++;
        }

        if (passing == 0)
        {
            KeepBelowThreshold(pixels, unscaled, histogram, threshold, cancellationToken);
            return;
        }

        var (lowest, above) = LowestPassingValue(histogram, passing);
        if (lowest == 0)
        {
            return;
        }

        var tied = SelectTies(unscaled, width, (byte)lowest, (int)(passing - above), cancellationToken);
        for (var texel = 0; texel < count; texel++)
        {
            CheckCancellation(texel, cancellationToken);
            var value = unscaled[texel];
            // round(u x threshold / v), in integers.
            var scaled = (2 * value * threshold + lowest) / (2 * lowest);
            var passes = value > lowest || (value == lowest && tied[texel]);
            pixels[texel * 4 + 3] = (byte)(passes
                ? Math.Clamp(scaled, threshold, byte.MaxValue)
                : Math.Min(scaled, threshold - 1));
        }
    }

    /// <summary>Scales a level whose target passes no texel so that its highest alpha stays below the threshold.</summary>
    /// <param name="pixels">The level, whose alpha channel is rewritten.</param>
    /// <param name="unscaled">The level's unscaled alpha.</param>
    /// <param name="histogram">The unscaled alpha's histogram.</param>
    /// <param name="threshold">The passing alpha, 1 to 255.</param>
    /// <param name="cancellationToken">Checked at most every 1024 texels.</param>
    private static void KeepBelowThreshold(Span<byte> pixels, byte[] unscaled, int[] histogram, int threshold,
        CancellationToken cancellationToken)
    {
        var highest = (int)byte.MaxValue;
        while (histogram[highest] == 0)
        {
            highest--;
        }

        if (highest < threshold)
        {
            return;
        }

        for (var texel = 0; texel < unscaled.Length; texel++)
        {
            CheckCancellation(texel, cancellationToken);
            pixels[texel * 4 + 3] = (byte)((2 * unscaled[texel] * (threshold - 1) + highest) / (2 * highest));
        }
    }

    /// <summary>Finds the lowest unscaled alpha among the target's passing texels and how many texels lie above it.</summary>
    /// <param name="histogram">The level's unscaled alpha histogram.</param>
    /// <param name="passing">The texels that must pass, at least one.</param>
    /// <returns>The lowest passing value v (zero when it would be zero) and the count of texels whose value exceeds it.</returns>
    private static (int Lowest, long Above) LowestPassingValue(int[] histogram, long passing)
    {
        long above = 0;
        for (var value = (int)byte.MaxValue; value > 0; value--)
        {
            if (above + histogram[value] >= passing)
            {
                return (value, above);
            }

            above += histogram[value];
        }

        return (0, above);
    }

    /// <summary>Picks the texels at the lowest passing value that pass: ordered-dither rank first, then raster order.</summary>
    /// <param name="unscaled">The level's unscaled alpha.</param>
    /// <param name="width">The level width.</param>
    /// <param name="value">The tied value.</param>
    /// <param name="needed">How many of the tied texels pass: at least one, at most the tied texels.</param>
    /// <param name="cancellationToken">Checked at most every 1024 texels in each scan.</param>
    /// <returns>A flag per texel, set on the chosen tied texels only.</returns>
    private static bool[] SelectTies(byte[] unscaled, int width, byte value, int needed,
        CancellationToken cancellationToken)
    {
        var perRank = new int[DitherRanks.Length];
        for (var texel = 0; texel < unscaled.Length; texel++)
        {
            CheckCancellation(texel, cancellationToken);
            if (unscaled[texel] == value)
            {
                perRank[DitherRank(texel, width)]++;
            }
        }

        // Every tied texel of a rank below the last one passes; of the last, the first ones in raster order.
        var lastRank = 0;
        var before = 0;
        while (before + perRank[lastRank] < needed)
        {
            before += perRank[lastRank];
            lastRank++;
        }

        var remaining = needed - before;
        var chosen = new bool[unscaled.Length];
        for (var texel = 0; texel < unscaled.Length; texel++)
        {
            CheckCancellation(texel, cancellationToken);
            if (unscaled[texel] != value)
            {
                continue;
            }

            var rank = DitherRank(texel, width);
            if (rank < lastRank)
            {
                chosen[texel] = true;
            }
            else if (rank == lastRank && remaining > 0)
            {
                chosen[texel] = true;
                remaining--;
            }
        }

        return chosen;
    }

    /// <summary>Gets a texel's rank in the 4 x 4 ordered dither.</summary>
    /// <param name="texel">The texel's raster index.</param>
    /// <param name="width">The level width.</param>
    /// <returns>The rank, 0 to 15.</returns>
    private static int DitherRank(int texel, int width)
    {
        return DitherRanks[((texel / width) & 3) * 4 + ((texel % width) & 3)];
    }

    /// <summary>Bounds cancellation latency in scans independently of row width or ring size.</summary>
    /// <param name="index">The zero-based scan position.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    private static void CheckCancellation(int index, CancellationToken cancellationToken)
    {
        if ((index & 1023) == 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Creates the fixed lookup decoding the 256 possible sRGB channel values, as <see cref="RgbaMipChain" /> does.</summary>
    /// <returns>Linear-light values.</returns>
    private static double[] CreateColorLookup()
    {
        var values = new double[256];
        for (var index = 0; index < values.Length; index++)
        {
            var encoded = index / 255.0;
            values[index] = encoded <= 0.04045 ? encoded / 12.92 : Math.Pow((encoded + 0.055) / 1.055, 2.4);
        }

        return values;
    }

    /// <summary>Interprets one stored channel as linear data or decoded sRGB color.</summary>
    /// <param name="value">The encoded byte.</param>
    /// <param name="colorLookup">Optional sRGB decoding values.</param>
    /// <returns>A normalized linear channel.</returns>
    private static double Decode(byte value, double[]? colorLookup)
    {
        return colorLookup is null ? value / 255.0 : colorLookup[value];
    }

    /// <summary>
    ///     Encodes a filtered linear channel exactly as <see cref="RgbaMipChain" /> does: nearest byte, halves up,
    ///     clamped.
    /// </summary>
    /// <param name="value">The finite normalized average.</param>
    /// <param name="srgb">Whether this RGB channel requires sRGB encoding.</param>
    /// <returns>The byte.</returns>
    private static byte Encode(double value, bool srgb)
    {
        if (srgb)
        {
            value = value <= 0.0031308 ? value * 12.92 : 1.055 * Math.Pow(value, 1 / 2.4) - 0.055;
        }

        return (byte)Math.Clamp((int)Math.Floor(value * 255 + 0.5), 0, 255);
    }

    /// <summary>Rejects a missing image or one whose buffer is not exactly its RGBA8 payload.</summary>
    /// <param name="source">The image.</param>
    private static void RequirePixels(DecodedImage source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (checked((long)source.Width * source.Height * 4) != source.Pixels.Length)
        {
            throw new ArgumentException("The RGBA buffer does not match the image dimensions.", nameof(source));
        }
    }

    /// <summary>Rejects an alpha threshold outside 0 to <see cref="NoPassingAlpha" />.</summary>
    /// <param name="threshold">The threshold.</param>
    /// <param name="name">The caller's parameter name.</param>
    private static void RequireThreshold(int threshold, string name)
    {
        if (threshold is < 0 or > NoPassingAlpha)
        {
            throw new ArgumentOutOfRangeException(name);
        }
    }

    /// <summary>A cutout's passing alpha and the base level's passing fraction, as exact counts.</summary>
    /// <param name="PassingAlpha">The lowest alpha byte the test passes.</param>
    /// <param name="PassingTexels">The base level's passing texels.</param>
    /// <param name="Texels">The base level's texels.</param>
    private readonly record struct CoverageTarget(int PassingAlpha, long PassingTexels, long Texels);

    /// <summary>One footprint's sums: alpha-weighted and plain color, and the alpha-weighted area.</summary>
    /// <param name="Red">Linear red times alpha times area.</param>
    /// <param name="Green">Linear green times alpha times area.</param>
    /// <param name="Blue">Linear blue times alpha times area.</param>
    /// <param name="Coverage">Alpha times area, the alpha-weighted color's divisor.</param>
    /// <param name="PlainRed">Linear red times area.</param>
    /// <param name="PlainGreen">Linear green times area.</param>
    /// <param name="PlainBlue">Linear blue times area.</param>
    private readonly record struct FootprintSum(
        double Red,
        double Green,
        double Blue,
        double Coverage,
        double PlainRed,
        double PlainGreen,
        double PlainBlue);

    /// <summary>A level being filtered: its pixels, the unscaled alpha it is weighted by, and the color lookup.</summary>
    private readonly ref struct WeightedLevel
    {
        private readonly byte[]? _alpha;
        private readonly ReadOnlySpan<byte> _pixels;

        /// <summary>Borrows a level.</summary>
        /// <param name="image">The level.</param>
        /// <param name="alpha">Its unscaled alpha, or null to use the alpha it stores.</param>
        /// <param name="colorLookup">The sRGB decoding values, or null for linear data.</param>
        internal WeightedLevel(DecodedImage image, byte[]? alpha, double[]? colorLookup)
        {
            _pixels = image.Pixels.Span;
            _alpha = alpha;
            ColorLookup = colorLookup;
            Width = image.Width;
            Height = image.Height;
        }

        /// <summary>Gets the level width.</summary>
        internal int Width { get; }

        /// <summary>Gets the level height.</summary>
        internal int Height { get; }

        /// <summary>Gets the sRGB decoding values, or null for linear data.</summary>
        internal double[]? ColorLookup { get; }

        /// <summary>Sums one destination texel's footprint with <see cref="RgbaMipChain" />'s exact integer overlaps.</summary>
        /// <param name="x">The destination column.</param>
        /// <param name="y">The destination row.</param>
        /// <param name="width">The destination width.</param>
        /// <param name="height">The destination height.</param>
        /// <returns>The sums.</returns>
        /// <remarks>
        ///     Weights and products are formed in <see cref="RgbaMipChain" />'s order, so an opaque texel (alpha one, which
        ///     leaves its weight unchanged) adds exactly what that filter adds, and an all-opaque footprint's divisor is its
        ///     exact area.
        /// </remarks>
        internal FootprintSum Sum(int x, int y, int width, int height)
        {
            var top = (long)y * Height;
            var bottom = (long)(y + 1) * Height;
            var left = (long)x * Width;
            var right = (long)(x + 1) * Width;
            var lastY = (int)((bottom + height - 1) / height);
            var lastX = (int)((right + width - 1) / width);
            double red = 0, green = 0, blue = 0, coverage = 0, plainRed = 0, plainGreen = 0, plainBlue = 0;
            for (var sy = (int)(top / height); sy < lastY; sy++)
            {
                var vertical = Math.Min(bottom, (long)(sy + 1) * height) - Math.Max(top, (long)sy * height);
                for (var sx = (int)(left / width); sx < lastX; sx++)
                {
                    var horizontal = Math.Min(right, (long)(sx + 1) * width) - Math.Max(left, (long)sx * width);
                    var weight = (double)horizontal * vertical;
                    var texel = sy * Width + sx;
                    var offset = texel * 4;
                    var r = Decode(_pixels[offset], ColorLookup);
                    var g = Decode(_pixels[offset + 1], ColorLookup);
                    var b = Decode(_pixels[offset + 2], ColorLookup);
                    var covered = (_alpha is null ? _pixels[offset + 3] : _alpha[texel]) / 255.0 * weight;
                    red += r * covered;
                    green += g * covered;
                    blue += b * covered;
                    coverage += covered;
                    plainRed += r * weight;
                    plainGreen += g * weight;
                    plainBlue += b * weight;
                }
            }

            return new FootprintSum(red, green, blue, coverage, plainRed, plainGreen, plainBlue);
        }
    }

    /// <summary>The state of one hidden-color dilation: the image being filled and which texels already hold a color.</summary>
    /// <param name="pixels">The owned copy being filled.</param>
    /// <param name="assigned">Whether each texel is shown or already filled; the caller updates it between rings.</param>
    /// <param name="width">The image width.</param>
    /// <param name="height">The image height.</param>
    /// <param name="shownAlpha">The lowest alpha byte the engine shows.</param>
    /// <param name="colorLookup">The sRGB decoding values, or null for linear data.</param>
    private sealed class HiddenFill(
        byte[] pixels,
        bool[] assigned,
        int width,
        int height,
        int shownAlpha,
        double[]? colorLookup)
    {
        /// <summary>Lists the unassigned neighbors of a ring once each, in the order they are found.</summary>
        /// <param name="frontier">The last assigned ring.</param>
        /// <param name="queued">Marks texels already listed; updated.</param>
        /// <param name="cancellationToken">Checked at most every 1024 frontier texels.</param>
        /// <returns>The next ring.</returns>
        internal List<int> NextRing(List<int> frontier, bool[] queued, CancellationToken cancellationToken)
        {
            var ring = new List<int>();
            for (var index = 0; index < frontier.Count; index++)
            {
                CheckCancellation(index, cancellationToken);
                var texel = frontier[index];
                var x = texel % width;
                var y = texel / width;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var neighbor = Neighbor(x + dx, y + dy);
                        if (neighbor < 0 || assigned[neighbor] || queued[neighbor])
                        {
                            continue;
                        }

                        queued[neighbor] = true;
                        ring.Add(neighbor);
                    }
                }
            }

            return ring;
        }

        /// <summary>Gives one hidden texel the weighted average color of its assigned neighbors; its alpha is kept.</summary>
        /// <param name="texel">The texel, which has at least one assigned neighbor.</param>
        internal void Fill(int texel)
        {
            var x = texel % width;
            var y = texel / width;
            double red = 0, green = 0, blue = 0, total = 0;
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var neighbor = Neighbor(x + dx, y + dy);
                    if (neighbor < 0 || !assigned[neighbor])
                    {
                        continue;
                    }

                    var offset = neighbor * 4;
                    var alpha = pixels[offset + 3];
                    // A shown texel weighs its alpha; a filled one, already an average of shown colors, weighs one.
                    var weight = alpha >= shownAlpha ? alpha / 255.0 : 1.0;
                    red += Decode(pixels[offset], colorLookup) * weight;
                    green += Decode(pixels[offset + 1], colorLookup) * weight;
                    blue += Decode(pixels[offset + 2], colorLookup) * weight;
                    total += weight;
                }
            }

            var target = texel * 4;
            var srgb = colorLookup is not null;
            pixels[target] = Encode(red / total, srgb);
            pixels[target + 1] = Encode(green / total, srgb);
            pixels[target + 2] = Encode(blue / total, srgb);
        }

        /// <summary>Gets a texel's raster index, or minus one outside the image.</summary>
        /// <param name="x">The column.</param>
        /// <param name="y">The row.</param>
        /// <returns>The index, or minus one.</returns>
        private int Neighbor(int x, int y)
        {
            return x < 0 || y < 0 || x >= width || y >= height ? -1 : y * width + x;
        }
    }
}
