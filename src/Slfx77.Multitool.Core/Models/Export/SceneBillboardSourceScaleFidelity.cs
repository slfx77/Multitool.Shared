// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Reports retained source billboard scale separately from implemented engine-facing behavior.</summary>
public static class SceneBillboardSourceScaleFidelity
{
    /// <summary>Classifies each declared rest-world scalar and any missing sampled scale on its animation path.</summary>
    /// <param name="document">The structurally validated source document; undeclared scalars are not inferred.</param>
    /// <param name="token">Cancels hierarchy, animation and per-node traversal.</param>
    /// <returns>Source-indexed rest-scale rows and separate animation gaps, without omitting scenes or clips.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="OperationCanceledException">Traversal was canceled.</exception>
    /// <remarks>
    ///     A positive rest scalar is retained metadata, not an engine-lowering certificate. Negative
    ///     rest scale has a conservative direction bound only. Zero or missing animated source scale has no
    ///     established finite position error; an absent observed bound preserves that distinction.
    /// </remarks>
    public static IEnumerable<ModelFidelityRow> CreateRows(ModelDocument document, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        token.ThrowIfCancellationRequested();
        bool[]? animated = null;
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (document.Nodes[index].Billboard?.SourceScale is not { } scale)
            {
                continue;
            }

            animated ??= SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(document, token);
            var target = new SceneElementRef(SceneElementKind.Node, index);
            var prefix = FormattableString.Invariant(
                $"Reader-declared pre-facing rest-world uniform scalar {scale.RestWorldScale:R} ({scale.Provenance}) is retained exactly for this source occurrence. ");
            if (scale.RestWorldScale > 0)
            {
                yield return new ModelFidelityRow(target, "billboard/source-scale", ModelFidelityOutcome.Metadata,
                    "billboard.source-scale-retained", prefix +
                                                       "This is source metadata, not recovered determinant scale, sampled animation state, or completed engine-facing lowering. Existing billboard presentation limitations remain separate.");
            }
            else if (scale.RestWorldScale < 0)
            {
                yield return new ModelFidelityRow(target, "billboard/source-scale", ModelFidelityOutcome.Degraded,
                    "billboard.source-scale-negative-unlowered", prefix +
                                                                 "Negative source-world scalar behavior has not been lowered into the target billboard implementation. The direction difference is conservatively bounded by 180 degrees, not a rendered measurement or a finite position-error bound. The source scene and clips remain present.",
                    new ModelFidelityBounds("billboard source-scale direction difference", "degrees", 0, 180));
            }
            else
            {
                yield return new ModelFidelityRow(target, "billboard/source-scale", ModelFidelityOutcome.Degraded,
                    "billboard.source-scale-zero-unlowered", prefix +
                                                             "The engine's zero-scale facing behavior is not reproduced. A zero determinant cannot establish a source-facing direction or a finite position error; no finite engine-error bound is claimed. The source scene and clips remain present.",
                    new ModelFidelityBounds("billboard source-scale position difference", "source units", 0));
            }

            if (animated[index])
            {
                yield return new ModelFidelityRow(target, "billboard/source-scale-animation",
                    ModelFidelityOutcome.Degraded,
                    "billboard.source-scale-animation-unlowered",
                    "This billboard's ancestry has a driven scale or a matrix/basis curve that can change its linear basis. Only a reader-declared rest-world scalar is available; the source's sampled signed world scalar is not represented. Rest metadata cannot qualify animated facing. Every source clip remains present, and no finite position-error bound is established for this missing behavior.",
                    new ModelFidelityBounds("animated billboard source-scale position difference", "source units", 0));
            }
        }
    }
}
