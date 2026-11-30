// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendAdmissionRows;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reports the declared blend cutoff and back-face lighting rule against what the importer builds today.</summary>
/// <remarks>
///     The package carries both declarations: the cutoff as the material's <c>blendAlphaCutoff</c> (kept in
///     <c>mt_portable</c>) and the rule in <c>mt_render_state</c>. Neither is drawn by the importer yet, so neither row
///     says Exact for the source's behavior until the importer builds it and a headless Blender readback confirms it.
///     A blend with a declared, enabled alpha test needs no cutoff row: its alpha-test row already compares it.
/// </remarks>
internal static class BlendDeclaredRasterRows
{
    /// <summary>Appends the rows for one material's declared blend cutoff and back-face lighting.</summary>
    /// <param name="target">The material identity.</param>
    /// <param name="material">The immutable material.</param>
    /// <param name="rows">The output fidelity rows.</param>
    /// <exception cref="ArgumentNullException">The material or the row list is null.</exception>
    internal static void Add(SceneElementRef target, SceneMaterial material, List<ModelFidelityRow> rows)
    {
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(rows);
        if (material.BlendAlphaCutoff is { } cutoff && material.RenderState?.AlphaTest is not { Enabled: true })
        {
            rows.Add(Row(target, "alphaCutoff", ModelFidelityOutcome.Degraded,
                BlendReasonCodes.AlphaBlendCutoffUnapplied,
                F(
                    $"Blend cutoff {cutoff:R} is kept in mt_portable as blendAlphaCutoff; the importer does not yet compare alpha with it, so fragments below it blend instead of being discarded.")));
        }

        if (material.RenderState?.BackFaceLighting is not { } lighting)
        {
            return;
        }

        rows.Add(lighting == SceneBackFaceLighting.ReversedNormal
            ? Row(target, "renderState/backFaceLighting", ModelFidelityOutcome.Exact,
                BlendReasonCodes.BackFaceLightingReversed,
                "Back faces are lit with the reversed normal: Blender turns the shading normal toward the viewer.")
            : Row(target, "renderState/backFaceLighting", ModelFidelityOutcome.Degraded,
                BlendReasonCodes.BackFaceLightingUnrepresented,
                "The source lights both raster sides with the authored normal; the importer does not yet undo Blender's back-facing normal, so back faces are lit with the reversed normal. The rule stays in mt_render_state."));
    }
}
