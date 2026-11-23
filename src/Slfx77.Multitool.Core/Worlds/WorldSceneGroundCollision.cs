// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     A world scene's ground-only collision source, such as a terrain walked as a floor and never as a wall, and the
///     layer
///     set that names the nodes it covers (<see cref="WorldSceneDocument.GroundCollision" />).
/// </summary>
/// <remarks>
///     <para>
///         A view composes it with collision over the rest of its shown geometry: the nodes it covers (see
///         <see cref="FindCoveredNodes" />) are left out of the geometry collision, the floor is the higher of its ground
///         and
///         the geometry's support within the walk body's step, and walls and ceilings are the geometry's alone
///         (<see cref="CompositeCameraCollisionProvider" />).
///     </para>
///     <para>
///         Coverage is by layer-set membership, not by instance: a classic world places its whole map as one model whose
///         terrain shares the instance with the meshes standing on it, and its scene readers already put that terrain in a
///         layer set (BethesdaMultitool's readers in <c>scene.terrain</c>), whose members keep their node indices through
///         the world view's lowerings and composition. A model that places its terrain alone covers it whole by declaring
///         the set over its root.
///     </para>
/// </remarks>
public sealed class WorldSceneGroundCollision
{
    /// <summary>Validates and retains the source and the layer set it covers.</summary>
    /// <param name="provider">The ground-only provider, in the document's coordinates; it must sample ground.</param>
    /// <param name="layerSetId">
    ///     The identity of the source layer set whose members the provider covers, compared ordinally with the identities
    ///     the placed models declare.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The provider cannot sample ground, or the identity is empty or white space.</exception>
    public WorldSceneGroundCollision(ICameraCollisionProvider provider, string layerSetId)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(layerSetId);
        if (!provider.CanSampleGround)
        {
            throw new ArgumentException("A ground collision source must sample ground.", nameof(provider));
        }

        Provider = provider;
        LayerSetId = layerSetId;
    }

    /// <summary>Gets the borrowed ground-only provider.</summary>
    public ICameraCollisionProvider Provider { get; }

    /// <summary>Gets the identity of the layer set whose members the provider covers.</summary>
    public string LayerSetId { get; }

    /// <summary>
    ///     Finds the nodes of a composed world scene this source covers: in every placement whose model declares
    ///     <see cref="LayerSetId" />, that set's members and every node under them, as the world view's layer lowering
    ///     treats a member's subtree.
    /// </summary>
    /// <param name="map">The composition's element map; its document is the scene a view presents.</param>
    /// <param name="placedModels">
    ///     The model each composed placement places, in placement order, with its layer sets (as the content provider
    ///     returned it; the world view's layer and source lowerings keep every node index), or null for a placement whose
    ///     model declares no layer set.
    /// </param>
    /// <param name="cancellationToken">Checked while walking nodes.</param>
    /// <returns>One flag per node of the map's document; true for a covered node.</returns>
    /// <remarks>
    ///     <see cref="ModelSceneComposer" /> copies each placement's nodes as one contiguous range, its model's nodes in
    ///     order followed by its root helpers, so a model node <c>m</c> of placement <c>p</c> is the composed node at the
    ///     first node the map assigns to <c>p</c>, plus <c>m</c>. O(nodes x log placements).
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The models are not one per placement, or a model declaring the set has more nodes than its placement holds.
    /// </exception>
    /// <exception cref="InvalidDataException">A member of the set is outside its model's node domain.</exception>
    /// <exception cref="OperationCanceledException">The search was canceled.</exception>
    public bool[] FindCoveredNodes(WorldSceneCompositionMap map, IReadOnlyList<ModelDocument?> placedModels,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(placedModels);
        if (placedModels.Count != map.PlacementCount)
        {
            throw new ArgumentException("Every composed placement needs exactly one model entry.",
                nameof(placedModels));
        }

        var nodes = map.Document.Nodes;
        var covered = new bool[nodes.Count];
        if (!placedModels.Any(Declares))
        {
            return covered;
        }

        var first = new int[placedModels.Count];
        var held = new int[placedModels.Count];
        Array.Fill(first, -1);
        for (var node = 0; node < nodes.Count; node++)
        {
            if ((node & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (!map.TryGetPlacementOfNode(node, out var placement))
            {
                continue;
            }

            if (first[placement] < 0)
            {
                first[placement] = node;
            }

            held[placement]++;
        }

        var pending = new Stack<int>();
        for (var placement = 0; placement < placedModels.Count; placement++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (placedModels[placement] is not { } model || !Declares(model))
            {
                continue;
            }

            if (held[placement] < model.Nodes.Count)
            {
                throw new ArgumentException("A placed model has more nodes than its composed placement holds.",
                    nameof(placedModels));
            }

            foreach (var member in model.LayerSets.Where(IsCoveredSet).SelectMany(static set => set.Members))
            {
                if ((uint)member >= (uint)model.Nodes.Count)
                {
                    throw new InvalidDataException("A layer-set member is outside the model's node domain.");
                }

                pending.Push(first[placement] + member);
            }
        }

        var visited = 0;
        while (pending.TryPop(out var node))
        {
            if (covered[node])
            {
                continue;
            }

            if ((++visited & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            covered[node] = true;
            foreach (var child in nodes[node].Children)
            {
                pending.Push(child);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return covered;
    }

    /// <summary>Tests whether a placed model declares this source's layer set.</summary>
    /// <param name="model">The model, or null for one that declares no layer set.</param>
    /// <returns>True when the model declares a set with <see cref="LayerSetId" />.</returns>
    private bool Declares(ModelDocument? model)
    {
        return model is not null && model.LayerSets.Any(IsCoveredSet);
    }

    /// <summary>Tests whether a layer set is the one this source covers.</summary>
    /// <param name="set">A placed model's layer set.</param>
    /// <returns>True when its identity is <see cref="LayerSetId" />, compared ordinally.</returns>
    private bool IsCoveredSet(SceneLayerSet set)
    {
        return string.Equals(set.Id, LayerSetId, StringComparison.Ordinal);
    }
}
