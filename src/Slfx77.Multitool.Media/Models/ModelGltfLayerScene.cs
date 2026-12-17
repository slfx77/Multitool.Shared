// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one source scene's selected roots and an optional exact layer alternative identity.</summary>
/// <param name="SourceSceneIndex">The original scene index, independent of scene names.</param>
/// <param name="LayerId">
///     The sole layer ID for an All-mode alternative; null denotes the original requested/default
///     selection.
/// </param>
/// <param name="SelectedLayerIds">Exact selected IDs in original source-layer order.</param>
/// <param name="RootNodeIndices">Retained roots in the source scene's original order.</param>
internal sealed record ModelGltfLayerScene(
    int SourceSceneIndex,
    string? LayerId,
    IReadOnlyList<string> SelectedLayerIds,
    IReadOnlyList<int> RootNodeIndices);
