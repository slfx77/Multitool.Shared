// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Refines ordinary vector interpolation with actual stored images on one unchanged key branch.</summary>
/// <remarks>The source evaluates weighted interpolation in binary64 and stores Float32. The destination
/// uses a stored Float32 fraction and either weighted or difference-form Lerp, including fused operations.
/// Interval operations enclose binary64 rounding; optional Float32 stores include both rounded and fused
/// results. Work and auxiliary storage are constant per lane. This does not change keys or playback times.</remarks>
internal static class ModelGltfHierarchyVectorImages
{
    /// <summary>Retains actual stored source and destination ranges on one unchanged interpolation branch.</summary>
    /// <param name="keys">The original bracketing Float32 key times.</param>
    /// <param name="window">An inclusive subdomain of that unchanged key interval.</param>
    /// <param name="values">Original first and last values of one translation or scale lane.</param>
    /// <param name="source">Receives the source's binary64 weighted interpolation followed by its Float32 store.</param>
    /// <param name="destination">Receives both qualified destination Lerp images, including fused schedules.</param>
    /// <returns>False for invalid inputs or nonfinite intermediate images; outputs remain unpublished on failure.</returns>
    internal static bool TryImages((float First, float Last) keys, (float First, float Last) window,
        (float First, float Last) values, out B source, out B destination)
    {
        source = destination = default;
        if (!float.IsFinite(keys.First) || !float.IsFinite(keys.Last) || keys.First >= keys.Last ||
            !float.IsFinite(window.First) || !float.IsFinite(window.Last) || window.First > window.Last ||
            window.First < keys.First || window.Last > keys.Last ||
            !float.IsFinite(values.First) || !float.IsFinite(values.Last)) return false;
        try
        {
            var numerator = B.FromBounds(window.First, window.Last) - B.Exact(keys.First);
            var denominator = B.Exact(keys.Last) - B.Exact(keys.First);
            var sourceAmount = UnitDomain(numerator / denominator);
            var destinationAmount = UnitDomain(Store(Store(numerator) / Store(denominator)));
            var first = B.Exact(values.First);
            var last = B.Exact(values.Last);
            var sourceImage = Store((B.Exact(1) - sourceAmount) * first + sourceAmount * last);
            var weighted = Store(Optional(Optional(B.Exact(1) - destinationAmount) * first) +
                Optional(destinationAmount * last));
            var difference = Store(first + Optional(Optional(last - first) * destinationAmount));
            // Original weighted/difference stores must both be finite before an optional chord refinement.
            sourceImage = ModelGltfWeightedInterpolationImages.Refine(sourceImage, sourceAmount,
                values.First, values.Last, true);
            weighted = ModelGltfWeightedInterpolationImages.Refine(weighted, destinationAmount,
                values.First, values.Last, false);
            var destinationImage = Hull(weighted, difference);
            source = sourceImage;
            destination = destinationImage;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Intersects a rounded fraction with its independently known bracketed-time domain.</summary>
    /// <param name="amount">An enclosure of the rounded quotient of monotone nonnegative time differences.</param>
    /// <returns>The same actual fraction enclosed within zero and one, including both endpoints.</returns>
    private static B UnitDomain(B amount) => B.FromBounds(Math.Max(0, amount.Low), Math.Min(1, amount.High));

    /// <summary>Retains a rounded intermediate and the unrounded value permitted by fused evaluation.</summary>
    /// <param name="value">The complete pre-store interval.</param>
    /// <returns>Both legal execution images.</returns>
    private static B Optional(B value) => Hull(value, Store(value));

    /// <summary>Reuses the finite, gradual-underflow, round-to-nearest Float32 image operation.</summary>
    /// <param name="value">The complete real input to a mandatory store.</param>
    /// <returns>Monotone stored endpoints, without a symmetric rounding allowance.</returns>
    /// <exception cref="NotSupportedException">The input or stored endpoints are nonfinite.</exception>
    private static B Store(B value) => ModelGltfHeldQuaternionImages.Store(value);

    /// <summary>Contains two qualified execution alternatives without widening their retained endpoints.</summary>
    /// <param name="first">The first actual image.</param><param name="second">The alternative image.</param>
    /// <returns>The smallest closed interval containing both alternatives.</returns>
    private static B Hull(B first, B second) => B.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
}
