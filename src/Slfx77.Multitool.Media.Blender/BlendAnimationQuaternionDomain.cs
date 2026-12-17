// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Repeats the importer's native quaternion amplitude and hemisphere checks on the exact packaged Float32 keys.</summary>
/// <remarks>
///     <para>
///         Core certifies each source curve before clock retiming, cubic bridges and sign continuity, so its proof never
///         sees
///         an adjacent-Float32 bridge the destination adds. The importer proves the package it receives: for a
///         <c>ComponentPolynomial</c> channel (<c>_animation_polynomial_rotation</c>), every knot's squared length lies in
///         [1/64, 64] and every non-STEP span's Bezier control hull, subdivided with outward-rounded de Casteljau steps,
///         keeps
///         the squared length in [1/64, 64]; for an ordinary channel, every knot's squared length lies in [1/64, 64], no
///         key is
///         cubic and every LINEAR span has a nonnegative dot product. Running the same arithmetic here refuses such a
///         package
///         before it is published instead of after Blender has started, so admission and the importer refuse the same
///         packages.
///     </para>
///     <para>
///         The arithmetic is the importer's, operation for operation: frame coordinates are seconds times 32 in double,
///         a cubic span's handle ordinates are the key value plus or minus one third of the frame span times the per-frame
///         derivative, rounded to Float32 as Blender stores them, squared lengths and dot products sum exact Float32
///         products
///         in component order in double, and the subdivision uses the same outward rounding, depth-first order, depth
///         limit and
///         per-channel node budget, so both sides reach the same verdict and the same message.
///     </para>
/// </remarks>
internal static class BlendAnimationQuaternionDomain
{
    /// <summary>The importer's per-channel proof node budget, <c>ANIMATION_MAXIMUM_QUATERNION_PROOF_NODES</c>.</summary>
    internal const int MaximumProofNodes = 4_194_304;

    /// <summary>The importer's subdivision depth limit, <c>ANIMATION_MAXIMUM_QUATERNION_PROOF_DEPTH</c>.</summary>
    internal const int MaximumProofDepth = 32;

    /// <summary>The importer's refusal for a polynomial knot outside the native amplitude domain.</summary>
    internal const string PolynomialKnotMessage =
        "Polynomial quaternion knots exceed the native amplitude domain [1/8,8].";

    /// <summary>The importer's refusal when the polynomial proof exceeds its node budget.</summary>
    internal const string PolynomialWorkMessage = "Polynomial quaternion conditioning exceeds its bounded proof work.";

    /// <summary>The importer's refusal when a polynomial span cannot be proved inside the native amplitude domain.</summary>
    internal const string PolynomialConditioningMessage =
        "Polynomial quaternion conditioning cannot retain the native amplitude domain.";

    /// <summary>The importer's refusal for an ordinary cubic quaternion channel.</summary>
    internal const string OrdinaryCubicMessage =
        "Native quaternion channels require certified component LINEAR or STEP keys.";

    /// <summary>The importer's refusal for an ordinary knot outside the packaged amplitude range.</summary>
    internal const string OrdinaryKnotMessage =
        "Native quaternion knots exceed the safe packaged amplitude range [1/8,8].";

    /// <summary>The importer's refusal for an ordinary LINEAR span with a negative dot product.</summary>
    internal const string OrdinaryHemisphereMessage =
        "Native quaternion LINEAR intervals must retain their certified nonnegative hemisphere.";

    private const double MinimumSquaredLength = 1d / 64;
    private const double MaximumSquaredLength = 64;

    /// <summary>Checks one lowered rotation channel exactly as the importer will; other properties are ignored.</summary>
    /// <param name="curve">The source channel, selecting the ordinary or ComponentPolynomial package contract.</param>
    /// <param name="times">The native key times in seconds.</param>
    /// <param name="values">The packaged values: four components per key, or in/value/out triples for CUBICSPLINE.</param>
    /// <param name="interpolation">The packaged uniform policy.</param>
    /// <param name="segments">The packaged per-interval policies, or null.</param>
    /// <param name="token">Cancels the key traversal and the proof.</param>
    /// <exception cref="NotSupportedException">The importer would refuse the channel, with the importer's message.</exception>
    internal static void Require(BlendAnimationCurve curve, IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation, IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        if (curve.Property != "Rotation")
        {
            return;
        }

        if (BlendAnimationQuaternionCurves.IsComponentPolynomial(curve))
        {
            RequirePolynomial(times, values, interpolation, segments, token);
        }
        else
        {
            RequireOrdinary(times, values, interpolation, segments, token);
        }
    }

