// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains shared native blend weights when refining already admitted source value ranges.</summary>
/// <remarks>
///     The original source graph and Float32 stores must be admitted before using this optional contraction.
///     The weights are actual rounded source values, not ideal clock fractions. Only the final weighted sum is
///     rewritten as an exact-real reference; every original complement, product and ordered sum keeps its own
///     arithmetic allowance. No controls, source execution or domain-grid metadata are changed. Each call takes
///     constant time and space and retains the original range when the additional proof is unavailable.
/// </remarks>
internal static class SceneGranny2BlendImages
{
    /// <summary>Bounds a two-control native weighted sum while preserving its shared rounded fraction.</summary>
    /// <param name="original">The admitted pre-store source result and its unchanged discrete grid.</param>
    /// <param name="amount">The actual rounded fraction after the original subtraction and division.</param>
    /// <param name="first">The exact first stored control lane.</param>
    /// <param name="last">The exact second stored control lane.</param>
    /// <param name="precision">The qualified source operation precision.</param>
    /// <returns>A no-wider pre-store range with the original grid, or the original on optional proof failure.</returns>
    internal static Domain Linear(Domain original, Domain amount, float first, float last,
        SceneGranny2Precision precision)
    {
        try
        {
            var weight = ExactImage(amount.Range);
            var inverse = Round(Node.Constant(1).Subtract(weight), precision);
            var left = Round(inverse.Multiply(Node.Constant(first)), precision);
            var right = Round(weight.Multiply(Node.Constant(last)), precision);
            var sum = Round(left.Add(right), precision);
            var reference = Bound.Exact(first) + amount.Range * Difference(last, first);
            return Intersect(original, reference, sum.Error);
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }

    /// <summary>Bounds the ordered three-control blend without losing cancellation between its two shared weights.</summary>
    /// <param name="original">The admitted pre-store source result and its unchanged discrete grid.</param>
    /// <param name="mix">The actual stored source mix, after its original arithmetic and Float32 spill.</param>
    /// <param name="final">The actual retained source final weight, including the original division and product.</param>
    /// <param name="first">The exact first stored control lane.</param>
    /// <param name="middle">The exact second stored control lane.</param>
    /// <param name="last">The exact third stored control lane.</param>
    /// <param name="precision">The qualified source operation precision.</param>
    /// <returns>A no-wider pre-store range with the original grid, or the original on optional proof failure.</returns>
    internal static Domain Quadratic(Domain original, Domain mix, Domain final, float first, float middle, float last,
        SceneGranny2Precision precision)
    {
        try
        {
            var mixedWeight = ExactImage(mix.Range);
            var finalWeight = ExactImage(final.Range);
            var firstWeight = Round(Node.Constant(1).Subtract(mixedWeight), precision);
            var secondWeight = Round(mixedWeight.Subtract(finalWeight), precision);
            var firstProduct = Round(firstWeight.Multiply(Node.Constant(first)), precision);
            var secondProduct = Round(secondWeight.Multiply(Node.Constant(middle)), precision);
            var lastProduct = Round(finalWeight.Multiply(Node.Constant(last)), precision);
            var firstSum = Round(firstProduct.Add(secondProduct), precision);
            var sum = Round(firstSum.Add(lastProduct), precision);
            // (1-m)*A + (m-f)*B + f*C = A + m*(B-A) + f*(C-B).
            // The weight ranges may be independent here; this identity holds at every actual pair.
            var reference = Bound.Exact(first) + mix.Range * Difference(middle, first) +
                            final.Range * Difference(last, middle);
            return Intersect(original, reference, sum.Error);
        }
        catch (NotSupportedException)
        {
            return original;
        }
    }


    /// <summary>Refines an admitted PC24 pose by complete shared-complement cells and native tuple evaluation.</summary>
    /// <param name="mix">The actual stored quadratic mix interval.</param>
    /// <param name="final">The original retained final-weight interval, with its unchanged grid.</param>
    /// <param name="controls">Three gathered XYZW controls; the first two must have identical bits.</param>
    /// <param name="source">The original contribution mode, rest rotation and sampling precision.</param>
    /// <param name="sampledDomain">Four already proved sampler ranges; impossible tuple outputs are discarded exactly.</param>
    /// <param name="original">Four already admitted final pose ranges; publication is atomic.</param>
    /// <param name="attemptedTuples">True once native tuple evaluation begins, even if optional refinement later refuses.</param>
    /// <param name="token">Cancels each complete cell and tuple before final publication.</param>
    /// <returns>True only after the entire optional domain fits one aggregate 256-tuple allowance.</returns>
    /// <remarks>
    ///     Each cell conditions all four lanes on the same exact RN(1-mix). Original products, ordered sums,
    ///     stores, sampler normalization and pose finalization are evaluated unchanged. The final weight may
    ///     remain independent: this enlarges the domain and cannot exclude a source execution. Unsupported
    ///     domains, over-budget unions and inconsistent intersections leave the original evidence unchanged.
    ///     Once tuple evaluation starts, a caller must retain the original pose on refusal rather than spend
    ///     another enumeration allowance in a fallback. Preflight-only refusal leaves that fallback available.
    ///     Work is O(C+K), C and the aggregate K each at most 256; scratch is constant and nothing is cached.
    /// </remarks>
    internal static bool TryContractQuaternionPose(Domain mix, Domain final, ReadOnlySpan<float> controls,
        SceneGranny2SrtCurve source, ReadOnlySpan<Bound> sampledDomain, Span<Bound> original,
        out bool attemptedTuples, CancellationToken token)
    {
        attemptedTuples = false;
        token.ThrowIfCancellationRequested();
        if (controls.Length != 12 || sampledDomain.Length != 4 || original.Length != 4)
        {
            throw new ArgumentException("A quadratic quaternion requires twelve controls and four pose lanes.");
        }

        if (source.SamplingPrecision != SceneGranny2Precision.Pc24 || !AdmittedComplementMix(mix.Range))
        {
            return false;
        }

        for (var lane = 0; lane < 4; lane++)
        {
            if (BitConverter.SingleToInt32Bits(controls[lane]) != BitConverter.SingleToInt32Bits(controls[4 + lane]) ||
                !double.IsFinite(original[lane].Low) || !double.IsFinite(original[lane].High) ||
                original[lane].Low > original[lane].High || !double.IsFinite(sampledDomain[lane].Low) ||
                !double.IsFinite(sampledDomain[lane].High) || sampledDomain[lane].Low > sampledDomain[lane].High)
            {
                return false;
            }
        }

        Span<Bound> raw = stackalloc Bound[4];
        Span<Bound> image = stackalloc Bound[4];
        Span<Bound> result = stackalloc Bound[4];
        Span<uint> starts = stackalloc uint[4];
        Span<int> counts = stackalloc int[4];
        Span<double> point = stackalloc double[4];
        var used = 0;
        var included = 0;
        try
        {
            var ranges = new SceneGranny2DomainArithmetic(SceneGranny2Precision.Pc24, true);
            var complementRange = ranges.Subtract(Domain.Exact(1), mix).Range;
            if (!SceneStoredFloatDomain.TryCreate(complementRange, SceneStoredQuaternionDomain.MaximumTuples,
                    false, out var firstComplement, out var cells))
            {
                return false;
            }

            var native = new SceneGrannyCurveArithmetic(true);
            // Complete the aggregate admission before running any native normalization tuple.
            // A refused union therefore does not spend a partial tuple allowance before the old fallback.
            for (var pass = 0; pass < 2; pass++)
            {
                used = 0;
                for (var cellIndex = 0; cellIndex < cells; cellIndex++)
                {
                    token.ThrowIfCancellationRequested();
                    var complement = SceneStoredFloatDomain.FromOrdered(firstComplement + (uint)cellIndex);
                    if (!TryComplementCell(mix.Range, complement, out var cell))
                    {
                        continue;
                    }

                    var second = ranges.Subtract(Domain.FromStoredRange(cell), final);
                    for (var lane = 0; lane < 4; lane++)
                    {
                        var left = ranges.Multiply(Domain.Exact(complement), Domain.Exact(controls[lane]));
                        var middle = ranges.Multiply(second, Domain.Exact(controls[4 + lane]));
                        var right = ranges.Multiply(final, Domain.Exact(controls[8 + lane]));
                        var blended = ranges.Add(ranges.Add(left, middle), right);
                        if (lane < 3)
                        {
                            raw[lane] = SceneGranny2DomainArithmetic.Store(blended).Range;
                        }
                        else
                        {
                            // PC24 normal registers are already Float32 values; W is not given a new store.
                            const double minimumNormal = 1.1754943508222875e-38;
                            if (!((blended.Low == 0 && blended.High == 0) ||
                                  (blended.Low >= minimumNormal && blended.High <= float.MaxValue) ||
                                  (blended.High <= -minimumNormal && blended.Low >= -float.MaxValue)) ||
                                !SceneHierarchyFloatImages.TryStoredRange(blended.Range, out var firstW, out var lastW))
                            {
                                return false;
                            }

                            raw[lane] = Bound.FromBounds(firstW, lastW);
                        }
                    }

                    if (!SceneStoredQuaternionDomain.TryCreate(raw, starts, counts, out var tuples) ||
                        tuples > SceneStoredQuaternionDomain.MaximumTuples - used)
                    {
                        return false;
                    }

                    if (pass == 0)
                    {
                        used += tuples;
                        continue;
                    }

                    for (var tuple = 0; tuple < tuples; tuple++)
                    {
                        token.ThrowIfCancellationRequested();
                        var ordinal = tuple;
                        for (var lane = 0; lane < 4; lane++)
                        {
                            point[lane] =
                                SceneStoredQuaternionDomain.FromOrdered(starts[lane] + (uint)(ordinal % counts[lane]));
                            ordinal /= counts[lane];
                        }

                        attemptedTuples = true;
                        var sampled = SceneGranny2QuaternionSampler.Normalize(point, native);
                        // Every actual sample lies in the already admitted box. Keeping only those exact
                        // tuple outputs makes this a subset of the old pose enumerator, even when it fits.
                        point[0] = sampled.X;
                        point[1] = sampled.Y;
                        point[2] = sampled.Z;
                        point[3] = sampled.W;
                        var admitted = true;
                        for (var lane = 0; lane < 4; lane++)
                        {
                            admitted &= point[lane] >= sampledDomain[lane].Low &&
                                        point[lane] <= sampledDomain[lane].High;
                        }

                        if (!admitted)
                        {
                            continue;
                        }

                        var accumulated = SceneGranny2PoseMath.AccumulateSingleRotation(sampled,
                            source.BindFrame.Rotation,
                            source.QuaternionMode, source.SamplingPrecision, token);
                        var finalized = SceneGranny2PoseMath.NormalizeAccumulatedRotation(accumulated,
                            source.SamplingPrecision, token);
                        point[0] = finalized.X;
                        point[1] = finalized.Y;
                        point[2] = finalized.Z;
                        point[3] = finalized.W;
                        for (var lane = 0; lane < 4; lane++)
                        {
                            if (!double.IsFinite(point[lane]))
                            {
                                return false;
                            }

                            image[lane] = included == 0
                                ? Bound.Exact(point[lane])
                                : Bound.FromBounds(Math.Min(image[lane].Low, point[lane]),
                                    Math.Max(image[lane].High, point[lane]));
                        }

                        included++;
                    }

                    used += tuples;
                }
            }

            if (included == 0)
            {
                return false;
            }

            for (var lane = 0; lane < 4; lane++)
            {
                var low = Math.Max(original[lane].Low, image[lane].Low);
                var high = Math.Min(original[lane].High, image[lane].High);
                if (low > high)
                {
                    return false;
                }

                result[lane] = Bound.FromBounds(low, high);
            }

            token.ThrowIfCancellationRequested();
            result.CopyTo(original);
            return true;
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }

    /// <summary>Returns the complete stored-mix preimage of one normal PC24 complement, including even ties.</summary>
    /// <param name="mix">Stored finite endpoints within [2^-24, 1/2].</param>
    /// <param name="complement">One exact Float32 complement in [1/2, 1).</param>
    /// <param name="cell">The exact stored endpoints of the intersection, only on success.</param>
    /// <returns>False for an empty or unsupported cell.</returns>
    /// <remarks>
    ///     On this gate 1-mix is exactly representable in binary64. Adjacent complement midpoints and their
    ///     inverse images are exact binary64 dyadics. Inward Float32 endpoints and odd-tie exclusion therefore
    ///     describe every stored mix in the cell without enumerating clocks or assuming a continuous source.
    /// </remarks>
    internal static bool TryComplementCell(Bound mix, float complement, out Bound cell)
    {
        cell = default;
        if (!AdmittedComplementMix(mix) || !(complement >= .5f && complement < 1f))
        {
            return false;
        }

        var lower = 1d - ((double)complement + MathF.BitIncrement(complement)) * .5;
        var upper = 1d - ((double)MathF.BitDecrement(complement) + complement) * .5;
        var low = (float)Math.Max(mix.Low, lower);
        var high = (float)Math.Min(mix.High, upper);
        if ((double)low < Math.Max(mix.Low, lower))
        {
            low = MathF.BitIncrement(low);
        }

        if ((double)high > Math.Min(mix.High, upper))
        {
            high = MathF.BitDecrement(high);
        }

        var odd = (BitConverter.SingleToUInt32Bits(complement) & 1) != 0;
        if (odd && (double)low == lower)
        {
            low = MathF.BitIncrement(low);
        }

        if (odd && (double)high == upper)
        {
            high = MathF.BitDecrement(high);
        }

        if (low > high)
        {
            return false;
        }

        cell = Bound.FromBounds(low, high);
        return true;
    }

    /// <summary>Admits the bounded exact-subtraction region without rounding stored mix endpoints.</summary>
    private static bool AdmittedComplementMix(Bound mix)
    {
        return double.IsFinite(mix.Low) && double.IsFinite(mix.High) &&
               mix.Low >= 5.9604644775390625e-8 && mix.High <= .5 && mix.Low <= mix.High &&
               ((double)(float)mix.Low).Equals(mix.Low) && ((double)(float)mix.High).Equals(mix.High);
    }

    /// <summary>Encloses an exact-real difference of retained controls without an intervening Float32 subtraction.</summary>
    /// <param name="first">The exact stored minuend.</param>
    /// <param name="second">The exact stored subtrahend.</param>
    /// <returns>An outward difference, preserving exact zero for identical encodings.</returns>
    private static Bound Difference(float first, float second)
    {
        return BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(second)
            ? Bound.Exact(0)
            : Bound.Exact(first) - Bound.Exact(second);
    }
}
