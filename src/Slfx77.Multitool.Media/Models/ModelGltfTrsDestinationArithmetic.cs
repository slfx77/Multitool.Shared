// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

#pragma warning disable S1244 // Exact stored-key equality selects an actually constant lane or quaternion sign.

namespace Slfx77.Multitool.Media.Models;

/// <summary>Bounds the pinned SharpGLTF sampler and .NET 10 affine construction against ideal stored TRS interpolation.</summary>
/// <remarks>
/// SamplerTraits uses Quaternion.Slerp and Vector3.Lerp; CurveSampler forms a binary32 fraction from stored seconds.
/// AffineTransform conditionally normalizes at a 0.00769 length tolerance, constructs Scale * QuaternionMatrix, then
/// assigns translation. Both normalization branches are enclosed. The existing Core SLERP certificate supplies its
/// .NET 10 branch and four-ulp MathF.Sin premise. Correctly rounded binary32 arithmetic, gradual underflow and finite
/// intermediates are required; arbitrary viewers, approximate reciprocal instructions and altered rounding modes are
/// not covered. Each method uses constant work and storage; no interior source sample is used as a proof.
/// </remarks>
internal static class ModelGltfTrsDestinationArithmetic
{
    /// <summary>The binary32 round-to-nearest unit roundoff.</summary>
    internal const double UnitRoundoff = 1d / 16_777_216;

    /// <summary>Bounds the pinned sampler's fraction at finite Float32 playback seconds within the shared SLERP premise.</summary>
    /// <param name="first">Stored first second.</param><param name="last">Stored later second.</param>
    /// <returns>Maximum absolute fraction error relative to exact stored-key seconds.</returns>
    internal static double FractionError(float first, float last)
    {
        if (!float.IsFinite(first) || !float.IsFinite(last) || !(first < last))
            throw new NotSupportedException("A destination sampler requires finite increasing stored seconds.");
        // CurveSampler selects an exact stored key before forming the fraction. Adjacent binary32 keys have
        // no representable interior playback second: the first uses 0 / delta, while the last selects its own
        // key (or the following interval with amount zero). Both are exact endpoint interpolation, even for
        // 0 and float.Epsilon. This says nothing about an imagined binary64 playback time between these keys.
        if (MathF.BitIncrement(first) == last) return 0;
        var duration = Bound.Exact(last) - Bound.Exact(first);
        // With gradual underflow, every binary32 number is an integer multiple of float.Epsilon. A positive
        // difference below the minimum normal value is exactly representable, as are all interior numerators.
        // For a nonzero numerator the quotient is >= 2^-23, hence normal; only its final division rounds.
        if (duration.High < MathF.ScaleB(1, -126)) return UnitRoundoff;
        // Both native subtractions have this absolute error. The numerator lies in [0, duration].
        var differenceError = Round(duration.High);
        var lower = (Bound.Exact(duration.Low) - Bound.Exact(differenceError)).Low;
        if (!(lower > 0)) throw new NotSupportedException("A destination sampler divisor can round to zero.");
        var quotientMagnitude = Divide(Add(duration.High, differenceError), lower);
        var error = Add(Divide(Add(differenceError, differenceError), lower), Round(quotientMagnitude));
        if (error > 4 * UnitRoundoff)
            throw new NotSupportedException("A destination time fraction exceeds the qualified four-unit-roundoff domain.");
        return error;
    }

