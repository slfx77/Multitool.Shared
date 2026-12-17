// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Bounds two helper rotations together while retaining every signed diagonal scale component.</summary>
/// <remarks>
///     In normalized segment time, write U=U0 exp(tX), V=exp(tY)V0 and D=sI+E.
///     For P=exp(tX)exp(tY), P'=exp(tX)Zexp(tY) and
///     P''=exp(tX)([X,Z]+Z squared)exp(tY), where Z=X+Y. With three-dimensional generator
///     vectors x and z, the rotation curvature is at most |x cross z|+|z| squared.
///     The residual diagonal contributes at most S squared max|E|+2S max|E'|, S=|x|+|y|.
///     A second bound retains the actual commutators with D and D', so a separated diagonal component
///     does not amplify rotation confined to two equal components.
///     All norms are operator bounds; each matrix component is therefore bounded as well. This is an
///     independent optional certificate, never a change to source controls, factors or admission limits.
/// </remarks>
internal static class ModelGltfAnimatedAffineRotationBounds
{
    private const int SeriesTerms = 24;

    /// <summary>Encloses complete helper-product curvature with cancellation in their common intermediate frame.</summary>
    /// <param name="first">The unchanged first stored factor endpoint.</param>
    /// <param name="last">The unchanged last stored factor endpoint.</param>
    /// <param name="curvature">An outward bound on every second matrix derivative in normalized segment time.</param>
    /// <returns>False when either shortest-arc hemisphere or a finite bound cannot be established.</returns>
    internal static bool TryBound(ModelGltfAnimatedAffineEndpoint first, ModelGltfAnimatedAffineEndpoint last,
        out double curvature)
    {
        curvature = double.PositiveInfinity;
        if (first.Child.Scale != Vector3.One || last.Child.Scale != Vector3.One ||
            first.Child.Translation != Vector3.Zero || last.Child.Translation != Vector3.Zero)
        {
            return false;
        }

        Span<Bound> x = stackalloc Bound[3];
        Span<Bound> y = stackalloc Bound[3];
        if (!TryVelocity(first.Child.Rotation, last.Child.Rotation, true, x) ||
            !TryVelocity(first.Parent.Rotation, last.Parent.Rotation, false, y))
        {
            return false;
        }

        Span<Bound> z = stackalloc Bound[3];
        for (var lane = 0; lane < 3; lane++)
        {
            z[lane] = x[lane] + y[lane];
        }

        Span<Bound> cross = stackalloc Bound[3];
        Cross(x, z, cross);
        var zNorm = Bound.Exact(Norm(z).High);
        var speed = Bound.Exact(Norm(x).High) + Bound.Exact(Norm(y).High);
        var rotationCurvature = Bound.Exact(Norm(cross).High) + zNorm.Square();

        var firstScalar = Midrange(first.Parent.Scale);
        var lastScalar = Midrange(last.Parent.Scale);
        var scalarChange = Bound.Exact(lastScalar) - Bound.Exact(firstScalar);
        var scalarMaximum = Math.Max(Math.Abs(firstScalar), Math.Abs(lastScalar));
        var residualMaximum = 0d;
        var residualChange = 0d;
        for (var lane = 0; lane < 3; lane++)
        {
            var a = Bound.Exact(first.Parent.Scale[lane]) - Bound.Exact(firstScalar);
            var b = Bound.Exact(last.Parent.Scale[lane]) - Bound.Exact(lastScalar);
            residualMaximum = Math.Max(residualMaximum, Math.Max(a.Magnitude(), b.Magnitude()));
            residualChange = Math.Max(residualChange, (b - a).Magnitude());
        }

        var result = Bound.Exact(scalarMaximum) * rotationCurvature +
                     Bound.Exact(2) * Bound.Exact(scalarChange.Magnitude()) * zNorm +
                     speed.Square() * Bound.Exact(residualMaximum) +
                     Bound.Exact(2) * speed * Bound.Exact(residualChange);
        var commutator = CommutatorCurvature(x, zNorm, rotationCurvature, first.Parent.Scale, last.Parent.Scale);
        curvature = Math.Min(result.High, commutator.High);
        return double.IsFinite(curvature) && curvature >= 0;
    }

