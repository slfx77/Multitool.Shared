// SPDX-License-Identifier: 0BSD

using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Encloses the complete qualified Granny 1 local-matrix source analytically, independently of either output
///     writer.
/// </summary>
/// <remarks>
///     The reference follows the original operation graph with exact-real variable arithmetic and the actual prepared
///     Float32 mapping and padded binary64 divisor constants. First and second derivatives use unrounded source seconds.
///     A separate error propagates every binary64 arithmetic rounding (2^-53 plus binary64 underflow allowance), the
///     caller's
///     Float32 time store, and each explicit Float32 intermediate/output store. It does not differentiate rounded
///     execution,
///     infer unit quaternions, fit sampled values, qualify other runtime revisions or claim every x87 exponent/subnormal
///     case.
///     Stable selector intervals are closed; a source knot and its next representable Float32 time delimit a separate
///     possible selector bridge. Such a crossing is refused rather than assigned a smooth derivative certificate.
///     The caller must separately bound bridge/time displacement, destination storage and interpolation error.
///     No parent hierarchy, matrix layer blending, vertex motion or affine factorization is certified here.
/// </remarks>
public static class SceneGranny1SrtCertificate
{
    /// <summary>The maximum returned boundary count, shared with existing bounded matrix component conversion.</summary>
    public const int MaximumBoundaries = SceneMatrixComponentConversion.MaximumKeys;

