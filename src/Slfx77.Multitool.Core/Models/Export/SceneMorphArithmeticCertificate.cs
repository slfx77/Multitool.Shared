// SPDX-License-Identifier: 0BSD

using System.Numerics;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses generated normal-correction morph arithmetic without choosing source-engine normal semantics.</summary>
/// <remarks>
///     The destination profile uses nearest-even binary32 operations, arbitrary dot association, fused
///     subsets and optional input/output subnormal flushing. It excludes approximate arithmetic, nonfinite
///     intermediates and final normal normalization. All input ranges must already enclose actual stored values.
/// </remarks>
public static class SceneMorphArithmeticCertificate
{
    private const double MinimumNormal = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Encloses a base normal plus nine row-major weighted basis deltas n[i] * axis(j).</summary>
    /// <param name="baseNormal">The exact finite Float32 normal actually written to the primitive.</param>
    /// <param name="weights">Nine complete finite ranges of the stored destination morph weights.</param>
    /// <param name="cancellationToken">Cancels before validation, each output axis and publication.</param>
    /// <returns>Three immutable intervals containing the completed, unnormalized binary32 normal.</returns>
    /// <exception cref="ArgumentNullException">The weight list is null.</exception>
    /// <exception cref="ArgumentException">There are not exactly nine weight ranges.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An input is nonfinite, unordered or outside Float32 range.</exception>
    /// <exception cref="NotSupportedException">Finite destination arithmetic cannot be established.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    /// <remarks>
    ///     For each axis, six deltas are exact zero. Their products remain zero for all finite weights.
    ///     Adding zero can only copy or flush a partial sum: it cannot introduce another rounding error. The
    ///     existing four-product dot proof already admits optional flushing around every retained addition and
    ///     the final result, so deleting those six additions preserves its enclosure, including fused subsets.
    /// </remarks>
    public static IReadOnlyList<B> EncloseNineLaneNormal(Vector3 baseNormal, IReadOnlyList<B> weights,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(weights);
        cancellationToken.ThrowIfCancellationRequested();
        if (weights.Count != 9)
        {
            throw new ArgumentException("Normal correction requires exactly nine weights.", nameof(weights));
        }

        for (var axis = 0; axis < 3; axis++)
        {
            RequireStored(B.Exact(baseNormal[axis]), nameof(baseNormal));
        }

        for (var lane = 0; lane < weights.Count; lane++)
        {
            RequireStored(weights[lane], nameof(weights));
        }

        var result = new B[3];
        Span<Scalar> left = stackalloc Scalar[4];
        Span<Scalar> right = stackalloc Scalar[4];
        for (var axis = 0; axis < result.Length; axis++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            left[0] = Scalar.Constant(baseNormal[axis]);
            right[0] = Scalar.Constant(1);
            var reference = B.Exact(baseNormal[axis]);
            for (var input = 0; input < 3; input++)
            {
                left[input + 1] = Scalar.Constant(baseNormal[input]);
                right[input + 1] = new Scalar(weights[input * 3 + axis], B.Exact(0), B.Exact(0), 0);
                reference += B.Exact(baseNormal[input]) * weights[input * 3 + axis];
            }

            var error = SceneHierarchyDotArithmetic.Enclose(left, right);
            if (!double.IsFinite(error))
            {
                throw new NotSupportedException("Normal morph arithmetic has no finite enclosure.");
            }

            result[axis] = Store(reference + B.Around(0, error));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Array.AsReadOnly(result);
    }

    /// <summary>Encloses a generated linear weight on one stored-key interval under destination binary32 arithmetic.</summary>
    /// <param name="firstWeight">Finite stored weight at the first key, including negative values.</param>
    /// <param name="lastWeight">Finite stored weight at the last key.</param>
    /// <param name="firstKey">First finite stored key second.</param>
    /// <param name="lastKey">Strictly later stored key second.</param>
    /// <param name="first">Inclusive finite playback-window start on this interval.</param>
    /// <param name="last">Inclusive finite playback-window end on this interval.</param>
    /// <param name="cancellationToken">Cancels before arithmetic and publication.</param>
    /// <returns>The stored weight image, retaining weighted-sum and difference-form interpolation alternatives.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Weights, times or the interval domain are invalid.</exception>
    /// <exception cref="NotSupportedException">A flushed divisor can be zero or an intermediate can overflow.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    /// <remarks>
    ///     The caller owns key selection, held endpoints and track clocks. No clamp to positive weights or
    ///     [0,1] is imposed. Optional intermediate stores include fused subsets. Mandatory stores reuse the existing
    ///     monotone Float32 endpoint operation; input/output flushing additionally admits zero for subnormal ranges.
    /// </remarks>
    public static B EncloseLinearWeight(float firstWeight, float lastWeight, float firstKey, float lastKey,
        float first, float last, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequireStored(B.Exact(firstWeight), nameof(firstWeight));
        RequireStored(B.Exact(lastWeight), nameof(lastWeight));
        if (!float.IsFinite(firstKey) || !float.IsFinite(lastKey) || firstKey >= lastKey ||
            !float.IsFinite(first) || !float.IsFinite(last) || first > last || first < firstKey || last > lastKey)
        {
            throw new ArgumentOutOfRangeException(nameof(first),
                "A linear weight requires a finite bracketed time window.");
        }

        var numerator = Store(Flush(B.FromBounds(first, last)) - Flush(B.Exact(firstKey)));
        var denominator = Store(Flush(B.Exact(lastKey)) - Flush(B.Exact(firstKey)));
        if (denominator.Low <= 0)
        {
            throw new NotSupportedException("The generated morph time divisor can flush to zero.");
        }

        var amount = Store(Flush(numerator) / Flush(denominator));
        var a = Flush(B.Exact(firstWeight));
        var b = Flush(B.Exact(lastWeight));
        var complement = Optional(B.Exact(1) - Flush(amount));
        var weighted = Store(Flush(Optional(Flush(complement) * a)) + Flush(Optional(Flush(amount) * b)));
        var difference = Optional(b - a);
        var delta = Optional(Flush(difference) * Flush(amount));
        var additive = Store(a + Flush(delta));
        weighted = ContractWeightedImage(weighted, amount, firstWeight, lastWeight);
        cancellationToken.ThrowIfCancellationRequested();
        return Hull(weighted, additive);
    }

    /// <summary>Retains the shared stored fraction inside an already admitted weighted interpolation.</summary>
    /// <param name="original">The unchanged weighted execution image after its complete finite-domain checks.</param>
    /// <param name="amount">The actual stored fraction, including time arithmetic and optional flushing.</param>
    /// <param name="first">The exact first stored control.</param>
    /// <param name="last">The exact last stored control.</param>
    /// <returns>The original image intersected with a correlated reference, or the original if the optional proof fails.</returns>
    /// <remarks>
    ///     The identity (1-t)*a+t*b = a+t*(b-a) uses the same actual stored t, not an ideal clock.
    ///     Complement subtraction, both products, the final sum and every operand keep their binary32 and DAZ/FTZ
    ///     allowances. Symmetric errors include zero for fused-away stores. The generic product/reduction helpers
    ///     admit unrounded intermediates; stored-operand dot shortcuts would not apply to a fused complement.
    ///     This fixed-size refinement neither changes the additive alternative nor introduces new domain refusals.
    /// </remarks>
    private static B ContractWeightedImage(B original, B amount, float first, float last)
    {
        try
        {
            var fraction = new Scalar(amount, B.Exact(0), B.Exact(0), 0);
            // Subtraction can flush its amount input independently of the other use of the stored fraction.
            var complement = Scalar.Constant(1).Subtract(fraction.Round(0, MinimumNormal))
                .Round(Scalar.Float32RoundingUnit, MinimumNormal);
            var left = SceneSkinPositionArithmetic.MultiplyFloat(complement, Scalar.Constant(first));
            var right = SceneSkinPositionArithmetic.MultiplyFloat(fraction, Scalar.Constant(last));
            var magnitude = SceneSkinPositionArithmetic.Sum(SceneSkinPositionArithmetic.Magnitude(left),
                SceneSkinPositionArithmetic.Magnitude(right));
            var sum = SceneSkinPositionArithmetic.FinishFloatSum(left.Add(right), magnitude, 2);
            var change = SceneSkinPositionArithmetic.SignedWeightChange(first, last);
            var reference = B.Exact(first) + amount * change;
            var refined = reference + B.Around(0, sum.Error);
            var low = Math.Max(original.Low, refined.Low);
            var high = Math.Min(original.High, refined.High);
            return double.IsFinite(low) && double.IsFinite(high) && low <= high
                ? B.FromBounds(low, high)
                : original;
        }
        catch (NotSupportedException)
        {
            // Optional widening may exceed the helper's domain even though the original image was admitted.
            return original;
        }
    }

    /// <summary>Rejects a purported stored-value range outside the finite binary32 domain.</summary>
    /// <param name="value">Already enclosed actual stored values.</param>
    /// <param name="name">Invalid-argument identity.</param>
    /// <exception cref="ArgumentOutOfRangeException">The endpoints are invalid or exceed finite Float32 values.</exception>
    private static void RequireStored(B value, string name)
    {
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
            value.Low < -float.MaxValue || value.High > float.MaxValue)
        {
            throw new ArgumentOutOfRangeException(name, "Stored morph operands must have finite Float32 ranges.");
        }
    }

