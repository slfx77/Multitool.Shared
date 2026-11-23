// SPDX-License-Identifier: 0BSD

using System.Numerics;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Core.Models.Export.SceneTrsBoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds ordinary source SLERP and its binary64 normalization against a common exact-real reference.</summary>
/// <remarks>
///     Uses the existing .NET 10 branch and four-ulp MathF.Sin premise. It neither sanitizes a destination
///     quaternion nor asserts equality between separately rounded samplers. Work and storage are constant per branch.
/// </remarks>
public static class SceneTrsRotationBounds
{
    /// <summary>Bounds the pinned destination's conditional sanitation against its normalized exact-real reference.</summary>
    /// <param name="norm">Admitted exact raw-reference norm from <see cref="Linear" />.</param>
    /// <param name="rawError">Complete nonnegative raw quaternion vector deviation from that reference numerator.</param>
    /// <returns>The Euclidean destination error retaining both outcomes of an unresolved sanitation threshold.</returns>
    /// <exception cref="NotSupportedException">A required length operation cannot remain finite Float32.</exception>
    /// <remarks>
    ///     Uses the pinned SharpGLTF 0.00769 length tolerance, including length and subtraction rounding.
    ///     The caller retains Linear's positive normalization floor and finite raw-interpolation admission.
    /// </remarks>
    public static double SanitizedError(B norm, double rawError)
    {
        var normalizedError = (B.Exact(rawError) / (B.Exact(norm.Low) - B.Exact(rawError))).High;
        var normalized = A.Add(normalizedError, 64 * A.UnitRoundoff);
        var skipped = A.Add(rawError, (norm - B.Exact(1)).Magnitude());
        var actualLow = (B.Exact(norm.Low) - B.Exact(rawError)).Low;
        var actualHigh = A.Add(norm.High, rawError);
        var lengthError = A.Multiply(16 * A.UnitRoundoff, actualHigh);
        var low = (B.Exact(actualLow) - B.Exact(lengthError)).Low;
        var high = (B.Exact(actualHigh) + B.Exact(lengthError)).High;
        if (low > 1 - (double).00769f && high < 1 + (double).00769f)
        {
            return skipped;
        }

        return low > 1 + (double).00769f || high < 1 - (double).00769f ? normalized : Math.Max(skipped, normalized);
    }

