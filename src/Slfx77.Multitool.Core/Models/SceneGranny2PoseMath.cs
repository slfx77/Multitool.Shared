// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Evaluates qualified Granny 2.4.0.10 local-pose quaternion contribution and finalization stages.</summary>
/// <remarks>
///     Contribution signs and normalization remain explicit operations. Curve interpolation, general weighted
///     accumulation, matrix construction and playback clocks are separate. The policy does not change the process FPU
///     mode.
/// </remarks>
public static class SceneGranny2PoseMath
{
    /// <summary>
    ///     Selects the original binding's quaternion sign mode from unchanged endpoint controls and the target rest
    ///     frame.
    /// </summary>
    /// <param name="firstControl">The first raw quaternion control; an absent orientation curve supplies identity.</param>
    /// <param name="lastControl">The last raw quaternion control; an absent orientation curve supplies identity.</param>
    /// <param name="rest">The target bone's original rest quaternion, without normalization.</param>
    /// <param name="precision">The source operation precision at binding creation.</param>
    /// <param name="cancellationToken">Cancels before computation and publication.</param>
    /// <returns>A fixed or rest-relative contribution mode, independent of the current sample and playback clock.</returns>
    /// <exception cref="ArgumentException">An endpoint or rest quaternion is nonfinite.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The precision is undefined.</exception>
    /// <exception cref="ArithmeticException">A binding dot product exceeds the supported arithmetic domain.</exception>
    /// <exception cref="OperationCanceledException">Binding is canceled.</exception>
    /// <remarks>
    ///     Time and auxiliary space are constant. Unlike contribution alignment, the binding uses z, y, w, x
    ///     dot reduction. Opposed endpoint signs require per-sample rest alignment; otherwise the first control
    ///     determines the fixed sign. No controls are rewritten and zero dot products do not select negation.
    /// </remarks>
    public static SceneGranny2QuaternionMode SelectQuaternionMode(Quaternion firstControl, Quaternion lastControl,
        Quaternion rest, SceneGranny2Precision precision, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SceneGrannySrt.IsFinite(firstControl))
        {
            throw new ArgumentException("First control quaternion components must be finite.", nameof(firstControl));
        }

        if (!SceneGrannySrt.IsFinite(lastControl))
        {
            throw new ArgumentException("Last control quaternion components must be finite.", nameof(lastControl));
        }

