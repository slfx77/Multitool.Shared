// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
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
        {
            result[index] = new Scalar(envelope.Components[index], Bound.Exact(0), Bound.Exact(0), errors?[index] ?? 0);
        }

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
            for (var lane = 1; lane < 4; lane++)
            {
                value = value.Add(local[row * 4 + lane].Multiply(parent[lane * 4 + column]));
            }

            value.RequireFinite();
            result[row * 4 + column] = value;
        }

        return result;
    }

    /// <summary>Encloses the qualified Granny parent-reduction schedule, including its intermediate translation store.</summary>
    /// <param name="local">Sixteen local references and inherited errors for stored source operands.</param>
    /// <param name="parent">Sixteen corresponding parent references and inherited errors.</param>
    /// <returns>The unchanged native reference and derivatives with separately bounded runtime error.</returns>
    /// <exception cref="NotSupportedException">The original native finite arithmetic admission fails.</exception>
    /// <remarks>
    ///     The complete original schedule is admitted before optional binade-specific store bounds are
    ///     evaluated. Both translation stores remain in their original order, with gradual underflow. Destination
    ///     Float32 reduction orders and denormal-flushing allowances are independent of this source refinement.
    /// </remarks>
    internal static Scalar[] NativeProduct(Scalar[] local, Scalar[] parent)
    {
        var result = NativeProductCore(local, parent, false);
        try
        {
            var refined = NativeProductCore(local, parent, true);
            for (var index = 0; index < result.Length; index++)
            {
                var original = result[index];
                result[index] = new Scalar(original.Value, original.First, original.Second,
                    Math.Min(original.Error, refined[index].Error));
            }
        }
        catch (NotSupportedException)
        {
            // Original admission is complete; unavailable optional rounding evidence retains that proof.
        }

        return result;
    }

    /// <summary>Retains an asymmetric runtime image while preserving the qualified native proof and original reference.</summary>
    /// <param name="local">Original local references and errors.</param>
    /// <param name="parent">Original parent references and errors.</param>
    /// <param name="localRuntime">Independent actual local matrix envelope for the same window.</param>
    /// <param name="parentRuntime">Independent actual parent matrix envelope for that window.</param>
    /// <param name="runtime">Receives the valid original runtime hull intersected with the optional native image.</param>
    /// <returns>The original Taylor fields with errors only reduced by an independently valid image.</returns>
    /// <remarks>
    ///     The image pass executes the same PC53 products, ordered sums and translation's intermediate Float32 store.
    ///     Its Error belongs to its image reference and is never copied into the original hierarchy proof.
    /// </remarks>
    internal static Scalar[] NativeProduct(Scalar[] local, Scalar[] parent, SceneAffineMatrixEnvelope localRuntime,
        SceneAffineMatrixEnvelope parentRuntime, out SceneAffineMatrixEnvelope runtime)
    {
        var result = NativeProduct(local, parent);
        runtime = RuntimeEnvelope(result);
        try
        {
            var actualLocal = Nodes(RuntimeEnvelope(local, localRuntime));
            var actualParent = Nodes(RuntimeEnvelope(parent, parentRuntime));
            var imageProof = NativeProduct(actualLocal, actualParent);
            runtime = RefineRuntime(result, RuntimeEnvelope(imageProof));
        }
        catch (NotSupportedException)
        {
            // The original native proof succeeded. Optional image arithmetic cannot invalidate that fallback.
        }

        return result;
    }

    /// <summary>Evaluates the exact qualified native operation order with the selected store bound.</summary>
    /// <param name="local">Original stored local operands.</param>
    /// <param name="parent">Original stored parent operands.</param>
    /// <param name="refineStores">Whether to narrow only the rounding allowance at the existing store boundaries.</param>
    /// <returns>Sixteen completed native scalars, or an exception on the selected finite arithmetic domain.</returns>
    /// <exception cref="NotSupportedException">A completed result has no finite Float32 enclosure.</exception>
    private static Scalar[] NativeProductCore(Scalar[] local, Scalar[] parent, bool refineStores)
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

            value = NativeStore(value, refineStores);
            if (row == 3)
            {
                value = NativeStore(value.Add(parent[12 + column]).Round(DoubleRoundoff, double.Epsilon), refineStores);
            }

            RequireFloatRange(value);
            result[row * 4 + column] = value;
        }

        return result;
    }

    /// <summary>Retains incoming error while optionally charging the exact interval's maximum Float32 conversion error.</summary>
    /// <param name="value">The complete pre-store native reference and independently accumulated runtime error.</param>
    /// <param name="refine">Whether the already-admitted optional pass may use the tighter store radius.</param>
    /// <returns>The original store proof or its finite error refinement, with identical Taylor fields.</returns>
    /// <remarks>
    ///     The rounding helper covers every real input in the full widened interval, including gradual
    ///     subnormal rounding. This is not a claim that source and destination stores share a rounding result.
    /// </remarks>
    private static Scalar NativeStore(Scalar value, bool refine)
    {
        var original = value.StoreFloat32();
        if (!refine || !original.IsFinite)
        {
            return original;
        }

        var rounding = Float32RoundingBound.MaximumError(value.LowInclusive, value.HighInclusive);
        var error = Sum(value.Error, rounding);
        return double.IsFinite(error)
            ? new Scalar(original.Value, original.First, original.Second, Math.Min(original.Error, error))
            : original;
    }

    /// <summary>Encloses any four-product, three-add binary32 dot reduction, with optional FMA and subnormal flushing.</summary>
    /// <param name="local">Sixteen row-major references and inherited errors for actual finite Float32 local entries.</param>
    /// <param name="parent">The corresponding parent entries, over the same parameter window.</param>
    /// <returns>Ideal affine products with inherited and newly introduced arithmetic errors kept separate.</returns>
    /// <exception cref="NotSupportedException">A finite Float32 intermediate or result cannot be proved.</exception>
    /// <remarks>
    ///     Actual operands are finite Float32 matrix entries, not arbitrary real numbers within their envelopes. Zero
    ///     products and signed-unit multiplication are numerically exact apart from the retained flushing allowances.
    ///     Other products charge denormal input loss, correctly rounded product error and output flushing. At most k-1
    ///     additions round a nonzero sum of k possibly nonzero products; additions of zero only contribute flushing.
    ///     All three additions' flushing allowances are charged before the remaining rounding, covering any ordering.
    ///     This covers every reduction order and fused subsets, without assuming the source's reduction order. It does not
    ///     cover approximate multiplication, non-nearest rounding, nonfinite intermediates or undocumented local TRS math.
    /// </remarks>
    internal static Scalar[] FloatProduct(Scalar[] local, Scalar[] parent)
    {
        return FloatProductCore(local, parent, true);
    }

    /// <summary>Propagates actual stored matrix images without replacing the common original-reference hierarchy.</summary>
    /// <param name="local">Original local references and complete inherited errors.</param>
    /// <param name="parent">Original parent references and complete inherited errors.</param>
    /// <param name="localRuntime">Independent actual local image for the identical parameter window.</param>
    /// <param name="parentRuntime">Independent actual parent image for that same window.</param>
    /// <param name="runtime">Receives a stored product image intersected with the original valid runtime hull.</param>
    /// <returns>Unchanged Taylor fields with conservative image-refined errors.</returns>
    /// <remarks>
    ///     All original product and reduction overflow checks execute first. Actual operand images may then
    ///     narrow new arithmetic rounding while the unchanged exact product retains every inherited error. One image
    ///     DP per component follows; only a failed optional image retries the old symmetric-image fallback.
    /// </remarks>
    internal static Scalar[] FloatProduct(Scalar[] local, Scalar[] parent, SceneAffineMatrixEnvelope localRuntime,
        SceneAffineMatrixEnvelope parentRuntime, out SceneAffineMatrixEnvelope runtime)
    {
        return FloatProduct(local, parent, localRuntime, parentRuntime, out runtime, Span<double>.Empty);
    }

    /// <summary>Optionally exports the raw dot bounds already evaluated over this product's actual operand images.</summary>
    /// <param name="local">Original local references and inherited errors.</param>
    /// <param name="parent">Original parent references and inherited errors.</param>
    /// <param name="localRuntime">Independent actual local image for this exact product.</param>
    /// <param name="parentRuntime">Independent actual parent image for this exact product.</param>
    /// <param name="runtime">Receives the unchanged completed stored product image.</param>
    /// <param name="dotArithmetic">
    ///     Empty, or sixteen caller-owned scratch lanes receiving raw arithmetic-only DP bounds.
    ///     NaN marks unavailable evidence; no partial result is published if product admission fails.
    /// </param>
    /// <returns>The same scalar proof as the established runtime-image overload.</returns>
    /// <exception cref="ArgumentException">The optional scratch length is neither zero nor sixteen.</exception>
    /// <exception cref="NotSupportedException">Original finite product admission fails.</exception>
    /// <remarks>
    ///     Exported bounds precede inherited errors, copying and image minima. They belong only to the
    ///     intersected actual operand images used here, and are copied out after the complete product succeeds.
    /// </remarks>
    internal static Scalar[] FloatProduct(Scalar[] local, Scalar[] parent, SceneAffineMatrixEnvelope localRuntime,
        SceneAffineMatrixEnvelope parentRuntime, out SceneAffineMatrixEnvelope runtime, Span<double> dotArithmetic)
    {
        if (dotArithmetic.Length is not (0 or 16))
        {
            throw new ArgumentException("Optional dot arithmetic requires sixteen scratch lanes.",
                nameof(dotArithmetic));
        }

        dotArithmetic.Fill(double.NaN);
        var result = FloatProductCore(local, parent, false);
        var actualLocal = RuntimeEnvelope(local, localRuntime);
        var actualParent = RuntimeEnvelope(parent, parentRuntime);
        var preparedArithmetic = dotArithmetic.IsEmpty ? Span<double>.Empty : stackalloc double[16];
        RefineFloatArithmetic(local, parent, actualLocal, actualParent, result, preparedArithmetic);
        var images = RuntimeEnvelope(result).Components.ToArray();
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 3; column++)
        {
            var index = row * 4 + column;
            if (SceneHierarchyFloatImages.TryImage(actualLocal, actualParent, row, column, out var image) &&
                TryIntersect(images[index], image, out var intersection))
            {
                images[index] = intersection;
                continue;
            }

            // Retain the established overload's optional proof when no independent actual image is available.
            if (SceneHierarchyFloatImages.TryError(local, parent, row, column, result[index], out var error))
            {
                var value = result[index];
                result[index] = new Scalar(value.Value, value.First, value.Second, Math.Min(value.Error, error));
                images[index] = RuntimeBounds(result[index]);
            }
        }

        runtime = RefineRuntime(result, new SceneAffineMatrixEnvelope(images));
        preparedArithmetic.CopyTo(dotArithmetic);
        return result;
    }

    /// <summary>Bounds only newly introduced rounding over independently retained actual operand images.</summary>
    /// <param name="local">Original local references with every inherited component error.</param>
    /// <param name="parent">Original parent references and inherited errors for the same parameter window.</param>
    /// <param name="actualLocal">Qualified actual local image intersected with its original runtime hull.</param>
    /// <param name="actualParent">Qualified actual parent image intersected with its original runtime hull.</param>
    /// <param name="result">Completed original finite proof whose errors may be reduced without changing Taylor fields.</param>
    /// <param name="dotArithmetic">
    ///     Optional sixteen-lane scratch receiving raw arithmetic-only bounds, or NaN on incomplete
    ///     evaluation.
    /// </param>
    /// <remarks>
    ///     The unchanged exact product propagates operand errors against the original reference. Error-free nodes of
    ///     the actual images serve only as rounding domains for the existing dot DP; their reference or error is never
    ///     substituted for inherited evidence. This retains every association, fused subset and denormal-flushing
    ///     allowance. A complete same-cell store domain may tighten rounding after original admission; exported raw
    ///     scratch retains its established half-spacing proof. Unsupported optional arithmetic leaves the original
    ///     proof intact. Work and storage are O(1) for sixteen affine lanes and fixed-size four-product dots;
    ///     every original finite check precedes this call.
    /// </remarks>
    private static void RefineFloatArithmetic(Scalar[] local, Scalar[] parent,
        SceneAffineMatrixEnvelope actualLocal, SceneAffineMatrixEnvelope actualParent, Scalar[] result,
        Span<double> dotArithmetic)
    {
        dotArithmetic.Clear();
        try
        {
            var inherited = ExactProduct(local, parent);
            var localOperands = Nodes(actualLocal);
            var parentOperands = Nodes(actualParent);
            for (var row = 0; row < 4; row++)
            for (var column = 0; column < 3; column++)
            {
                var index = row * 4 + column;
                var arithmetic =
                    SceneHierarchyDotArithmetic.EncloseWithinCells(localOperands, parentOperands, row, column);
                if (!dotArithmetic.IsEmpty)
                {
                    dotArithmetic[index] =
                        SceneHierarchyDotArithmetic.Enclose(localOperands, parentOperands, row, column);
                }

                var candidate = Sum(inherited[index].Error, arithmetic);
                if (!double.IsFinite(candidate))
                {
                    continue;
                }

                var original = result[index];
                result[index] = new Scalar(original.Value, original.First, original.Second,
                    Math.Min(original.Error, candidate));
            }
        }
        catch (NotSupportedException)
        {
            dotArithmetic.Fill(double.NaN);
            // Optional rounding-domain work cannot invalidate the already admitted original product.
        }
    }

    /// <summary>Runs unchanged admission and arithmetic bounds, optionally retaining the original symmetric image refinement.</summary>
    /// <param name="local">Original local references/errors.</param>
    /// <param name="parent">Original parent references/errors.</param>
    /// <param name="includeImages">Whether this is the existing overload without separately retained images.</param>
    /// <returns>The original component proof before any separately supplied image is considered.</returns>
    private static Scalar[] FloatProductCore(Scalar[] local, Scalar[] parent, bool includeImages)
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
                {
                    operationLoss = Sum(Product(Scalar.Float32RoundingUnit, Sum(product, inputLoss)), operationLoss);
                }

                roundoff = Sum(roundoff, Sum(inputLoss, operationLoss));
                RequireFloatMagnitude(Sum(product, Sum(inputLoss, operationLoss)));
            }

            // Moving every possible addition flush before all remaining normal roundings safely covers
            // associations which first add zero terms and perform the last nonzero addition afterward.
            if (activeProducts > 0)
            {
                roundoff = Sum(roundoff, Product(9, MinimumNormalFloat));
            }

            for (var addition = 1; addition < activeProducts; addition++)
            {
                roundoff = Sum(roundoff, Product(Scalar.Float32RoundingUnit, Sum(absoluteSum, roundoff)));
            }

            // An arbitrary legal association may form the entire absolute sum before cancellation.
            RequireFloatMagnitude(Sum(absoluteSum, roundoff));
            if (activeProducts > 1)
            {
                roundoff = Math.Min(roundoff, SceneHierarchyDotArithmetic.Enclose(local, parent, row, column));
            }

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
            {
                value = new Scalar(value.Value, value.First, value.Second, Math.Min(value.Error, copiedError));
            }

            if (includeImages &&
                SceneHierarchyFloatImages.TryError(local, parent, row, column, reference, out var imageError))
            {
                value = new Scalar(value.Value, value.First, value.Second, Math.Min(value.Error, imageError));
            }

            result[row * 4 + column] = value;
        }

        return result;
    }

    /// <summary>Retains a complete actual matrix hull, optionally intersecting another independently proved image.</summary>
    /// <param name="matrix">Sixteen affine scalar references with complete runtime errors.</param>
    /// <param name="candidate">An optional runtime image for the same source, space and parameter window.</param>
    /// <returns>An immutable finite hull; a disjoint or out-of-range optional candidate preserves the original hull.</returns>
    /// <remarks>
    ///     These are runtime values, not replacement references. Structural affine lanes remain exact. The
    ///     scalar finite checks precede intersection. A conservative reference-plus-error hull can exceed Float32 even
    ///     when every actual matrix is finite; product methods retain their own original Float32 admission separately.
    /// </remarks>
    internal static SceneAffineMatrixEnvelope RuntimeEnvelope(Scalar[] matrix,
        SceneAffineMatrixEnvelope? candidate = null)
    {
        var bounds = new Bound[16];
        var intersections = new Bound[16];
        var validCandidate = candidate is not null;
        for (var index = 0; index < bounds.Length; index++)
        {
            matrix[index].RequireFinite();
            bounds[index] = RuntimeBounds(matrix[index]);
            if (candidate is not null &&
                !TryIntersect(bounds[index], candidate.Components[index], out intersections[index]))
            {
                validCandidate = false;
            }
        }

        return new SceneAffineMatrixEnvelope(validCandidate ? intersections : bounds);
    }

    /// <summary>Charges actual-image distance only against unchanged references, retaining both independent bounds.</summary>
    /// <param name="result">The original finite proof, whose Taylor fields are never changed.</param>
    /// <param name="candidate">A complete independently proved actual image.</param>
    /// <returns>The resulting actual hull after the original and refined error bounds are intersected.</returns>
    private static SceneAffineMatrixEnvelope RefineRuntime(Scalar[] result, SceneAffineMatrixEnvelope candidate)
    {
        var image = RuntimeEnvelope(result, candidate);
        for (var index = 0; index < result.Length; index++)
        {
            var original = result[index];
            var error = (image.Components[index] - original.Value).Magnitude();
            if (double.IsFinite(error))
            {
                result[index] = new Scalar(original.Value, original.First, original.Second,
                    Math.Min(original.Error, error));
            }
        }

        return RuntimeEnvelope(result, image);
    }

    /// <summary>Extracts a scalar's full actual interval without widening error-free structural affine constants.</summary>
    /// <param name="value">An already finite reference and its nonnegative runtime error.</param>
    /// <returns>The original value hull, or the outward reference-plus-error hull.</returns>
    private static Bound RuntimeBounds(Scalar value)
    {
        return value.Error <= 0
            ? value.Value
            : Bound.FromBounds(value.LowInclusive, value.HighInclusive);
    }

    /// <summary>Intersects two valid runtime enclosures without accepting a nonfinite or contradictory optional image.</summary>
    /// <param name="original">The original admitted hull.</param>
    /// <param name="candidate">An independently proved image.</param>
    /// <param name="intersection">Receives their common hull only on success.</param>
    /// <returns>Whether both finite Float32 ranges have a nonempty intersection.</returns>
    private static bool TryIntersect(Bound original, Bound candidate, out Bound intersection)
    {
        intersection = default;
        if (!double.IsFinite(candidate.Low) || !double.IsFinite(candidate.High) || candidate.Low > candidate.High ||
            candidate.Low < -float.MaxValue || candidate.High > float.MaxValue)
        {
            return false;
        }

        var low = Math.Max(original.Low, candidate.Low);
        var high = Math.Min(original.High, candidate.High);
        if (low > high)
        {
            return false;
        }

        intersection = Bound.FromBounds(low, high);
        return true;
    }

    /// <summary>Recognizes a structural real-reference constant without using the runtime Float32 lattice.</summary>
    /// <param name="value">An enclosed runtime Float32 operand.</param>
    /// <param name="constant">Exact structural value.</param>
    /// <returns>Whether the reference and runtime are both exactly the supplied value throughout the window.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact singleton constants and zero inherited error are required to remove a rounding operation; an epsilon would be unsound.")]
    private static bool IsReferenceConstant(Scalar value, double constant)
    {
        return value.Error.Equals(0d) && value.Value.Low.Equals(constant) && value.Value.High.Equals(constant);
    }

    /// <summary>Proves a zero or signed-unit actual operand even when outward reference arithmetic introduced width.</summary>
    /// <param name="value">An enclosure whose actual values are already finite Float32 matrix entries.</param>
    /// <param name="constant">The requested numeric zero, positive one or negative one.</param>
    /// <returns>Whether the complete runtime interval admits only the requested representable Float32 value.</returns>
    /// <remarks>
    ///     The interval must contain the constant and exclude both adjacent Float32 values strictly. Exact
    ///     binary64 neighbor constants avoid host Float32 conversion or denormal-mode dependence. Inherited error and
    ///     reference derivatives remain intact; this proof only removes an inapplicable new rounding operation.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact zero and signed-one constants select their exact adjacent Float32 values; approximate equality would select the wrong lattice interval.")]
    internal static bool IsRuntimeConstant(Scalar value, double constant)
    {
        if (IsReferenceConstant(value, constant))
        {
            return true;
        }

        var low = value.LowInclusive;
        var high = value.HighInclusive;
        if (low > constant || high < constant)
        {
            return false;
        }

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
        else
        {
            return false;
        }

        return low > previous && high < next;
    }

    /// <summary>Recognizes multiplication by signed one without assuming a particular matrix or processor.</summary>
    /// <param name="value">An enclosed runtime Float32 operand.</param>
    /// <returns>Whether multiplication can only copy or negate the other Float32 operand.</returns>
    private static bool IsUnit(Scalar value)
    {
        return IsRuntimeConstant(value, 1) || IsRuntimeConstant(value, -1);
    }

    /// <summary>Extracts immutable reference intervals with the exact affine border.</summary>
    internal static SceneAffineMatrixEnvelope Envelope(Scalar[] matrix)
    {
        return new SceneAffineMatrixEnvelope(matrix.Select(value => value.Value).ToArray());
    }

    /// <summary>Extracts twelve finite error bounds and four structural zeros.</summary>
    internal static double[] Errors(Scalar[] matrix)
    {
        return matrix.Select(value => value.Error).ToArray();
    }

    /// <summary>Checks that every actual matrix component is within the finite binary32 domain.</summary>
    internal static void RequireFloatMatrix(Scalar[] matrix)
    {
        foreach (var value in matrix)
        {
            RequireFloatRange(value);
        }
    }

    /// <summary>Adds nonnegative error bounds upward, retaining a provably exact zero without artificial subnormal noise.</summary>
    internal static double Sum(double first, double second)
    {
        if (first <= 0)
        {
            return second;
        }

        return second <= 0 ? first : (Bound.Exact(first) + Bound.Exact(second)).High;
    }

    /// <summary>Multiplies nonnegative bounds upward with exact-zero handling.</summary>
    /// <param name="first">First nonnegative magnitude bound.</param>
    /// <param name="second">Second magnitude bound.</param>
    /// <returns>The outward upper product, preserving an exactly zero magnitude.</returns>
    internal static double Product(double first, double second)
    {
        return first <= 0 || second <= 0 ? 0 : (Bound.Exact(first) * Bound.Exact(second)).High;
    }

    /// <summary>Bounds the actual operand magnitude after inherited errors.</summary>
    private static double Magnitude(Scalar value)
    {
        return Sum(value.Value.Magnitude(), value.Error);
    }

    /// <summary>Charges one PC53 rounded product without a premature Float32 store.</summary>
    private static Scalar NativeTerm(Scalar left, Scalar right)
    {
        return left.Multiply(right).Round(DoubleRoundoff, double.Epsilon);
    }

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
        {
            throw new NotSupportedException("Hierarchy arithmetic has no finite Float32 enclosure.");
        }
    }

    /// <summary>Creates an exact affine identity without executing a parent multiplication.</summary>
    internal static Scalar[] Identity()
    {
        var result = new Scalar[16];
        for (var index = 0; index < result.Length; index++)
        {
            result[index] = Scalar.Constant(index % 5 == 0 ? 1 : 0);
        }

        return result;
    }
}
