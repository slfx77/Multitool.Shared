// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Optionally contracts admitted native frame images using smooth source references and separate execution
///     errors.
/// </summary>
/// <remarks>
///     This is a source-only range refinement, not a source/destination time-correlation certificate.
///     Original complete-domain admission must finish first. Three fixed-size Taylor evaluations retain unchanged
///     source selectors, a single contribution sign and one normalization branch. Time remains logarithmic in
///     source control counts, with constant scratch storage and no retained per-window cache.
/// </remarks>
internal static class SceneGranny2SrtImages
{
    /// <summary>Atomically intersects complete source lanes with endpoint-chord and direct Taylor images.</summary>
    /// <param name="source">The unchanged original track after whole-window definedness admission.</param>
    /// <param name="start">Inclusive stored source-time start.</param>
    /// <param name="stop">Inclusive later source-time end.</param>
    /// <param name="rotationSigns">The original contribution-sign mask; ambiguous masks retain the original lanes.</param>
    /// <param name="original">Exactly sixteen admitted runtime lanes, changed only after every optional check succeeds.</param>
    /// <param name="token">Cancels Taylor evaluation, lane refinement and final publication.</param>
    /// <exception cref="ArgumentException">The result has a different lane count.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves every original lane unchanged.</exception>
    /// <remarks>
    ///     For a twice differentiable reference, its endpoint chord differs by at most max|f''|*h²/8.
    ///     Endpoint Value ranges enclose the exact reference, not sampled stored values. Full-window Error is added
    ///     once for native execution. Unsupported branches, nonfinite arithmetic and inconsistent intersections
    ///     retain the complete original image. No budget or other caller callback executes inside the optional catch.
    /// </remarks>
    internal static void TryContract(SceneGranny2SrtCurve source, float start, float stop, int rotationSigns,
        Span<Bound> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (original.Length != 16)
        {
            throw new ArgumentException("A native frame requires sixteen lanes.", nameof(original));
        }

        if (!(start < stop) || rotationSigns is not
                (SceneGranny2FrameBounds.KeepRotationSign or SceneGranny2FrameBounds.NegateRotationSign))
        {
            return;
        }

        try
        {
            Span<Node> whole = stackalloc Node[16];
            Span<Node> first = stackalloc Node[16];
            Span<Node> last = stackalloc Node[16];
            SceneGranny2SrtTaylor.EncloseAdmitted(source, start, stop, rotationSigns, whole, token);
            SceneGranny2SrtTaylor.EncloseAdmitted(source, start, start, rotationSigns, first, token);
            SceneGranny2SrtTaylor.EncloseAdmitted(source, stop, stop, rotationSigns, last, token);
            var width = Bound.Exact(stop) - Bound.Exact(start);
            var squaredWidth = width.Square();
            Span<Bound> result = stackalloc Bound[16];
            for (var lane = 0; lane < result.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                whole[lane].RequireFinite();
                first[lane].RequireFinite();
                last[lane].RequireFinite();
                var endpoints = Bound.FromBounds(Math.Min(first[lane].Value.Low, last[lane].Value.Low),
                    Math.Max(first[lane].Value.High, last[lane].Value.High));
                var remainder = (Bound.Exact(whole[lane].Second.Magnitude()) * squaredWidth / Bound.Exact(8)).High;
                var radius = SceneHierarchyArithmetic.Sum(remainder, whole[lane].Error);
                var chord = endpoints + Bound.Around(0, radius);
                var direct = whole[lane].Value + Bound.Around(0, whole[lane].Error);
                if (!TryIntersect(original[lane], chord, direct, out result[lane]))
                {
                    return;
                }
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

    /// <summary>Retains original endpoint bits on ties while requiring both complete optional images to be finite.</summary>
    /// <param name="original">The admitted original lane.</param>
    /// <param name="chord">Endpoint-chord runtime image.</param>
    /// <param name="direct">Full-window Taylor runtime image.</param>
    /// <param name="result">The no-wider intersection on success.</param>
    /// <returns>False for a nonfinite or disjoint optional image without publishing an invalid lane.</returns>
    private static bool TryIntersect(Bound original, Bound chord, Bound direct, out Bound result)
    {
        result = original;
        if (!double.IsFinite(chord.Low) || !double.IsFinite(chord.High) ||
            !double.IsFinite(direct.Low) || !double.IsFinite(direct.High))
        {
            return false;
        }

        var low = chord.Low > original.Low ? chord.Low : original.Low;
        low = direct.Low > low ? direct.Low : low;
        var high = chord.High < original.High ? chord.High : original.High;
        high = direct.High < high ? direct.High : high;
        if (low > high)
        {
            return false;
        }

        result = Bound.FromBounds(low, high);
        return true;
    }
}
