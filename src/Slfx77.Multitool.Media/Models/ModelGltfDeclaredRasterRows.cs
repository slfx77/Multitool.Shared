// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reports the declared blend cutoff and back-face lighting rule against what a glTF material can carry.</summary>
/// <remarks>
///     Rows only: the planned glTF material is unchanged and no row here blocks the write. The model document keeps
///     both declarations. glTF's <c>alphaCutoff</c> applies only to MASK, and a double-sided glTF material lights a back
///     face with the reversed normal. Time and space are constant.
/// </remarks>
internal static class ModelGltfDeclaredRasterRows
{
    /// <summary>Appends the rows for one material's declared blend cutoff and back-face lighting.</summary>
    /// <param name="source">The original material, never modified.</param>
    /// <param name="index">The original material index.</param>
    /// <param name="doubleSided">The admitted output face visibility, after cull and stencil declarations.</param>
    /// <param name="rows">The evidence destination.</param>
    /// <exception cref="ArgumentNullException">The material or the row list is null.</exception>
    internal static void Add(SceneMaterial source, int index, bool doubleSided, List<ModelFidelityRow> rows)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rows);
        if (source.BlendAlphaCutoff is { } cutoff)
        {
            Add(rows, index, "material/blend-alpha-cutoff", ModelFidelityOutcome.Degraded,
                "material.blend-cutoff-unrepresented",
                FormattableString.Invariant(
                    $"glTF alphaCutoff applies only to MASK, so the declared blend cutoff {cutoff:R} is not written: fragments below it blend instead of being discarded. The model document keeps the declaration."));
        }

        if (source.RenderState is not { BackFaceLighting: { } lighting } state)
        {
            return;
        }

        if (lighting == SceneBackFaceLighting.ReversedNormal)
        {
            Add(rows, index, "render-state/back-face-lighting", ModelFidelityOutcome.Exact,
                "material.back-face-lighting-retained",
                "Back faces are lit with the reversed normal, which is glTF's double-sided rule.");
        }
        else if (source.Unlit ||
                 (!doubleSided && state.Cull is not (SceneCullMode.Front or SceneCullMode.FrontAndBack)))
        {
            Add(rows, index, "render-state/back-face-lighting", ModelFidelityOutcome.Exact,
                "material.back-face-lighting-unused",
                "The source lights back faces with the authored normal, but the output draws no lit back face: the material is unlit or single-sided without front culling.");
        }
        else
        {
            Add(rows, index, "render-state/back-face-lighting", ModelFidelityOutcome.Degraded,
                "material.back-face-normal-reversed",
                "The source lights both raster sides with the authored normal; a double-sided glTF material lights a back face with the reversed normal, so back faces facing away from the light are darker than in the source. Triangles are not duplicated to preserve it.");
        }
    }

    /// <summary>Adds one non-blocking decision with a stable material identity.</summary>
    /// <param name="rows">The destination list.</param>
    /// <param name="index">The original material index.</param>
    /// <param name="feature">The stable feature key within that material.</param>
    /// <param name="outcome">The established handling classification.</param>
    /// <param name="reason">The invariant reason code.</param>
    /// <param name="description">The concrete behavior and its limits.</param>
    private static void Add(List<ModelFidelityRow> rows, int index, string feature, ModelFidelityOutcome outcome,
        string reason, string description)
    {
        rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, index), feature, outcome, reason,
            description));
    }
}
