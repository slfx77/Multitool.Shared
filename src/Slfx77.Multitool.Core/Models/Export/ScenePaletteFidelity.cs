// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Reports original palette data omitted by interchange writers that carry image appearance separately.</summary>
public static class ScenePaletteFidelity
{
    /// <summary>Creates one explicit source-data omission per palette without inventing a rendering or cycling guarantee.</summary>
    /// <param name="document">The original structurally validated palette domain.</param>
    /// <param name="cancellationToken">Cancels before and between rows.</param>
    /// <returns>Source-indexed loss rows for palette bytes, entries, rules, transparency declarations and auxiliary tables.</returns>
    /// <remarks>
    ///     The caller uses these rows only when its output omits those values. Image conversion and rendering
    ///     fidelity remain separate; a palette declaration does not implement a display transformation.
    /// </remarks>
    public static IEnumerable<ModelFidelityRow> CreateOmissionRows(ModelDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < document.Palettes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Palette, index), "source/palette",
                ModelFidelityOutcome.Dropped,
                "source.palette-provenance-omitted",
                "The typed palette declaration (original bytes, expanded entries, interpretation/transparency rules " +
                "and auxiliary tables) remains in the source document and dump; this output has no palette representation. " +
                "Independent native metadata may retain reader-supplied details but does not reconstruct that declaration. " +
                "Image appearance has separate fidelity rows; no palette-cycling behavior or visual error bound is inferred.");
        }
    }
}
