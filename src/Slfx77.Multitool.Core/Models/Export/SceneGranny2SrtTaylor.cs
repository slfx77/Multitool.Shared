// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains smooth reference derivatives and separate native rounding for an admitted Granny 2 local pose.</summary>
/// <remarks>
///     The parameter is stored source seconds, not output time or a fitted clock. Original source definedness
///     must already be proved. A fixed contribution sign and one normalization branch are required over the entire
///     window; ambiguous branches retain the existing range proof. No source curve, quaternion amplitude or dispatch
///     flag is changed. Each invocation takes logarithmic selector lookup plus O(K) factor refinement for K at most
///     256 complete stored norms, with O(1) arithmetic scratch space and no persistent factor cache.
/// </remarks>
internal static class SceneGranny2SrtTaylor
{
    /// <summary>Encloses the exact-reference local pose and all native arithmetic errors on one admitted source window.</summary>
    /// <param name="source">The unchanged native track and prepared contribution policy.</param>
    /// <param name="start">Inclusive finite stored source time.</param>
    /// <param name="stop">Inclusive stored end time.</param>
    /// <param name="rotationSigns">The original admitted whole-window contribution sign; a union is unsupported.</param>
    /// <param name="destination">At least sixteen lanes, published together as translation, quaternion and scale/shear.</param>
    /// <param name="token">Cancels curve evaluation, finalization and publication.</param>
    /// <exception cref="ArgumentException">The destination has too few lanes.</exception>
    /// <exception cref="NotSupportedException">The optional smooth branch or finite runtime error cannot be proved.</exception>
    /// <remarks>
    ///     Call only after SceneGranny2SrtBounds has completed its original definedness proof. This helper never
    ///     calls that owner, so it can also refine the owner's completed ranges without recursive certification.
    /// </remarks>
    internal static void EncloseAdmitted(SceneGranny2SrtCurve source, float start, float stop, int rotationSigns,
        Span<Node> destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (destination.Length < 16)
        {
            throw new ArgumentException("A native pose requires sixteen result lanes.", nameof(destination));
        }

        if (!float.IsFinite(start) || !float.IsFinite(stop) || stop < start)
        {
            throw new ArgumentOutOfRangeException(nameof(start));
        }

        if (rotationSigns is not (SceneGranny2FrameBounds.KeepRotationSign
            or SceneGranny2FrameBounds.NegateRotationSign))
        {
            throw new NotSupportedException("A smooth native pose requires one admitted contribution sign.");
        }

        Span<Node> lanes = stackalloc Node[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = Node.Constant(0);
        }

        lanes[6] = lanes[7] = lanes[11] = lanes[15] = Node.Constant(1);
        if (source.Translation is { } translation)
        {
            SceneGranny2CurveTaylor.EncloseAdmitted(translation, start, stop, source.SamplingPrecision, false,
                lanes[..3], token);
        }

        if (source.Rotation is { } rotation)
        {
            SceneGranny2CurveTaylor.EncloseAdmitted(rotation, start, stop, source.SamplingPrecision, true,
                lanes.Slice(3, 4), token);
        }

        for (var row = 0; row < source.ScaleRows.Count; row++)
        {
            SceneGranny2CurveTaylor.EncloseAdmitted(source.ScaleRows[row], start, stop, source.SamplingPrecision,
                false, lanes.Slice(7 + row * 3, 3), token);
        }

        // Exact global sign changes leave each native rounded square unchanged. Keep the unsigned
        // norm graph and apply the admitted sign only to the final component products.
        var precision = source.SamplingPrecision;
        var norm = Add(Multiply(lanes[5], lanes[5], precision), Multiply(lanes[4], lanes[4], precision), precision);
        norm = Add(norm, Multiply(lanes[3], lanes[3], precision), precision);
        norm = Add(norm, Multiply(lanes[6], lanes[6], precision), precision);
        var factor = NormalizationFactor(norm, precision, token);
        for (var lane = 3; lane < 7; lane++)
        {
            var component = rotationSigns == SceneGranny2FrameBounds.NegateRotationSign
                ? Node.Constant(0).Subtract(lanes[lane])
                : lanes[lane];
            lanes[lane] =
                SceneGranny2ImageRefinement.StoreRoundedRegister(Multiply(factor, component, precision), precision);
        }

        foreach (var lane in lanes)
        {
            lane.RequireFinite();
        }

        token.ThrowIfCancellationRequested();
        lanes.CopyTo(destination);
    }