    /// <summary>Bounds twelve local matrix components for one held point or complete STEP/LINEAR interval.</summary>
    /// <param name="first">Exact first stored factor.</param><param name="last">Exact last stored factor.</param>
    /// <param name="linear">Whether the interval executes LINEAR interpolation.</param>
    /// <param name="fractionError">Admitted normalized-time error; zero for held factors.</param>
    /// <returns>Sixteen component errors; the exact affine border retains zero error.</returns>
    internal static double[] FactorErrors(SceneTrs first, SceneTrs last, bool linear, double fractionError)
    {
        if (!double.IsFinite(fractionError) || fractionError < 0 || fractionError > 4 * UnitRoundoff)
            throw new NotSupportedException("The supplied destination fraction error is outside the qualified domain.");
        if (!linear && ModelGltfHeldTrsDestinationArithmetic.TryErrors(first, last, out var heldErrors))
            return heldErrors;
        var quaternionError = QuaternionError(first.Rotation, last.Rotation, linear, fractionError);
        var qMagnitude = Add(1, quaternionError);
        // Each quadratic term changes by at most 2e + e². A quaternion matrix component contains at most
        // two such terms, multiplied by two. Eight rounded operations cover doubled-component and product-first
        // implementations, their additions/subtractions, and fused variants which remove a rounding.
        var rotationInputError = Multiply(4, Add(Multiply(2, quaternionError), Multiply(quaternionError, quaternionError)));
        var rotationMagnitude = Add(1, Multiply(4, Multiply(qMagnitude, qMagnitude)));
        double rotationArithmetic = 0;
        for (var operation = 0; operation < 8; operation++)
            rotationArithmetic = Add(rotationArithmetic, Round(Add(rotationMagnitude, rotationArithmetic)));
        var rotationError = Add(rotationInputError, rotationArithmetic);
        var result = new double[16];
        for (var row = 0; row < 3; row++)
        {
            var scale = Math.Max(Math.Abs((double)first.Scale[row]), Math.Abs((double)last.Scale[row]));
            var scaleError = linear ? Linear(first.Scale[row], last.Scale[row], fractionError) : 0;
            var actualScale = Add(scale, scaleError);
            var actualRotation = Add(1, rotationError);
            var scaledMagnitude = Multiply(actualScale, actualRotation);
            var scaledError = Add(Add(Multiply(scale, rotationError), scaleError), Multiply(scaleError, rotationError));
            // AffineTransform executes a matrix product. A diagonal scale leaves one nonzero product per
            // component; three further additions cover the actual dot reduction without assuming SIMD association.
            for (var operation = 0; operation < 4; operation++)
                scaledError = Add(scaledError, Round(Add(scaledMagnitude, scaledError)));
            for (var column = 0; column < 3; column++) result[row * 4 + column] = scaledError;
            result[12 + row] = linear ? Linear(first.Translation[row], last.Translation[row], fractionError) : 0;
        }
        return result;
    }

    /// <summary>Bounds the sampled, conditionally sanitized quaternion against ideal normalized endpoint SLERP.</summary>
    /// <param name="first">Exact stored first quaternion.</param><param name="last">Exact stored last quaternion.</param>
    /// <param name="linear">Whether to enclose all intermediate samples instead of only held endpoints.</param>
    /// <param name="fractionError">Qualified stored-time fraction error, charged against changing aligned endpoints.</param>
    /// <returns>A Euclidean vector error covering either conditional normalization branch.</returns>
    private static double QuaternionError(Quaternion first, Quaternion last, bool linear, double fractionError)
    {
        Span<Bound> a = stackalloc Bound[4];
        Span<Bound> b = stackalloc Bound[4];
        Raw(first, a); Raw(last, b);
        var aNorm = SceneQuaternionGeometry.Norm(a);
        var bNorm = SceneQuaternionGeometry.Norm(b);
        if (!(aNorm.Low >= .5 && aNorm.High <= 2 && bNorm.Low >= .5 && bNorm.High <= 2))
            throw new NotSupportedException("Stored destination quaternion norms leave the qualified finite domain.");
        var normError = Math.Max((aNorm - Bound.Exact(1)).Magnitude(), (bNorm - Bound.Exact(1)).Magnitude());
        double rawError = 0, idealChordError = 0, signError = 0;
        var weighted = linear && TryLinearBranchError(first, last, fractionError, out rawError);
        if (linear && (!weighted || first != last && first != -last))
        {
            if (!weighted) rawError = SceneQuaternionComponentConversion.RawRuntimeChordError(first, last);
            if (Quaternion.Dot(first, last) < 0)
                for (var lane = 0; lane < 4; lane++) b[lane] = Bound.Exact(0) - b[lane];
            Span<Bound> reference = stackalloc Bound[4];
            Span<Bound> pair = stackalloc Bound[8];
            for (var lane = 0; lane < 4; lane++)
            {
                reference[lane] = a[lane] + b[lane];
                pair[lane] = a[lane]; pair[4 + lane] = b[lane];
            }
            var normFloor = (Bound.Exact(SceneQuaternionGeometry.ProjectionMinimum(pair, reference)) -
                             Bound.Exact(rawError)).Low;
            if (!(normFloor >= 1d / 32))
                throw new NotSupportedException("The destination quaternion normalization has no certified normal-length floor.");
            SceneQuaternionGeometry.Normalize(a, a);
            SceneQuaternionGeometry.Normalize(b, b);
            var dot = Bound.Exact(0);
            for (var lane = 0; lane < 4; lane++) dot += a[lane] * b[lane];
            var angle = ModelGltfAnimatedAffineCertificate.Angle(first, last);
            if (!double.IsFinite(angle)) angle = 2; // Every shortest quaternion arc is at most pi/2 < 2.
            idealChordError = Divide(Multiply(angle, angle), 8);
            // Float32 dot ties can select either orthogonal arc. Cover both instead of silently assigning the
            // normalized ideal's sign to the actual sampler. Ordinary adaptive leaves have a strict common hemisphere.
            if (!(dot.Low > 0)) signError = 2;
        }
        var deviation = Add(Add(rawError, normError), Add(idealChordError, signError));
        RequireFloat(Add(2, rawError));
        // For unit q, |normalize(r)-q| <= 2|r-q|. On the proved raw-length domain [1/32, 4], dot(r,r) has no
        // cancellation: four rounded products plus three additions cost <= gamma(7)*|r|² + 16*float.Epsilon,
        // hence < 8u relative error. Correctly rounded sqrt then changes the length by < 6u; component division
        // changes the resulting unit vector by < 16u in Euclidean norm. 64u conservatively covers both steps,
        // their higher-order terms and subnormal component rounding. All dot/sqrt intermediates remain normal
        // and finite. Taking the larger branch avoids relying on the 0.00769 threshold comparison's rounding.
        if (Add(2, rawError) > 4)
            throw new NotSupportedException("The destination quaternion exceeds the qualified normalization domain.");
        return Add(Multiply(2, deviation), 64 * UnitRoundoff);
    }

