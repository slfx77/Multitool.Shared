// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Transforms;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Compares the same retained quaternion keys under Core and the pinned SharpGLTF runtime.</summary>
/// <remarks>The common reference is the normalized sine-weight expression using the actual Float32 dot,
/// Acos and reciprocal-Sin constants. No endpoint-chord deviation is charged as a conversion loss. The existing
/// .NET 10 and four-ulp MathF.Sin premises apply; all other operations have explicit round-to-nearest bounds.</remarks>
internal static class ModelGltfHierarchyTrsRotation
{
    /// <summary>Encloses held source/destination quaternions after their actual, possibly different normalization.</summary>
    /// <param name="sourceValue">The finite retained source quaternion before any source normalization.</param>
    /// <param name="writtenValue">The finite quaternion passed to the destination's affine transform.</param>
    /// <param name="normalizeSource">Whether the source sampler normalizes this held value.</param>
    /// <returns>The source reference, separate displacement bounds, reference norm bound, and exact stored source and destination images.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Only identical finite stored components prove zero held displacement; approximate equality would discard real error.")]
    internal static (B[] Reference, double SourceError, double DestinationError, double ReferenceNorm,
        B[]? SourceImages, B[]? DestinationImages) Held(
        Quaternion sourceValue, Quaternion writtenValue, bool normalizeSource)
    {
        var source = normalizeSource ? NormalizeSource(sourceValue) : sourceValue;
        var destination = new AffineTransform(Vector3.One, writtenValue, Vector3.Zero).Rotation;
        var difference = new B[4];
        var reference = Values(source);
        var target = Values(destination);
        for (var lane = 0; lane < 4; lane++) difference[lane] = target[lane] - reference[lane];
        // Equal retained components have exactly zero numeric displacement. Sending that fact through
        // outward subtraction/square-root would introduce an artificial perturbation and hide exact cases.
        var destinationError = source.Equals(destination) ? 0 : SceneQuaternionGeometry.Norm(difference).High;
        return (reference, 0, destinationError,
            SceneQuaternionGeometry.Norm(reference).High, reference, target);
    }

    /// <summary>Bounds every source and target sample on a subset of one unchanged LINEAR quaternion segment.</summary>
    /// <param name="first">Original first XYZW key, also written verbatim.</param>
    /// <param name="last">Original last key, also written verbatim.</param>
    /// <param name="amount">Exact stored-time fraction interval, before either sampler's division rounding.</param>
    /// <param name="fractionError">A bound covering both source and destination fraction rounding.</param>
    /// <returns>Common normalized reference and separate runtime quaternion vector errors; actual images remain unqualified.</returns>
    internal static (B[] Reference, double SourceError, double DestinationError, double ReferenceNorm,
        B[]? SourceImages, B[]? DestinationImages) Linear(
        Quaternion first, Quaternion last, B amount, double fractionError)
        => Linear(first, last, amount, fractionError, out _, out _);

