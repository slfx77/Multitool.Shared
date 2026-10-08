// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.WinUI.Direct3D12.Worlds;

/// <summary>Loads the models a composition plan names and composes the planned placements into one model document.</summary>
/// <remarks>
///     Each distinct model key is loaded once through the scene's <see cref="IWorldSceneContentProvider" />; placements
///     whose key resolves to nothing are left out and counted. The rest become <see cref="ModelScenePlacement" />s with
///     the instance's exact transform, in plan order, and <see cref="ModelSceneComposer" /> shares each model's geometry
///     among its placements (D2: one decode path through <see cref="ModelDocument" />). Runs off the UI thread.
/// </remarks>
internal sealed class WorldSceneModelComposer
{
    /// <summary>Retains a completed composition.</summary>
    /// <param name="map">The element map of the composed document, or null when nothing could be composed.</param>
    /// <param name="instanceIndices">The document instance of each composed placement.</param>
    /// <param name="missingCount">The planned placements whose model could not be loaded.</param>
    private WorldSceneModelComposer(WorldSceneCompositionMap? map, int[] instanceIndices, int missingCount)
    {
        Map = map;
        InstanceIndices = instanceIndices;
        MissingCount = missingCount;
    }

    /// <summary>Gets the element map of the composed document, or null when no planned model could be loaded.</summary>
    internal WorldSceneCompositionMap? Map { get; }

    /// <summary>Gets each composed placement's index into the scene document's instances.</summary>
    internal IReadOnlyList<int> InstanceIndices { get; }

    /// <summary>Gets the number of planned placements left out because their model could not be loaded.</summary>
    internal int MissingCount { get; }

    /// <summary>Loads and composes a plan.</summary>
    /// <param name="presentation">The scene presentation, whose entry names the composition.</param>
    /// <param name="plan">The admitted plan.</param>
    /// <param name="content">The scene's content provider.</param>
    /// <param name="cancellationToken">Cancels loading and composing.</param>
    /// <returns>The composition.</returns>
    /// <exception cref="OperationCanceledException">The work was canceled.</exception>
    /// <exception cref="NotSupportedException">The composition exceeds the composer's row or reference budget.</exception>
    internal static async Task<WorldSceneModelComposer> ComposeAsync(WorldScenePresentation presentation,
        WorldSceneCompositionPlan plan, IWorldSceneContentProvider content, CancellationToken cancellationToken)
    {
        var models = new ModelDocument?[plan.ModelKeys.Count];
        for (var model = 0; model < models.Length; model++)
            models[model] = await content.LoadModelAsync(plan.ModelKeys[model], cancellationToken)
                .ConfigureAwait(false);
        var document = plan.Document;
        var placements = new List<ModelScenePlacement>(plan.PlacementCount);
        var elementIds = new List<ulong>(plan.PlacementCount);
        var selectable = new List<bool>(plan.PlacementCount);
        var instances = new List<int>(plan.PlacementCount);
        var missing = 0;
        for (var placement = 0; placement < plan.PlacementCount; placement++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (models[plan.ModelIndices[placement]] is not { } model)
            {
                missing++;
                continue;
            }

            var instanceIndex = plan.InstanceIndices[placement];
            var instance = document.Instances[instanceIndex];
            // Placement identities are names in the composed document; the ordinal keeps repeated identities distinct.
            var identity = string.Create(CultureInfo.InvariantCulture, $"{instance.Id:X16}#{placement}");
            placements.Add(new ModelScenePlacement(identity, model, instance.Transform));
            elementIds.Add(instance.Id);
            selectable.Add(plan.IsSelectable(placement));
            instances.Add(instanceIndex);
        }

        if (placements.Count == 0) return new WorldSceneModelComposer(null, [], missing);
        var entry = presentation.Entry;
        var name = string.IsNullOrWhiteSpace(entry.Label) ? entry.Id : entry.Label;
        var composition = ModelSceneComposer.Compose(name, placements, document.Units, null, entry.Id,
            cancellationToken);
        var map = WorldSceneCompositionMap.Create(composition, elementIds, selectable, cancellationToken);
        return new WorldSceneModelComposer(map, [.. instances], missing);
    }
}
