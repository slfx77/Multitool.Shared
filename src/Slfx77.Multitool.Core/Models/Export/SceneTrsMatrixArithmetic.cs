// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Core.Models.Export.SceneTrsBoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds the shared .NET quaternion polynomial and diagonal-scale matrix construction per affine lane.</summary>
/// <remarks>
///     Finite binary32 operations with gradual underflow are required. Doubling and additions of exact zero
///     introduce no numeric rounding; product-first, doubled-component, alternate addition association and fused
///     implementations are enclosed by independent product/reduction bounds. Quaternion error is a Euclidean bound,
///     not four independent equal perturbations. No renderer, FTZ/DAZ or approximate reciprocal profile is inferred.
/// </remarks>
public static class SceneTrsMatrixArithmetic
{
    /// <summary>Combines one exact-scale/rotation product with independently bounded inputs and native matrix arithmetic.</summary>
    /// <param name="rotation">The ideal unscaled lane enclosure.</param>
    /// <param name="scale">The ideal diagonal scale enclosure.</param>
    /// <param name="rotationError">Complete absolute deviation of the rounded rotation lane.</param>
    /// <param name="scaleError">Complete absolute deviation of the rounded scale.</param>
    /// <returns>The product's complete absolute error, preserving exact zero and signed-unit scale cases.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exact zero error and exactly constant zero or unit scale make the product rounding-free.")]
    public static double ScaleError(B rotation, B scale, double rotationError, double scaleError)
    {
        var error = A.Add(A.Add(A.Multiply(scale.Magnitude(), rotationError),
            A.Multiply(rotation.Magnitude(), scaleError)), A.Multiply(rotationError, scaleError));
        var magnitude = A.Multiply(A.Add(rotation.Magnitude(), rotationError), A.Add(scale.Magnitude(), scaleError));
        // Diagonal S leaves exactly one nonzero product in each finite dot. The other products are exact
        // zero; adding zero introduces no numeric rounding, under the declared gradual-underflow profile.
        // The source's following pure-translation product likewise copies each finite linear lane exactly.
        if (scaleError == 0 && scale.Low.Equals(scale.High))
        {
            if (scale.Low.Equals(0d))
            {
                return 0;
            }

            if (Math.Abs(scale.Low).Equals(1d))
            {
                return rotationError;
            }
        }

        return A.Add(error, A.Round(magnitude));
    }

    /// <summary>Bounds each quaternion-matrix polynomial using its gradient norm and actual product/reduction structure.</summary>
    /// <param name="reference">Four finite XYZW reference intervals from an admitted quaternion domain.</param>
    /// <param name="inputError">A nonnegative Euclidean bound on the complete quaternion perturbation.</param>
    /// <param name="referenceNorm">An upper bound on the reference vector's Euclidean norm.</param>
    /// <returns>Sixteen row-major component errors; copied affine border entries have zero error.</returns>
    /// <exception cref="NotSupportedException">An intermediate cannot remain within the finite binary32 profile.</exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only exactly zero perturbation admits the exact integer cardinal proof; approximate equality would discard real error.")]
    public static double[] RotationErrors(IReadOnlyList<B> reference, double inputError, double referenceNorm)
    {
        var result = new double[16];
        if (inputError.Equals(0d) && IsExactCardinal(reference))
        {
            return result;
        }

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
                    products = A.Add(DoubledRound(firstProduct), DoubledRound(secondProduct));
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
                    products = A.Add(DoubledRound(A.Multiply(2, A.Multiply(actual[a], actual[b]))),
                        DoubledRound(A.Multiply(2, A.Multiply(actual[c], actual[d]))));
                    reductionMagnitude = 0;
                    referenceMagnitude = normSquared;
                }

                var arithmetic = products;
                if (row == column)
                {
                    arithmetic = A.Add(arithmetic, DoubledRound(A.Add(reductionMagnitude, products)));
                }

