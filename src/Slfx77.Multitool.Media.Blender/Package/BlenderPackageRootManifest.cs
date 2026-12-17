// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     The one root transform the script applies to its <c>mt_root</c> empty: output scale times the rotation to +Z
///     up.
/// </summary>
/// <param name="Matrix">
///     Sixteen row-major values of the row-vector matrix (v' = v × M; translation in elements 12–14),
///     float32-rounded.
/// </param>
/// <param name="Scale">The exact double product of the document's meters per unit and the requested output scale.</param>
/// <param name="MetersPerUnit">The document's meters-per-unit factor, one when undeclared.</param>
/// <param name="OptionScale">The requested output scale from the conversion options.</param>
/// <param name="Rotation">
///     A label for the rotation case: <c>identity</c>, <c>x+90</c>, <c>x-90</c>, <c>x180</c>,
///     <c>y+90</c>, <c>y-90</c> or <c>shortestArc</c>.
/// </param>
/// <remarks>
///     Only the source up direction selects the rotation: +Z up is identity, +Y up is +90° about X (y → z, z → −y),
///     and the remaining axis-aligned cases are the exact matrices listed by <see cref="Rotation" />. A non-axis-aligned
///     up
///     takes the shortest-arc rotation onto +Z, computed in double and float32-rounded. The forward direction and the
///     handedness are recorded in the basis manifest and are not folded into this matrix.
/// </remarks>
public sealed record BlenderPackageRootManifest(
    IReadOnlyList<float> Matrix,
    double Scale,
    double MetersPerUnit,
    double OptionScale,
    string Rotation)
{
    /// <summary>Computes the root transform from the document's units and basis declarations and the requested scale.</summary>
    /// <param name="document">
    ///     The document whose <see cref="ModelDocument.Units" /> and
    ///     <see cref="ModelDocument.SourceBasis" /> are read.
    /// </param>
    /// <param name="optionScale">
    ///     The finite positive output scale from
    ///     <see cref="Core.Models.Export.ModelConvertOptions.Scale" />.
    /// </param>
    /// <returns>The root manifest; identity rotation and scale one for a document declaring neither units nor basis.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not finite and positive.</exception>
    public static BlenderPackageRootManifest FromDocument(ModelDocument document, double optionScale)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!double.IsFinite(optionScale) || optionScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(optionScale));
        }

        var metersPerUnit = document.Units?.MetersPerUnit ?? 1.0;
        var scale = metersPerUnit * optionScale;
        var (rotation, label) = Rotate(document.SourceBasis?.Up);
        var matrix = new float[16];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                matrix[row * 4 + column] = (float)(rotation[row * 3 + column] * scale);
            }
        }

        matrix[15] = 1f;
        return new BlenderPackageRootManifest(matrix, scale, metersPerUnit, optionScale, label);
    }

    /// <summary>Selects the exact axis-aligned rotation or the shortest arc that carries the source up direction onto +Z.</summary>
    /// <param name="up">The declared source up direction, or null.</param>
    /// <returns>A row-major 3×3 rotation in row-vector convention and its label.</returns>
    private static (double[] Rotation, string Label) Rotate(Vector3? up)
    {
        if (up is not { } direction)
        {
            return (Identity(), "identity");
        }

        if (direction.X == 0 && direction.Y == 0)
        {
            if (direction.Z > 0)
            {
                return (Identity(), "identity");
            }

            double[] x180 = [1, 0, 0, 0, -1, 0, 0, 0, -1];
            return (x180, "x180");
        }

        if (direction.X == 0 && direction.Z == 0)
        {
            if (direction.Y > 0)
            {
                double[] xPositive = [1, 0, 0, 0, 0, 1, 0, -1, 0];
                return (xPositive, "x+90");
            }

            double[] xNegative = [1, 0, 0, 0, 0, -1, 0, 1, 0];
            return (xNegative, "x-90");
        }

        if (direction.Y == 0 && direction.Z == 0)
        {
            if (direction.X > 0)
            {
                double[] yNegative = [0, 0, 1, 0, 1, 0, -1, 0, 0];
                return (yNegative, "y-90");
            }

            double[] yPositive = [0, 0, -1, 0, 1, 0, 1, 0, 0];
            return (yPositive, "y+90");
        }

        return (ShortestArc(direction), "shortestArc");
    }

    /// <summary>The identity rotation.</summary>
    private static double[] Identity()
    {
        return [1, 0, 0, 0, 1, 0, 0, 0, 1];
    }

    /// <summary>Rodrigues' rotation from the unit source up direction onto +Z, transposed into row-vector convention.</summary>
    /// <param name="direction">A finite nonzero direction that is not axis aligned.</param>
    /// <returns>The row-major 3×3 rotation for v' = v × R.</returns>
    private static double[] ShortestArc(Vector3 direction)
    {
        var length = Math.Sqrt((double)direction.X * direction.X + (double)direction.Y * direction.Y +
                               (double)direction.Z * direction.Z);
        double ux = direction.X / length, uy = direction.Y / length, uz = direction.Z / length;
        // axis = u × (0, 0, 1) = (uy, -ux, 0); cosine = uz; sine squared = ux² + uy².
        double ax = uy, ay = -ux;
        var sineSquared = ax * ax + ay * ay;
        if (sineSquared < 1e-24)
        {
            if (uz > 0)
            {
                return Identity();
            }

            double[] flipped = [1, 0, 0, 0, -1, 0, 0, 0, -1];
            return flipped;
        }

        var k = (1 - uz) / sineSquared;
        // Column-vector form: R = I + K + k·K², with K the cross-product matrix of the axis (az = 0).
        double[] cross = [0, 0, ay, 0, 0, -ax, -ay, ax, 0];
        var column = new double[9];
        for (var row = 0; row < 3; row++)
        {
            for (var col = 0; col < 3; col++)
            {
                double squared = 0;
                for (var inner = 0; inner < 3; inner++)
                {
                    squared += cross[row * 3 + inner] * cross[inner * 3 + col];
                }

                column[row * 3 + col] = (row == col ? 1 : 0) + cross[row * 3 + col] + k * squared;
            }
        }

        // Row-vector convention is the transpose of the column-vector matrix.
        var result = new double[9];
        for (var row = 0; row < 3; row++)
        {
            for (var col = 0; col < 3; col++)
            {
                result[row * 3 + col] = column[col * 3 + row];
            }
        }

        return result;
    }
}
