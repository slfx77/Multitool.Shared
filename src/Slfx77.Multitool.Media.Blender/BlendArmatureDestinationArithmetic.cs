// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses the stored arithmetic used by Blender's linear armature modifier.</summary>
/// <remarks>
///     The profile is Blender 5.1.1 nearest-even Float32, with optional subnormal flushing and contracted
///     scalar multiply/add operations. It excludes arbitrary reassociation. Both the C matrix product and the C++
///     float4x4 product use the SSE pair reduction: math_matrix_c.cc mul_m4_m4m4, and math_matrix.cc's explicit
///     float4x4 operator* specialization, which replaces BLI_math_matrix_types.hh's ordered loop whenever SSE2 is
///     available. The C++ product forms armature_deform.cc's armature_to_target. Measured end to end in the official
///     Windows x64 5.1.1 binary, the pair reduction reproduced every deformed vertex while the ordered loop did not.
///     transform_point follows BLI_math_matrix.hh and the ordered MatView/vector reduction in BLI_math_matrix_types.hh.
///     All matrices use scene row-vector lane order.
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/intern/math_matrix_c.cc .
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/intern/math_matrix.cc .
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/BLI_math_matrix_types.hh .
///     No inverse, source skin evaluation or normal transport is inferred by this arithmetic owner.
/// </remarks>
internal static class BlendArmatureDestinationArithmetic
{
    /// <summary>Products at least this large keep an exactly representable fused residual.</summary>
    private static readonly double MinimumExactProduct = Math.ScaleB(1d, -969);

    /// <summary>Requires an already bounded stored matrix to fit entirely in finite Float32 storage.</summary>
    internal static void Validate(SceneAffineMatrixEnvelope matrix, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        Validate(matrix.Components, token);
    }

    /// <summary>Validates a complete runtime matrix without replacing its computed homogeneous border.</summary>
    internal static void Validate(BlendMatrixEnvelope matrix, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        Validate(matrix.Components, token);
    }

    /// <summary>Checks immutable sixteen-lane runtime operands before using them in stored arithmetic.</summary>
    private static void Validate(IReadOnlyList<B> components, CancellationToken token)
    {
        foreach (var component in components)
        {
            token.ThrowIfCancellationRequested();
            if (component.Low < -float.MaxValue || component.High > float.MaxValue)
            {
                throw new NotSupportedException("A Blender armature matrix range exceeds finite Float32 storage.");
            }
        }
    }

    /// <summary>Encloses Blender's SSE four-term pair reduction for a stored row-vector matrix product.</summary>
    /// <remarks>This is mul_m4_m4m4 and the SSE2 float4x4 operator*, including the modifier's armature_to_target.</remarks>
    internal static BlendMatrixEnvelope Product(BlendMatrixEnvelope left,
        BlendMatrixEnvelope right, CancellationToken token)
    {
        var result = new B[16];
        var a = left.Components;
        var b = right.Components;
        for (var row = 0; row < 4; row++)
        {
            token.ThrowIfCancellationRequested();
            for (var column = 0; column < 4; column++)
            {
                var first = Store(Sum(Store(Multiply(Input(a[row * 4]), Input(b[column]))),
                    Store(Multiply(Input(a[row * 4 + 1]), Input(b[4 + column])))));
                var second = Store(Sum(Store(Multiply(Input(a[row * 4 + 2]), Input(b[8 + column]))),
                    Store(Multiply(Input(a[row * 4 + 3]), Input(b[12 + column])))));
                result[row * 4 + column] = Store(Sum(first, second));
            }
        }

        token.ThrowIfCancellationRequested();
        return new BlendMatrixEnvelope(result);
    }

    /// <summary>Encloses the ordered three products from positive zero, followed by translation and a vector store.</summary>
    internal static void Transform(SceneAffineMatrixEnvelope matrix, ReadOnlySpan<B> point, Span<B> result)
    {
        Transform(matrix.Components, point, result);
    }

    /// <summary>Applies the modifier's three-coordinate transform without an invented perspective division.</summary>
    internal static void Transform(BlendMatrixEnvelope matrix, ReadOnlySpan<B> point, Span<B> result)
    {
        Transform(matrix.Components, point, result);
    }

