// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses the stored arithmetic used by Blender's linear armature modifier.</summary>
/// <remarks>
/// The profile is Blender 5.1.1 nearest-even Float32, with optional subnormal flushing and contracted
/// scalar multiply/add operations. It excludes arbitrary reassociation. The C matrix product follows
/// math_matrix_c.cc's SSE pair reduction; transform_point follows BLI_math_matrix.hh and the ordered
/// MatView/vector reduction in BLI_math_matrix_types.hh. All matrices use scene row-vector lane order.
/// https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/intern/math_matrix_c.cc .
/// https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/BLI_math_matrix_types.hh .
/// No inverse, source skin evaluation or normal transport is inferred by this arithmetic owner.
/// </remarks>
internal static class BlendArmatureDestinationArithmetic
{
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
                throw new NotSupportedException("A Blender armature matrix range exceeds finite Float32 storage.");
        }
    }

    /// <summary>Encloses the C four-term pair reduction for a stored row-vector matrix product.</summary>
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
                var first = Store(Store(Input(a[row * 4]) * Input(b[column])) +
                    Store(Input(a[row * 4 + 1]) * Input(b[4 + column])));
                var second = Store(Store(Input(a[row * 4 + 2]) * Input(b[8 + column])) +
                    Store(Input(a[row * 4 + 3]) * Input(b[12 + column])));
                result[row * 4 + column] = Store(first + second);
            }
        }
        token.ThrowIfCancellationRequested();
        return new BlendMatrixEnvelope(result);
    }

    /// <summary>Encloses Blender's C++ MatBase product, which accumulates four terms sequentially from positive zero.</summary>
    /// <param name="left">The left operand in scene row-vector order.</param>
    /// <param name="right">The right operand in scene row-vector order.</param>
    /// <param name="token">Cancels fixed sixteen-lane execution before publication.</param>
    /// <returns>All sixteen stored product lanes, without enforcing an affine border.</returns>
    /// <remarks>
    /// BLI_math_matrix_types.hh detail::matrix_mul_impl initializes result to zero and adds terms in index order.
    /// This is distinct from C mul_m4_m4m4's pair reduction. The optional product store includes permitted scalar
    /// contraction while retaining the ordered accumulated sums; arbitrary reassociation is excluded.
    /// </remarks>
    internal static BlendMatrixEnvelope ProductSequential(BlendMatrixEnvelope left,
        BlendMatrixEnvelope right, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        token.ThrowIfCancellationRequested();
        var result = new B[16];
        var a = left.Components;
        var b = right.Components;
        for (var row = 0; row < 4; row++)
        {
            token.ThrowIfCancellationRequested();
            for (var column = 0; column < 4; column++)
            {
                var sum = B.Exact(0);
                for (var term = 0; term < 4; term++)
                    sum = Store(sum + Optional(Input(a[row * 4 + term]) * Input(b[term * 4 + column])));
                result[row * 4 + column] = sum;
            }
        }
        token.ThrowIfCancellationRequested();
        return new BlendMatrixEnvelope(result);
    }

    /// <summary>Encloses the ordered three products from positive zero, followed by translation and a vector store.</summary>
    internal static void Transform(SceneAffineMatrixEnvelope matrix, ReadOnlySpan<B> point, Span<B> result)
        => Transform(matrix.Components, point, result);

    /// <summary>Applies the modifier's three-coordinate transform without an invented perspective division.</summary>
    internal static void Transform(BlendMatrixEnvelope matrix, ReadOnlySpan<B> point, Span<B> result)
        => Transform(matrix.Components, point, result);

    /// <summary>Uses the consumed three columns of the complete runtime matrix; spans must not overlap.</summary>
    private static void Transform(IReadOnlyList<B> lanes, ReadOnlySpan<B> point, Span<B> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = B.Exact(0);
            for (var component = 0; component < 3; component++)
                sum = Optional(sum + Optional(Input(point[component]) * Input(lanes[component * 4 + axis])));
            result[axis] = Store(sum + Input(lanes[12 + axis]));
        }
    }

    /// <summary>Includes the possible flush of a subnormal stored operand before an arithmetic operation.</summary>
    internal static B Input(B value)
    {
        var minimum = BlendGrannySrtDestinationArithmetic.MinimumNormal;
        if (value.Low < minimum && value.High > -minimum)
            return B.FromBounds(Math.Min(0, value.Low), Math.Max(0, value.High));
        return value;
    }

    /// <summary>Includes both a rounded intermediate and its removal by scalar contraction.</summary>
    internal static B Optional(B value) => Union(value, Store(value));

    /// <summary>Includes every value from either admitted branch without selecting a midpoint.</summary>
    internal static B Union(B left, B right) =>
        B.FromBounds(Math.Min(left.Low, right.Low), Math.Max(left.High, right.High));

    /// <summary>Requires a finite Float32 store throughout the domain and includes optional subnormal flushing.</summary>
    internal static B Store(B value)
    {
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
            value.Low < -float.MaxValue || value.High > float.MaxValue)
            throw new NotSupportedException("A Blender armature intermediate may exceed finite Float32 storage.");
        var stored = B.FromBounds((float)value.Low, (float)value.High);
        return Input(stored);
    }
}
