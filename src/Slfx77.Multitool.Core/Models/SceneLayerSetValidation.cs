// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks source layer identities, membership and exclusive defaults without choosing visibility.</summary>
internal static class SceneLayerSetValidation
{
    /// <summary>Validates the retained source declarations and rejects them in consumers without explicit layer lowering.</summary>
    /// <param name="document">The owned source document containing indexed nodes and layer sets.</param>
    /// <param name="cancellationToken">Cancellation observed before traversal and for every set and member.</param>
    /// <param name="requireLegacyInterpretation">True to reject any source layer set before legacy drawing or export.</param>
    /// <exception cref="InvalidDataException">
    ///     Identities repeat, a node index is invalid, an exclusive group has
    ///     multiple default-on alternatives, or a legacy consumer receives a source layer set.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    /// <remarks>
    ///     Overlapping membership, repeated members, repeated labels and groups with no default-on
    ///     alternative are valid. Only explicitly matching ordinal group identities establish exclusivity.
    /// </remarks>
    internal static void Validate(ModelDocument document, CancellationToken cancellationToken,
        bool requireLegacyInterpretation = true)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (document.LayerSets.Count == 0)
        {
            return;
        }

        if (requireLegacyInterpretation)
        {
            throw new InvalidDataException(
                "Source layer sets require explicit model-writer lowering before legacy scene interpretation.");
        }

        var identities = new HashSet<string>(StringComparer.Ordinal);
        var selectedGroups = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in document.LayerSets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!identities.Add(layer.Id))
            {
                throw new InvalidDataException("Layer-set identities must be unique within the model.");
            }

            if (layer.DefaultOn && layer.ExclusiveGroup is { } group && !selectedGroups.Add(group))
            {
                throw new InvalidDataException("An exclusive layer group cannot have multiple default-on sets.");
            }

            foreach (var member in layer.Members)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)member >= (uint)document.Nodes.Count)
                {
                    throw new InvalidDataException("A layer-set member is outside the model's node domain.");
                }
            }
        }
    }
}
