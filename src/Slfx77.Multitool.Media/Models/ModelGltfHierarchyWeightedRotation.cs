// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Provides an optional pointwise comparison for weighted quaternion interpolation with a proved common stored
///     fraction.
/// </summary>
/// <remarks>
///     The common reference is normalize(c*A+r*B), with the actual shared Float32 fraction r and complement
///     c=Float32(1-r). Source and destination product/add schedules remain independently bounded; their raw
///     quaternion results are not assumed equal. Source binary64 normalization and destination conditional
///     binary32 normalization retain their separate errors. Only the existing .NET weighted branch, nearest-even
///     arithmetic and gradual underflow are covered. Sine branches, independent four-ULP sine allowances,
///     approximate reciprocals and changed clocks are not admitted by this refinement.
///     The caller must first retain the complete original local finite/profile checks and may use this evidence
///     only to reduce the same branch's source-versus-destination error. Work and auxiliary storage are O(1).
/// </remarks>
internal static class ModelGltfHierarchyWeightedRotation
{
    /// <summary>
    ///     Bounds both actual interpolation paths against one normalized moving reference without changing their runtime
    ///     images.
    /// </summary>
    /// <param name="keys">
    ///     Original increasing nonnegative stored key times, with a zero origin or last key at most twice the
    ///     first.
    /// </param>
    /// <param name="window">A finite, non-singleton stored-time domain strictly inside the unchanged key segment.</param>
    /// <param name="first">Original first XYZW key, also retained by the destination.</param>
    /// <param name="last">Original last key with its authored sign, also retained by the destination.</param>
    /// <param name="reference">Receives four component intervals of a pointwise unit-length common reference.</param>
    /// <param name="sourceError">Receives the source quaternion's Euclidean error after its actual normalization and stores.</param>
    /// <param name="destinationError">
    ///     Receives the target error covering its proved sanitation branch or both possible
    ///     branches.
    /// </param>
    /// <returns>False with empty/zero outputs when any optional premise or finite normalization enclosure is unavailable.</returns>
    /// <remarks>
    ///     For firstKey=0, both samplers subtract zero exactly. Dividing two positive Float32 operands in binary64
    ///     then storing Float32 equals correctly rounded Float32 division: after normalizing their significands,
    ///     a non-tie quotient N/D is more than 2^-48 from any Float32 midpoint, while binary64 rounding moves it
    ///     at most 2^-53. Exact midpoints have at most 25 significant bits and are exact in binary64, so ties agree.
    ///     Zero results and subnormal Float32 outputs use the same argument on the coarser midpoint grid.
    ///     For 0 &lt; firstKey &lt; lastKey &lt;= 2*firstKey, Sterbenz's lemma makes both t-firstKey and
    ///     lastKey-firstKey exact Float32 values throughout the admitted time window, including subnormal
    ///     differences under gradual underflow. Binary64 subtraction therefore supplies the same operands,
    ///     and the division argument applies unchanged. The factor-of-two guard is evaluated in binary64
    ///     to avoid Float32 overflow; negative keys and wider nonzero-origin spans remain unsupported.
    ///     This proves pointwise fraction equality, not equality inferred from overlapping interval images.
    /// </remarks>
    internal static bool TryEnclose((float First, float Last) keys, (float First, float Last) window,
        Quaternion first, Quaternion last, out B[] reference, out double sourceError, out double destinationError)
    {
        return TryEncloseComponents(keys, window, first, last, out reference, out sourceError, out destinationError,
            out _, out _);
    }

