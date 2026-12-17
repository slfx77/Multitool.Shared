// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains normalization correlation across admitted PC24 quaternion domains.</summary>
/// <remarks>
///     The original blend, stores and normalization must already have passed finite-domain admission.
///     XYZ are stored before normalization; W remains in its source register. A PC24 register wholly inside
///     the normal Float32 range has the same representable significands as Float32, so its complete domain
///     can reuse stored-component enumeration without inserting a new source store. PC53 and wider-exponent
///     W domains retain their original bounds. A fixed-size cubic image preserves component/norm dependence
///     independently of complete tuple enumeration, with every native operation and store error retained.
///     Work is O(K), K at most the existing 256-tuple image cap, with
///     constant stack space and no retained allocation. As with pose-finalization images, this fixed work is
///     part of its enclosing source-cell charge, not an increase to the conversion's source-work allowance.
/// </remarks>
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
        {
            throw new ArgumentException("Quaternion normalization requires four components.", nameof(blended));
        }

        Span<Domain> polynomial = stackalloc Domain[4];
        Span<Domain> tuples = stackalloc Domain[4];
        Span<Domain> result = stackalloc Domain[4];
        original.CopyTo(polynomial);
        original.CopyTo(tuples);
        TryContractPolynomial(blended, precision, polynomial, token);
        TryContractTuples(blended, precision, tuples, token);
        for (var lane = 0; lane < result.Length; lane++)
        {
            var low = polynomial[lane].Low > tuples[lane].Low ? polynomial[lane].Low : tuples[lane].Low;
            var high = polynomial[lane].High < tuples[lane].High ? polynomial[lane].High : tuples[lane].High;
            if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
            {
                return;
            }

            result[lane] = new Domain(Bound.FromBounds(low, high), original[lane].QuantumExponent);
        }

        token.ThrowIfCancellationRequested();
        result.CopyTo(original);
    }

    /// <summary>Intersects the original image with a complete bounded Cartesian normalization image.</summary>
    /// <param name="blended">Four original interpolation registers.</param>
    /// <param name="precision">The unchanged source arithmetic policy.</param>
    /// <param name="original">Private copies of the completed original normalized ranges and grids.</param>
    /// <param name="token">Cancels preflight, each tuple and publication.</param>
    /// <remarks>The unchanged 256-tuple preflight either admits the entire product or retains the original.</remarks>
    private static void TryContractTuples(ReadOnlySpan<Domain> blended, SceneGranny2Precision precision,
        Span<Domain> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (blended.Length != 4 || original.Length != 4)
        {
            throw new ArgumentException("Quaternion normalization requires four components.", nameof(blended));
        }

        if (precision != SceneGranny2Precision.Pc24 || !HasStoredRegisterDomain(blended[3]))
        {
            return;
        }

        var varying = false;
        foreach (var lane in original)
        {
            if (!double.IsFinite(lane.Low) || !double.IsFinite(lane.High) || lane.Low > lane.High)
            {
                return;
            }

            varying |= lane.Low < lane.High;
        }

        if (!varying)
        {
            return;
        }

        Span<Bound> raw = stackalloc Bound[4];
        Span<uint> starts = stackalloc uint[4];
        Span<int> counts = stackalloc int[4];
        Span<Bound> image = stackalloc Bound[4];
        try
        {
            for (var lane = 0; lane < 3; lane++)
            {
                raw[lane] = SceneGranny2DomainArithmetic.Store(blended[lane]).Range;
            }

            // The PC24/normal-W gate proves every attainable register value is already Float32.
            // Blend contraction may leave non-stored hull endpoints; restrict to contained values,
            // without executing an additional store or rounding either endpoint outside that hull.
            if (!SceneHierarchyFloatImages.TryStoredRange(blended[3].Range, out var firstW, out var lastW))
            {
                return;
            }

            raw[3] = Bound.FromBounds(firstW, lastW);
            if (!SceneStoredQuaternionDomain.TryCreate(raw, starts, counts, out var tuples))
            {
                return;
            }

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
            if (low > high)
            {
                return;
            }

            contracted[lane] = new Domain(Bound.FromBounds(low, high), prior.QuantumExponent);
        }

        token.ThrowIfCancellationRequested();
        contracted.CopyTo(original);
    }

    /// <summary>Preserves component/norm dependence in the exact-real sampler cubic, separately from native rounding.</summary>
    /// <param name="blended">The already admitted interpolation registers, before the sampler's component stores.</param>
    /// <param name="precision">Only the existing PC24 representable-W domain is eligible.</param>
    /// <param name="original">Four completed images, changed atomically only after all optional proof steps succeed.</param>
    /// <param name="token">Cancels each fixed-size traversal and final publication.</param>
    /// <remarks>
    ///     For g_i(q)=q_i*(3-q.q)/2, the box gradient is delta_ij*(3-q.q)/2-q_i*q_j.
    ///     The mean-value theorem encloses every segment from the midpoint to an input in the convex raw box.
    ///     XYZ are the actual stored inputs; the existing W gate proves its retained PC24 register and store
    ///     agree. The independent error graph keeps the ordered X/Y/Z/W norm with no imaginary norm store,
    ///     the factor, each product and each final store. Nothing assumes a unit quaternion or a continuous clock.
    /// </remarks>
    private static void TryContractPolynomial(ReadOnlySpan<Domain> blended, SceneGranny2Precision precision,
        Span<Domain> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (precision != SceneGranny2Precision.Pc24 || !HasStoredRegisterDomain(blended[3]))
        {
            return;
        }

        Span<Bound> raw = stackalloc Bound[4];
        Span<Bound> centers = stackalloc Bound[4];
        Span<Bound> deltas = stackalloc Bound[4];
        Span<Node> inputs = stackalloc Node[4];
        Span<Domain> result = stackalloc Domain[4];
        try
        {
            var squaredNorm = Bound.Exact(0);
            var centerNorm = Bound.Exact(0);
            for (var lane = 0; lane < raw.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                raw[lane] = lane == 3 ? blended[lane].Range : SceneGranny2DomainArithmetic.Store(blended[lane]).Range;
                if (!double.IsFinite(raw[lane].Low) || !double.IsFinite(raw[lane].High) ||
                    raw[lane].Low > raw[lane].High ||
                    !double.IsFinite(original[lane].Low) || !double.IsFinite(original[lane].High) ||
                    original[lane].Low > original[lane].High)
                {
                    return;
                }

                var center = raw[lane].Center();
                if (!double.IsFinite(center) || center < raw[lane].Low || center > raw[lane].High)
                {
                    return;
                }

                centers[lane] = Bound.Exact(center);
                deltas[lane] = raw[lane] - centers[lane];
                inputs[lane] = ExactImage(raw[lane]);
                squaredNorm += raw[lane].Square();
                centerNorm += centers[lane].Square();
            }

            var norm = Round(Round(inputs[0].Multiply(inputs[0]), precision)
                .Add(Round(inputs[1].Multiply(inputs[1]), precision)), precision);
            norm = Round(norm.Add(Round(inputs[2].Multiply(inputs[2]), precision)), precision);
            norm = Round(norm.Add(Round(inputs[3].Multiply(inputs[3]), precision)), precision);
            var factor = Round(Round(Node.Constant(3).Subtract(norm), precision).Multiply(Node.Constant(.5)),
                precision);
            var polynomial = (Bound.Exact(3) - squaredNorm) * Bound.Exact(.5);
            var centerFactor = (Bound.Exact(3) - centerNorm) * Bound.Exact(.5);
            for (var lane = 0; lane < result.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                var reference = centers[lane] * centerFactor;
                for (var other = 0; other < raw.Length; other++)
                {
                    var gradient = other == lane
                        ? polynomial - raw[lane].Square()
                        : Bound.Exact(0) - raw[lane] * raw[other];
                    reference += gradient * deltas[other];
                }

                var execution = StoreRoundedRegister(Round(factor.Multiply(inputs[lane]), precision), precision);
                execution.RequireFinite();
                var image = reference + Bound.Around(0, execution.Error);
                var prior = original[lane];
                var low = image.Low > prior.Low ? image.Low : prior.Low;
                var high = image.High < prior.High ? image.High : prior.High;
                if (!double.IsFinite(image.Low) || !double.IsFinite(image.High) || low > high)
                {
                    return;
                }

                // Every final component is stored. Keep exact Float32 endpoints for the later pose admission.
                if (!SceneHierarchyFloatImages.TryStoredRange(Bound.FromBounds(low, high), out var first, out var last))
                {
                    return;
                }

                result[lane] = new Domain(Bound.FromBounds(first, last), prior.QuantumExponent);
            }

            token.ThrowIfCancellationRequested();
            result.CopyTo(original);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Proves that PC24 register precision requires no additional values between Float32 numbers.</summary>
    /// <param name="retained">The pre-store W range after the source's final PC24 blend operation.</param>
    /// <returns>True for signed zero alone or a finite range wholly within either normal Float32 half-line.</returns>
    /// <remarks>
    ///     Rounded hull endpoints are restricted to contained Float32 values before complete-domain preflight. A range
    ///     crossing
    ///     zero can contain PC24 values below the Float32 exponent range and cannot use this enumeration.
    /// </remarks>
    private static bool HasStoredRegisterDomain(Domain retained)
    {
        if (!double.IsFinite(retained.Low) || !double.IsFinite(retained.High) || retained.Low > retained.High)
        {
            return false;
        }

        const double minimumNormal = 1.1754943508222875e-38;
        return retained.IsZero ||
               (retained.Low >= minimumNormal && retained.High <= float.MaxValue) ||
               (retained.High <= -minimumNormal && retained.Low >= -float.MaxValue);
    }

    /// <summary>Accumulates one finite stored component into the complete tuple image.</summary>
    /// <param name="image">Private four-lane image scratch.</param>
    /// <param name="lane">The component being accumulated.</param>
    /// <param name="value">A stored output of the unchanged native normalization kernel.</param>
    /// <param name="tuple">Zero initializes the image; subsequent tuples extend its bounds.</param>
    private static void Include(Span<Bound> image, int lane, float value, int tuple)
    {
        image[lane] = tuple == 0
            ? Bound.Exact(value)
            : Bound.FromBounds(
                Math.Min(image[lane].Low, value), Math.Max(image[lane].High, value));
    }
}
