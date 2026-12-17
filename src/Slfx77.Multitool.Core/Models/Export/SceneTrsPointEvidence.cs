// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains actual written TRS operands and their independent matrix-construction losses for a projected point.</summary>
/// <remarks>
///     Ten stored operand intervals and nine errors are privately owned. Point queries use fixed stack
///     scratch and O(1) work over three point, four quaternion and nine projection lanes. No source clock,
///     native normalization policy, unit-quaternion assumption, point store or retained query cache is introduced.
/// </remarks>
internal sealed class SceneTrsPointEvidence
{
    private readonly double[] _errors;
    private readonly Bound[] _rotation;
    private readonly Bound[] _scale;
    private readonly Bound[] _translation;

    /// <summary>Takes ownership of newly allocated, completely qualified operand and error arrays.</summary>
    /// <param name="rotation">Four privately copied actual quaternion ranges.</param>
    /// <param name="translation">Three privately copied actual translation ranges.</param>
    /// <param name="scale">Three privately copied actual scale ranges.</param>
    /// <param name="errors">Nine finite nonnegative matrix-and-scale construction losses.</param>
    private SceneTrsPointEvidence(Bound[] rotation, Bound[] translation, Bound[] scale, double[] errors)
    {
        _rotation = rotation;
        _translation = translation;
        _scale = scale;
        _errors = errors;
    }

    /// <summary>Qualifies actual stored operands using the existing ordinary quaternion and scale kernels.</summary>
    /// <param name="rotation">Four actual post-sanitation quaternion ranges.</param>
    /// <param name="translation">Three actual translation ranges.</param>
    /// <param name="scale">Three actual scale ranges.</param>
    /// <returns>Complete owned evidence, or null without changing the original local admission.</returns>
    internal static SceneTrsPointEvidence? TryCreate(IReadOnlyList<Bound> rotation,
        IReadOnlyList<Bound> translation, IReadOnlyList<Bound> scale)
    {
        if (rotation.Count != 4 || translation.Count != 3 || scale.Count != 3)
        {
            return null;
        }

        try
        {
            var q = new Bound[4];
            var t = new Bound[3];
            var s = new Bound[3];
            var squaredNorm = Bound.Exact(0);
            for (var lane = 0; lane < q.Length; lane++)
            {
                q[lane] = SceneTrsLocalImages.Stored(rotation[lane]);
                squaredNorm += q[lane].Square();
            }

            for (var lane = 0; lane < t.Length; lane++)
            {
                t[lane] = SceneTrsLocalImages.Stored(translation[lane]);
                s[lane] = SceneTrsLocalImages.Stored(scale[lane]);
            }

            if (!SceneTrsLocalImages.TryEnclose(q, t, s, out _))
            {
                return null;
            }

            var errors = ConstructionErrors(q, s, squaredNorm.Sqrt().High);
            return errors is null ? null : new SceneTrsPointEvidence(q, t, s, errors);
        }
        catch (NotSupportedException)
        {
            return null;
        }
        catch (ArithmeticException)
        {
            return null;
        }
    }

    /// <summary>Retains every existing quaternion-matrix schedule and final scale-store allowance.</summary>
    /// <param name="rotation">Four actual stored quaternion ranges, with no preceding perturbation.</param>
    /// <param name="scale">Three actual stored scale ranges.</param>
    /// <param name="norm">A proved quaternion norm upper bound.</param>
    /// <returns>Nine finite construction losses, or null when optional arithmetic is unsupported.</returns>
    private static double[]? ConstructionErrors(Bound[] rotation, Bound[] scale, double norm)
    {
        var rotationErrors = SceneTrsMatrixArithmetic.RotationErrors(rotation, 0, norm);
        var matrix = SceneTrsMatrixArithmetic.Matrix(rotation);
        var errors = new double[9];
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            var error = SceneTrsMatrixArithmetic.ScaleError(matrix[row * 4 + column], scale[row],
                rotationErrors[row * 4 + column], 0);
            if (!double.IsFinite(error) || error < 0)
            {
                return null;
            }

            errors[row * 3 + column] = error;
        }

