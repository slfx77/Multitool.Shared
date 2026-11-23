// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.WinUI.Direct3D12.Worlds;

/// <summary>Loads the models a composition plan names and composes the planned placements into one model document.</summary>
/// <remarks>
///     Each distinct model key is loaded once through the scene's <see cref="IWorldSceneContentProvider" />, and its
///     source layer sets are lowered once with the world view's policy (<see cref="WorldSceneLayerLowering" />) before
///     any placement is composed, so the composed document declares no layer set and the native scene stack, which
///     draws none, admits it. Lowering a model once is the same as lowering the composed document: the composer scopes
///     every set and exclusive group by placement, so no group spans placements. Its source geometry forms (face lists,
///     point indices, attribute streams, normal provenance, unnormalized vertex normals) and its extras are lowered next
///     (<see cref="WorldSceneSourceLowering" />), for the same reason and without changing what is drawn; a model the
///     lowering refuses fails the composition with the refusal's message. The attribute streams a material's palette
///     light program selects are then restored onto the lowered model (<see cref="WorldScenePaletteLightStreams" />),
///     which keeps every other stream dropped. Each placement's root node is named by
///     <see cref="WorldScenePlacementName" />, the full occurrence identity (instance id and plan ordinal) a palette light
///     route maps to its placement record. Placements whose key resolves to
///     nothing are left out and counted. The rest become <see cref="ModelScenePlacement" />s with the instance's exact
///     transform, in plan order, and <see cref="ModelSceneComposer" /> shares each model's geometry among its placements
///     (D2: one decode path through <see cref="ModelDocument" />). The viewer's display settings join the lowerings:
///     the layer sets it turned off are hidden by the layer lowering, and with faithful texture filtering every sampler
///     is point sampled (<see cref="WorldSceneTextureFiltering" />) before the source lowering merges equal samplers. A
///     presenter recomposing the same presentation for a changed setting passes the models it already loaded, so only
///     the lowerings and the composition run again. Runs off the UI thread.
/// </remarks>
internal sealed class WorldSceneModelComposer
{
    /// <summary>Retains a completed composition.</summary>
    /// <param name="map">The element map of the composed document, or null when nothing could be composed.</param>
    /// <param name="instanceIndices">The document instance of each composed placement.</param>
    /// <param name="missingCount">The planned placements whose model could not be loaded.</param>
    /// <param name="layers">The lowering of each loaded model that declared layer sets.</param>
    /// <param name="sources">The lowering of each loaded model that carried source geometry forms or extras.</param>
    private WorldSceneModelComposer(WorldSceneCompositionMap? map, int[] instanceIndices, int missingCount,
        WorldSceneLayerLowering[] layers, WorldSceneSourceLowering[] sources)
    {
        Map = map;
        InstanceIndices = instanceIndices;
        MissingCount = missingCount;
        Layers = Array.AsReadOnly(layers);
        Sources = Array.AsReadOnly(sources);
    }

    /// <summary>Gets the element map of the composed document, or null when no planned model could be loaded.</summary>
    internal WorldSceneCompositionMap? Map { get; }

    /// <summary>Gets each composed placement's index into the scene document's instances.</summary>
    internal IReadOnlyList<int> InstanceIndices { get; }

    /// <summary>Gets the number of planned placements left out because their model could not be loaded.</summary>
    internal int MissingCount { get; }

    /// <summary>
    ///     Gets the lowering of every loaded model that declared layer sets, in the plan's model-key order, each with
    ///     its <see cref="WorldSceneLayerLowering.ModelKey" />; models without layer sets are not listed.
    /// </summary>
    internal IReadOnlyList<WorldSceneLayerLowering> Layers { get; }

    /// <summary>
    ///     Gets the source-form lowering of every loaded model that carried source geometry forms or extras, in the plan's
    ///     model-key order, each with its <see cref="WorldSceneSourceLowering.ModelKey" />; other models are not listed.
    /// </summary>
    internal IReadOnlyList<WorldSceneSourceLowering> Sources { get; }