    /// <summary>
    ///     Mirrors the importer's ordinary quaternion rule: STEP or LINEAR keys, knots in [1/8,8], nonnegative LINEAR
    ///     dots.
    /// </summary>
    /// <param name="times">The native key times in seconds.</param>
    /// <param name="values">Four XYZW components per key.</param>
    /// <param name="interpolation">The packaged uniform policy.</param>
    /// <param name="segments">The packaged per-interval policies, or null.</param>
    /// <param name="token">Cancels the key traversal.</param>
    /// <exception cref="NotSupportedException">The importer would refuse the channel.</exception>
    internal static void RequireOrdinary(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        if (interpolation == SceneInterpolation.CubicSpline)
        {
            throw new NotSupportedException(OrdinaryCubicMessage);
        }

        RequireLayout(times, values, 4);
        for (var key = 0; key < times.Count; key++)
        {
            if ((key & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var squared = BlendAnimationQuaternionSigns.Dot(values, key * 4, key * 4);
            if (squared < MinimumSquaredLength || squared > MaximumSquaredLength)
            {
                throw new NotSupportedException(OrdinaryKnotMessage);
            }
        }

        for (var key = 1; key < times.Count; key++)
        {
            if ((key & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var linear = (segments is null ? interpolation : segments[key - 1]) == SceneInterpolation.Linear;
            if (linear && BlendAnimationQuaternionSigns.Dot(values, (key - 1) * 4, key * 4) < 0)
            {
                throw new NotSupportedException(OrdinaryHemisphereMessage);
            }
        }
    }

    /// <summary>Mirrors the importer's ComponentPolynomial proof on the native Float32 knots and Bezier handles.</summary>
    /// <param name="times">The native key times in seconds.</param>
    /// <param name="values">Four components per key, or in/value/out triples for CUBICSPLINE.</param>
    /// <param name="interpolation">The packaged uniform policy.</param>
    /// <param name="segments">The packaged per-interval policies, or null.</param>
    /// <param name="token">Cancels the key traversal and the proof.</param>
    /// <exception cref="NotSupportedException">The importer would refuse the channel.</exception>
    internal static void RequirePolynomial(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token)
    {
        var cubic = interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 12 : 4;
        var offset = cubic ? 4 : 0;
        RequireLayout(times, values, stride);
        for (var key = 0; key < times.Count; key++)
        {
            if ((key & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var squared = BlendAnimationQuaternionSigns.Dot(values, key * stride + offset, key * stride + offset);
            if (squared < MinimumSquaredLength || squared > MaximumSquaredLength)
            {
                throw new NotSupportedException(PolynomialKnotMessage);
            }
        }

        var proof = new Proof(token);
        var controls = new double[16];
        for (var key = 0; key + 1 < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var mode = segments is null ? interpolation : segments[key];
            if (mode == SceneInterpolation.Step)
            {
                continue;
            }

            var count = mode == SceneInterpolation.CubicSpline ? 4 : 2;
            var first = key * stride + offset;
            var second = (key + 1) * stride + offset;
            for (var component = 0; component < 4; component++)
            {
                controls[component] = values[first + component];
                controls[(count - 1) * 4 + component] = values[second + component];
            }

            if (count == 4)
            {
                // _animation_coordinates: delta is one third of the span in frames; derivatives are per second, so
                // dividing by the frame rate gives per-frame slopes. Blender stores each handle ordinate as Float32.
                var delta = ((double)times[key + 1] * BlendAnimationAdmission.FramesPerSecond -
                             (double)times[key] * BlendAnimationAdmission.FramesPerSecond) / 3.0;
                for (var component = 0; component < 4; component++)
                {
                    controls[4 + component] = (float)(values[first + component] +
                                                      delta * ((double)values[first + 4 + component] /
                                                               BlendAnimationAdmission.FramesPerSecond));
                    controls[8 + component] = (float)(values[second + component] -
                                                      delta * ((double)values[second - 4 + component] /
                                                               BlendAnimationAdmission.FramesPerSecond));
                }
            }

            proof.Visit(controls, controls, count, 0);
        }
    }

    /// <summary>Refuses a buffer whose length does not match the declared per-key component count.</summary>
    private static void RequireLayout(IReadOnlyList<float> times, IReadOnlyList<float> values, int stride)
    {
        if ((long)times.Count * stride != values.Count)
        {
            throw new ArgumentException(
                "A native quaternion channel requires four components per key in its declared layout.", nameof(values));
        }
    }

    /// <summary>The importer's outward-rounded Bernstein hull proof, depth first, with one node budget per channel.</summary>
    /// <param name="token">Cancels the traversal.</param>
    private sealed class Proof(CancellationToken token)
    {
        private readonly double[] _hi = new double[16];
        private readonly double[][] _leftLower = Levels();
        private readonly double[][] _leftUpper = Levels();
        private readonly double[] _lo = new double[16];
        private readonly double[][] _rightLower = Levels();
        private readonly double[][] _rightUpper = Levels();
        private int _work;

        /// <summary>
        ///     Proves one node's hull or subdivides it at the midpoint, visiting the left half first like the importer's
        ///     stack.
        /// </summary>
        /// <param name="lower">Lower bounds of the control points, four components each.</param>
        /// <param name="upper">Upper bounds of the control points, four components each.</param>
        /// <param name="count">Two control points for a LINEAR span, four for a cubic span.</param>
        /// <param name="depth">The node's subdivision depth.</param>
        /// <exception cref="NotSupportedException">The node budget is exhausted or the depth limit is reached unproved.</exception>
        internal void Visit(double[] lower, double[] upper, int count, int depth)
        {
            if (++_work > MaximumProofNodes)
            {
                throw new NotSupportedException(PolynomialWorkMessage);
            }

            if ((_work & 4095) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (Proved(lower, upper, count))
            {
                return;
            }

            if (depth >= MaximumProofDepth)
            {
                throw new NotSupportedException(PolynomialConditioningMessage);
            }

            var level = depth + 1;
            Subdivide(lower, upper, count, level);
            Visit(_leftLower[level], _leftUpper[level], count, level);
            Visit(_rightLower[level], _rightUpper[level], count, level);
        }

        /// <summary>Bounds the squared length over the component box of the hull, rounding each partial sum outward.</summary>
        private static bool Proved(double[] lower, double[] upper, int count)
        {
            double lowSquared = 0, highSquared = 0;
            for (var component = 0; component < 4; component++)
            {
                var minimum = lower[component];
                var maximum = upper[component];
                for (var point = 1; point < count; point++)
                {
                    minimum = Math.Min(minimum, lower[point * 4 + component]);
                    maximum = Math.Max(maximum, upper[point * 4 + component]);
                }

                var nearest = minimum > 0 ? minimum : maximum < 0 ? -maximum : 0;
                var farthest = Math.Max(Math.Abs(minimum), Math.Abs(maximum));
                lowSquared = Math.BitDecrement(lowSquared + Math.BitDecrement(nearest * nearest));
                highSquared = Math.BitIncrement(highSquared + Math.BitIncrement(farthest * farthest));
            }

            return lowSquared >= MinimumSquaredLength && highSquared <= MaximumSquaredLength;
        }

        /// <summary>Splits the hull at its midpoint with de Casteljau averages rounded outward, into this level's buffers.</summary>
        private void Subdivide(double[] lower, double[] upper, int count, int level)
        {
            var leftLower = _leftLower[level];
            var leftUpper = _leftUpper[level];
            var rightLower = _rightLower[level];
            var rightUpper = _rightUpper[level];
            Array.Copy(lower, _lo, count * 4);
            Array.Copy(upper, _hi, count * 4);
            for (var component = 0; component < 4; component++)
            {
                leftLower[component] = _lo[component];
                leftUpper[component] = _hi[component];
                rightLower[(count - 1) * 4 + component] = _lo[(count - 1) * 4 + component];
                rightUpper[(count - 1) * 4 + component] = _hi[(count - 1) * 4 + component];
            }

            for (var step = 1; step < count; step++)
            {
                var remaining = count - step;
                for (var point = 0; point < remaining; point++)
                for (var component = 0; component < 4; component++)
                {
                    var index = point * 4 + component;
                    _lo[index] = Math.BitDecrement(Math.BitDecrement(_lo[index] + _lo[index + 4]) / 2);
                    _hi[index] = Math.BitIncrement(Math.BitIncrement(_hi[index] + _hi[index + 4]) / 2);
                }

                for (var component = 0; component < 4; component++)
                {
                    leftLower[step * 4 + component] = _lo[component];
                    leftUpper[step * 4 + component] = _hi[component];
                    rightLower[(count - 1 - step) * 4 + component] = _lo[(remaining - 1) * 4 + component];
                    rightUpper[(count - 1 - step) * 4 + component] = _hi[(remaining - 1) * 4 + component];
                }
            }
        }

        /// <summary>Allocates one sixteen-component buffer per subdivision level, reused by every span of the channel.</summary>
        private static double[][] Levels()
        {
            var result = new double[MaximumProofDepth + 1][];
            for (var level = 0; level < result.Length; level++)
            {
                result[level] = new double[16];
            }

            return result;
        }
    }
}
