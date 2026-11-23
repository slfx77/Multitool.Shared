// SPDX-License-Identifier: 0BSD

using System.Numerics;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses Blender 5.1.1's checked Float32 four-by-four inverse and object-world safe retry.</summary>
/// <remarks>
///     Blender's intern/eigen/intern/matrix.cc and blenlib/intern/math_matrix.cc use computeInverseWithCheck
///     with threshold zero. Its pinned Eigen revision is 8a1083e9bf41b91fdea6546681f806154efdc25a.
///     Eigen LU/Determinant.h supplies the scalar branch predicate; LU/arch/InverseSize4.h supplies the
///     separate SSE block inverse. These two determinants are not interchangeable. The Windows x86 profile includes
///     nearest-even stores, optional subnormal flushing, scalar contraction and, by default, either packet division or
///     the enabled RCPPS/two-FMA reciprocal refinement. A qualified schedule admits division alone; it is valid only
///     for the executable it was measured for, see BlendRuntimeQualification. Arbitrary reassociation and non-x86 inverse
///     kernels
///     are not included. Windows clang-cl explicitly disables implicit packet contraction in platform_win32.cmake;
///     explicit Eigen scalar multiply-adds are enclosed separately. All retained arithmetic must remain finite; uncertain
///     predicates and unsupported
///     reciprocal domains are conservatively refused, rather than silently selecting a fallback.
///     https://github.com/blender/blender/blob/v5.1.1/intern/eigen/intern/matrix.cc .
///     https://gitlab.com/libeigen/eigen/-/blob/8a1083e9bf41b91fdea6546681f806154efdc25a/Eigen/src/LU/arch/InverseSize4.h
///     .
///     Both public entry points use constant-size scratch and perform at most two fixed inverse graphs.
/// </remarks>
internal static class BlendMatrixInverseBounds
{
    /// <summary>Encloses the direct checked inverse, retaining the all-zero matrix on a proved singular predicate.</summary>
    /// <param name="matrix">Actual stored input matrix ranges, including all nonaffine lanes.</param>
    /// <param name="token">Cancels fixed-size arithmetic before the completed owner is published.</param>
    /// <returns>Actual native output lanes; the last column is never normalized to an affine border.</returns>
    /// <exception cref="NotSupportedException">A whole finite branch or reciprocal domain cannot be established.</exception>
    internal static BlendMatrixEnvelope Enclose(BlendMatrixEnvelope matrix, CancellationToken token)
    {
        return Enclose(matrix, BlendInverseReciprocalSchedule.Admitted, token);
    }

    /// <summary>Encloses the direct checked inverse under one reciprocal schedule.</summary>
    /// <param name="matrix">Actual stored input matrix ranges, including all nonaffine lanes.</param>
    /// <param name="schedule">The reciprocal outcomes to cover; a qualified schedule binds the executable.</param>
    /// <param name="token">Cancels fixed-size arithmetic before the completed owner is published.</param>
    /// <returns>Actual native output lanes; the last column is never normalized to an affine border.</returns>
    internal static BlendMatrixEnvelope Enclose(BlendMatrixEnvelope matrix, BlendInverseReciprocalSchedule schedule,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        token.ThrowIfCancellationRequested();
        var result = Checked(matrix, schedule, token);
        token.ThrowIfCancellationRequested();
        return result ?? BlendMatrixEnvelope.FromMatrix(default);
    }

    /// <summary>Retains the same direct inverse and optional evidence of its single packet reciprocal operand.</summary>
    /// <param name="matrix">Actual stored input ranges, including all sixteen lanes.</param>
    /// <param name="witness">Optional same-owner evidence; a singular return has no reciprocal witness.</param>
    /// <param name="token">Cancels the original graph and optional fixed-size evidence before publication.</param>
    /// <returns>The unchanged direct inverse enclosure, including the original singular policy.</returns>
    internal static BlendMatrixEnvelope Enclose(BlendMatrixEnvelope matrix,
        out BlendMatrixInverseWitness? witness, CancellationToken token)
    {
        return Enclose(matrix, BlendInverseReciprocalSchedule.Admitted, out witness, token);
    }