    /// <summary>Loads, lowers and composes a plan.</summary>
    /// <param name="presentation">The scene presentation, whose entry names the composition.</param>
    /// <param name="plan">The admitted plan.</param>
    /// <param name="content">The scene's content provider.</param>
    /// <param name="cancellationToken">Cancels loading, lowering and composing.</param>
    /// <returns>The composition.</returns>
    /// <exception cref="OperationCanceledException">The work was canceled.</exception>
    /// <exception cref="InvalidDataException">A loaded model's layer set names a node outside the model.</exception>
    /// <exception cref="NotSupportedException">
    ///     A loaded model carries a source form the lowering refuses, or the composition exceeds the composer's row or
    ///     reference budget.
    /// </exception>
    internal static Task<WorldSceneModelComposer> ComposeAsync(WorldScenePresentation presentation,
        WorldSceneCompositionPlan plan, IWorldSceneContentProvider content, CancellationToken cancellationToken)
    {
        return ComposeAsync(presentation, plan, content, null, false, null, cancellationToken);
    }

    /// <summary>Loads (or reuses), lowers and composes a plan under the viewer's display settings.</summary>
    /// <param name="presentation">The scene presentation, whose entry names the composition.</param>
    /// <param name="plan">The admitted plan.</param>
    /// <param name="content">The scene's content provider.</param>
    /// <param name="hiddenLayerSets">The identities of the layer sets the viewer turned off, or null for none.</param>
    /// <param name="pointSampled">Whether every texture is presented point sampled.</param>
    /// <param name="loaded">
    ///     The models already loaded for this presentation by key (a failed load as null), reused and filled in; null to
    ///     load every model.
    /// </param>
    /// <param name="cancellationToken">Cancels loading, lowering and composing.</param>
    /// <returns>The composition.</returns>
    /// <exception cref="OperationCanceledException">The work was canceled.</exception>
    /// <exception cref="InvalidDataException">A loaded model's layer set names a node outside the model.</exception>
    /// <exception cref="NotSupportedException">
    ///     A loaded model carries a source form the lowering refuses, or the composition exceeds the composer's row or
    ///     reference budget.
    /// </exception>
    internal static async Task<WorldSceneModelComposer> ComposeAsync(WorldScenePresentation presentation,
        WorldSceneCompositionPlan plan, IWorldSceneContentProvider content, IReadOnlySet<string>? hiddenLayerSets,
        bool pointSampled, ConcurrentDictionary<string, ModelDocument?>? loaded, CancellationToken cancellationToken)
    {
        var models = new ModelDocument?[plan.ModelKeys.Count];
        var layers = new List<WorldSceneLayerLowering>();
        var sources = new List<WorldSceneSourceLowering>();
        for (var model = 0; model < models.Length; model++)
        {
            var key = plan.ModelKeys[model];
            if (loaded is null || !loaded.TryGetValue(key, out var document))
            {
                document = await content.LoadModelAsync(key, cancellationToken).ConfigureAwait(false);
                loaded?.TryAdd(key, document);
            }

            if (document is null)
            {
                continue;
            }

            // The native stack draws no layer set and refuses a document that declares one: lower each model once here.
            var lowering = WorldSceneLayerLowering.Lower(document, key, hiddenLayerSets, cancellationToken);
            if (lowering.IsLowered)
            {
                layers.Add(lowering);
            }

            var shown = pointSampled
                ? WorldSceneTextureFiltering.PointSample(lowering.Document, cancellationToken)
                : lowering.Document;
            // It also refuses source geometry forms and unnormalized vertex normals; the composer's metadata budget
            // would carry each model's extras.
            var source = WorldSceneSourceLowering.Lower(shown, key, cancellationToken);
            if (source.IsLowered)
            {
                sources.Add(source);
            }

            // Palette light programs read named streams through their route: restore exactly those.
            models[model] = WorldScenePaletteLightStreams.Restore(source, cancellationToken);
        }

        var scene = plan.Document;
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
            var instance = scene.Instances[instanceIndex];
            // Placement identities are names in the composed document; the ordinal keeps repeated identities distinct.
            var identity = WorldScenePlacementName.Format(instance.Id, placement);
            placements.Add(new ModelScenePlacement(identity, model, instance.Transform));
            elementIds.Add(instance.Id);
            selectable.Add(plan.IsSelectable(placement));
            instances.Add(instanceIndex);
        }

        if (placements.Count == 0)
        {
            return new WorldSceneModelComposer(null, [], missing, [.. layers], [.. sources]);
        }

        var entry = presentation.Entry;
        var name = string.IsNullOrWhiteSpace(entry.Label) ? entry.Id : entry.Label;
        var composition = ModelSceneComposer.Compose(name, placements, scene.Units, null, entry.Id,
            cancellationToken);
        var map = WorldSceneCompositionMap.Create(composition, elementIds, selectable, cancellationToken);
        return new WorldSceneModelComposer(map, [.. instances], missing, [.. layers], [.. sources]);
    }
}
