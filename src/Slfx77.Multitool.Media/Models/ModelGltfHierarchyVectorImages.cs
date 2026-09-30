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
    /// <summary>Bounds stored source and destination values against the caller's existing moving reference.</summary>
    /// <param name="keys">The original bracketing Float32 key times.</param>
    /// <param name="window">An inclusive subdomain of that unchanged key interval.</param>
    /// <param name="values">Original first and last values of one translation or scale lane.</param>
    /// <param name="reference">The same real-interpolation enclosure used by the original arithmetic proof.</param>
    /// <param name="sourceError">Receives the complete source image distance when the optional proof succeeds.</param>
    /// <param name="destinationError">Receives the union of supported destination execution distances.</param>
    /// <returns>False if an intermediate image leaves the finite profile; callers retain their original bounds.</returns>
    internal static bool TryErrors((float First, float Last) keys, (float First, float Last) window,
        (float First, float Last) values, B reference, out double sourceError, out double destinationError)
    {
        sourceError = destinationError = 0;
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
            var source = Store((B.Exact(1) - sourceAmount) * first + sourceAmount * last);
            var weighted = Store(Optional(Optional(B.Exact(1) - destinationAmount) * first) +
                Optional(destinationAmount * last));
            var difference = Store(first + Optional(Optional(last - first) * destinationAmount));
            var destination = Hull(weighted, difference);
            sourceError = (source - reference).Magnitude();
            destinationError = (destination - reference).Magnitude();
            return double.IsFinite(sourceError) && double.IsFinite(destinationError);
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