    /// <summary>Retains the direct inverse under one reciprocal schedule and optional evidence of its reciprocal.</summary>
    internal static BlendMatrixEnvelope Enclose(BlendMatrixEnvelope matrix, BlendInverseReciprocalSchedule schedule,
        out BlendMatrixInverseWitness? witness, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        token.ThrowIfCancellationRequested();
        witness = null;
        Span<B> numerator = stackalloc B[16];
        var result = Checked(matrix, numerator, schedule, out var reciprocal, token);
        var candidate = result is null
            ? null
            : BlendMatrixInverseWitness.TryCreate(matrix, result, numerator, reciprocal, token);
        token.ThrowIfCancellationRequested();
        witness = candidate;
        return result ?? BlendMatrixEnvelope.FromMatrix(default);
    }

    /// <summary>Encloses object world_to_object's direct attempt, stored diagonal perturbation, and final identity fallback.</summary>
    /// <param name="matrix">The complete evaluated object-to-world matrix domain.</param>
    /// <param name="token">Cancels either fixed inverse attempt before publication.</param>
    /// <returns>The unchanged successful native inverse, perturbed inverse, or proved identity fallback.</returns>
    /// <remarks>math_matrix_c.cc invert_m4_m4_safe adds exactly 1e-8f to only the first three diagonals after failure.</remarks>
    internal static BlendMatrixEnvelope EncloseObjectWorld(BlendMatrixEnvelope matrix, CancellationToken token)
    {
        return EncloseObjectWorld(matrix, BlendInverseReciprocalSchedule.Admitted, token);
    }