        if (!SceneGrannySrt.IsFinite(rest))
        {
            throw new ArgumentException("Rest quaternion components must be finite.", nameof(rest));
        }

        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }

        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        SceneGranny2QuaternionMode mode;
        if (BindingDot(lastControl, firstControl, arithmetic) < 0)
        {
            mode = SceneGranny2QuaternionMode.RestRelative;
        }
        else if (BindingDot(rest, firstControl, arithmetic) < 0)
        {
            mode = SceneGranny2QuaternionMode.Negate;
        }
        else
        {
            mode = SceneGranny2QuaternionMode.Keep;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return mode;
    }

    /// <summary>Preserves the first unit-weight quaternion contribution's explicit native sign policy.</summary>
    /// <param name="sample">The finite sampled XYZW quaternion, before local-pose accumulation.</param>
    /// <param name="rest">The bone's finite original rest quaternion; its magnitude is not changed.</param>
    /// <param name="mode">The original contribution sign policy, without inferred defaults.</param>
    /// <param name="precision">The operation precision used by the rest-relative dot product.</param>
    /// <param name="cancellationToken">Cancels before computation and publication.</param>
    /// <returns>The stored first unit-weight contribution, including signed zero, before pose normalization.</returns>
    /// <exception cref="ArgumentException">A sample or rest component is nonfinite.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The precision or sign policy is undefined.</exception>
    /// <exception cref="ArithmeticException">The ordered dot product exceeds the supported arithmetic domain.</exception>
    /// <exception cref="OperationCanceledException">Accumulation is canceled.</exception>
    /// <remarks>
    ///     Time and auxiliary space are constant. The native dot reduction is w, z, y, x, with no Float32
    ///     spill before the strict-negative comparison. Multiplication by the resulting unit weight changes only
    ///     signs. This does not implement multiple contributions, fractional weights, rest fill or normalization.
    /// </remarks>
    public static Quaternion AccumulateSingleRotation(Quaternion sample, Quaternion rest,
        SceneGranny2QuaternionMode mode, SceneGranny2Precision precision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SceneGrannySrt.IsFinite(sample))
        {
            throw new ArgumentException("Sample quaternion components must be finite.", nameof(sample));
        }

        if (!SceneGrannySrt.IsFinite(rest))
        {
            throw new ArgumentException("Rest quaternion components must be finite.", nameof(rest));
        }

        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }

        var negate = mode == SceneGranny2QuaternionMode.Negate;
        if (mode == SceneGranny2QuaternionMode.RestRelative)
        {
            var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
            var dot = arithmetic.Add(arithmetic.Multiply(rest.W, sample.W), arithmetic.Multiply(rest.Z, sample.Z));
            dot = arithmetic.Add(dot, arithmetic.Multiply(rest.Y, sample.Y));
            dot = arithmetic.Add(dot, arithmetic.Multiply(rest.X, sample.X));
            negate = dot < 0;
        }

        var result = negate ? new Quaternion(-sample.X, -sample.Y, -sample.Z, -sample.W) : sample;
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Preserves the binding constructor's ordered z, y, w, x quaternion dot product without scalar spills.</summary>
    /// <param name="left">Finite first quaternion operand.</param>
    /// <param name="right">Finite second quaternion operand.</param>
    /// <param name="arithmetic">The binding's explicit operation precision.</param>
    /// <returns>The finite retained dot product used by a strict-negative branch.</returns>
    private static double BindingDot(Quaternion left, Quaternion right, SceneGrannyCurveArithmetic arithmetic)
    {
        var dot = arithmetic.Add(arithmetic.Multiply(left.Z, right.Z), arithmetic.Multiply(left.Y, right.Y));
        dot = arithmetic.Add(dot, arithmetic.Multiply(left.W, right.W));
        return arithmetic.Add(dot, arithmetic.Multiply(left.X, right.X));
    }

    /// <summary>Applies the native near-unit polynomial or reciprocal-square-root correction to an accumulated quaternion.</summary>
    /// <param name="rotation">Finite stored accumulated XYZW components, before pose finalization.</param>
    /// <param name="precision">The explicit source operation precision.</param>
    /// <param name="cancellationToken">Cancels before computation and before publishing the result.</param>
    /// <returns>Finite Float32 components, preserving source signs and the native correction's residual amplitude.</returns>
    /// <exception cref="ArgumentException">An input component is nonfinite.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The arithmetic precision is not defined.</exception>
    /// <exception cref="ArithmeticException">The quaternion is zero or required arithmetic cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Finalization is canceled.</exception>
    /// <remarks>
    ///     Time and auxiliary space are constant. The stored norm selects the branch and supplies the polynomial;
    ///     the reciprocal-square-root branch retains the pre-store norm. A stored norm may overflow Float32 while its
    ///     retained intermediate and normalized output remain finite. No exact unit projection is added.
    /// </remarks>
    public static Quaternion NormalizeAccumulatedRotation(Quaternion rotation, SceneGranny2Precision precision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SceneGrannySrt.IsFinite(rotation))
        {
            throw new ArgumentException("Quaternion components must be finite.", nameof(rotation));
        }

        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }

        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        var norm = arithmetic.Add(arithmetic.Multiply(rotation.Z, rotation.Z),
            arithmetic.Multiply(rotation.Y, rotation.Y));
        norm = arithmetic.Add(norm, arithmetic.Multiply(rotation.X, rotation.X));
        norm = arithmetic.Add(norm, arithmetic.Multiply(rotation.W, rotation.W));
        var storedNorm = (float)norm;
        double factor;
        if (storedNorm >= .9f && storedNorm <= 1.1f)
        {
            factor = PolynomialNormalizationFactor(storedNorm, arithmetic);
        }
        else
        {
            factor = arithmetic.Divide(1, arithmetic.SquareRoot(norm));
        }

        var result = new Quaternion(
            SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, rotation.X)),
            SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, rotation.Y)),
            SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, rotation.Z)),
            SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, rotation.W)));
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Evaluates the original six ordered operations of the near-unit pose-normalization factor.</summary>
    /// <param name="storedNorm">The actual Float32 norm already selected into the inclusive .9f through 1.1f branch.</param>
    /// <param name="arithmetic">The unchanged PC24 or PC53 operation policy.</param>
    /// <returns>The retained finite factor without adding a Float32 store.</returns>
    /// <exception cref="ArithmeticException">A required operation cannot remain finite in the selected policy.</exception>
    /// <remarks>
    ///     The caller owns branch selection and prior source admission. This constant-time scalar kernel is
    ///     shared by native execution and complete stored-norm images; it does not recompute a norm or normalize inputs.
    /// </remarks>
    internal static double PolynomialNormalizationFactor(float storedNorm, SceneGrannyCurveArithmetic arithmetic)
    {
        var residual = arithmetic.Subtract(3, storedNorm);
        var squared = arithmetic.Multiply(residual, residual);
        var weighted = arithmetic.Multiply(squared, storedNorm);
        return arithmetic.Multiply(arithmetic.Multiply(arithmetic.Subtract(12, weighted), residual), .0625);
    }
}