    /// <summary>Retains the admitted common reference, raw deviations and complete source normalization error.</summary>
    /// <param name="first">Original first stored XYZW key.</param>
    /// <param name="last">Original final stored key, retaining its authored sign.</param>
    /// <param name="amount">Exact stored-time fraction interval within zero and one.</param>
    /// <param name="fractionError">Admitted absolute fraction error, at most four binary32 unit roundoffs.</param>
    /// <returns>Owned reference lanes, source error, raw norm, raw vector error and raw component errors.</returns>
    /// <exception cref="NotSupportedException">The existing finite interpolation and normalization profile is unproved.</exception>
    public static (B[] Reference, double SourceError, B Norm, double RawError, double[] RawComponents) Linear(
        Quaternion first, Quaternion last, B amount, double fractionError)
    {
        if (amount.Low < 0 || amount.High > 1 || !double.IsFinite(fractionError) || fractionError < 0 ||
            fractionError > 4 * A.UnitRoundoff)
        {
            throw new NotSupportedException("Ordinary hierarchy SLERP requires a bracketed normalized-time domain.");
        }

        var a = Values(first);
        var b = Values(last);
        var normA = SceneQuaternionGeometry.Norm(a);
        var normB = SceneQuaternionGeometry.Norm(b);
        if (!(normA.Low >= .5 && normA.High <= 2 && normB.Low >= .5 && normB.High <= 2))
        {
            throw new NotSupportedException("Ordinary hierarchy SLERP leaves the qualified endpoint-norm domain.");
        }

        var cosine = Quaternion.Dot(first, last);
        if (cosine < 0)
        {
            last = -last;
            b = Values(last);
            cosine = -cosine;
        }

        B leftWeight, rightWeight, normSquared;
        double leftError, rightError;
        var weighted = cosine > 1f - 1e-6f;
        if (weighted)
        {
            leftWeight = B.Exact(1) - amount;
            rightWeight = amount;
            leftError = A.Add(fractionError, A.Round(1));
            rightError = fractionError;
            // A normalized-time affine chord has a convex squared norm. Its distance from unit length is
            // bounded by endpoint amplitude error plus the exact shared t(1-t) separation term.
            var distance = B.Exact(0);
            for (var lane = 0; lane < 4; lane++)
            {
                distance += (a[lane] - b[lane]).Square();
            }

            var low = Math.Min(normA.Square().Low, normB.Square().Low);
            var high = Math.Max(normA.Square().High, normB.Square().High);
            normSquared = Hull((B.Exact(low) - distance / B.Exact(4)).Low, high);
        }
        else
        {
            var omega = MathF.Acos(cosine);
            var inverseSine = 1 / MathF.Sin(omega);
            if (!float.IsFinite(omega) || !(omega > 0) || omega > Math.PI / 2 + .001 ||
                !float.IsFinite(inverseSine) || !(inverseSine > 0))
            {
                throw new NotSupportedException("Ordinary hierarchy SLERP has unqualified trigonometric constants.");
            }

            leftWeight = SinRange((B.Exact(1) - amount) * B.Exact(omega), omega) * B.Exact(inverseSine);
            rightWeight = SinRange(amount * B.Exact(omega), omega) * B.Exact(inverseSine);
            leftError = WeightError(omega, inverseSine, A.Add(fractionError, A.Round(1)));
            rightError = WeightError(omega, inverseSine, fractionError);
            var dot = B.Exact(0);
            for (var lane = 0; lane < 4; lane++)
            {
                dot += a[lane] * b[lane];
            }

            var sin = Trig(omega, false);
            var cos = Trig(omega, true);
            var weightMaximum = A.Multiply(Math.Min(1, omega), inverseSine);
            // w0²+w1²+2*cos(omega)*w0*w1 == (sin(omega)*inverseSine)².
            // The remaining terms contain only the retained endpoint Gram errors, not independent moving boxes.
            var gramError = A.Add(A.Add((normA.Square() - B.Exact(1)).Magnitude(),
                (normB.Square() - B.Exact(1)).Magnitude()), A.Multiply(2, (dot - cos).Magnitude()));
            gramError = A.Multiply(gramError, A.Multiply(weightMaximum, weightMaximum));
            normSquared = (sin * B.Exact(inverseSine)).Square() + B.Around(0, gramError);
        }

        if (!(normSquared.Low > 0))
        {
            throw new NotSupportedException("Ordinary hierarchy SLERP has no certified normalization floor.");
        }

        var norm = normSquared.Sqrt();
        var reference = new B[4];
        var laneErrors = new B[4];
        for (var lane = 0; lane < 4; lane++)
        {
            var leftMagnitude = A.Multiply(leftWeight.Magnitude(), a[lane].Magnitude());
            var rightMagnitude = A.Multiply(rightWeight.Magnitude(), b[lane].Magnitude());
            var left = A.Multiply(leftError, a[lane].Magnitude());
            var right = A.Multiply(rightError, b[lane].Magnitude());
            var error = A.Add(left, right);
            if (weighted)
            {
                // Both weights use the same stored amount. Its perturbation multiplies B-A exactly;
                // the separately rounded (1-amount) still contributes its own error on A.
                error = A.Add(A.Multiply((b[lane] - a[lane]).Magnitude(), fractionError),
                    A.Multiply(a[lane].Magnitude(), A.Round(1)));
            }

            error = A.Add(error, A.Add(A.Round(A.Add(leftMagnitude, left)), A.Round(A.Add(rightMagnitude, right))));
            error = A.Add(error, A.Round(A.Add(A.Add(leftMagnitude, rightMagnitude), error)));
            laneErrors[lane] = B.Exact(error);
            reference[lane] = (leftWeight * a[lane] + rightWeight * b[lane]) / norm;
        }

        var rawError = SceneQuaternionGeometry.Norm(laneErrors).High;
        if (!((B.Exact(norm.Low) - B.Exact(rawError)).Low >= 1d / 32) || A.Add(norm.High, rawError) > 4)
        {
            throw new NotSupportedException("Ordinary hierarchy rotation leaves the finite normalization profile.");
        }

        // The normalization Jacobian has operator norm 1/|q|. Every point of the perturbation segment has
        // norm at least norm.Low-rawError, so its integrated displacement is bounded without the factor-two
        // triangle inequality. The positive floor above also rules out crossing the origin.
        var normalizedError = (B.Exact(rawError) / (B.Exact(norm.Low) - B.Exact(rawError))).High;
        // Source products of Float32 components are exact in binary64. Positive summation, sqrt and four
        // divisions are covered by 32u64; the Euclidean Float32-store error is u32 times the vector norm
        // plus two minimum subnormals, rather than charging four independent full-magnitude stores.
        const double normalizationArithmetic = 32d / 9007199254740992;
        var sourceStores = A.Add(A.Multiply(A.UnitRoundoff, A.Add(1, normalizationArithmetic)),
            2d * float.Epsilon);
        var sourceError = A.Add(normalizedError, A.Add(normalizationArithmetic, sourceStores));
        if (weighted)
        {
            RefineWeightedReference(reference, a, b, amount, norm, 0);
        }

        var rawComponents = new double[4];
        for (var lane = 0; lane < rawComponents.Length; lane++)
        {
            rawComponents[lane] = laneErrors[lane].High;
        }

        return (reference, sourceError, norm, rawError, rawComponents);
    }

