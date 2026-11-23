// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Preserves native pose-finalization correlation over a complete small stored quaternion domain.</summary>
/// <remarks>
///     Original curve, sign and finite-domain admission must finish first. This optional source-only
///     refinement runs the existing native finalizer for every stored input combination, not selected times.
///     It takes O(K) work for K at most 256, constant stack space and no retained allocation. Wider domains,
///     unsupported tuples and inconsistent images retain the original result without changing export admission.
/// </remarks>
internal static class SceneGranny2RotationImages
{
    /// <summary>Atomically contracts four admitted rotation lanes with their complete native finalization image.</summary>
    /// <param name="raw">Four stored XYZW curve-output ranges before contribution and pose finalization.</param>
    /// <param name="source">Unchanged bind rotation, contribution mode and sampling precision.</param>
    /// <param name="original">Four admitted final rotation lanes; unchanged unless the complete image succeeds.</param>
    /// <param name="token">Cancels before admission, each tuple and publication.</param>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The result does not have four lanes.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the original result unchanged.</exception>
    internal static void TryContract(ReadOnlySpan<Bound> raw, SceneGranny2SrtCurve source,
        Span<Bound> original, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (original.Length != 4)
        {
            throw new ArgumentException("A rotation requires four lanes.", nameof(original));
        }

        var varying = false;
        foreach (var prior in original)
        {
            if (!double.IsFinite(prior.Low) || !double.IsFinite(prior.High) || prior.Low > prior.High)
            {
                return;
            }

            varying |= prior.Low < prior.High;
        }

        if (!varying)
        {
            return;
        }

        Span<uint> starts = stackalloc uint[4];
        Span<int> counts = stackalloc int[4];
        if (!SceneStoredQuaternionDomain.TryCreate(raw, starts, counts, out var tuples))
        {
            return;
        }

        Span<float> point = stackalloc float[4];
        Span<Bound> image = stackalloc Bound[4];
        try
        {
            for (var tuple = 0; tuple < tuples; tuple++)
            {
                token.ThrowIfCancellationRequested();
                var remaining = tuple;
                for (var lane = 0; lane < point.Length; lane++)
                {
                    var digit = (uint)(remaining % counts[lane]);
                    remaining /= counts[lane];
                    point[lane] = SceneStoredQuaternionDomain.FromOrdered(starts[lane] + digit);
                }

                var sample = new Quaternion(point[0], point[1], point[2], point[3]);
                var accumulated = SceneGranny2PoseMath.AccumulateSingleRotation(sample, source.BindFrame.Rotation,
                    source.QuaternionMode, source.SamplingPrecision, token);
                var finalized = SceneGranny2PoseMath.NormalizeAccumulatedRotation(accumulated,
                    source.SamplingPrecision, token);
                point[0] = finalized.X;
                point[1] = finalized.Y;
                point[2] = finalized.Z;
                point[3] = finalized.W;
                for (var lane = 0; lane < image.Length; lane++)
                {
                    if (!float.IsFinite(point[lane]))
                    {
                        return;
                    }

                    image[lane] = tuple == 0
                        ? Bound.Exact(point[lane])
                        : Bound.FromBounds(
                            Math.Min(image[lane].Low, point[lane]), Math.Max(image[lane].High, point[lane]));
                }
            }
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return;
        }

        for (var lane = 0; lane < image.Length; lane++)
        {
            var prior = original[lane];
            var low = image[lane].Low > prior.Low ? image[lane].Low : prior.Low;
            var high = image[lane].High < prior.High ? image[lane].High : prior.High;
            if (low > high)
            {
                return;
            }

            image[lane] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        image.CopyTo(original);
    }
}
