// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Bounds ideal two-TRS interpolation against an affine matrix chord without sampling an interior pose.</summary>
internal static class ModelGltfAnimatedAffineCertificate
{
    /// <summary>Bounds normalized stored-factor reconstruction against the retained analytic chord endpoint.</summary>
    internal static double EndpointError(SceneTrs child, SceneTrs parent, ReadOnlySpan<Bound> reference)
    {
        var a = Matrix(child, child, 0);
        var b = Matrix(parent, parent, 0);
        var error = 0d;
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var sum = Bound.Exact(0);
                for (var inner = 0; inner < 4; inner++)
                {
                    sum += a[row * 4 + inner] * b[inner * 4 + column];
                }

                error = Math.Max(error, (sum - reference[row * 4 + column]).Magnitude());
            }
        }

        return error;
    }

    /// <summary>Bounds complete real helper interpolation, including stored endpoint reconstruction.</summary>
    /// <remarks>
    ///     For A=Rchild D Rparent, ||A''|| is at most
    ///     4(thetaChild+thetaParent)^2 max|D| + 4(thetaChild+thetaParent) max|D'| in normalized segment time.
    ///     The distance from A to its endpoint chord is at most max||A''||/8. Translation is exactly linear.
    ///     Quaternion angles are bounded by 2 tan(theta/2), using the shared outward normalized geometry proof.
    ///     A separate coupled-rotation certificate can tighten this bound while retaining every diagonal residual.
    /// </remarks>
    internal static bool TryBound(ModelGltfAnimatedAffineEndpoint first, ModelGltfAnimatedAffineEndpoint last,
        bool step, out double error, out Bound[] child, out Bound[] parent)
    {
        var childAngle = step ? 0 : Angle(first.Child.Rotation, last.Child.Rotation);
        var parentAngle = step ? 0 : Angle(first.Parent.Rotation, last.Parent.Rotation);
        error = double.PositiveInfinity;
        child = [];
        parent = [];
        if (!double.IsFinite(childAngle) || !double.IsFinite(parentAngle))
        {
            return false;
        }

        var angle = Bound.Exact(childAngle) + Bound.Exact(parentAngle);
        var scale = Math.Max(Maximum(first.Parent.Scale), Maximum(last.Parent.Scale));
        var change = step
            ? 0
            : Math.Max(
                (Bound.Exact(last.Parent.Scale.X) - Bound.Exact(first.Parent.Scale.X)).Magnitude(), Math.Max(
                    (Bound.Exact(last.Parent.Scale.Y) - Bound.Exact(first.Parent.Scale.Y)).Magnitude(),
                    (Bound.Exact(last.Parent.Scale.Z) - Bound.Exact(first.Parent.Scale.Z)).Magnitude()));
        var curvature = Bound.Exact(4) * angle.Square() * Bound.Exact(scale) +
                        Bound.Exact(4) * angle * Bound.Exact(change);
        if (!step && ModelGltfAnimatedAffineRotationBounds.TryBound(first, last, out var coupledCurvature))
        {
            curvature = Bound.Exact(Math.Min(curvature.High, coupledCurvature));
        }

        error = (Bound.Exact(Math.Max(first.MaximumError, last.MaximumError)) +
                 curvature / Bound.Exact(8)).High;
        if (!double.IsFinite(error))
        {
            return false;
        }

        child = step ? EndpointHull(first.Child, last.Child) : Matrix(first.Child, last.Child, childAngle);
        parent = step ? EndpointHull(first.Parent, last.Parent) : Matrix(first.Parent, last.Parent, parentAngle);
        return child.All(static value => double.IsFinite(value.Low) && double.IsFinite(value.High)) &&
               parent.All(static value => double.IsFinite(value.Low) && double.IsFinite(value.High));
    }

    /// <summary>Encloses a complete selector transition without applying the ordinary smooth-span allowance.</summary>
    /// <remarks>
    ///     The emitted factor interpolation is compared with the same matrix chord, so the endpoint and analytic
    ///     curvature certificate applies when its shortest arcs are proved. Source selector loss and time displacement
    ///     remain separate bridge evidence. If an arc cannot be proved, every shortest unit-quaternion arc has length
    ///     at most pi/2, bounded here by two; the full factor product and original chord hull retain a finite amplitude
    ///     bound even for an ambiguous orthogonal-axis choice. Neither branch authorizes an ordinary source interval.
    /// </remarks>
    internal static bool TryBoundBridge(ModelGltfAnimatedAffineEndpoint first, ModelGltfAnimatedAffineEndpoint last,
        out double error, out Bound[] child, out Bound[] parent)
    {
        if (TryBound(first, last, false, out error, out child, out parent))
        {
            return true;
        }

        child = Matrix(first.Child, last.Child, 2);
        parent = Matrix(first.Parent, last.Parent, 2);
        error = 0;
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var actual = Bound.Exact(0);
                for (var inner = 0; inner < 4; inner++)
                {
                    actual += child[row * 4 + inner] * parent[inner * 4 + column];
                }

                var reference = Hull(first.Reference[row * 4 + column], last.Reference[row * 4 + column]);
                error = Math.Max(error, (actual - reference).Magnitude());
            }
        }

        return double.IsFinite(error);
    }

    /// <summary>Encloses the shortest normalized quaternion arc without evaluating transcendental functions.</summary>
    internal static double Angle(Quaternion first, Quaternion last)
    {
        if (first == last || first == -last)
        {
            return 0;
        }

        Span<Bound> a = stackalloc Bound[4];
        Span<Bound> b = stackalloc Bound[4];
        SceneQuaternionGeometry.QuaternionIntervals(first, a);
        SceneQuaternionGeometry.QuaternionIntervals(last, b);
        var dot = Bound.Exact(0);
        for (var lane = 0; lane < 4; lane++)
        {
            dot += a[lane] * b[lane];
        }

        if (dot.High < 0)
        {
            for (var lane = 0; lane < 4; lane++)
            {
                b[lane] = Bound.Exact(0) - b[lane];
            }
        }

        return (Bound.Exact(2) * Bound.Exact(SceneQuaternionGeometry.HalfAngleTangent(a, b))).High;
    }

    /// <summary>Encloses every ideal factor matrix over a shortest-arc rotation and linear scale/translation.</summary>
    private static Bound[] Matrix(SceneTrs first, SceneTrs last, double angle)
    {
        Span<Bound> q = stackalloc Bound[4];
        SceneQuaternionGeometry.QuaternionIntervals(first.Rotation, q);
        if (angle > 0)
        {
            // A unit-speed great-circle parameterization changes each component by at most its arc length.
            for (var lane = 0; lane < 4; lane++)
            {
                q[lane] += Bound.Around(0, angle);
            }
        }

        var x = q[0];
        var y = q[1];
        var z = q[2];
        var w = q[3];
        var one = Bound.Exact(1);
        var two = Bound.Exact(2);
        var result = new Bound[16];
        result[0] = one - two * (y.Square() + z.Square());
        result[1] = two * (x * y + z * w);
        result[2] = two * (x * z - y * w);
        result[4] = two * (x * y - z * w);
        result[5] = one - two * (x.Square() + z.Square());
        result[6] = two * (y * z + x * w);
        result[8] = two * (x * z + y * w);
        result[9] = two * (y * z - x * w);
        result[10] = one - two * (x.Square() + y.Square());
        ReadOnlySpan<Bound> scales =
        [
            Hull(first.Scale.X, last.Scale.X), Hull(first.Scale.Y, last.Scale.Y),
            Hull(first.Scale.Z, last.Scale.Z)
        ];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                result[row * 4 + column] *= scales[row];
            }
        }

        result[12] = Hull(first.Translation.X, last.Translation.X);
        result[13] = Hull(first.Translation.Y, last.Translation.Y);
        result[14] = Hull(first.Translation.Z, last.Translation.Z);
        result[15] = one;
        return result;
    }

    /// <summary>Includes both held endpoint matrices without pretending a STEP bridge continuously rotates between them.</summary>
    private static Bound[] EndpointHull(SceneTrs first, SceneTrs last)
    {
        var a = Matrix(first, first, 0);
        var b = Matrix(last, last, 0);
        for (var lane = 0; lane < a.Length; lane++)
        {
            a[lane] = Hull(a[lane], b[lane]);
        }

        return a;
    }

    /// <summary>Encloses exact endpoint constants and all their real convex combinations.</summary>
    private static Bound Hull(double first, double last)
    {
        return Hull(Bound.Exact(first), Bound.Exact(last));
    }

    /// <summary>Encloses two intervals using the existing outward midpoint-radius constructor.</summary>
    [SuppressMessage("Major Code Smell", "S1244", Justification =
        "An exactly degenerate interval must remain exact; a tolerance would discard a nonzero certified width.")]
    private static Bound Hull(Bound first, Bound last)
    {
        var low = Math.Min(first.Low, last.Low);
        var high = Math.Max(first.High, last.High);
        if (low == high)
        {
            return Bound.Exact(low);
        }

        var center = low * .5 + high * .5;
        var radius = Math.Max((Bound.Exact(center) - Bound.Exact(low)).High,
            (Bound.Exact(high) - Bound.Exact(center)).High);
        return Bound.Around(center, radius);
    }

    /// <summary>Bounds the diagonal operator norm of an exact stored scale.</summary>
    private static double Maximum(Vector3 value)
    {
        return Math.Max(Math.Abs((double)value.X),
            Math.Max(Math.Abs((double)value.Y), Math.Abs((double)value.Z)));
    }
}