                // The final operation evaluates this lane's polynomial, not the worst lane permitted by
                // the quaternion norm. Both enclosures are independently valid; sensitivity and every
                // earlier operation error still enlarge the final pre-rounding interval below.
                referenceMagnitude = Math.Min(referenceMagnitude, polynomial[row * 4 + column].Magnitude());
                var finalMagnitude = A.Add(A.Add(referenceMagnitude, sensitivity), arithmetic);
                arithmetic = A.Add(arithmetic, row == column ? A.Round(finalMagnitude) : DoubledRound(finalMagnitude));
                result[row * 4 + column] = A.Add(sensitivity, arithmetic);
            }
        }

        // Held inputs admit a direct image proof across the same operation schedules. This preserves
        // exact stored diagonals near identity without changing the ideal polynomial or raw amplitude.
        // Run after the original finite-domain checks and retain its independent conservative bound.
        if (inputError.Equals(0d) && SceneTrsQuaternionImages.TryErrors(reference, out var held))
        {
            for (var lane = 0; lane < result.Length; lane++)
            {
                result[lane] = Math.Min(result[lane], held[lane]);
            }
        }

        return result;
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
    ///     between independently executed source and destination operations is assumed. After original finite admission,
    ///     independently stored runtime images may further contract complete errors against the same ideal matrix.
    ///     This preserves lanes independent of an uncertain quaternion component. Work and storage are constant.
    /// </remarks>
    public static double[] RotationComponentErrors(IReadOnlyList<B> reference,
        IReadOnlyList<double> inputErrors, double referenceNorm)
    {
        if (reference.Count != 4 || inputErrors.Count != 4 || !double.IsFinite(referenceNorm) || referenceNorm < 0)
        {
            throw new NotSupportedException(
                "Component rotation evidence requires four finite lanes and a nonnegative norm bound.");
        }

        var actual = new B[4];
        var magnitudes = new double[4];
        var squaredError = B.Exact(0);
        for (var lane = 0; lane < 4; lane++)
        {
            var value = reference[lane];
            var error = inputErrors[lane];
            if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
                !double.IsFinite(error) || error < 0)
            {
                throw new NotSupportedException("Quaternion component evidence must be finite and ordered.");
            }

            var low = Math.Max(-referenceNorm, value.Low);
            var high = Math.Min(referenceNorm, value.High);
            if (low > high)
            {
                throw new NotSupportedException("Quaternion component and norm evidence are inconsistent.");
            }

            var component = B.FromBounds(low, high);
            actual[lane] = error.Equals(0d) ? component : component + B.Around(0, error);
            magnitudes[lane] = component.Magnitude();
            squaredError += B.Exact(error).Square();
        }

        var arithmetic = RotationErrors(actual, 0, A.Add(referenceNorm, squaredError.Sqrt().High));
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            double sensitivity;
            if (row == column)
            {
                var first = row == 0 ? 1 : 0;
                var second = row == 2 ? 1 : 2;
                // 2*((q+e)^2-q^2) is bounded by 4*|q|*|e|+2*e^2 for each participating lane.
                sensitivity = A.Add(
                    A.Multiply(4, A.Add(A.Multiply(magnitudes[first], inputErrors[first]),
                        A.Multiply(magnitudes[second], inputErrors[second]))),
                    A.Multiply(2, A.Add(A.Multiply(inputErrors[first], inputErrors[first]),
                        A.Multiply(inputErrors[second], inputErrors[second]))));
            }
            else
            {
                var (a, b, c, d) = (row, column) switch
                {
                    (0, 1) or (1, 0) => (0, 1, 2, 3),
                    (0, 2) or (2, 0) => (0, 2, 1, 3),
                    _ => (1, 2, 0, 3)
                };
                sensitivity = A.Multiply(2, A.Add(ProductDisplacement(a, b, magnitudes, inputErrors),
                    ProductDisplacement(c, d, magnitudes, inputErrors)));
            }

            var index = row * 4 + column;
            arithmetic[index] = A.Add(arithmetic[index], sensitivity);
        }

        if (SceneTrsQuaternionImages.TryRuntimeImages(actual, out var runtime))
        {
            var ideal = Matrix(reference);
            for (var lane = 0; lane < arithmetic.Length; lane++)
            {
                var distance = (runtime[lane] - ideal[lane]).Magnitude();
                if (double.IsFinite(distance))
                {
                    arithmetic[lane] = Math.Min(arithmetic[lane], distance);
                }
            }
        }

        return arithmetic;
    }

    /// <summary>Bounds a bilinear product's change, including the cross term of two independent component errors.</summary>
    /// <param name="first">First quaternion lane.</param>
    /// <param name="second">Second quaternion lane.</param>
    /// <param name="magnitudes">Pointwise reference component magnitude bounds.</param>
    /// <param name="errors">Complete per-component perturbation radii.</param>
    /// <returns>An outward absolute product displacement.</returns>
    private static double ProductDisplacement(int first, int second, double[] magnitudes,
        IReadOnlyList<double> errors)
    {
        return A.Add(A.Add(A.Multiply(magnitudes[first], errors[second]),
            A.Multiply(magnitudes[second], errors[first])), A.Multiply(errors[first], errors[second]));
    }

    /// <summary>Covers rounding a doubled result and doubling an independently stored product or reduction.</summary>
    /// <param name="magnitude">Finite magnitude bound after the exact mathematical doubling.</param>
    /// <returns>The larger rounding radius of the two admitted operation orders.</returns>
    /// <exception cref="NotSupportedException">The original finite Float32 magnitude admission fails.</exception>
    /// <remarks>
    ///     Normal spacing scales by two. Subnormal spacing does not: doubling a half-subnormal
    ///     rounding error costs a full subnormal. Keep both radii rather than commute rounding with doubling.
    /// </remarks>
    private static double DoubledRound(double magnitude)
    {
        return Math.Max(A.Round(magnitude), A.Multiply(2, A.Round(magnitude / 2)));
    }

    /// <summary>Proves the integer-only cardinal case independently of a particular CPU or observed matrix execution.</summary>
    /// <param name="reference">Four exact-or-enclosed XYZW components.</param>
    /// <returns>Whether precisely one component is signed one and every other component is exactly zero.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact singleton zero/unit components are required to prove integer-only execution under every supported association.")]
    private static bool IsExactCardinal(IReadOnlyList<B> reference)
    {
        var nonzero = 0;
        foreach (var value in reference)
        {
            if (!value.Low.Equals(value.High))
            {
                return false;
            }

            if (value.Low.Equals(0d))
            {
                continue;
            }

            if (!Math.Abs(value.Low).Equals(1d))
            {
                return false;
            }

            nonzero++;
        }

        // Exactly one unit component makes every product, doubling, subtraction and alternative/FMA
        // reduction an exactly representable integer. Numerical signed-zero distinctions are irrelevant.
        return nonzero == 1;
    }

    /// <summary>Encloses the exact quaternion matrix polynomial in the scene's row-vector convention.</summary>
    /// <param name="q">Four finite XYZW reference intervals.</param>
    /// <returns>Sixteen row-major ideal component intervals, without adding runtime rounding or normalizing the quaternion.</returns>
    public static B[] Matrix(IReadOnlyList<B> q)
    {
        var x = q[0];
        var y = q[1];
        var z = q[2];
        var w = q[3];
        var one = B.Exact(1);
        var two = B.Exact(2);
        var result = new B[16];
        result[0] = one - two * (y.Square() + z.Square());
        result[1] = two * (x * y + z * w);
        result[2] = two * (x * z - y * w);
        result[4] = two * (x * y - z * w);
        result[5] = one - two * (x.Square() + z.Square());
        result[6] = two * (y * z + x * w);
        result[8] = two * (x * z + y * w);
        result[9] = two * (y * z - x * w);
        result[10] = one - two * (x.Square() + y.Square());
        result[15] = one;
        return result;
    }
}