        return errors;
    }

    /// <summary>Intersects an actual written point image while retaining its quaternion through the complete projection.</summary>
    /// <param name="point">Three finite exact-real point coefficient intervals.</param>
    /// <param name="projection">Nine row-major parent-linear coefficients; parent translation is excluded.</param>
    /// <param name="original">Three admitted projected images, changed only after every optional lane succeeds.</param>
    /// <param name="token">Cancels before arithmetic, each axis and atomic publication.</param>
    /// <returns>Whether all three finite intersections were published; false retains every original lane.</returns>
    /// <exception cref="ArgumentException">The point, projection or output has an unsupported shape.</exception>
    /// <exception cref="OperationCanceledException">Cancellation retains the original images.</exception>
    /// <remarks>
    ///     For fixed realized point, scale and projection coefficients, the quaternion polynomial is
    ///     exactly quadratic: F(q0+d)=F(q0)+gradient(F)(q0)*d+Q(d). Their full independent interval boxes cover
    ///     all realized coefficients without assuming a relation to the quaternion or native source. Existing
    ///     quaternion-matrix and scale-store errors are projected once by absolute point/column coefficients.
    /// </remarks>
    internal bool TryContractProjected(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> projection,
        Span<Bound> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (point.Length != 3 || projection.Length != 9 || original.Length != 3)
        {
            throw new ArgumentException(
                "A written TRS point requires three point/image lanes and nine projection coefficients.");
        }

        if (!AllFinite(point) || !AllFinite(projection) || !AllFinite(original))
        {
            return false;
        }

        Span<Bound> center = stackalloc Bound[4];
        Span<Bound> delta = stackalloc Bound[4];
        Span<Bound> scaledPoint = stackalloc Bound[3];
        Span<Bound> column = stackalloc Bound[3];
        Span<Bound> completed = stackalloc Bound[3];
        for (var lane = 0; lane < center.Length; lane++)
        {
            center[lane] = Bound.Exact(_rotation[lane].Low * .5 + _rotation[lane].High * .5);
            delta[lane] = _rotation[lane] - center[lane];
        }

        for (var lane = 0; lane < scaledPoint.Length; lane++)
        {
            scaledPoint[lane] = point[lane] * _scale[lane];
        }

        for (var axis = 0; axis < completed.Length; axis++)
        {
            token.ThrowIfCancellationRequested();
            for (var row = 0; row < 3; row++)
            {
                column[row] = projection[row * 3 + axis];
            }

            var image = EncloseAxis(point, scaledPoint, column, center, delta);
            if (!Finite(image))
            {
                return false;
            }

            var low = Math.Max(original[axis].Low, image.Low);
            var high = Math.Min(original[axis].High, image.High);
            if (low > high)
            {
                return false;
            }

            completed[axis] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        completed.CopyTo(original);
        return true;
    }

    /// <summary>Encloses one complete projected polynomial and all original matrix/scale construction losses.</summary>
    /// <param name="point">Three original point coefficients for rounding propagation.</param>
    /// <param name="scaledPoint">Their exact-real products with actual scale ranges.</param>
    /// <param name="column">Three output coefficients.</param>
    /// <param name="center">Four quaternion center constants.</param>
    /// <param name="delta">Four complete quaternion remainder intervals.</param>
    /// <returns>The complete scalar image.</returns>
    private Bound EncloseAxis(ReadOnlySpan<Bound> point, ReadOnlySpan<Bound> scaledPoint,
        ReadOnlySpan<Bound> column, ReadOnlySpan<Bound> center, ReadOnlySpan<Bound> delta)
    {
        var reference = Dot(scaledPoint, column) + Quadratic(center, scaledPoint, column);
        for (var lane = 0; lane < center.Length; lane++)
        {
            reference += Gradient(center, scaledPoint, column, lane) * delta[lane];
        }

        reference += Quadratic(delta, scaledPoint, column);
        var error = Bound.Exact(0);
        for (var row = 0; row < 3; row++)
        for (var component = 0; component < 3; component++)
        {
            error += Bound.Exact(point[row].Magnitude()) * Bound.Exact(column[component].Magnitude()) *
                     Bound.Exact(_errors[row * 3 + component]);
        }

        return Dot(_translation, column) + reference + Bound.Around(0, error.High);
    }

    /// <summary>Rejects an incomplete finite domain before any optional arithmetic.</summary>
    /// <param name="values">A fixed-size input or output span.</param>
    /// <returns>Whether every lane is finite and ordered.</returns>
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

    /// <summary>Contracts the complete homogeneous quadratic part of the row-vector quaternion rotation.</summary>
    /// <param name="q">Four quaternion constants or increments.</param>
    /// <param name="p">Three scaled point ranges.</param>
    /// <param name="c">Three projection coefficients.</param>
    /// <returns>The complete quadratic scalar interval.</returns>
    private static Bound Quadratic(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, ReadOnlySpan<Bound> c)
    {
        return Bound.Exact(2) * (Dot(q, p) * Dot(q, c) - Dot(p, c) *
            (q[0].Square() + q[1].Square() + q[2].Square()) + q[3] * Cross(q, p, c));
    }

    /// <summary>Contracts one exact quadratic derivative before enclosing its common quaternion increment.</summary>
    /// <param name="q">Four fixed quaternion center lanes.</param>
    /// <param name="p">Three scaled point ranges.</param>
    /// <param name="c">Three projection coefficients.</param>
    /// <param name="lane">Quaternion differentiation lane.</param>
    /// <returns>The scalar derivative enclosure.</returns>
    private static Bound Gradient(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, ReadOnlySpan<Bound> c, int lane)
    {
        if (lane == 3)
        {
            return Bound.Exact(2) * Cross(q, p, c);
        }

        var next = (lane + 1) % 3;
        var last = (lane + 2) % 3;
        return Bound.Exact(2) * (p[lane] * Dot(q, c) + c[lane] * Dot(q, p) -
            Bound.Exact(2) * q[lane] * Dot(p, c) + q[3] * (p[next] * c[last] - p[last] * c[next]));
    }

    /// <summary>Retains the scalar triple product before multiplication by the shared quaternion W lane.</summary>
    /// <param name="q">Quaternion vector lanes.</param>
    /// <param name="p">Scaled point lanes.</param>
    /// <param name="c">Projection lanes.</param>
    /// <returns>The exact-real triple-product enclosure.</returns>
    private static Bound Cross(ReadOnlySpan<Bound> q, ReadOnlySpan<Bound> p, ReadOnlySpan<Bound> c)
    {
        return q[0] * (p[1] * c[2] - p[2] * c[1]) + q[1] * (p[2] * c[0] - p[0] * c[2]) +
               q[2] * (p[0] * c[1] - p[1] * c[0]);
    }

    /// <summary>Encloses the exact-real dot of three supplied lanes without adding an executed point store.</summary>
    /// <param name="left">At least three left lanes.</param>
    /// <param name="right">At least three right lanes.</param>
    /// <returns>The outward dot enclosure.</returns>
    private static Bound Dot(ReadOnlySpan<Bound> left, ReadOnlySpan<Bound> right)
    {
        return left[0] * right[0] + left[1] * right[1] + left[2] * right[2];
    }

    /// <summary>Requires a finite ordered optional interval before atomic publication.</summary>
    /// <param name="value">The optional image.</param>
    /// <returns>Whether it is finite and ordered.</returns>
    private static bool Finite(Bound value)
    {
        return double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
    }
}