    /// <summary>Encloses object world_to_object's direct attempt, retry and fallback under one reciprocal schedule.</summary>
    internal static BlendMatrixEnvelope EncloseObjectWorld(BlendMatrixEnvelope matrix,
        BlendInverseReciprocalSchedule schedule, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        token.ThrowIfCancellationRequested();
        var result = Checked(matrix, schedule, token);
        if (result is null)
        {
            var perturbed = matrix.Components.ToArray();
            for (var axis = 0; axis < 3; axis++)
            {
                perturbed[axis * 5] = Add(perturbed[axis * 5], B.Exact(1e-8f));
            }

            result = Checked(new BlendMatrixEnvelope(perturbed), schedule, token) ??
                     BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        }

        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>
    ///     Retains reciprocal evidence only for a successful direct object-world inverse; safe retries keep their
    ///     original result.
    /// </summary>
    internal static BlendMatrixEnvelope EncloseObjectWorld(BlendMatrixEnvelope matrix,
        out BlendMatrixInverseWitness? witness, CancellationToken token)
    {
        return EncloseObjectWorld(matrix, BlendInverseReciprocalSchedule.Admitted, out witness, token);
    }

    /// <summary>Retains reciprocal evidence for a successful direct object-world inverse under one schedule.</summary>
    internal static BlendMatrixEnvelope EncloseObjectWorld(BlendMatrixEnvelope matrix,
        BlendInverseReciprocalSchedule schedule, out BlendMatrixInverseWitness? witness, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        token.ThrowIfCancellationRequested();
        witness = null;
        Span<B> numerator = stackalloc B[16];
        var result = Checked(matrix, numerator, schedule, out var reciprocal, token);
        BlendMatrixInverseWitness? candidate = null;
        if (result is null)
        {
            var perturbed = matrix.Components.ToArray();
            for (var axis = 0; axis < 3; axis++)
            {
                perturbed[axis * 5] = Add(perturbed[axis * 5], B.Exact(1e-8f));
            }

            result = Checked(new BlendMatrixEnvelope(perturbed), schedule, token) ??
                     BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        }
        else
        {
            candidate = BlendMatrixInverseWitness.TryCreate(matrix, result, numerator, reciprocal, token);
        }

        token.ThrowIfCancellationRequested();
        witness = candidate;
        return result;
    }

    /// <summary>Uses the actual stored scalar determinant solely to select the inverse or singular return.</summary>
    private static BlendMatrixEnvelope? Checked(BlendMatrixEnvelope matrix, BlendInverseReciprocalSchedule schedule,
        CancellationToken token)
    {
        return Checked(matrix, [], schedule, out _, token);
    }

    /// <summary>Captures optional operands only after the unchanged scalar predicate selects the packet inverse.</summary>
    private static BlendMatrixEnvelope? Checked(BlendMatrixEnvelope matrix, Span<B> numerator,
        BlendInverseReciprocalSchedule schedule, out B reciprocal, CancellationToken token)
    {
        reciprocal = default;
        var determinant = PredicateDeterminant(matrix.Components);
        token.ThrowIfCancellationRequested();
        if (determinant.Low > 0 || determinant.High < 0)
        {
            return Inverse(matrix.Components, numerator, schedule, out reciprocal, token);
        }

        if (determinant.Low.Equals(0d) && determinant.High.Equals(0d))
        {
            return null;
        }

        throw new NotSupportedException(
            "The Blender inverse determinant predicate is not stable throughout this matrix domain.");
    }

    /// <summary>Encloses Eigen's row-indexed scalar minors on the column-major view of the scene lanes.</summary>
    private static B PredicateDeterminant(IReadOnlyList<B> matrix)
    {
        var d01 = Minor(matrix, 0, 1);
        var d02 = Minor(matrix, 0, 2);
        var d03 = Minor(matrix, 0, 3);
        var d12 = Minor(matrix, 1, 2);
        var d13 = Minor(matrix, 1, 3);
        var d23 = Minor(matrix, 2, 3);
        var c0 = Triple(matrix, 1, d23, 2, d13, 3, d12);
        var c1 = Triple(matrix, 0, d23, 2, d03, 3, d02);
        var c2 = Triple(matrix, 0, d13, 1, d03, 3, d01);
        var c3 = Triple(matrix, 0, d12, 1, d02, 2, d01);
        return Add(MultiplyAdd(Negate(matrix[12]), c0, Multiply(matrix[13], c1)),
            MultiplyAdd(Negate(matrix[14]), c2, Multiply(matrix[15], c3)));
    }

    /// <summary>Preserves the scalar two-product subtraction, including permitted contraction of either product.</summary>
    private static B Minor(IReadOnlyList<B> matrix, int first, int second)
    {
        return A.Store(A.Difference(A.Optional(A.Multiply(A.Input(matrix[first]), A.Input(matrix[4 + second]))),
            A.Optional(A.Multiply(A.Input(matrix[second]), A.Input(matrix[4 + first])))));
    }

    /// <summary>Preserves the inner then outer scalar multiply-add grouping of a three-row minor.</summary>
    private static B Triple(IReadOnlyList<B> matrix, int first, B a, int second, B b, int third, B c)
    {
        return MultiplyAdd(matrix[8 + first], a,
            MultiplyAdd(Negate(matrix[8 + second]), b, Multiply(matrix[8 + third], c)));
    }

    /// <summary>Executes the pinned packet graph expressed as four ordered two-by-two blocks.</summary>
    private static BlendMatrixEnvelope Inverse(IReadOnlyList<B> matrix, Span<B> numerator,
        BlendInverseReciprocalSchedule schedule, out B reciprocal, CancellationToken token)
    {
        var a = new Block(matrix[0], matrix[1], matrix[4], matrix[5]);
        var b = new Block(matrix[2], matrix[3], matrix[6], matrix[7]);
        var c = new Block(matrix[8], matrix[9], matrix[12], matrix[13]);
        var d = new Block(matrix[10], matrix[11], matrix[14], matrix[15]);
        var ab = AdjacentProduct(a, b);
        var dc = AdjacentProduct(d, c);
        var da = Determinant(a);
        var db = Determinant(b);
        var dcValue = Determinant(c);
        var dd = Determinant(d);
        var firstTrace = Add(Multiply(dc.X00, ab.X00), Multiply(dc.X01, ab.X10));
        var secondTrace = Add(Multiply(dc.X10, ab.X01), Multiply(dc.X11, ab.X11));
        var divisor = Subtract(Add(Multiply(da, dd), Multiply(db, dcValue)), Add(firstTrace, secondTrace));
        reciprocal = Reciprocal(divisor, schedule);
        token.ThrowIfCancellationRequested();
        var upperLeft = Difference(Scale(a, dd), Product(b, dc));
        var upperRight = Difference(Scale(c, db), RightAdjacentProduct(d, ab));
        var lowerLeft = Difference(Scale(b, dcValue), RightAdjacentProduct(a, dc));
        var lowerRight = Difference(Scale(d, da), Product(c, ab));
        var output = new B[16];
        Write(output, 0, 0, upperLeft, reciprocal);
        Write(output, 0, 2, upperRight, reciprocal);
        Write(output, 2, 0, lowerLeft, reciprocal);
        Write(output, 2, 2, lowerRight, reciprocal);
        if (!numerator.IsEmpty)
        {
            WriteNumerator(numerator, 0, 0, upperLeft);
            WriteNumerator(numerator, 0, 2, upperRight);
            WriteNumerator(numerator, 2, 0, lowerLeft);
            WriteNumerator(numerator, 2, 2, lowerRight);
        }

        token.ThrowIfCancellationRequested();
        return new BlendMatrixEnvelope(output);
    }

    /// <summary>Computes adjugate(left) times right with each packet product and subtraction stored.</summary>
    private static Block AdjacentProduct(Block left, Block right)
    {
        return new Block(
            Subtract(Multiply(left.X11, right.X00), Multiply(left.X01, right.X10)),
            Subtract(Multiply(left.X11, right.X01), Multiply(left.X01, right.X11)),
            Subtract(Multiply(left.X00, right.X10), Multiply(left.X10, right.X00)),
            Subtract(Multiply(left.X00, right.X11), Multiply(left.X10, right.X01)));
    }

    /// <summary>Computes left times adjugate(right), retaining the packet graph's subtraction order.</summary>
    private static Block RightAdjacentProduct(Block left, Block right)
    {
        return new Block(
            Subtract(Multiply(left.X00, right.X11), Multiply(left.X01, right.X10)),
            Subtract(Multiply(left.X01, right.X00), Multiply(left.X00, right.X01)),
            Subtract(Multiply(left.X10, right.X11), Multiply(left.X11, right.X10)),
            Subtract(Multiply(left.X11, right.X00), Multiply(left.X10, right.X01)));
    }

    /// <summary>Computes an ordered two-product packet matrix product without replacing it with exact-real algebra.</summary>
    private static Block Product(Block left, Block right)
    {
        return new Block(
            Add(Multiply(left.X00, right.X00), Multiply(left.X01, right.X10)),
            Add(Multiply(left.X00, right.X01), Multiply(left.X01, right.X11)),
            Add(Multiply(left.X10, right.X00), Multiply(left.X11, right.X10)),
            Add(Multiply(left.X10, right.X01), Multiply(left.X11, right.X11)));
    }

    /// <summary>Computes the stored sub-block determinant in its actual packet lane order.</summary>
    private static B Determinant(Block block)
    {
        return Subtract(Multiply(block.X11, block.X00), Multiply(block.X01, block.X10));
    }

    /// <summary>Multiplies all four packet lanes by their retained sub-block determinant.</summary>
    private static Block Scale(Block block, B scalar)
    {
        return new Block(
            Multiply(block.X00, scalar), Multiply(block.X01, scalar), Multiply(block.X10, scalar),
            Multiply(block.X11, scalar));
    }

    /// <summary>Subtracts corresponding stored packet lanes.</summary>
    private static Block Difference(Block left, Block right)
    {
        return new Block(
            Subtract(left.X00, right.X00), Subtract(left.X01, right.X01), Subtract(left.X10, right.X10),
            Subtract(left.X11, right.X11));
    }

    /// <summary>Applies reciprocal sign bits, final packet products and the native adjugate lane permutation.</summary>
    private static void Write(B[] output, int row, int column, Block block, B reciprocal)
    {
        output[row * 4 + column] = Multiply(block.X11, reciprocal);
        output[row * 4 + column + 1] = Multiply(block.X01, Negate(reciprocal));
        output[(row + 1) * 4 + column] = Multiply(block.X10, Negate(reciprocal));
        output[(row + 1) * 4 + column + 1] = Multiply(block.X00, reciprocal);
    }

    /// <summary>Moves only the exact reciprocal sign mask onto the same permuted packet numerator lanes.</summary>
    private static void WriteNumerator(Span<B> output, int row, int column, Block block)
    {
        output[row * 4 + column] = block.X11;
        output[row * 4 + column + 1] = Negate(block.X01);
        output[(row + 1) * 4 + column] = Negate(block.X10);
        output[(row + 1) * 4 + column + 1] = block.X00;
    }

    /// <summary>
    ///     Encloses division and, unless a measured schedule excludes it, the pinned optional RCPPS/two-FMA
    ///     reciprocal refinement on a wholly normal domain.
    /// </summary>
    /// <remarks>
    ///     Intel's RCPPS bound is |e| &lt;= 1.5*2^-12. With normal seed and input, two FMAs compute
    ///     x*(1+round(1-a*x)); the exact relative residual is -e^2. Two nearest-even errors contribute
    ///     at most e*(1+e)*u + (1+e^2+e*(1+e)*u)*u, u=2^-24. Eight u conservatively covers this sum,
    ///     division, and the absolute subnormal flush error in the near-zero first FMA. Seed underflow or
    ///     overflow is refused, including the RCPPS behavior that flushes a tiny reciprocal to zero.
    ///     Division alone is the correctly rounded quotient of every admitted divisor; nearest rounding is monotone,
    ///     so storing the outward exact quotient encloses it. Both schedules share one refusal domain, and the
    ///     division enclosure lies inside the admitted one.
    /// </remarks>
    private static B Reciprocal(B denominator, BlendInverseReciprocalSchedule schedule)
    {
        var negative = denominator.High < 0;
        if (!negative && !(denominator.Low > 0))
        {
            throw new NotSupportedException("The Blender packet inverse divisor can be zero.");
        }

        var magnitude = negative ? Negate(denominator) : denominator;
        const double seedError = 1.5 / 4096;
        const double finalError = 8d / 16_777_216;
        if (magnitude.Low < BlendGrannySrtDestinationArithmetic.MinimumNormal)
        {
            throw new NotSupportedException("The Blender reciprocal input may be subnormal.");
        }

        var exact = B.Exact(1) / magnitude;
        var seed = exact * B.FromBounds(1 - seedError, 1 + seedError);
        if (seed.Low < BlendGrannySrtDestinationArithmetic.MinimumNormal || seed.High > float.MaxValue)
        {
            throw new NotSupportedException("The Blender reciprocal seed may underflow or overflow.");
        }

        var result = schedule switch
        {
            BlendInverseReciprocalSchedule.Division => A.Store(exact),
            BlendInverseReciprocalSchedule.Admitted => A.Store(exact * B.FromBounds(1 - finalError, 1 + finalError)),
            _ => throw new ArgumentOutOfRangeException(nameof(schedule))
        };
        return negative ? Negate(result) : result;
    }

    /// <summary>Preserves the Float32 addition boundary and optional input flushing.</summary>
    private static B Add(B left, B right)
    {
        return A.Store(A.Sum(A.Input(left), A.Input(right)));
    }

    /// <summary>Preserves the Float32 subtraction boundary and optional input flushing.</summary>
    private static B Subtract(B left, B right)
    {
        return A.Store(A.Difference(A.Input(left), A.Input(right)));
    }

    /// <summary>Preserves the Float32 packet multiplication boundary and optional input flushing.</summary>
    private static B Multiply(B left, B right)
    {
        return A.Store(A.Multiply(A.Input(left), A.Input(right)));
    }

    /// <summary>Includes scalar fused and unfused multiply-add evaluation without changing expression grouping.</summary>
    private static B MultiplyAdd(B left, B right, B addend)
    {
        return A.Store(A.Sum(A.Optional(A.Multiply(A.Input(left), A.Input(right))), A.Input(addend)));
    }

    /// <summary>Negates bounds by exact sign reversal, including a retained signed zero.</summary>
    private static B Negate(B value)
    {
        return B.FromBounds(-value.High, -value.Low);
    }

    /// <summary>Retains four ordered packet lanes as one row-major two-by-two block.</summary>
    /// <param name="X00">First row, first column.</param>
    /// <param name="X01">First row, second column.</param>
    /// <param name="X10">Second row, first column.</param>
    /// <param name="X11">Second row, second column.</param>
    private readonly record struct Block(B X00, B X01, B X10, B X11);
}