    /// <summary>Retains scale-axis correspondence instead of charging all anisotropy against every rotation.</summary>
    /// <remarks>
    ///     Writing Z=X+Y gives the exact inner second derivative
    ///     [X,[X,D]]+2[X,D]Z+D[X,Z]+DZ squared+2[X,D']+2D'Z.
    ///     The diagonal and its commutator vary linearly, so endpoint norm maxima cover the complete span.
    /// </remarks>
    private static Bound CommutatorCurvature(ReadOnlySpan<Bound> x, Bound zNorm, Bound rotationCurvature,
        Vector3 first, Vector3 last)
    {
        Span<Bound> a = stackalloc Bound[3];
        Span<Bound> b = stackalloc Bound[3];
        Span<Bound> delta = stackalloc Bound[3];
        var maximum = 0d;
        var change = 0d;
        for (var lane = 0; lane < 3; lane++)
        {
            a[lane] = Bound.Exact(first[lane]);
            b[lane] = Bound.Exact(last[lane]);
            delta[lane] = b[lane] - a[lane];
            maximum = Math.Max(maximum, Math.Max(a[lane].Magnitude(), b[lane].Magnitude()));
            change = Math.Max(change, delta[lane].Magnitude());
        }

        var commutator = Bound.Exact(Math.Max(CommutatorNorm(x, a), CommutatorNorm(x, b)));
        var derivativeCommutator = Bound.Exact(CommutatorNorm(x, delta));
        return Bound.Exact(2) * Bound.Exact(Norm(x).High) * commutator +
               Bound.Exact(2) * commutator * zNorm + Bound.Exact(maximum) * rotationCurvature +
               Bound.Exact(2) * derivativeCommutator + Bound.Exact(2) * Bound.Exact(change) * zNorm;
    }

    /// <summary>Bounds the symmetric matrix [X,D] by its maximum absolute row sum.</summary>
    /// <remarks>
    ///     Its off-diagonal entry is Xij times (dj-di); the remaining generator-vector lane
    ///     supplies Xij up to sign. Symmetry makes this row-sum bound also a spectral-norm bound.
    /// </remarks>
    private static double CommutatorNorm(ReadOnlySpan<Bound> generator, ReadOnlySpan<Bound> diagonal)
    {
        var maximum = 0d;
        for (var row = 0; row < 3; row++)
        {
            var sum = Bound.Exact(0);
            for (var column = 0; column < 3; column++)
            {
                if (row == column)
                {
                    continue;
                }

                var entry = generator[3 - row - column] * (diagonal[column] - diagonal[row]);
                sum += Bound.Exact(entry.Magnitude());
            }

            maximum = Math.Max(maximum, sum.High);
        }

        return maximum;
    }

    /// <summary>Encloses a shortest-arc generator using the correct side of each row-matrix increment.</summary>
    /// <remarks>
    ///     Row matrices reverse Hamilton multiplication. U0 transpose times U1 uses b*conjugate(a),
    ///     whereas V1 times V0 transpose uses conjugate(a)*b. Both vectors consequently live between U0 and V0.
    ///     For half-angle tangent t and its reduced tangent r, the vector coefficient is
    ///     4(1+t squared) atan(r)/(r(1+sqrt(1+t squared))), with its continuous value at zero.
    /// </remarks>
    private static bool TryVelocity(Quaternion first, Quaternion last, bool rightIncrement, Span<Bound> velocity)
    {
        if (first == last || first == -last)
        {
            velocity.Clear();
            return true;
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
                b[lane] = Negate(b[lane]);
            }

            dot = Negate(dot);
        }

        if (!(dot.Low > 0))
        {
            return false;
        }

