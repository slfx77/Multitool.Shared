// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns finite, outward enclosures of sixteen row-vector affine matrix components.</summary>
/// <remarks>
///     The last column must be exactly zero, zero, zero, one. Construction copies the caller's data in O(1) space and
///     time.
/// </remarks>
public sealed class SceneAffineMatrixEnvelope
{
    /// <summary>Copies a complete affine enclosure without changing its endpoints or normalization.</summary>
    /// <param name="components">Sixteen finite ordered intervals in M11 through M44 order.</param>
    /// <exception cref="ArgumentException">The count, interval ordering or affine border is invalid.</exception>
    public SceneAffineMatrixEnvelope(IReadOnlyList<SceneClockInterval> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        if (components.Count != 16)
        {
            throw new ArgumentException("An affine enclosure requires sixteen components.", nameof(components));
        }

        var copy = new SceneClockInterval[16];
        for (var index = 0; index < copy.Length; index++)
        {
            var value = components[index];
            if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High)
            {
                throw new ArgumentException("Matrix intervals must be finite and ordered.", nameof(components));
            }

            if ((index & 3) == 3 && !ExactBorder(value, index == 15 ? 1 : 0))
            {
                throw new ArgumentException("An affine enclosure requires an exact zero, zero, zero, one last column.",
                    nameof(components));
            }

            copy[index] = value;
        }

        Components = Array.AsReadOnly(copy);
    }

    /// <summary>Shares an unchanged admitted matrix while retaining its producer's privately owned actual TRS operands.</summary>
    /// <param name="original">The complete matrix envelope, whose components remain unchanged.</param>
    /// <param name="evidence">Optional point evidence created from the same executed local.</param>
    internal SceneAffineMatrixEnvelope(SceneAffineMatrixEnvelope original, SceneTrsPointEvidence evidence)
    {
        Components = original.Components;
        TrsPointEvidence = evidence;
    }

    /// <summary>Immutable row-major intervals; they describe a whole parameter window, not just sampled keys.</summary>
    public IReadOnlyList<SceneClockInterval> Components { get; }

    /// <summary>Optional actual-operand evidence for this exact local; arbitrary matrix construction supplies none.</summary>
    internal SceneTrsPointEvidence? TrsPointEvidence { get; }

    /// <summary>Retains the exact Float32 components of one static affine matrix.</summary>
    /// <param name="matrix">A finite row-vector affine matrix.</param>
    /// <returns>A singleton enclosure of every component.</returns>
    /// <exception cref="ArgumentException">The matrix is nonfinite or nonaffine.</exception>
    public static SceneAffineMatrixEnvelope FromMatrix(Matrix4x4 matrix)
    {
        return new SceneAffineMatrixEnvelope(new[]
        {
            matrix.M11, matrix.M12, matrix.M13, matrix.M14, matrix.M21, matrix.M22, matrix.M23, matrix.M24,
            matrix.M31, matrix.M32, matrix.M33, matrix.M34, matrix.M41, matrix.M42, matrix.M43, matrix.M44
        }.Select(value => SceneClockInterval.Exact(value)).ToArray());
    }

    /// <summary>Checks an exact structural constant without erasing a small but nonaffine interval.</summary>
    private static bool ExactBorder(SceneClockInterval value, double expected)
    {
#pragma warning disable S1244 // Exact structural constants are required; an epsilon would admit perspective matrices.
        return value.Low == expected && value.High == expected;
#pragma warning restore S1244
    }
}