    /// <summary>Chooses one stable stored-norm branch while retaining the distinct polynomial and retained-norm graphs.</summary>
    /// <param name="norm">The native z, y, x, w norm before its branch-only Float32 store.</param>
    /// <param name="precision">The original arithmetic precision.</param>
    /// <param name="token">Cancels before branch selection and every optional stored-norm evaluation.</param>
    /// <returns>The qualified factor Taylor node with its original reference and derivatives.</returns>
    /// <exception cref="NotSupportedException">A branch crossing, nonpositive norm or nonfinite bound prevents qualification.</exception>
    /// <exception cref="OperationCanceledException">The optional factor proof is canceled before publication.</exception>
    /// <remarks>
    ///     The original six-operation polynomial graph runs before its error is optionally capped by at most
    ///     256 complete paired norm evaluations. Reciprocal-root execution and both original branch thresholds remain
    ///     unchanged.
    /// </remarks>
    private static Node NormalizationFactor(Node norm, SceneGranny2Precision precision, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        norm.RequireFinite();
        if (!(norm.LowInclusive > 0))
        {
            throw new NotSupportedException("A native pose Taylor norm is not provably positive.");
        }

        var storedLow = (float)norm.LowInclusive;
        var storedHigh = (float)norm.HighInclusive;
        if (storedLow >= .9f && storedHigh <= 1.1f)
        {
            var stored = SceneGranny2ImageRefinement.StoreRoundedRegister(norm, precision);
            var residual = Round(Node.Constant(3).Subtract(stored), precision);
            var weighted = Multiply(Multiply(residual, residual, precision), stored, precision);
            var remaining = Round(Node.Constant(12).Subtract(weighted), precision);
            var original = Multiply(Multiply(remaining, residual, precision), Node.Constant(.0625), precision);
            return SceneGranny2NormalizationImages.RefinePolynomialFactor(stored, original, precision, token);
        }

        if (storedHigh < .9f || storedLow > 1.1f)
        {
            return ReciprocalSquareRoot(norm, precision);
        }

        throw new NotSupportedException("A native pose Taylor window crosses a stored normalization branch.");
    }

    /// <summary>Charges the original square root and division independently using retained-norm PC24 or PC53 arithmetic.</summary>
    /// <param name="norm">Positive reference and runtime norm enclosures before the branch-only store.</param>
    /// <param name="precision">The source arithmetic precision, including its binary64 exponent range.</param>
    /// <returns>The smooth reciprocal-root reference derivatives and separate propagated execution error.</returns>
    /// <exception cref="NotSupportedException">The reference or rounded root cannot be bounded away from zero.</exception>
    /// <remarks>
    ///     The Float32 reciprocal-root helper is deliberately not used: this branch consumes the retained
    ///     norm and does not insert a Float32 store between square root and division.
    /// </remarks>
    private static Node ReciprocalSquareRoot(Node norm, SceneGranny2Precision precision)
    {
        if (!(norm.Value.Low > 0))
        {
            throw new NotSupportedException("A native pose Taylor reference norm is not positive.");
        }

        var root = norm.Value.Sqrt();
        if (!(root.Low > 0))
        {
            throw new NotSupportedException("A native pose Taylor reference root is not positive.");
        }

        var factor = Bound.Exact(1) / root;
        var cube = factor * factor * factor;
        var fifth = cube * factor * factor;
        var first = Bound.Exact(-.5) * cube * norm.First;
        var second = Bound.Exact(.75) * fifth * norm.First.Square() - Bound.Exact(.5) * cube * norm.Second;

        // |sqrt(n+e)-sqrt(n)| <= |e|/sqrt(n); both arguments are positive by the original domain
        // proof and the runtime lower bound above. The root's reference derivatives are unused here.
        var rootCarried = (Bound.Exact(norm.Error) / root).High;
        var roundedRoot = Round(new Node(root, Bound.Exact(0), Bound.Exact(0), rootCarried), precision);
        roundedRoot.RequireFinite();
        var floor = Bound.Exact(root.Low) - Bound.Exact(roundedRoot.Error);
        if (!(floor.Low > 0))
        {
            throw new NotSupportedException("A rounded native pose root cannot be bounded away from zero.");
        }

        var carried = (Bound.Exact(roundedRoot.Error) / (Bound.Exact(root.Low) * floor)).High;
        return Round(new Node(factor, first, second, carried), precision);
    }

    /// <summary>Adds two reference graphs and charges the original native addition.</summary>
    /// <param name="left">First operand.</param>
    /// <param name="right">Second operand.</param>
    /// <param name="precision">Native operation precision.</param>
    /// <returns>The rounded sum enclosure.</returns>
    private static Node Add(Node left, Node right, SceneGranny2Precision precision)
    {
        return Round(left.Add(right), precision);
    }

    /// <summary>Multiplies two reference graphs and charges the original native product.</summary>
    /// <param name="left">First operand.</param>
    /// <param name="right">Second operand.</param>
    /// <param name="precision">Native operation precision.</param>
    /// <returns>The rounded product enclosure.</returns>
    private static Node Multiply(Node left, Node right, SceneGranny2Precision precision)
    {
        return Round(left.Multiply(right), precision);
    }

    /// <summary>Applies the existing qualified x87 arithmetic error schedule without adding a component store.</summary>
    /// <param name="value">Reference graph and previously charged error.</param>
    /// <param name="precision">Native operation precision.</param>
    /// <returns>The finite rounded enclosure.</returns>
    private static Node Round(Node value, SceneGranny2Precision precision)
    {
        var rounded = SceneGranny2ImageRefinement.Round(value, precision);
        rounded.RequireFinite();
        return rounded;
    }
}
