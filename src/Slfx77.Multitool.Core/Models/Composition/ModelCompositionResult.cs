// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Composition;

/// <summary>An owned composed document and exact source mappings for inspection and independent playback selections.</summary>
public sealed class ModelCompositionResult
{
    /// <summary>Snapshots the completed mapping list after validation and cancellation checks.</summary>
    internal ModelCompositionResult(ModelDocument document, IEnumerable<ModelCompositionMap> placements)
    {
        Document = document;
        Placements = SceneCollections.Copy(placements);
    }

    /// <summary>The normalized document whose default scene combines every selected placement scene.</summary>
    public ModelDocument Document { get; }

    /// <summary>Original sources and output-domain offsets in placement order; no labels are used as keys.</summary>
    public IReadOnlyList<ModelCompositionMap> Placements { get; }
}