    /// <summary>Includes optional DAZ/FTZ without broadening ranges whose values are all normal.</summary>
    /// <param name="value">A finite input or output image.</param>
    /// <returns>The image with possible subnormal zeros included.</returns>
    private static B Flush(B value)
    {
        return value.Low < MinimumNormal && value.High > -MinimumNormal
            ? B.FromBounds(Math.Min(0, value.Low), Math.Max(0, value.High))
            : value;
    }

    /// <summary>Includes an intermediate's rounded and fused-away-store alternatives.</summary>
    /// <param name="value">The real intermediate image.</param>
    /// <returns>Both finite execution alternatives.</returns>
    private static B Optional(B value)
    {
        return Hull(value, Store(value));
    }

    /// <summary>Reuses monotone binary32 storage and includes optional output subnormal flushing.</summary>
    /// <param name="value">The complete pre-store image.</param>
    /// <returns>All stored values in the declared profile.</returns>
    /// <exception cref="NotSupportedException">A finite Float32 result cannot be proved.</exception>
    private static B Store(B value)
    {
        return Flush(SceneTrsQuaternionImages.Store(value));
    }

    /// <summary>Combines independently valid execution alternatives without changing their endpoints.</summary>
    /// <param name="first">One image.</param>
    /// <param name="last">Another image.</param>
    /// <returns>The closed union hull.</returns>
    private static B Hull(B first, B last)
    {
        return B.FromBounds(Math.Min(first.Low, last.Low), Math.Max(first.High, last.High));
    }
}