    /// <summary>Bounds the actual near-collinear weighted branch when its stored dot and sign are proven.</summary>
    /// <param name="first">Finite first quaternion in the previously admitted norm domain.</param>
    /// <param name="last">Finite second quaternion, including changing or antipodal stored components.</param>
    /// <param name="fractionError">Actual binary32 fraction versus exact stored-key seconds.</param>
    /// <param name="error">Receives the raw Euclidean weighted-arithmetic error, without normalization.</param>
    /// <returns>Whether the stored dot product provably selects .NET 10's linear SLERP branch.</returns>
    private static bool TryLinearBranchError(Quaternion first, Quaternion last, double fractionError, out double error)
    {
        error = 0;
        Span<Bound> a = stackalloc Bound[4];
        Span<Bound> b = stackalloc Bound[4];
        Raw(first, a); Raw(last, b);
        var dot = Bound.Exact(0);
        double products = 0;
        for (var lane = 0; lane < 4; lane++)
        {
            var product = a[lane] * b[lane];
            dot += product;
            products = Add(products, product.Magnitude());
        }
        // Four products and three additions are bounded by the sum of absolute products, even when
        // components cancel or a SIMD reduction changes their association. A strict signed interval plus
        // this rounding radius proves both the antipodal choice and the actual branch; uncertainty falls back.
        double dotError = 0;
        for (var operation = 0; operation < 7; operation++)
            dotError = Add(dotError, Round(Add(products, dotError)));
        var positive = dot.Low > dotError;
        var negative = dot.High < -dotError;
        if (!positive && !negative) return false;
        var alignedDot = negative ? Bound.Exact(0) - dot : dot;
        if (!((alignedDot - Bound.Exact(dotError)).Low > 1f - 1e-6f)) return false;
        if (negative)
        {
            // Negating finite Float32 components is exact, including the sampler's antipodal sign correction.
            Raw(-last, b);
        }

        // Pinned key selection brackets the stored second; monotonic rounded subtraction and division keep
        // stored t in [0,1]. The exact weighted expression is affine in that shared t: its timing error is
        // |B-A|*fractionError, not two independent endpoint errors. Charge the rounded (1-t), both weighted
        // products and their final sum separately. The caller still charges ideal normalized-arc curvature
        // for changing endpoints, their original amplitude errors and either sanitation branch.
        var weightError = Round(1);
        Span<Bound> componentErrors = stackalloc Bound[4];
        for (var lane = 0; lane < 4; lane++)
        {
            var magnitude = Math.Max(a[lane].Magnitude(), b[lane].Magnitude());
            if (magnitude == 0)
            {
                componentErrors[lane] = Bound.Exact(0);
                continue;
            }
            var weightContribution = Multiply(a[lane].Magnitude(), weightError);
            var productErrors = Add(Round(Add(a[lane].Magnitude(), weightContribution)), Round(b[lane].Magnitude()));
            var sumMagnitude = Add(Add(magnitude, weightContribution), productErrors);
            var timing = Multiply((b[lane] - a[lane]).Magnitude(), fractionError);
            componentErrors[lane] = Bound.Exact(Add(timing, Add(Add(weightContribution, productErrors), Round(sumMagnitude))));
        }
        error = SceneQuaternionGeometry.Norm(componentErrors).High;
        return true;
    }