    /// <summary>Finds bounded source-domain breakpoints without scanning repeated runs or changing source knots.</summary>
    /// <param name="source">The immutable complete source and prepared mapping.</param>
    /// <param name="startSeconds">Finite inclusive unrounded caller-time start.</param>
    /// <param name="stopSeconds">Finite inclusive stop, at least the start.</param>
    /// <param name="cancellationToken">Cancels domain traversal and output publication.</param>
    /// <returns>Sorted unique Float32 endpoints, source knots and their finite successors inside the requested interval.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interval is nonfinite or reversed.</exception>
    /// <exception cref="NotSupportedException">The complete boundary count exceeds the fixed budget.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled; no partial boundary array is returned.</exception>
    /// <remarks>Costs O(B log(N) + B log(B)) time and O(B) storage, with B capped at MaximumBoundaries per domain.</remarks>
    public static float[] Boundaries(SceneGranny1SrtCurve source, float startSeconds, float stopSeconds,
        CancellationToken cancellationToken = default)
    {
        Validate(source, startSeconds, stopSeconds, cancellationToken);
        var boundaries = new SortedSet<float> { startSeconds, stopSeconds };
        Include(source.Translation, boundaries, startSeconds, stopSeconds, cancellationToken);
        Include(source.Rotation, boundaries, startSeconds, stopSeconds, cancellationToken);
        if (source.ScaleRows.Count != 0)
        {
            Include(source.ScaleRows[0], boundaries, startSeconds, stopSeconds, cancellationToken);
        }

        var result = new float[boundaries.Count];
        var index = 0;
        foreach (var value in boundaries)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            result[index++] = value;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Encloses a complete stable-selector interval through the actual source, quaternion, mapping and matrix DAG.</summary>
    /// <param name="source">Immutable raw channels and the actual prepared Float32 mapping.</param>
    /// <param name="startSeconds">Finite inclusive unrounded caller-time start.</param>
    /// <param name="stopSeconds">Finite inclusive stop, at least the start.</param>
    /// <param name="cancellationToken">Cancels between fixed-size stages and before publication.</param>
    /// <returns>Sixteen immutable value, derivative and runtime-error enclosures in Shared row-major matrix order.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interval is nonfinite or reversed.</exception>
    /// <exception cref="NotSupportedException">Selectors cross, a required divisor is zero, or any enclosure is nonfinite.</exception>
    /// <exception cref="OperationCanceledException">Certification was canceled; no partial certificate is returned.</exception>
    /// <remarks>
    ///     Costs O(log(P) + log(Q) + log(S)) time and fixed-size stack/16-lane output storage. A finite but overly broad
    ///     interval can be refused; an adaptive caller may subdivide within its own work limit. No numeric tolerance is
    ///     relaxed.
    /// </remarks>
    public static SceneGranny1SrtCertificateInterval Enclose(SceneGranny1SrtCurve source, float startSeconds,
        float stopSeconds, CancellationToken cancellationToken = default)
    {
        Validate(source, startSeconds, stopSeconds, cancellationToken);
        Span<Node> lanes = stackalloc Node[16];
        SceneGranny1SrtCertificateMath.Enclose(source, startSeconds, stopSeconds, lanes, cancellationToken);
        var components = new SceneGranny1SrtCertificateComponent[16];
        for (var index = 0; index < components.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            components[index] = new SceneGranny1SrtCertificateComponent(lanes[index]);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneGranny1SrtCertificateInterval(startSeconds, stopSeconds, components);
    }

    /// <summary>Rejects invalid intervals before stack work or boundary allocation.</summary>
    /// <param name="source">The complete retained source.</param>
    /// <param name="start">Requested inclusive start.</param>
    /// <param name="stop">Requested inclusive stop.</param>
    /// <param name="token">Cancellation checked before any source work.</param>
    private static void Validate(SceneGranny1SrtCurve source, float start, float stop, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (!float.IsFinite(start))
        {
            throw new ArgumentOutOfRangeException(nameof(start));
        }

        if (!float.IsFinite(stop) || stop < start)
        {
            throw new ArgumentOutOfRangeException(nameof(stop));
        }
    }

    /// <summary>Adds relevant distinct knot boundaries using logarithmic jumps over repeated runs.</summary>
    /// <param name="curve">Optional source domain; absent lanes contribute no boundaries.</param>
    /// <param name="boundaries">The bounded union, initially containing the requested endpoints.</param>
    /// <param name="start">Inclusive requested start.</param>
    /// <param name="stop">Inclusive requested stop.</param>
    /// <param name="token">Cancellation checked once per distinct source knot.</param>
    private static void Include(SceneGrannyCurve? curve, SortedSet<float> boundaries, float start, float stop,
        CancellationToken token)
    {
        if (curve is null)
        {
            return;
        }

        var index = SceneGranny1SrtCertificateCurve.Select(curve.Times, start);
        while (index < curve.Times.Count && curve.Times[index] <= stop)
        {
            token.ThrowIfCancellationRequested();
            var knot = curve.Times[index];
            AddBoundary(boundaries, knot, start, stop);
            AddBoundary(boundaries, MathF.BitIncrement(knot), start, stop);
            index = After(curve.Times, knot);
        }
    }

    /// <summary>Finds the first strictly later original knot so a repeated run costs one boundary visit.</summary>
    /// <param name="times">Finite nondecreasing original knots.</param>
    /// <param name="value">The current finite knot.</param>
    /// <returns>The first later index, or the source count.</returns>
    private static int After(IReadOnlyList<float> times, float value)
    {
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] <= value)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }

    /// <summary>Admits one finite in-window boundary before increasing the bounded set's allocation.</summary>
    /// <param name="boundaries">Existing sorted unique values.</param>
    /// <param name="value">A knot or its adjacent Float32 successor.</param>
    /// <param name="start">Requested inclusive lower bound.</param>
    /// <param name="stop">Requested inclusive upper bound.</param>
    private static void AddBoundary(SortedSet<float> boundaries, float value, float start, float stop)
    {
        if (!float.IsFinite(value) || value < start || value > stop || boundaries.Contains(value))
        {
            return;
        }

        if (boundaries.Count >= MaximumBoundaries)
        {
            throw new NotSupportedException(
                "The complete Granny SRT selector-boundary set exceeds its bounded key budget.");
        }

        boundaries.Add(value);
    }
}