    /// <summary>Retains optional component evidence from the same admitted raw interpolation errors and normalization reference.</summary>
    /// <param name="first">Original first XYZW key, also retained by the destination.</param>
    /// <param name="last">Original last key with its authored sign.</param>
    /// <param name="amount">Common exact stored-time fraction interval before either sampler's independent rounding.</param>
    /// <param name="fractionError">The unchanged bound covering both sampler fractions.</param>
    /// <param name="sourceComponents">Receives four source normalization/store errors, or an empty array if optional evidence is unavailable.</param>
    /// <param name="destinationComponents">Receives four destination sanitation errors, or an empty array if optional evidence is unavailable.</param>
    /// <returns>The original reference, scalar errors, norm and image fields without modification.</returns>
    /// <exception cref="NotSupportedException">The original interpolation or finite normalization profile cannot be admitted.</exception>
    /// <remarks>Both weighted and sine branches already bound independent raw executions against one same-time
    /// exact-real quaternion. This reuses those four bounds; it does not assume equal rounded fractions, sine values,
    /// raw samples or normalization results. Original scalar admission completes before optional component work.
    /// Work and auxiliary storage are constant per branch.</remarks>
    internal static (B[] Reference, double SourceError, double DestinationError, double ReferenceNorm,
        B[]? SourceImages, B[]? DestinationImages) Linear(
        Quaternion first, Quaternion last, B amount, double fractionError,
        out double[] sourceComponents, out double[] destinationComponents)
    {
        sourceComponents = destinationComponents = [];
        if (amount.Low < 0 || amount.High > 1 || !double.IsFinite(fractionError) || fractionError < 0 ||
            fractionError > 4 * A.UnitRoundoff)
            throw new NotSupportedException("Ordinary hierarchy SLERP requires a bracketed normalized-time domain.");
        var a = Values(first);
        var b = Values(last);
        var normA = SceneQuaternionGeometry.Norm(a);
        var normB = SceneQuaternionGeometry.Norm(b);
        if (!(normA.Low >= .5 && normA.High <= 2 && normB.Low >= .5 && normB.High <= 2))
            throw new NotSupportedException("Ordinary hierarchy SLERP leaves the qualified endpoint-norm domain.");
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
            for (var lane = 0; lane < 4; lane++) distance += (a[lane] - b[lane]).Square();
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
                throw new NotSupportedException("Ordinary hierarchy SLERP has unqualified trigonometric constants.");
            leftWeight = SinRange((B.Exact(1) - amount) * B.Exact(omega), omega) * B.Exact(inverseSine);
            rightWeight = SinRange(amount * B.Exact(omega), omega) * B.Exact(inverseSine);
            leftError = WeightError(omega, inverseSine, A.Add(fractionError, A.Round(1)));
            rightError = WeightError(omega, inverseSine, fractionError);
            var dot = B.Exact(0);
            for (var lane = 0; lane < 4; lane++) dot += a[lane] * b[lane];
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
            throw new NotSupportedException("Ordinary hierarchy SLERP has no certified normalization floor.");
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
            throw new NotSupportedException("Ordinary hierarchy rotation leaves the finite normalization profile.");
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
        var normalizedTarget = A.Add(normalizedError, 64 * A.UnitRoundoff);
        var rawTarget = A.Add(rawError, (norm - B.Exact(1)).Magnitude());
        var actualLow = (B.Exact(norm.Low) - B.Exact(rawError)).Low;
        var actualHigh = A.Add(norm.High, rawError);
        var lengthError = A.Multiply(16 * A.UnitRoundoff, actualHigh);
        // Sanitized uses abs(Length()-1) > 0.00769. Include the Length and subtraction rounding before
        // selecting a branch; an unresolved comparison retains both possible normalization outcomes.
        var computedLow = (B.Exact(actualLow) - B.Exact(lengthError)).Low;
        var computedHigh = (B.Exact(actualHigh) + B.Exact(lengthError)).High;
        var skipped = computedLow > 1 - (double).00769f && computedHigh < 1 + (double).00769f;
        var normalized = computedLow > 1 + (double).00769f || computedHigh < 1 - (double).00769f;
        var targetError = skipped ? rawTarget : Math.Max(rawTarget, normalizedTarget);
        if (normalized) targetError = normalizedTarget;
        if (weighted) RefineWeightedReference(reference, a, b, amount, norm, 0);
        Span<double> rawComponents = stackalloc double[4];
        for (var lane = 0; lane < rawComponents.Length; lane++) rawComponents[lane] = laneErrors[lane].High;
        ModelGltfQuaternionComponentErrors.TryEnclose(reference, norm, rawComponents,
            out sourceComponents, out destinationComponents);
        return (reference, sourceError, targetError, 1, null, null);
    }

    /// <summary>Intersects an admitted normalized weighted reference with its common-fraction affine chord.</summary>
    /// <param name="reference">Four original normalized component images, refined in place only on valid overlap.</param>
    /// <param name="first">Four retained exact first-key components.</param>
    /// <param name="last">Four retained exact final-key components after the original sign alignment.</param>
    /// <param name="amount">The reference's single exact or stored interpolation fraction domain.</param>
    /// <param name="norm">The original admitted positive norm of the same reference numerator.</param>
    /// <param name="complementError">Zero for the exact complement, or the admitted bound on stored (1-r) minus (1-r).</param>
    /// <remarks>The identity c*A+r*B = A+r*(B-A)+(c-(1-r))*A preserves the common fraction.
    /// This tightens only the reference image after original scalar, finite and norm admission; it does not
    /// identify source/destination executions, change their roundoff bounds or alter sine interpolation.
    /// Work and auxiliary storage are constant for four lanes.</remarks>
    internal static void RefineWeightedReference(B[] reference, B[] first, B[] last, B amount,
        B norm, double complementError)
    {
        for (var lane = 0; lane < reference.Length; lane++)
        {
            var numerator = first[lane] + amount * (last[lane] - first[lane]);
            if (complementError > 0)
                numerator += B.Around(0, A.Multiply(complementError, first[lane].Magnitude()));
            var candidate = numerator / norm;
            var low = Math.Max(reference[lane].Low, candidate.Low);
            var high = Math.Min(reference[lane].High, candidate.High);
            if (double.IsFinite(low) && double.IsFinite(high) && low <= high)
                reference[lane] = B.FromBounds(low, high);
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
    internal static B SinRange(B argument, float omega)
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
            throw new NotSupportedException("Ordinary hierarchy trigonometric enclosure leaves its bounded domain.");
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
    private static Quaternion NormalizeSource(Quaternion value)
    {
        var length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y +
            (double)value.Z * value.Z + (double)value.W * value.W);
        if (!double.IsFinite(length) || !(length > 0)) throw new NotSupportedException("A held rotation is undefined.");
        return new Quaternion((float)(value.X / length), (float)(value.Y / length),
            (float)(value.Z / length), (float)(value.W / length));
    }

    /// <summary>Copies exact quaternion components into constant interval lanes.</summary>
    private static B[] Values(Quaternion value) => [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];

    /// <summary>Retains already enclosed finite endpoints without midpoint cancellation or additional widening.</summary>
    internal static B Hull(double low, double high)
    {
        if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
            throw new NotSupportedException("Ordinary hierarchy component bounds are not finite and ordered.");
        return B.FromBounds(low, high);
    }
}