        Span<Bound> cross = stackalloc Bound[3];
        Cross(a, b, cross);
        Span<Bound> relative = stackalloc Bound[3];
        var squared = Bound.Exact(0);
        for (var lane = 0; lane < 3; lane++)
        {
            relative[lane] = a[3] * b[lane] - b[3] * a[lane] +
                             (rightIncrement ? cross[lane] : Negate(cross[lane]));
            squared += relative[lane].Square();
        }

        var halfDenominator = Bound.Exact(1) + dot;
        var halfTangentSquared = squared / halfDenominator.Square();
        // The exact relative quaternion is unit and its scalar part is positive. Thus tan(alpha/2)^2
        // is in [0,1], independently of the wider boxes introduced by normalization and multiplication.
        halfTangentSquared = Bound.FromBounds(Math.Max(0, halfTangentSquared.Low),
            Math.Min(1, halfTangentSquared.High));
        var reduction = Bound.Exact(1) + (Bound.Exact(1) + halfTangentSquared).Sqrt();
        var reducedSquared = halfTangentSquared / reduction.Square();
        var ratio = AtanRatio(reducedSquared);
        // The reduced ratio remains defined at zero without an approximate inverse-trigonometric call.
        var coefficient = Bound.Exact(4) * (Bound.Exact(1) + halfTangentSquared) / reduction * ratio;
        for (var lane = 0; lane < 3; lane++)
        {
            velocity[lane] = coefficient * relative[lane];
            if (!double.IsFinite(velocity[lane].Low) || !double.IsFinite(velocity[lane].High))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Encloses atan(r)/r by a finite alternating polynomial plus its signed remainder, including r=0.</summary>
    /// <remarks>
    ///     Half-angle reduction proves r squared at most (sqrt(2)-1) squared, below one.
    ///     The first omitted term after 24 terms is positive and at most (r squared)^24/49.
    /// </remarks>
    private static Bound AtanRatio(Bound squared)
    {
        var result = Bound.Exact(0);
        for (var term = SeriesTerms - 1; term >= 0; term--)
        {
            var sign = (term & 1) == 0 ? 1 : -1;
            result = Bound.Exact(sign) / Bound.Exact(2 * term + 1) + squared * result;
        }

        var power = Bound.Exact(1);
        for (var term = 0; term < SeriesTerms; term++)
        {
            power *= Bound.Exact(squared.High);
        }

        var remainder = (power / Bound.Exact(2 * SeriesTerms + 1)).High;
        return result + Bound.FromBounds(0, remainder);
    }

    /// <summary>Chooses a finite exact scalar for the identity part; the complete difference stays in the residual.</summary>
    private static double Midrange(Vector3 scale)
    {
        var minimum = Math.Min(scale.X, Math.Min((double)scale.Y, scale.Z));
        var maximum = Math.Max(scale.X, Math.Max((double)scale.Y, scale.Z));
        return minimum * .5 + maximum * .5;
    }

    /// <summary>Encloses a three-dimensional cross product without assuming independent operand occurrences cancel.</summary>
    private static void Cross(ReadOnlySpan<Bound> first, ReadOnlySpan<Bound> last, Span<Bound> result)
    {
        for (var lane = 0; lane < 3; lane++)
        {
            var a = (lane + 1) % 3;
            var b = (lane + 2) % 3;
            result[lane] = first[a] * last[b] - first[b] * last[a];
        }
    }

    /// <summary>Bounds the Euclidean norm of three complete component intervals.</summary>
    private static Bound Norm(ReadOnlySpan<Bound> vector)
    {
        var squared = Bound.Exact(0);
        for (var lane = 0; lane < 3; lane++)
        {
            squared += vector[lane].Square();
        }

        return squared.Sqrt();
    }

    /// <summary>Reverses signs exactly while retaining both interval endpoints.</summary>
    private static Bound Negate(Bound value)
    {
        return Bound.FromBounds(-value.High, -value.Low);
    }
}
