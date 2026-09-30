// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Models.ModelGltfTrsDestinationArithmetic;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Bounds the shared .NET quaternion polynomial and diagonal-scale matrix construction per affine lane.</summary>
/// <remarks>Finite binary32 operations with gradual underflow are required. Doubling and additions of exact zero
/// introduce no numeric rounding; product-first, doubled-component, alternate addition association and fused
/// implementations are enclosed by independent product/reduction bounds. Quaternion error is a Euclidean bound,
/// not four independent equal perturbations. No renderer, FTZ/DAZ or approximate reciprocal profile is inferred.</remarks>
internal static class ModelGltfTrsMatrixArithmetic
{
    /// <summary>Combines one exact-scale/rotation product with independently bounded inputs and native matrix arithmetic.</summary>
    /// <param name="rotation">The ideal unscaled lane enclosure.</param>
    /// <param name="scale">The ideal diagonal scale enclosure.</param>
    /// <param name="rotationError">Complete absolute deviation of the rounded rotation lane.</param>
    /// <param name="scaleError">Complete absolute deviation of the rounded scale.</param>
    /// <returns>The product's complete absolute error, preserving exact zero and signed-unit scale cases.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Only exact zero error and exactly constant zero or unit scale make the product rounding-free.")]
    internal static double ScaleError(B rotation, B scale, double rotationError, double scaleError)
    {
        var error = A.Add(A.Add(A.Multiply(scale.Magnitude(), rotationError),
            A.Multiply(rotation.Magnitude(), scaleError)), A.Multiply(rotationError, scaleError));
        var magnitude = A.Multiply(A.Add(rotation.Magnitude(), rotationError), A.Add(scale.Magnitude(), scaleError));
        // Diagonal S leaves exactly one nonzero product in each finite dot. The other products are exact
        // zero; adding zero introduces no numeric rounding, under the declared gradual-underflow profile.
        // The source's following pure-translation product likewise copies each finite linear lane exactly.
        if (scaleError == 0 && scale.Low.Equals(scale.High))
        {
            if (scale.Low.Equals(0d)) return 0;
            if (Math.Abs(scale.Low).Equals(1d)) return rotationError;
        }
        return A.Add(error, A.Round(magnitude));
    }

