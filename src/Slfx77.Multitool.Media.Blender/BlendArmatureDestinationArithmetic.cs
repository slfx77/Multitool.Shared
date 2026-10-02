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
        foreach (var component in matrix.Components)
        {
            token.ThrowIfCancellationRequested();
            if (component.Low < -float.MaxValue || component.High > float.MaxValue)
                throw new NotSupportedException("A Blender armature matrix range exceeds finite Float32 storage.");
        }
    }

    /// <summary>Encloses the C four-term pair reduction for a stored row-vector matrix product.</summary>
    internal static SceneAffineMatrixEnvelope Product(SceneAffineMatrixEnvelope left,
        SceneAffineMatrixEnvelope right, CancellationToken token)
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
        return new SceneAffineMatrixEnvelope(result);
    }

    /// <summary>Encloses the ordered three products from positive zero, followed by translation and a vector store.</summary>
    internal static void Transform(SceneAffineMatrixEnvelope matrix, ReadOnlySpan<B> point, Span<B> result)
    {
        var lanes = matrix.Components;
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