    /// <summary>Bounds both ordinary Vector3.Lerp algebraic schedules with the pinned fraction and finite intermediates.</summary>
    /// <param name="first">Stored left component.</param><param name="last">Stored right component.</param>
    /// <param name="fractionError">Complete admitted absolute fraction error.</param><returns>Additional component error.</returns>
    private static double Linear(float first, float last, double fractionError)
    {
        if (first == 0 && last == 0) return 0;
        var sum = Add(Math.Abs((double)first), Math.Abs((double)last));
        var difference = (Bound.Exact(last) - Bound.Exact(first)).Magnitude();
        var magnitude = Multiply(sum, Add(1, fractionError));
        var error = Multiply(difference, fractionError);
        for (var operation = 0; operation < 8; operation++) error = Add(error, Round(Add(magnitude, error)));
        return error;
    }

    /// <summary>Copies exact quaternion components without normalization or a source-sign rewrite.</summary>
    /// <param name="value">Stored quaternion.</param><param name="result">Four destination lanes.</param>
    private static void Raw(Quaternion value, Span<Bound> result)
    {
        result[0] = Bound.Exact(value.X); result[1] = Bound.Exact(value.Y);
        result[2] = Bound.Exact(value.Z); result[3] = Bound.Exact(value.W);
    }

    /// <summary>Bounds one correctly rounded binary32 result with gradual underflow.</summary>
    /// <param name="magnitude">Finite nonnegative bound on the operation result.</param><returns>Absolute rounding error.</returns>
    internal static double Round(double magnitude)
    {
        RequireFloat(magnitude);
        return Float32RoundingBound.MaximumRoundoff(-magnitude, magnitude);
    }

    /// <summary>Adds nonnegative bounds outward, preserving exact zero.</summary>
    /// <param name="first">First bound.</param><param name="last">Second bound.</param><returns>Outward sum.</returns>
    internal static double Add(double first, double last)
    {
        if (first == 0) return last;
        return last == 0 ? first : (Bound.Exact(first) + Bound.Exact(last)).High;
    }

    /// <summary>Multiplies nonnegative bounds outward, preserving exact zero.</summary>
    /// <param name="first">First bound.</param><param name="last">Second bound.</param><returns>Outward product.</returns>
    internal static double Multiply(double first, double last) => first == 0 || last == 0 ? 0 :
        (Bound.Exact(first) * Bound.Exact(last)).High;

    /// <summary>Divides by a proved positive bound.</summary>
    /// <param name="value">Nonnegative numerator.</param><param name="divisor">Positive lower bound.</param><returns>Outward quotient.</returns>
    private static double Divide(double value, double divisor) => value == 0 ? 0 :
        (Bound.Exact(value) / Bound.Exact(divisor)).High;

    /// <summary>Refuses possible runtime overflow before returning a certificate.</summary>
    /// <param name="magnitude">Outward bound on an actual binary32 intermediate.</param>
    private static void RequireFloat(double magnitude)
    {
        if (!double.IsFinite(magnitude) || magnitude > float.MaxValue)
            throw new NotSupportedException("Destination TRS arithmetic may overflow binary32.");
    }
}
#pragma warning restore S1244
