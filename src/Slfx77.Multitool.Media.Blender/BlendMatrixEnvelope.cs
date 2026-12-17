// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns sixteen finite Float32-range matrix intervals without imposing an affine border.</summary>
/// <remarks>Blender inverse rounding and its all-zero singular fallback must retain their actual last column.</remarks>
internal sealed class BlendMatrixEnvelope
{
    /// <summary>Copies a complete finite stored-matrix domain in row-vector scene lane order.</summary>
    /// <param name="components">Exactly sixteen ordered finite intervals within Float32 storage range.</param>
    /// <exception cref="ArgumentException">A lane count or interval is invalid.</exception>
    internal BlendMatrixEnvelope(IReadOnlyList<B> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        if (components.Count != 16)
        {
            throw new ArgumentException("A Blender matrix enclosure requires sixteen lanes.", nameof(components));
        }

        var copy = new B[16];
        for (var lane = 0; lane < copy.Length; lane++)
        {
            var value = components[lane];
            if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
                value.Low < -float.MaxValue || value.High > float.MaxValue)
            {
                throw new ArgumentException("Blender matrix lanes must enclose finite stored Float32 values.",
                    nameof(components));
            }

            copy[lane] = value;
        }

        Components = Array.AsReadOnly(copy);
    }

    /// <summary>Immutable M11 through M44 component intervals, including the unmodified last column.</summary>
    internal IReadOnlyList<B> Components { get; }

    /// <summary>Copies an already admitted affine domain without modifying any endpoints.</summary>
    internal static BlendMatrixEnvelope FromAffine(SceneAffineMatrixEnvelope matrix)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        return new BlendMatrixEnvelope(matrix.Components);
    }

    /// <summary>Retains the exact sixteen stored lanes of any finite Float32 matrix, including a zero or nonaffine matrix.</summary>
    internal static BlendMatrixEnvelope FromMatrix(Matrix4x4 matrix)
    {
        var lanes = new B[16];
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            lanes[row * 4 + column] = B.Exact(matrix[row, column]);
        }

        return new BlendMatrixEnvelope(lanes);
    }
}
