// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Evaluates the qualified Granny 2.4.0.10 quaternion finalization after local-pose accumulation.</summary>
/// <remarks>Curve interpolation, weighted accumulation, rest-relative signs, matrix construction and playback clocks
/// remain separate stages. The arithmetic policy does not change the process floating-point mode.</remarks>
public static class SceneGranny2PoseMath
{
    /// <summary>Applies the native near-unit polynomial or reciprocal-square-root correction to an accumulated quaternion.</summary>
    /// <param name="rotation">Finite stored accumulated XYZW components, before pose finalization.</param>
    /// <param name="precision">The explicit source operation precision.</param>
    /// <param name="cancellationToken">Cancels before computation and before publishing the result.</param>
    /// <returns>Finite Float32 components, preserving source signs and the native correction's residual amplitude.</returns>
    /// <exception cref="ArgumentException">An input component is nonfinite.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The arithmetic precision is not defined.</exception>
    /// <exception cref="ArithmeticException">The quaternion is zero or required arithmetic cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Finalization is canceled.</exception>
    /// <remarks>Time and auxiliary space are constant. The stored norm selects the branch and supplies the polynomial;
    /// the reciprocal-square-root branch retains the pre-store norm. A stored norm may overflow Float32 while its
    /// retained intermediate and normalized output remain finite. No exact unit projection is added.</remarks>
    public static Quaternion NormalizeAccumulatedRotation(Quaternion rotation, SceneGranny2Precision precision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SceneGrannySrt.IsFinite(rotation))
            throw new ArgumentException("Quaternion components must be finite.", nameof(rotation));
        if (!Enum.IsDefined(precision)) throw new ArgumentOutOfRangeException(nameof(precision));
        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        var norm = arithmetic.Add(arithmetic.Multiply(rotation.Z, rotation.Z), arithmetic.Multiply(rotation.Y, rotation.Y));
        norm = arithmetic.Add(norm, arithmetic.Multiply(rotation.X, rotation.X));
        norm = arithmetic.Add(norm, arithmetic.Multiply(rotation.W, rotation.W));
        var storedNorm = (float)norm;
        double factor;
        if (storedNorm >= .9f && storedNorm <= 1.1f)
        {
            var residual = arithmetic.Subtract(3, storedNorm);
            var squared = arithmetic.Multiply(residual, residual);
            var weighted = arithmetic.Multiply(squared, storedNorm);
            factor = arithmetic.Multiply(arithmetic.Multiply(arithmetic.Subtract(12, weighted), residual), .0625);
        }
        else factor = arithmetic.Divide(1, arithmetic.SquareRoot(norm));

        var result = new Quaternion(
            SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, rotation.X)),
            SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, rotation.Y)),
            SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, rotation.Z)),
            SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(factor, rotation.W)));
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