    /// <summary>Retains optional component-sized quaternion evidence alongside the complete original Euclidean bounds.</summary>
    /// <param name="keys">Original increasing stored key times in the exact-subtraction domain of <see cref="TryEnclose" />.</param>
    /// <param name="window">Non-singleton stored-time interval strictly inside that key segment.</param>
    /// <param name="first">First retained raw XYZW key.</param>
    /// <param name="last">Last retained raw key with authored sign.</param>
    /// <param name="reference">Receives the common pointwise normalized moving reference.</param>
    /// <param name="sourceError">Receives the complete original source Euclidean error.</param>
    /// <param name="destinationError">Receives the complete original destination Euclidean error.</param>
    /// <param name="sourceComponents">
    ///     Receives four independent component bounds, or an empty array if optional evidence is
    ///     unavailable.
    /// </param>
    /// <param name="destinationComponents">Receives corresponding destination component bounds or an empty array.</param>
    /// <returns>Whether the original weighted-branch proof is admitted; component refinement does not change its admission.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact zero selects identity subtraction; nonzero keys must separately satisfy the exact Sterbenz ratio. A tolerance invalidates the common-fraction proof.")]
    [SuppressMessage("Sonar", "S107", Justification =
        "The original reference and Euclidean proof remain explicit alongside optional component evidence; no hidden mutable result state is introduced.")]
    internal static bool TryEncloseComponents((float First, float Last) keys, (float First, float Last) window,
        Quaternion first, Quaternion last, out B[] reference, out double sourceError, out double destinationError,
        out double[] sourceComponents, out double[] destinationComponents)
    {
        reference = [];
        sourceError = destinationError = 0;
        sourceComponents = destinationComponents = [];
        if (!float.IsFinite(keys.First) || keys.First < 0 || !float.IsFinite(keys.Last) || !(keys.Last > keys.First) ||
            !float.IsFinite(window.First) || !float.IsFinite(window.Last) ||
            !(window.First > keys.First && window.First < window.Last && window.Last < keys.Last) ||
            !Finite(first) || !Finite(last))
        {
            return false;
        }

        if (!keys.First.Equals(0f) && keys.Last > 2d * keys.First)
        {
            return false;
        }

        var cosine = Quaternion.Dot(first, last);
        if (!float.IsFinite(cosine))
        {
            return false;
        }

        if (cosine < 0)
        {
            last = -last;
            cosine = -cosine;
        }

        if (!(cosine > 1f - 1e-6f))
        {
            return false;
        }

        try
        {
            var a = Values(first);
            var b = Values(last);
            var normA = SceneQuaternionGeometry.Norm(a);
            var normB = SceneQuaternionGeometry.Norm(b);
            if (!(normA.Low >= .5 && normA.High <= 2 && normB.Low >= .5 && normB.High <= 2))
            {
                return false;
            }

            // Admission proves these endpoint and denominator subtractions exact in both formats.
            var numerator = B.FromBounds((double)window.First - keys.First, (double)window.Last - keys.First);
            var denominator = B.Exact((double)keys.Last - keys.First);
            var amount = UnitDomain(ModelGltfHeldQuaternionImages.Store(numerator / denominator));
            var exactComplement = UnitDomain(B.Exact(1) - amount);
            var complement = ModelGltfHeldQuaternionImages.Store(exactComplement);
            var complementError = Math.Min(Rounding(exactComplement), (complement - exactComplement).Magnitude());
            var norm = ReferenceNorm(a, b, amount, normA, normB, complementError);
            var result = new B[4];
            Span<B> laneErrors = stackalloc B[4];
            for (var lane = 0; lane < result.Length; lane++)
            {
                var left = complement * a[lane];
                var right = amount * b[lane];
                var leftExact = ExactStoredProduct(complement, a[lane]);
                var rightExact = ExactStoredProduct(amount, b[lane]);
                var productError = A.Add(leftExact ? 0 : Rounding(left), rightExact ? 0 : Rounding(right));
                var sum = left + right;
                var copy = ((IsZero(complement) || IsZero(a[lane])) && rightExact) ||
                           ((IsZero(amount) || IsZero(b[lane])) && leftExact);
                var sumError = copy ? 0 : Rounding(sum + B.Around(0, productError));
                laneErrors[lane] = B.Exact(A.Add(productError, sumError));
                result[lane] = sum / norm;
                if (!double.IsFinite(result[lane].Low) || !double.IsFinite(result[lane].High))
                {
                    return false;
                }
            }

            var rawError = SceneQuaternionGeometry.Norm(laneErrors).High;
            var (source, destination) = NormalizationErrors(norm, rawError);
            if (!double.IsFinite(source) || !double.IsFinite(destination))
            {
                return false;
            }

            ModelGltfHierarchyTrsRotation.RefineWeightedReference(result, a, b, amount, norm, complementError);
            Span<double> rawComponents = stackalloc double[4];
            for (var lane = 0; lane < rawComponents.Length; lane++)
            {
                rawComponents[lane] = laneErrors[lane].High;
            }

            ModelGltfQuaternionComponentErrors.TryEnclose(result, norm, rawComponents,
                out sourceComponents, out destinationComponents);
            reference = result;
            sourceError = source;
            destinationError = destination;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Bounds the common weighted norm using its correlated chord and the actual complement's rounding displacement.</summary>
    /// <param name="first">Four exact first-key component intervals.</param>
    /// <param name="last">Four exact sign-aligned last-key component intervals.</param>
    /// <param name="amount">Common stored fraction domain inside zero and one.</param>
    /// <param name="firstNorm">Qualified first-key norm.</param>
    /// <param name="lastNorm">Qualified last-key norm.</param>
    /// <param name="complementError">Absolute displacement of Float32(1-r) from the exact complement.</param>
    /// <returns>A positive finite norm interval for c*A+r*B, without losing shared-fraction correlation.</returns>
    /// <exception cref="NotSupportedException">A strictly positive finite norm is not proved.</exception>
    private static B ReferenceNorm(B[] first, B[] last, B amount, B firstNorm, B lastNorm, double complementError)
    {
        var distanceSquared = B.Exact(0);
        for (var lane = 0; lane < 4; lane++)
        {
            distanceSquared += (last[lane] - first[lane]).Square();
        }

        var firstSquared = firstNorm.Square();
        var lastSquared = lastNorm.Square();
        // |(1-r)A+rB|² = (1-r)|A|²+r|B|²-r(1-r)|B-A|².
        // The local cross-weight range replaces a whole-segment quarter-distance floor.
        var linearGram = firstSquared + amount * (lastSquared - firstSquared);
        var squared = linearGram - CrossWeight(amount) * distanceSquared;
        if (!(squared.Low > 0) || !double.IsFinite(squared.High))
        {
            throw new NotSupportedException("The common weighted chord has no finite positive norm.");
        }

        var chordNorm = squared.Sqrt();
        var displacement = A.Multiply(complementError, firstNorm.High);
        var low = (B.Exact(chordNorm.Low) - B.Exact(displacement)).Low;
        var high = A.Add(chordNorm.High, displacement);
        if (!(low > 0) || !double.IsFinite(high))
        {
            throw new NotSupportedException("The rounded weighted complement has no finite positive norm.");
        }

        return B.FromBounds(low, high);
    }

    /// <summary>Encloses r(1-r) by its endpoint minima and its possible interior maximum at one half.</summary>
    /// <param name="amount">Finite ordered fraction interval within zero and one.</param>
    /// <returns>The complete concave quadratic image, independent of interval component duplication.</returns>
    private static B CrossWeight(B amount)
    {
        var first = B.Exact(amount.Low) * (B.Exact(1) - B.Exact(amount.Low));
        var last = B.Exact(amount.High) * (B.Exact(1) - B.Exact(amount.High));
        var low = Math.Max(0, Math.Min(first.Low, last.Low));
        var high = amount.Low <= .5 && amount.High >= .5 ? .25 : Math.Min(.25, Math.Max(first.High, last.High));
        return B.FromBounds(low, high);
    }

    /// <summary>Retains separate source normalization and target sanitation around the common normalized reference.</summary>
    /// <param name="norm">Exact-real norm enclosure of the common weighted quaternion before independent arithmetic.</param>
    /// <param name="rawError">Euclidean error covering each independent stored product/add schedule.</param>
    /// <returns>Separate source and target quaternion errors in the existing normalization profile.</returns>
    /// <exception cref="NotSupportedException">
    ///     The actual raw norm leaves the existing finite range of one thirty-second
    ///     through four.
    /// </exception>
    private static (double Source, double Destination) NormalizationErrors(B norm, double rawError)
    {
        var actualLow = (B.Exact(norm.Low) - B.Exact(rawError)).Low;
        var actualHigh = A.Add(norm.High, rawError);
        if (!(actualLow >= 1d / 32) || actualHigh > 4 || !double.IsFinite(actualHigh))
        {
            throw new NotSupportedException(
                "Weighted quaternion arithmetic leaves the qualified normalization profile.");
        }

        // The normalization Jacobian is bounded by the inverse minimum norm along the perturbation segment.
        var normalizedError = (B.Exact(rawError) / B.Exact(actualLow)).High;
        const double sourceArithmetic = 32d / 9007199254740992;
        var sourceStores = A.Add(A.Multiply(A.UnitRoundoff, A.Add(1, sourceArithmetic)), 2d * float.Epsilon);
        var source = A.Add(normalizedError, A.Add(sourceArithmetic, sourceStores));
        var normalizedTarget = A.Add(normalizedError, 64 * A.UnitRoundoff);
        var rawTarget = A.Add(rawError, (norm - B.Exact(1)).Magnitude());
        // Preserve the existing conservative length/subtraction allowance before choosing sanitation.
        var lengthError = A.Multiply(16 * A.UnitRoundoff, actualHigh);
        var computedLow = (B.Exact(actualLow) - B.Exact(lengthError)).Low;
        var computedHigh = (B.Exact(actualHigh) + B.Exact(lengthError)).High;
        var skipped = computedLow > 1 - (double).00769f && computedHigh < 1 + (double).00769f;
        var normalized = computedLow > 1 + (double).00769f || computedHigh < 1 - (double).00769f;
        var destination = skipped ? rawTarget : Math.Max(rawTarget, normalizedTarget);
        if (normalized)
        {
            destination = normalizedTarget;
        }

        return (source, destination);
    }

    /// <summary>Bounds a mandatory product or sum store over its actual pre-rounding image.</summary>
    /// <param name="value">Finite exact-real result interval, including every earlier independent rounding error.</param>
    /// <returns>A valid nearest-even Float32 rounding radius under gradual underflow.</returns>
    /// <exception cref="NotSupportedException">Finite Float32 storage is not proved.</exception>
    private static double Rounding(B value)
    {
        var error = Float32RoundingBound.MaximumError(value.Low, value.High);
        if (!double.IsFinite(error))
        {
            throw new NotSupportedException("A weighted quaternion store is not finite.");
        }

        return error;
    }

    /// <summary>Proves structural zero, copying or negation when both actual operands are stored Float32 values.</summary>
    /// <param name="first">Stored component or weight image.</param>
    /// <param name="second">Stored component or weight image.</param>
    /// <returns>Whether every product is exact under the retained gradual-underflow profile, including optional fusion.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact singleton zero or signed-unit operands establish copying and negation; approximate matching would omit real multiplication error.")]
    private static bool ExactStoredProduct(B first, B second)
    {
        return IsZero(first) || IsZero(second) ||
               (first.Low.Equals(first.High) && Math.Abs(first.Low).Equals(1d)) ||
               (second.Low.Equals(second.High) && Math.Abs(second.Low).Equals(1d));
    }

    /// <summary>Identifies an exact numeric zero operand without dropping a small or merely zero-containing value.</summary>
    /// <param name="value">An independently qualified stored operand image.</param>
    /// <returns>Whether both endpoints are exactly zero, with either sign.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exact numeric zero is an additive or multiplicative identity; a tolerance would discard actual interpolation contributions.")]
    private static bool IsZero(B value)
    {
        return value.Low.Equals(0d) && value.High.Equals(0d);
    }

    /// <summary>Intersects a proved bracketed fraction or complement image with its known unit domain.</summary>
    /// <param name="value">An outward enclosure already known to contain only admitted values in zero through one.</param>
    /// <returns>The narrowed finite interval.</returns>
    private static B UnitDomain(B value)
    {
        return B.FromBounds(Math.Max(0, value.Low), Math.Min(1, value.High));
    }

    /// <summary>Copies retained Float32 quaternion lanes without normalizing or changing their stored values.</summary>
    /// <param name="value">Finite XYZW quaternion.</param>
    /// <returns>Four exact component intervals.</returns>
    private static B[] Values(Quaternion value)
    {
        return [B.Exact(value.X), B.Exact(value.Y), B.Exact(value.Z), B.Exact(value.W)];
    }

    /// <summary>Checks retained quaternion inputs before dot, sign or weighted-branch selection.</summary>
    /// <param name="value">Quaternion whose four stored lanes must be finite.</param>
    /// <returns>Whether every component is finite.</returns>
    private static bool Finite(Quaternion value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
    }
}