    /// <summary>Bounds each quaternion-matrix polynomial using its gradient norm and actual product/reduction structure.</summary>
    /// <param name="reference">Four finite XYZW reference intervals from an admitted quaternion domain.</param>
    /// <param name="inputError">A nonnegative Euclidean bound on the complete quaternion perturbation.</param>
    /// <param name="referenceNorm">An upper bound on the reference vector's Euclidean norm.</param>
    /// <returns>Sixteen row-major component errors; copied affine border entries have zero error.</returns>
    /// <exception cref="NotSupportedException">An intermediate cannot remain within the finite binary32 profile.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Only exactly zero perturbation admits the exact integer cardinal proof; approximate equality would discard real error.")]
    internal static double[] RotationErrors(IReadOnlyList<B> reference, double inputError, double referenceNorm)
    {
        var result = new double[16];
        if (inputError.Equals(0d) && IsExactCardinal(reference)) return result;
        var actual = reference.Select(value => A.Add(Math.Min(value.Magnitude(), referenceNorm), inputError)).ToArray();
        var polynomial = Matrix(reference);
        var normSquared = A.Multiply(referenceNorm, referenceNorm);
        var squaredError = A.Multiply(inputError, inputError);
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                double sensitivity, products, reductionMagnitude, referenceMagnitude;
                if (row == column)
                {
                    var first = row == 0 ? 1 : 0;
                    var second = row == 2 ? 1 : 2;
                    var subsetNorm = Math.Min(referenceNorm,
                        (reference[first].Square() + reference[second].Square()).Sqrt().High);
                    sensitivity = A.Add(A.Multiply(A.Multiply(4, subsetNorm), inputError),
                        A.Multiply(2, squaredError));
                    var firstProduct = A.Multiply(2, A.Multiply(actual[first], actual[first]));
                    var secondProduct = A.Multiply(2, A.Multiply(actual[second], actual[second]));
                    products = A.Add(A.Round(firstProduct), A.Round(secondProduct));
                    // Covers both 1-(2yy+2zz) and (1-2yy)-2zz schedules. Doubling is exact for the
                    // qualified finite operands; the first reduction may be a sum or subtraction.
                    reductionMagnitude = Math.Max(A.Add(firstProduct, secondProduct),
                        Math.Max(1, Math.Max(Math.Abs((B.Exact(1) - B.Exact(firstProduct)).Low),
                            Math.Abs((B.Exact(1) - B.Exact(secondProduct)).Low))));
                    referenceMagnitude = Math.Max(1, Math.Abs((B.Exact(1) - B.Exact(2) * B.Exact(normSquared)).Low));
                }
                else
                {
                    var (a, b, c, d) = (row, column) switch
                    {
                        (0, 1) or (1, 0) => (0, 1, 2, 3),
                        (0, 2) or (2, 0) => (0, 2, 1, 3),
                        _ => (1, 2, 0, 3)
                    };
                    sensitivity = A.Add(A.Multiply(A.Multiply(2, referenceNorm), inputError), squaredError);
                    products = A.Add(A.Round(A.Multiply(2, A.Multiply(actual[a], actual[b]))),
                        A.Round(A.Multiply(2, A.Multiply(actual[c], actual[d]))));
                    reductionMagnitude = 0;
                    referenceMagnitude = normSquared;
                }
                var arithmetic = products;
                if (row == column) arithmetic = A.Add(arithmetic, A.Round(A.Add(reductionMagnitude, products)));
                // The final operation evaluates this lane's polynomial, not the worst lane permitted by
                // the quaternion norm. Both enclosures are independently valid; sensitivity and every
                // earlier operation error still enlarge the final pre-rounding interval below.
                referenceMagnitude = Math.Min(referenceMagnitude, polynomial[row * 4 + column].Magnitude());
                arithmetic = A.Add(arithmetic, A.Round(A.Add(A.Add(referenceMagnitude, sensitivity), arithmetic)));
                result[row * 4 + column] = A.Add(sensitivity, arithmetic);
            }
        }
        // Held inputs admit a direct image proof across the same operation schedules. This preserves
        // exact stored diagonals near identity without changing the ideal polynomial or raw amplitude.
        // Run after the original finite-domain checks and retain its independent conservative bound.
        if (inputError.Equals(0d) && ModelGltfHeldQuaternionImages.TryErrors(reference, out var held))
            for (var lane = 0; lane < result.Length; lane++) result[lane] = Math.Min(result[lane], held[lane]);
        return result;
    }

    /// <summary>Proves the integer-only cardinal case independently of a particular CPU or observed matrix execution.</summary>
    /// <param name="reference">Four exact-or-enclosed XYZW components.</param>
    /// <returns>Whether precisely one component is signed one and every other component is exactly zero.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Exact singleton zero/unit components are required to prove integer-only execution under every supported association.")]
    private static bool IsExactCardinal(IReadOnlyList<B> reference)
    {
        var nonzero = 0;
        foreach (var value in reference)
        {
            if (!value.Low.Equals(value.High)) return false;
            if (value.Low.Equals(0d)) continue;
            if (!Math.Abs(value.Low).Equals(1d)) return false;
            nonzero++;
        }
        // Exactly one unit component makes every product, doubling, subtraction and alternative/FMA
        // reduction an exactly representable integer. Numerical signed-zero distinctions are irrelevant.
        return nonzero == 1;
    }

    /// <summary>Encloses the exact quaternion matrix polynomial in the scene's row-vector convention.</summary>
    /// <param name="q">Four finite XYZW reference intervals.</param>
    /// <returns>Sixteen row-major ideal component intervals, without adding runtime rounding or normalizing the quaternion.</returns>
    internal static B[] Matrix(IReadOnlyList<B> q)
    {
        var x = q[0]; var y = q[1]; var z = q[2]; var w = q[3];
        var one = B.Exact(1); var two = B.Exact(2);
        var result = new B[16];
        result[0] = one - two * (y.Square() + z.Square());
        result[1] = two * (x * y + z * w); result[2] = two * (x * z - y * w);
        result[4] = two * (x * y - z * w); result[5] = one - two * (x.Square() + z.Square());
        result[6] = two * (y * z + x * w); result[8] = two * (x * z + y * w);
        result[9] = two * (y * z - x * w); result[10] = one - two * (x.Square() + y.Square());
        result[15] = one;
        return result;
    }

}
