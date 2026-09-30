// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Propagates affine errors with explicit native PC53 and conservative binary32 multiplication schedules.</summary>
internal static class SceneHierarchyArithmetic
{
    private const double DoubleRoundoff = 1d / 9007199254740992;
    private const double MinimumNormalFloat = 1d / 85070591730234615865843651857942052864d;

    /// <summary>Creates scalar references with optional already-proved component deviations.</summary>
    internal static Scalar[] Nodes(SceneAffineMatrixEnvelope envelope, IReadOnlyList<double>? errors = null)
    {
        var result = new Scalar[16];
        for (var index = 0; index < result.Length; index++)
            result[index] = new Scalar(envelope.Components[index], Bound.Exact(0), Bound.Exact(0), errors?[index] ?? 0);
        return result;
    }

    /// <summary>Builds ordinary exact-real matrix products; existing operand deviations remain separately propagated.</summary>
    internal static Scalar[] ExactProduct(Scalar[] local, Scalar[] parent)
    {
        var result = Identity();
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 3; column++)
            {
                var value = local[row * 4].Multiply(parent[column]);
                for (var lane = 1; lane < 4; lane++) value = value.Add(local[row * 4 + lane].Multiply(parent[lane * 4 + column]));
                value.RequireFinite();
                result[row * 4 + column] = value;
            }
        return result;
    }

    /// <summary>Encloses the qualified Granny parent-reduction schedule, including its intermediate translation store.</summary>
    internal static Scalar[] NativeProduct(Scalar[] local, Scalar[] parent)
    {
        ReadOnlySpan<int> order = [1, 2, 0, 2, 1, 0, 1, 0, 2, 2, 1, 0];
        var result = Identity();
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 3; column++)
            {
                var first = order[row * 3];
                var value = NativeTerm(local[row * 4 + first], parent[first * 4 + column]);
                for (var term = 1; term < 3; term++)
                {
                    var lane = order[row * 3 + term];
                    value = value.Add(NativeTerm(local[row * 4 + lane], parent[lane * 4 + column]))
                        .Round(DoubleRoundoff, double.Epsilon);
                }
                value = value.StoreFloat32();
                if (row == 3) value = value.Add(parent[12 + column]).Round(DoubleRoundoff, double.Epsilon).StoreFloat32();
                RequireFloatRange(value);
                result[row * 4 + column] = value;
            }
        return result;
    }

    /// <summary>Encloses any four-product, three-add binary32 dot reduction, with optional FMA and subnormal flushing.</summary>
    /// <remarks>
    /// Each multiply charges possible denormal input loss, correctly rounded product error and output flushing. Each
    /// of three additions conservatively charges rounding against the complete absolute term sum plus all prior error.
    /// This covers every reduction order and fused subsets, without assuming the source's reduction order. It does not
    /// cover approximate multiplication, non-nearest rounding, nonfinite intermediates or undocumented local TRS math.
    /// </remarks>
    internal static Scalar[] FloatProduct(Scalar[] local, Scalar[] parent)
    {
        var result = ExactProduct(local, parent);
        for (var row = 0; row < 4; row++)
            for (var column = 0; column < 3; column++)
            {
                double absoluteSum = 0, roundoff = 0;
                for (var lane = 0; lane < 4; lane++)
                {
                    var left = Magnitude(local[row * 4 + lane]);
                    var right = Magnitude(parent[lane * 4 + column]);
                    var product = Product(left, right);
                    absoluteSum = Sum(absoluteSum, product);
                    var inputLoss = Sum(Product(MinimumNormalFloat, Sum(left, right)),
                        Product(MinimumNormalFloat, MinimumNormalFloat));
                    var operationLoss = Sum(Product(Scalar.Float32RoundingUnit, Sum(product, inputLoss)), MinimumNormalFloat);
                    roundoff = Sum(roundoff, Sum(inputLoss, operationLoss));
                    RequireFloatMagnitude(Sum(product, Sum(inputLoss, operationLoss)));
                }
                for (var addition = 0; addition < 3; addition++)
                {
                    var flushedInputs = Product(2, MinimumNormalFloat);
                    var operationLoss = Sum(Product(Scalar.Float32RoundingUnit,
                        Sum(absoluteSum, Sum(roundoff, flushedInputs))), MinimumNormalFloat);
                    roundoff = Sum(roundoff, Sum(flushedInputs, operationLoss));
                }
                // An arbitrary legal association may form the entire absolute sum before cancellation.
                RequireFloatMagnitude(Sum(absoluteSum, roundoff));
                var reference = result[row * 4 + column];
                var value = new Scalar(reference.Value, reference.First, reference.Second, Sum(reference.Error, roundoff));
                RequireFloatRange(value);
                result[row * 4 + column] = value;
            }
        return result;
    }

    /// <summary>Extracts immutable reference intervals with the exact affine border.</summary>
    internal static SceneAffineMatrixEnvelope Envelope(Scalar[] matrix) => new(matrix.Select(value => value.Value).ToArray());

    /// <summary>Extracts twelve finite error bounds and four structural zeros.</summary>
    internal static double[] Errors(Scalar[] matrix) => matrix.Select(value => value.Error).ToArray();

    /// <summary>Checks that every actual matrix component is within the finite binary32 domain.</summary>
    internal static void RequireFloatMatrix(Scalar[] matrix)
    {
        foreach (var value in matrix) RequireFloatRange(value);
    }

    /// <summary>Adds nonnegative error bounds upward, retaining a provably exact zero without artificial subnormal noise.</summary>
    internal static double Sum(double first, double second)
    {
        if (first <= 0) return second;
        return second <= 0 ? first : (Bound.Exact(first) + Bound.Exact(second)).High;
    }

    /// <summary>Multiplies nonnegative bounds upward with exact-zero handling.</summary>
    private static double Product(double first, double second) => first <= 0 || second <= 0 ? 0 :
        (Bound.Exact(first) * Bound.Exact(second)).High;

    /// <summary>Bounds the actual operand magnitude after inherited errors.</summary>
    private static double Magnitude(Scalar value) => Sum(value.Value.Magnitude(), value.Error);

    /// <summary>Charges one PC53 rounded product without a premature Float32 store.</summary>
    private static Scalar NativeTerm(Scalar left, Scalar right) => left.Multiply(right).Round(DoubleRoundoff, double.Epsilon);

    /// <summary>Rejects an error or value interval that cannot represent finite matrix arithmetic.</summary>
    private static void RequireFloatRange(Scalar value)
    {
        value.RequireFinite();
        RequireFloatMagnitude(Magnitude(value));
    }

    /// <summary>Rejects possible intermediate overflow before a bound can authorize conversion.</summary>
    private static void RequireFloatMagnitude(double magnitude)
    {
        if (!double.IsFinite(magnitude) || magnitude > float.MaxValue)
            throw new NotSupportedException("Hierarchy arithmetic has no finite Float32 enclosure.");
    }

    /// <summary>Creates an exact affine identity without executing a parent multiplication.</summary>
    internal static Scalar[] Identity()
    {
        var result = new Scalar[16];
        for (var index = 0; index < result.Length; index++) result[index] = Scalar.Constant(index % 5 == 0 ? 1 : 0);
        return result;
    }
}