    /// <summary>Intersects an admitted normalized weighted reference with its common-fraction affine chord.</summary>
    /// <param name="reference">Four original normalized component images, refined in place only on valid overlap.</param>
    /// <param name="first">Four retained exact first-key components.</param>
    /// <param name="last">Four retained exact final-key components after the original sign alignment.</param>
    /// <param name="amount">The reference's single exact or stored interpolation fraction domain.</param>
    /// <param name="norm">The original admitted positive norm of the same reference numerator.</param>
    /// <param name="complementError">Zero for the exact complement, or the admitted bound on stored (1-r) minus (1-r).</param>
    /// <remarks>
    ///     The identity c*A+r*B = A+r*(B-A)+(c-(1-r))*A preserves the common fraction.
    ///     This tightens only the reference image after original scalar, finite and norm admission; it does not
    ///     identify source/destination executions, change their roundoff bounds or alter sine interpolation.
    ///     Work and auxiliary storage are constant for four lanes.
    /// </remarks>
    public static void RefineWeightedReference(B[] reference, B[] first, B[] last, B amount,
        B norm, double complementError)
    {
        for (var lane = 0; lane < reference.Length; lane++)
        {
            var numerator = first[lane] + amount * (last[lane] - first[lane]);
            if (complementError > 0)
            {
                numerator += B.Around(0, A.Multiply(complementError, first[lane].Magnitude()));
            }

            var candidate = numerator / norm;
            var low = Math.Max(reference[lane].Low, candidate.Low);
            var high = Math.Min(reference[lane].High, candidate.High);
            if (double.IsFinite(low) && double.IsFinite(high) && low <= high)
            {
                reference[lane] = B.FromBounds(low, high);
            }
        }
    }

