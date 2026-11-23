// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Forwards the retained GLB proof entry points to the shared portable numeric kernel.</summary>
internal static class ModelGltfTrsMatrixArithmetic
{
    /// <summary>Combines one exact-scale/rotation product with independently bounded inputs and native matrix arithmetic.</summary>
    /// <param name="rotation">The ideal unscaled lane enclosure.</param>
    /// <param name="scale">The ideal diagonal scale enclosure.</param>
    /// <param name="rotationError">Complete absolute deviation of the rounded rotation lane.</param>
    /// <param name="scaleError">Complete absolute deviation of the rounded scale.</param>
    /// <returns>The product's complete absolute error, preserving exact zero and signed-unit scale cases.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exact zero error and exactly constant zero or unit scale make the product rounding-free.")]
    internal static double ScaleError(B rotation, B scale, double rotationError, double scaleError)
    {
        return SceneTrsMatrixArithmetic.ScaleError(rotation, scale, rotationError, scaleError);
    }

    /// <summary>Bounds each quaternion-matrix polynomial using its gradient norm and actual product/reduction structure.</summary>
    /// <param name="reference">Four finite XYZW reference intervals from an admitted quaternion domain.</param>
    /// <param name="inputError">A nonnegative Euclidean bound on the complete quaternion perturbation.</param>
    /// <param name="referenceNorm">An upper bound on the reference vector's Euclidean norm.</param>
    /// <returns>Sixteen row-major component errors; copied affine border entries have zero error.</returns>
    /// <exception cref="NotSupportedException">An intermediate cannot remain within the finite binary32 profile.</exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exactly zero perturbation admits the exact integer cardinal proof; approximate equality would discard real error.")]
    internal static double[] RotationErrors(IReadOnlyList<B> reference, double inputError, double referenceNorm)
    {
        return SceneTrsMatrixArithmetic.RotationErrors(reference, inputError, referenceNorm);
    }

    /// <summary>
    ///     Bounds matrix construction using independently proved component perturbations rather than a uniform quaternion
    ///     radius.
    /// </summary>
    /// <param name="reference">Four finite moving XYZW intervals of the common quaternion reference.</param>
    /// <param name="inputErrors">Four nonnegative absolute component errors, including all earlier normalization and stores.</param>
    /// <param name="referenceNorm">A finite upper bound on the pointwise reference norm.</param>
    /// <returns>Sixteen matrix component errors, with zero error on copied affine border entries.</returns>
    /// <exception cref="NotSupportedException">Input evidence is malformed or intermediate Float32 finiteness is not proved.</exception>
    /// <remarks>
    ///     Polynomial differences retain the same moving reference in both evaluations. Runtime arithmetic
    ///     is bounded separately over the perturbed quaternion image by the existing schedule proof. No equality
    ///     between independently executed source and destination operations is assumed. Work and storage are constant.
    /// </remarks>
    internal static double[] RotationComponentErrors(IReadOnlyList<B> reference,
        IReadOnlyList<double> inputErrors, double referenceNorm)
    {
        return SceneTrsMatrixArithmetic.RotationComponentErrors(reference, inputErrors, referenceNorm);
    }

    /// <summary>Encloses the exact quaternion matrix polynomial in the scene's row-vector convention.</summary>
    /// <param name="q">Four finite XYZW reference intervals.</param>
    /// <returns>Sixteen row-major ideal component intervals, without adding runtime rounding or normalizing the quaternion.</returns>
    internal static B[] Matrix(IReadOnlyList<B> q)
    {
        return SceneTrsMatrixArithmetic.Matrix(q);
    }
}
