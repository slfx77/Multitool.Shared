// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains two actual ordered written factors for optional exact-real projected point contraction.</summary>
/// <remarks>
///     Both immutable factors retain their stored matrix/scale construction losses. Their operands remain
///     independent; no shared clock or intermediate Float32 point store is assumed. Executed factor/world product
///     rounding remains in the original hierarchy recurrence. Work and scratch are O(1) for two factors and 3/4/9 lanes.
/// </remarks>
internal sealed class SceneTrsFactorPointEvidence
{
    private readonly SceneAffineMatrixEnvelope _first;
    private readonly SceneAffineMatrixEnvelope _second;

    /// <summary>Shares two completely admitted immutable factor owners in child-to-parent order.</summary>
    /// <param name="first">The child factor with actual stored TRS evidence.</param>
    /// <param name="second">The following parent factor with actual stored TRS evidence.</param>
    private SceneTrsFactorPointEvidence(SceneAffineMatrixEnvelope first, SceneAffineMatrixEnvelope second)
    {
        _first = first;
        _second = second;
    }

    /// <summary>Admits only two enriched factors without changing any original matrix or factor order.</summary>
    /// <param name="factors">The existing completely admitted destination factors.</param>
    /// <returns>Constant-size shared evidence, or null for missing evidence and every other factor count.</returns>
    internal static SceneTrsFactorPointEvidence? TryCreate(IReadOnlyList<SceneAffineMatrixEnvelope> factors)
    {
        return factors.Count == 2 && factors[0].TrsPointEvidence is not null && factors[1].TrsPointEvidence is not null
            ? new SceneTrsFactorPointEvidence(factors[0], factors[1])
            : null;
    }

