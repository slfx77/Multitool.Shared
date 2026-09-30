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
    /// <param name="local">Sixteen row-major references and inherited errors for actual finite Float32 local entries.</param>
    /// <param name="parent">The corresponding parent entries, over the same parameter window.</param>
    /// <returns>Ideal affine products with inherited and newly introduced arithmetic errors kept separate.</returns>
    /// <exception cref="NotSupportedException">A finite Float32 intermediate or result cannot be proved.</exception>
    /// <remarks>
    /// Actual operands are finite Float32 matrix entries, not arbitrary real numbers within their envelopes. Zero
    /// products and signed-unit multiplication are numerically exact apart from the retained flushing allowances.
    /// Other products charge denormal input loss, correctly rounded product error and output flushing. At most k-1
    /// additions round a nonzero sum of k possibly nonzero products; additions of zero only contribute flushing.
    /// All three additions' flushing allowances are charged before the remaining rounding, covering any ordering.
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
                var activeProducts = 0;
                var structuralZero = true;
                for (var lane = 0; lane < 4; lane++)
                {
                    var leftValue = local[row * 4 + lane];
                    var rightValue = parent[lane * 4 + column];
                    if (IsRuntimeConstant(leftValue, 0) || IsRuntimeConstant(rightValue, 0))
                    {
                        structuralZero &= IsReferenceConstant(leftValue, 0) || IsReferenceConstant(rightValue, 0);
                        continue;
                    }
                    activeProducts++;
                    var left = Magnitude(leftValue);
                    var right = Magnitude(rightValue);
                    var product = Product(left, right);
                    absoluteSum = Sum(absoluteSum, product);
                    var inputLoss = Sum(Product(MinimumNormalFloat, Sum(left, right)),
                        Product(MinimumNormalFloat, MinimumNormalFloat));
                    var operationLoss = MinimumNormalFloat;
                    if (!IsUnit(leftValue) && !IsUnit(rightValue))
                        operationLoss = Sum(Product(Scalar.Float32RoundingUnit, Sum(product, inputLoss)), operationLoss);
                    roundoff = Sum(roundoff, Sum(inputLoss, operationLoss));
                    RequireFloatMagnitude(Sum(product, Sum(inputLoss, operationLoss)));
                }
                // Moving every possible addition flush before all remaining normal roundings safely covers
                // associations which first add zero terms and perform the last nonzero addition afterward.
                if (activeProducts > 0) roundoff = Sum(roundoff, Product(9, MinimumNormalFloat));
                for (var addition = 1; addition < activeProducts; addition++)
                {
                    roundoff = Sum(roundoff, Product(Scalar.Float32RoundingUnit, Sum(absoluteSum, roundoff)));
                }
                // An arbitrary legal association may form the entire absolute sum before cancellation.
                RequireFloatMagnitude(Sum(absoluteSum, roundoff));
                if (activeProducts > 1)
                    roundoff = Math.Min(roundoff, SceneHierarchyDotArithmetic.Enclose(local, parent, row, column));
                var reference = result[row * 4 + column];
                var value = new Scalar(reference.Value, reference.First, reference.Second, Sum(reference.Error, roundoff));
                if (activeProducts == 0)
                {
                    // Structural zero retains the original exact-zero behavior. A Float32-lattice proof may
                    // instead establish actual zero around a nonzero ideal reference: retain that reference
                    // and derivatives, charging its entire distance to the independently proved actual zero.
                    value = structuralZero
                        ? new Scalar(Bound.Exact(0), reference.First, reference.Second, 0)
                        : new Scalar(reference.Value, reference.First, reference.Second, reference.Value.Magnitude());
                }
                RequireFloatRange(value);
                if (SceneHierarchyFloatCopy.TryEnclose(local, parent, row, column, reference, out var copiedError))
                    value = new Scalar(value.Value, value.First, value.Second, Math.Min(value.Error, copiedError));
                if (SceneHierarchyFloatImages.TryError(local, parent, row, column, reference, out var imageError))
                    value = new Scalar(value.Value, value.First, value.Second, Math.Min(value.Error, imageError));
                result[row * 4 + column] = value;
            }
        return result;
    }

    /// <summary>Recognizes a structural real-reference constant without using the runtime Float32 lattice.</summary>
    /// <param name="value">An enclosed runtime Float32 operand.</param><param name="constant">Exact structural value.</param>
    /// <returns>Whether the reference and runtime are both exactly the supplied value throughout the window.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Exact singleton constants and zero inherited error are required to remove a rounding operation; an epsilon would be unsound.")]
    private static bool IsReferenceConstant(Scalar value, double constant) =>
        value.Error.Equals(0d) && value.Value.Low.Equals(constant) && value.Value.High.Equals(constant);

    /// <summary>Proves a zero or signed-unit actual operand even when outward reference arithmetic introduced width.</summary>
    /// <param name="value">An enclosure whose actual values are already finite Float32 matrix entries.</param>
    /// <param name="constant">The requested numeric zero, positive one or negative one.</param>
    /// <returns>Whether the complete runtime interval admits only the requested representable Float32 value.</returns>
    /// <remarks>The interval must contain the constant and exclude both adjacent Float32 values strictly. Exact
    /// binary64 neighbor constants avoid host Float32 conversion or denormal-mode dependence. Inherited error and
    /// reference derivatives remain intact; this proof only removes an inapplicable new rounding operation.</remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Exact zero and signed-one constants select their exact adjacent Float32 values; approximate equality would select the wrong lattice interval.")]
    internal static bool IsRuntimeConstant(Scalar value, double constant)
    {
        if (IsReferenceConstant(value, constant)) return true;
        var low = value.LowInclusive;
        var high = value.HighInclusive;
        if (low > constant || high < constant) return false;
        double previous, next;
        if (constant.Equals(0d))
        {
            previous = -Math.ScaleB(1d, -149);
            next = Math.ScaleB(1d, -149);
        }
        else if (constant.Equals(1d))
        {
            previous = 1 - Math.ScaleB(1d, -24);
            next = 1 + Math.ScaleB(1d, -23);
        }
        else if (constant.Equals(-1d))
        {
            previous = -1 - Math.ScaleB(1d, -23);
            next = -1 + Math.ScaleB(1d, -24);
        }
        else return false;
        return low > previous && high < next;
    }

    /// <summary>Recognizes multiplication by signed one without assuming a particular matrix or processor.</summary>
    /// <param name="value">An enclosed runtime Float32 operand.</param>
    /// <returns>Whether multiplication can only copy or negate the other Float32 operand.</returns>
    private static bool IsUnit(Scalar value) => IsRuntimeConstant(value, 1) || IsRuntimeConstant(value, -1);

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
    /// <param name="first">First nonnegative magnitude bound.</param><param name="second">Second magnitude bound.</param>
    /// <returns>The outward upper product, preserving an exactly zero magnitude.</returns>
    internal static double Product(double first, double second) => first <= 0 || second <= 0 ? 0 :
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