    /// <summary>Uses the consumed three columns of the complete runtime matrix; spans must not overlap.</summary>
    private static void Transform(IReadOnlyList<B> lanes, ReadOnlySpan<B> point, Span<B> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = B.Exact(0);
            for (var component = 0; component < 3; component++)
            {
                sum = Optional(
                    Sum(sum, Optional(Multiply(Input(point[component]), Input(lanes[component * 4 + axis])))));
            }

            result[axis] = Store(Sum(sum, Input(lanes[12 + axis])));
        }
    }

    /// <summary>Encloses a real sum; two singleton operands whose binary64 sum is exact stay a singleton.</summary>
    /// <remarks>
    ///     Interval operators widen both endpoints by one binary64 step even when the result is exact. A later
    ///     Float32 store would then split an exact nearest-even tie into two values, although the hardware returns one.
    ///     The zero TwoSum residual proves exactness for any finite binary64 operands.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Singleton detection and a zero TwoSum residual are exact identities; a tolerance would be unsound.")]
    internal static B Sum(B left, B right)
    {
        if (left.Low == left.High && right.Low == right.High)
        {
            var a = left.Low;
            var b = right.Low;
            var sum = a + b;
            var addend = sum - a;
            if (double.IsFinite(sum) && a - (sum - addend) + (b - addend) == 0)
            {
                return B.Exact(sum);
            }
        }

        return left + right;
    }

    /// <summary>Encloses a real difference under the same exact singleton rule as <see cref="Sum" />.</summary>
    internal static B Difference(B left, B right)
    {
        return Sum(left, B.FromBounds(-right.High, -right.Low));
    }

    /// <summary>Encloses a real product; two singleton operands whose binary64 product is exact stay a singleton.</summary>
    /// <remarks>
    ///     A zero fused residual proves exactness only while that residual cannot underflow, so tiny nonzero
    ///     products keep the outward interval. A zero operand gives an exact zero.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Singleton detection, exact zero operands and a zero fused residual are exact identities; a tolerance would be unsound.")]
    internal static B Multiply(B left, B right)
    {
        if (left.Low == left.High && right.Low == right.High)
        {
            var a = left.Low;
            var b = right.Low;
            var product = a * b;
            if (double.IsFinite(product) && (a == 0 || b == 0 ||
                                             (Math.Abs(product) >= MinimumExactProduct &&
                                              Math.FusedMultiplyAdd(a, b, -product) == 0)))
            {
                return B.Exact(product);
            }
        }

        return left * right;
    }

    /// <summary>Includes the possible flush of a subnormal stored operand before an arithmetic operation.</summary>
    internal static B Input(B value)
    {
        var minimum = BlendGrannySrtDestinationArithmetic.MinimumNormal;
        if (value.Low < minimum && value.High > -minimum)
        {
            return B.FromBounds(Math.Min(0, value.Low), Math.Max(0, value.High));
        }

        return value;
    }

    /// <summary>Includes both a rounded intermediate and its removal by scalar contraction.</summary>
    internal static B Optional(B value)
    {
        return Union(value, Store(value));
    }

    /// <summary>Includes every value from either admitted branch without selecting a midpoint.</summary>
    internal static B Union(B left, B right)
    {
        return B.FromBounds(Math.Min(left.Low, right.Low), Math.Max(left.High, right.High));
    }

    /// <summary>Requires a finite Float32 store throughout the domain and includes optional subnormal flushing.</summary>
    /// <remarks>
    ///     Flush-to-zero hardware may judge tininess on the unrounded result: x86 flushes a real product just
    ///     below the smallest normal even when its nearest-even store is that normal. The flushed zero therefore follows
    ///     the unrounded domain, which also covers hardware that judges tininess before rounding.
    /// </remarks>
    internal static B Store(B value)
    {
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
            value.Low < -float.MaxValue || value.High > float.MaxValue)
        {
            throw new NotSupportedException("A Blender armature intermediate may exceed finite Float32 storage.");
        }

        var stored = Input(B.FromBounds((float)value.Low, (float)value.High));
        var minimum = BlendGrannySrtDestinationArithmetic.MinimumNormal;
        return value.Low < minimum && value.High > -minimum ? Union(stored, B.Exact(0)) : stored;
    }
}
