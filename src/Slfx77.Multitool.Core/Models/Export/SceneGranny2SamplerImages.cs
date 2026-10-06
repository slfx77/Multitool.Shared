// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains normalization correlation across a complete small PC24 quaternion domain.</summary>
/// <remarks>The original blend, stores and normalization must already have passed finite-domain admission.
/// XYZ are stored before normalization; W remains in its source register. A PC24 register wholly inside
/// the normal Float32 range has the same representable significands as Float32, so its complete domain
/// can reuse stored-component enumeration without inserting a new source store. PC53 and wider-exponent
/// W domains retain their original bounds. Work is O(K), K at most the existing 256-tuple image cap, with
/// constant stack space and no retained allocation. As with pose-finalization images, this fixed work is
/// part of its enclosing source-cell charge, not an increase to the conversion's source-work allowance.</remarks>
internal static class SceneGranny2SamplerImages
{
    /// <summary>Atomically intersects admitted normalized lanes with every eligible native normalization output.</summary>
    /// <param name="blended">Four PC24 register ranges from the completed original interpolation graph.</param>
    /// <param name="precision">The source arithmetic policy; PC53 retains the original result.</param>
    /// <param name="original">Four admitted normalized Float32 ranges and their unchanged proved grids.</param>
    /// <param name="token">Cancels before preflight, each complete tuple and publication.</param>
    /// <exception cref="ArgumentException">Either span does not contain exactly four components.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves all original lanes unchanged.</exception>
    internal static void TryContract(ReadOnlySpan<Domain> blended, SceneGranny2Precision precision,
        Span<Domain> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (blended.Length != 4 || original.Length != 4)
            throw new ArgumentException("Quaternion normalization requires four components.", nameof(blended));
        if (precision != SceneGranny2Precision.Pc24 || !HasStoredRegisterDomain(blended[3])) return;
        var varying = false;
        foreach (var lane in original)
        {
            if (!double.IsFinite(lane.Low) || !double.IsFinite(lane.High) || lane.Low > lane.High) return;
            varying |= lane.Low < lane.High;
        }
        if (!varying) return;

        Span<Bound> raw = stackalloc Bound[4];
        Span<uint> starts = stackalloc uint[4];
        Span<int> counts = stackalloc int[4];
        Span<Bound> image = stackalloc Bound[4];
        try
        {
            for (var lane = 0; lane < 3; lane++)
                raw[lane] = SceneGranny2DomainArithmetic.Store(blended[lane]).Range;
            raw[3] = blended[3].Range;
            if (!SceneStoredQuaternionDomain.TryCreate(raw, starts, counts, out var tuples)) return;
            Span<double> point = stackalloc double[4];
            var arithmetic = new SceneGrannyCurveArithmetic(true);
            for (var tuple = 0; tuple < tuples; tuple++)
            {
                token.ThrowIfCancellationRequested();
                var remaining = tuple;
                for (var lane = 0; lane < 4; lane++)
                {
                    var digit = (uint)(remaining % counts[lane]);
                    remaining /= counts[lane];
                    point[lane] = SceneStoredQuaternionDomain.FromOrdered(starts[lane] + digit);
                }
                var normalized = SceneGranny2QuaternionSampler.Normalize(point, arithmetic);
                Include(image, 0, normalized.X, tuple);
                Include(image, 1, normalized.Y, tuple);
                Include(image, 2, normalized.Z, tuple);
                Include(image, 3, normalized.W, tuple);
            }
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return;
        }

        Span<Domain> contracted = stackalloc Domain[4];
        for (var lane = 0; lane < 4; lane++)
        {
            var prior = original[lane];
            var low = image[lane].Low > prior.Low ? image[lane].Low : prior.Low;
            var high = image[lane].High < prior.High ? image[lane].High : prior.High;
            if (low > high) return;
            contracted[lane] = new Domain(Bound.FromBounds(low, high), prior.QuantumExponent);
        }
        token.ThrowIfCancellationRequested();
        contracted.CopyTo(original);
    }

    /// <summary>Proves that PC24 register precision requires no additional values between Float32 numbers.</summary>
    /// <param name="retained">The pre-store W range after the source's final PC24 blend operation.</param>
    /// <returns>True for signed zero alone or a finite range wholly within either normal Float32 half-line.</returns>
    /// <remarks>Endpoint representability is checked separately by complete-domain preflight. A range crossing
    /// zero can contain PC24 values below the Float32 exponent range and cannot use this enumeration.</remarks>
    private static bool HasStoredRegisterDomain(Domain retained)
    {
        if (!double.IsFinite(retained.Low) || !double.IsFinite(retained.High) || retained.Low > retained.High)
            return false;
        const double minimumNormal = 1.1754943508222875e-38;
        return retained.IsZero ||
            retained.Low >= minimumNormal && retained.High <= float.MaxValue ||
            retained.High <= -minimumNormal && retained.Low >= -float.MaxValue;
    }

    /// <summary>Accumulates one finite stored component into the complete tuple image.</summary>
    /// <param name="image">Private four-lane image scratch.</param>
    /// <param name="lane">The component being accumulated.</param>
    /// <param name="value">A stored output of the unchanged native normalization kernel.</param>
    /// <param name="tuple">Zero initializes the image; subsequent tuples extend its bounds.</param>
    private static void Include(Span<Bound> image, int lane, float value, int tuple) =>
        image[lane] = tuple == 0 ? Bound.Exact(value) : Bound.FromBounds(
            Math.Min(image[lane].Low, value), Math.Max(image[lane].High, value));
}
