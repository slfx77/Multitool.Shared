// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2BoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses successful Granny 2 unit-weight local-pose sampling and finalization on stable selector windows.</summary>
/// <remarks>Endpoints are already stored Float32 source times. The ranges include source arithmetic and memory stores,
/// but do not prove complete interior definedness, interpolation error, clocks, matrices, hierarchy or skinning.
/// In particular, rejected PC24 subnormal intermediates are not certified by finite endpoint arithmetic.
/// Original source curves, binding decisions and raw controls are never replaced.</remarks>
public static class SceneGranny2SrtBounds
{
    /// <summary>Encloses every successful finite sampled frame over one unchanged selector in each present source domain.</summary>
    /// <param name="source">The unchanged source track, including prepared quaternion mode and both precisions.</param>
    /// <param name="startSeconds">Finite inclusive stored Float32 source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="cancellationToken">Cancels curve traversal, pose stages and publication.</param>
    /// <returns>Sixteen immutable stored-component ranges with the exact source flags and sampling precision.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite, reversed or outside a present source domain.</exception>
    /// <exception cref="NotSupportedException">A selector changes, or a normalization divisor cannot be proved positive.</exception>
    /// <exception cref="ArithmeticException">Required endpoint arithmetic or output storage is invalid.</exception>
    /// <exception cref="OperationCanceledException">No partial frame is published.</exception>
    /// <remarks>Costs O(log(P) + log(Q) + log(S)) time and constant space for the present control counts.
    /// A present empty track supplies identities and still performs contribution and pose finalization; it never
    /// substitutes the bind frame. Singleton windows use the same interval graph as larger windows.</remarks>
    public static SceneGranny2FrameBounds Enclose(SceneGranny2SrtCurve source, float startSeconds, float stopSeconds,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (!float.IsFinite(startSeconds)) throw new ArgumentOutOfRangeException(nameof(startSeconds));
        if (!float.IsFinite(stopSeconds) || stopSeconds < startSeconds) throw new ArgumentOutOfRangeException(nameof(stopSeconds));
        var lanes = new Bound[16];
        lanes[6] = lanes[7] = lanes[11] = lanes[15] = Bound.Exact(1);
        if (source.Translation is { } translation)
            SceneGranny2CurveBounds.EncloseNumeric(translation, startSeconds, stopSeconds, source.SamplingPrecision,
                lanes.AsSpan(0, 3), cancellationToken);
        if (source.Rotation is { } rotation)
            SceneGranny2CurveBounds.EncloseQuaternion(rotation, startSeconds, stopSeconds, source.SamplingPrecision,
                lanes.AsSpan(3, 4), cancellationToken);
        for (var row = 0; row < source.ScaleRows.Count; row++)
            SceneGranny2CurveBounds.EncloseNumeric(source.ScaleRows[row], startSeconds, stopSeconds, source.SamplingPrecision,
                lanes.AsSpan(7 + row * 3, 3), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var arithmetic = new SceneGranny2BoundArithmetic(source.SamplingPrecision);
        var orientation = lanes.AsSpan(3, 4);
        // An exact sign change leaves each rounded square unchanged. Keep that correlation when a
        // rest-relative dot crosses zero; the union of +q and -q need not imply an attainable zero norm.
        var norm = Norm(orientation, arithmetic);
        Accumulate(orientation, source.BindFrame.Rotation, source.QuaternionMode, arithmetic);
        var factor = NormalizationFactor(norm, arithmetic);
        for (var lane = 0; lane < orientation.Length; lane++)
            orientation[lane] = Store(arithmetic.Multiply(factor, orientation[lane]));
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneGranny2FrameBounds(lanes, source.Components, source.SamplingPrecision);
    }

    /// <summary>Accumulates the ordered z, y, x, w squared norm before the finalizer's explicit Float32 branch store.</summary>
    private static Bound Norm(ReadOnlySpan<Bound> rotation, SceneGranny2BoundArithmetic arithmetic)
    {
        var norm = arithmetic.Add(arithmetic.Square(rotation[2]), arithmetic.Square(rotation[1]));
        norm = arithmetic.Add(norm, arithmetic.Square(rotation[0]));
        return arithmetic.Add(norm, arithmetic.Square(rotation[3]));
    }

    /// <summary>Retains the fixed contribution sign or unions both strict-negative rest-relative outcomes.</summary>
    private static void Accumulate(Span<Bound> rotation, Quaternion rest, SceneGranny2QuaternionMode mode,
        SceneGranny2BoundArithmetic arithmetic)
    {
        var negate = mode == SceneGranny2QuaternionMode.Negate;
        var uncertain = false;
        if (mode == SceneGranny2QuaternionMode.RestRelative)
        {
            var dot = arithmetic.Add(arithmetic.Multiply(Bound.Exact(rest.W), rotation[3]),
                arithmetic.Multiply(Bound.Exact(rest.Z), rotation[2]));
            dot = arithmetic.Add(dot, arithmetic.Multiply(Bound.Exact(rest.Y), rotation[1]));
            dot = arithmetic.Add(dot, arithmetic.Multiply(Bound.Exact(rest.X), rotation[0]));
            negate = dot.High < 0;
            uncertain = dot.Low < 0 && dot.High >= 0;
        }
        if (!negate && !uncertain) return;
        for (var lane = 0; lane < rotation.Length; lane++)
            rotation[lane] = uncertain ? Union(rotation[lane], Negate(rotation[lane])) : Negate(rotation[lane]);
    }

    /// <summary>Unions eligible native polynomial and retained-norm reciprocal-root factors without requiring a finite norm store.</summary>
    /// <exception cref="NotSupportedException">The retained norm cannot be proved strictly positive.</exception>
    private static Bound NormalizationFactor(Bound norm, SceneGranny2BoundArithmetic arithmetic)
    {
        if (!(norm.Low > 0))
            throw new NotSupportedException("Granny 2 pose enclosure cannot prove a positive accumulated quaternion norm.");
        // Unlike component stores, this branch-only store intentionally permits +infinity. The native
        // reciprocal-root branch still uses the finite pre-store norm and may return a finite quaternion.
        var storedLow = (float)norm.Low;
        var storedHigh = (float)norm.High;
        var polynomial = storedHigh >= .9f && storedLow <= 1.1f;
        var reciprocal = storedLow < .9f || storedHigh > 1.1f;
        var factor = default(Bound);
        if (polynomial)
        {
            var selected = Bound.FromBounds(Math.Max(storedLow, .9f), Math.Min(storedHigh, 1.1f));
            var residual = arithmetic.Subtract(Bound.Exact(3), selected);
            var squared = arithmetic.Square(residual);
            var weighted = arithmetic.Multiply(squared, selected);
            factor = arithmetic.Multiply(arithmetic.Multiply(arithmetic.Subtract(Bound.Exact(12), weighted), residual),
                Bound.Exact(.0625));
        }
        if (reciprocal)
        {
            var alternative = arithmetic.Divide(Bound.Exact(1), arithmetic.SquareRoot(norm));
            factor = polynomial ? Union(factor, alternative) : alternative;
        }
        return factor;
    }
}
