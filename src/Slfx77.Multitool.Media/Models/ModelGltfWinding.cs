// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Coordinates material front-face declarations with derived GLB triangle indices without changing source
///     channels.
/// </summary>
internal static class ModelGltfWinding
{
    /// <summary>Tests the exact source material declaration independently of coordinate transforms or ordinary summaries.</summary>
    /// <param name="document">The structurally validated original document.</param>
    /// <param name="primitive">The original primitive before output material remapping.</param>
    /// <returns>True only for an explicitly clockwise original material.</returns>
    internal static bool RequiresReversal(ModelDocument document, ScenePrimitive primitive)
    {
        return primitive.MaterialIndex is { } index &&
               document.Materials[index].RenderState?.FrontFace == SceneFaceWinding.Clockwise;
    }

    /// <summary>Updates the existing triangle evidence key so the writer never claims unchanged indices after reversing them.</summary>
    /// <param name="row">A geometry or color row produced by the ordinary lowerer.</param>
    /// <param name="reverse">Whether this exact primitive's source material declares clockwise fronts.</param>
    /// <returns>The unchanged row or an explicit conversion classification for the same primitive and feature.</returns>
    internal static ModelFidelityRow Classify(ModelFidelityRow row, bool reverse)
    {
        return reverse && row.FeatureId == "geometry/triangles"
            ? new ModelFidelityRow(row.Target, row.FeatureId, ModelFidelityOutcome.Converted,
                "geometry.clockwise-front-reversed",
                "Each original triangle keeps its first corner and exchanges its second and third corners for glTF counterclockwise fronts. Vertex order, authored normals, tangents, morph channels and influences are unchanged by this step. Flat normals derive from the reversed faces; coordinate-parent reflection is separate.")
            : row;
    }

    /// <summary>
    ///     Streams corrected triangles into the derived primitive's owned index snapshot without allocating a second
    ///     complete index array.
    /// </summary>
    /// <param name="indices">Complete validated triangle triples in their original order.</param>
    /// <param name="reverse">Whether to exchange each triangle's second and third corners.</param>
    /// <param name="cancellationToken">Cancels before every triangle and after the final one.</param>
    /// <returns>The original triples or their reversed orientation, preserving triangle count and first corners.</returns>
    internal static IEnumerable<int> Indices(IReadOnlyList<int> indices, bool reverse,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (indices.Count % 3 != 0)
        {
            throw new InvalidDataException("Winding conversion requires complete triangle triples.");
        }

        for (var offset = 0; offset < indices.Count; offset += 3)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return indices[offset];
            yield return indices[offset + (reverse ? 2 : 1)];
            yield return indices[offset + (reverse ? 1 : 2)];
        }

        cancellationToken.ThrowIfCancellationRequested();
    }
}