    /// <summary>Bounds argument, four-ulp sine, reciprocal multiplication and stored weight arithmetic.</summary>
    private static double WeightError(float omega, float inverseSine, double amountError)
    {
        var argumentError = A.Add(A.Multiply(omega, amountError), A.Round(A.Multiply(omega, A.Add(1, amountError))));
        var sineError = A.Add(argumentError,
            A.Add(A.Multiply(8 * A.UnitRoundoff, A.Add(Math.Min(1, omega), argumentError)), 4d * float.Epsilon));
        var error = A.Multiply(inverseSine, sineError);
        return A.Add(error, A.Round(A.Add(A.Multiply(inverseSine, Math.Min(1, omega)), error)));
    }

    /// <summary>Encloses sine by its unit Lipschitz constant around a rigorously enclosed polynomial center.</summary>
    /// <param name="argument">An outward argument interval independently known to lie between zero and omega.</param>
    /// <param name="omega">The finite positive angle already admitted below pi/2 plus .001.</param>
    /// <returns>The mathematical sine image without the separately charged runtime four-ULP allowance.</returns>
    public static B SinRange(B argument, float omega)
    {
        // Callers have already proved amount in [0,1] and omega in (0,pi/2+.001]. Intersect the
        // outward arithmetic with that known domain; this does not discard any mathematical argument.
        argument = Hull(Math.Max(0, argument.Low), Math.Min(omega, argument.High));
        var center = argument.Center();
        var radius = (argument - B.Exact(center)).Magnitude();
        var value = Trig(center, false) + B.Around(0, radius);
        return Hull(Math.Max(0, value.Low), Math.Min(1, value.High));
    }

    /// <summary>Uses 24 alternating Taylor terms and an outward first-omitted-term bound on |x| less than two.</summary>
    private static B Trig(double value, bool cosine)
    {
        if (!double.IsFinite(value) || Math.Abs(value) >= 2)
        {
            throw new NotSupportedException("Ordinary hierarchy trigonometric enclosure leaves its bounded domain.");
        }

        var squared = B.Exact(value).Square();
        var term = cosine ? B.Exact(1) : B.Exact(value);
        var sum = term;
        for (var index = 1; index < 24; index++)
        {
            var degree = 2 * index + (cosine ? 0 : 1);
            term = B.Exact(0) - term * squared / B.Exact((double)degree * (degree - 1));
            sum += term;
        }

        var nextDegree = cosine ? 48 : 49;
        var remainder = (term * squared / B.Exact((double)nextDegree * (nextDegree - 1))).Magnitude();
        return sum + B.Around(0, remainder);
    }

    /// <summary>Mirrors the qualified source's held-key binary64 normalization and final Float32 stores.</summary>
    /// <param name="value">Original finite nonzero stored quaternion.</param>
    /// <returns>The source-normalized stored quaternion.</returns>
    /// <exception cref="NotSupportedException">The source length is not finite and positive.</exception>
    public static Quaternion NormalizeHeld(Quaternion value)
    {
        var length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y +
                               (double)value.Z * value.Z + (double)value.W * value.W);
        if (!double.IsFinite(length) || !(length > 0))
        {
            throw new NotSupportedException("A held rotation is undefined.");
        }

        return new Quaternion((float)(value.X / length), (float)(value.Y / length),
            (float)(value.Z / length), (float)(value.W / length));
    }

    /// <summary>Copies exact quaternion components into constant interval lanes.</summary>
    private static B[] Values(Quaternion value)
    {
        return [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];
    }

    /// <summary>Retains already enclosed finite endpoints without midpoint cancellation or additional widening.</summary>
    /// <param name="low">Already enclosed finite lower endpoint.</param>
    /// <param name="high">Already enclosed finite upper endpoint.</param>
    /// <returns>The retained ordered interval.</returns>
    /// <exception cref="NotSupportedException">An endpoint is nonfinite or reversed.</exception>
    public static B Hull(double low, double high)
    {
        if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
        {
            throw new NotSupportedException("Ordinary hierarchy component bounds are not finite and ordered.");
        }

        return B.FromBounds(low, high);
    }
}