    /// <summary>Intersects two complete enclosures of p*F0*F1*C, publishing only after both candidates finish.</summary>
    /// <param name="point">Three finite input coordinates with an implicit exact homogeneous one.</param>
    /// <param name="projection">Nine row-major parent-linear coefficients; parent translation is excluded.</param>
    /// <param name="original">Three admitted complete images, changed atomically after finite intersections.</param>
    /// <param name="token">Cancels each fixed candidate and before publication.</param>
    /// <returns>Whether a complete finite intersection was published; false leaves all original lanes unchanged.</returns>
    /// <exception cref="ArgumentException">A span has an unsupported shape.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the original images unchanged.</exception>
    internal bool TryContractProjected(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> projection,
        Span<Bound> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (point.Length != 3 || projection.Length != 9 || original.Length != 3)
        {
            throw new ArgumentException(
                "A two-factor TRS point requires three point/image lanes and nine projection coefficients.");
        }

        if (!AllFinite(point) || !AllFinite(projection) || !AllFinite(original))
        {
            return false;
        }

        Span<Bound> input = stackalloc Bound[4];
        point.CopyTo(input);
        input[3] = Bound.Exact(1);
        Span<Bound> firstPoint = stackalloc Bound[4];
        if (!SceneHierarchyPointComparison.TransformPoint(input, _first, firstPoint))
        {
            return false;
        }

        Span<Bound> forward = stackalloc Bound[3];
        Span<Bound> backward = stackalloc Bound[3];
        if (!TryForward(point, firstPoint, projection, forward, token) ||
            !TryBackward(point, firstPoint, projection, backward, token))
        {
            return false;
        }

        Span<Bound> completed = stackalloc Bound[3];
        for (var axis = 0; axis < completed.Length; axis++)
        {
            var low = Math.Max(original[axis].Low, Math.Max(forward[axis].Low, backward[axis].Low));
            var high = Math.Min(original[axis].High, Math.Min(forward[axis].High, backward[axis].High));
            if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
            {
                return false;
            }

            completed[axis] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        completed.CopyTo(original);
        return true;
    }

    /// <summary>Contracts the first point image before retaining the second quaternion through the final projection.</summary>
    /// <param name="point">The original three point intervals.</param>
    /// <param name="firstPoint">The admitted p*F0 image.</param>
    /// <param name="projection">Nine final linear coefficients.</param>
    /// <param name="result">Private three-lane output.</param>
    /// <param name="token">Cancels both original factor contractions.</param>
    /// <returns>Whether the full image is finite.</returns>
    private bool TryForward(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> firstPoint,
        ReadOnlySpan<Bound> projection, Span<Bound> result, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Span<Bound> identity = stackalloc Bound[9];
        identity.Clear();
        identity[0] = identity[4] = identity[8] = Bound.Exact(1);
        Span<Bound> intermediate = stackalloc Bound[4];
        firstPoint.CopyTo(intermediate);
        _first.TrsPointEvidence!.TryContractProjected(point, identity, intermediate[..3], token);
        Span<Bound> secondPoint = stackalloc Bound[4];
        if (!SceneHierarchyPointComparison.TransformPoint(intermediate, _second, secondPoint) ||
            !Project(secondPoint, projection, result))
        {
            return false;
        }

        _second.TrsPointEvidence!.TryContractProjected(intermediate[..3], projection, result, token);
        return AllFinite(result);
    }

    /// <summary>Retains the first quaternion through the actual second factor's complete linear suffix.</summary>
    /// <param name="point">The original three point intervals.</param>
    /// <param name="firstPoint">The admitted p*F0 image.</param>
    /// <param name="projection">Nine final linear coefficients.</param>
    /// <param name="result">Private three-lane output.</param>
    /// <param name="token">Cancels before contraction and suffix translation.</param>
    /// <returns>Whether the full image is finite.</returns>
    /// <remarks>
    ///     The second factor's stored coefficient envelope forms D=F1.linear*C. The separate p*F0*D
    ///     baseline is contracted before adding F1.translation*C; the latter cannot enter the first-factor query.
    /// </remarks>
    private bool TryBackward(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> firstPoint,
        ReadOnlySpan<Bound> projection, Span<Bound> result, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Span<Bound> suffix = stackalloc Bound[9];
        Span<Bound> translation = stackalloc Bound[3];
        for (var row = 0; row < 4; row++)
        for (var axis = 0; axis < 3; axis++)
        {
            var value = Bound.Exact(0);
            for (var lane = 0; lane < 3; lane++)
            {
                value += _second.Components[row * 4 + lane] * projection[lane * 3 + axis];
            }

            if (!Finite(value))
            {
                return false;
            }

            if (row == 3)
            {
                translation[axis] = value;
            }
            else
            {
                suffix[row * 3 + axis] = value;
            }
        }

        if (!Project(firstPoint, suffix, result))
        {
            return false;
        }

        _first.TrsPointEvidence!.TryContractProjected(point, suffix, result, token);
        token.ThrowIfCancellationRequested();
        for (var axis = 0; axis < result.Length; axis++)
        {
            result[axis] += translation[axis];
        }

        return AllFinite(result);
    }

    /// <summary>Projects three exact-real point lanes without a parent translation or an executed point store.</summary>
    /// <param name="point">At least three admitted point lanes.</param>
    /// <param name="projection">Nine row-major coefficients.</param>
    /// <param name="result">Three private result lanes.</param>
    /// <returns>Whether every projected dot is finite.</returns>
    private static bool Project(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> projection, Span<Bound> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var value = Bound.Exact(0);
            for (var row = 0; row < 3; row++)
            {
                value += point[row] * projection[row * 3 + axis];
            }

            if (!Finite(value))
            {
                return false;
            }

            result[axis] = value;
        }

        return true;
    }

    /// <summary>Rejects optional nonfinite domains before arithmetic or publication.</summary>
    /// <param name="values">A fixed span of at most nine lanes.</param>
    /// <returns>Whether every interval is finite and ordered.</returns>
    private static bool AllFinite(ReadOnlySpan<Bound> values)
    {
        foreach (var value in values)
        {
            if (!Finite(value))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Checks one optional interval for finite ordered endpoints.</summary>
    /// <param name="value">The interval to inspect.</param>
    /// <returns>Whether its endpoints admit finite arithmetic.</returns>
    private static bool Finite(Bound value)
    {
        return double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
    }
}
