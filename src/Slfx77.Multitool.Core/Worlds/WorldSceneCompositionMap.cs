// SPDX-License-Identifier: 0BSD

using System.Collections.Frozen;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>
///     Maps the nodes and the triangle-pick occurrences of a composed world scene back to the element identities of its
///     placements, and element identities forward to them.
/// </summary>
/// <remarks>
///     <see cref="ModelSceneComposer" /> copies each placement's nodes as one contiguous range starting at its
///     <see cref="ModelCompositionMap.NodeOffset" />, followed by the placement's root helper nodes, so a node belongs to
///     the placement with the largest offset not above it. The shared triangle picker
///     (<see cref="SceneTriangleInspectionProvider" /> over the default scene's <see cref="ScenePoseWorkspace" />) numbers
///     one occurrence per node, in ascending node order, for every node reachable from the default scene's roots whose
///     mesh has at least one primitive; this map reproduces that numbering so a selection made by element identity can be
///     shown in the picker's own domain, and <see cref="MatchesPickDomain" /> confirms the count and document before it is
///     trusted. Element identities are kept whole in both directions; only selectable placements (see
///     <see cref="WorldSceneCompositionPlan.IsSelectable" />) are reachable by identity. Building is O(nodes +
///     placements);
///     every lookup is O(1) or a binary search. Immutable and safe for concurrent reads.
/// </remarks>
public sealed class WorldSceneCompositionMap
{
    private readonly ulong[] _elementIds;
    private readonly int[] _firstOccurrences;
    private readonly int[] _nodeOffsets;
    private readonly int[] _occurrencePlacements;
    private readonly FrozenDictionary<ulong, int> _placementsByElement;
    private readonly bool[] _selectable;

    /// <summary>Retains a completed map.</summary>
    /// <param name="document">The composed document.</param>
    /// <param name="nodeOffsets">The first node of each placement, ascending.</param>
    /// <param name="elementIds">The element identity of each placement.</param>
    /// <param name="selectable">Whether each placement is selectable.</param>
    /// <param name="firstOccurrences">The first pick occurrence of each placement, or minus one.</param>
    /// <param name="occurrencePlacements">The placement of each pick occurrence.</param>
    /// <param name="placementsByElement">The placement of each selectable identity.</param>
    private WorldSceneCompositionMap(ModelDocument document, int[] nodeOffsets, ulong[] elementIds, bool[] selectable,
        int[] firstOccurrences, int[] occurrencePlacements, FrozenDictionary<ulong, int> placementsByElement)
    {
        Document = document;
        _nodeOffsets = nodeOffsets;
        _elementIds = elementIds;
        _selectable = selectable;
        _firstOccurrences = firstOccurrences;
        _occurrencePlacements = occurrencePlacements;
        _placementsByElement = placementsByElement;
        SelectableElementIds = Array.AsReadOnly(elementIds.Where((_, placement) => selectable[placement]).ToArray());
    }

    /// <summary>Gets the composed document whose default scene is drawn and picked.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the number of composed placements.</summary>
    public int PlacementCount => _elementIds.Length;

    /// <summary>Gets the number of occurrences the shared triangle picker numbers for the default scene.</summary>
    public int PickOccurrenceCount => _occurrencePlacements.Length;

    /// <summary>Gets the identities of the selectable placements, in placement order, each once.</summary>
    public IReadOnlyList<ulong> SelectableElementIds { get; }

    /// <summary>Maps a composition to the element identities of its placements.</summary>
    /// <param name="composition">The result of <see cref="ModelSceneComposer.Compose" />.</param>
    /// <param name="elementIds">The element identity of each placement, in composition order.</param>
    /// <param name="selectable">Whether each placement is selectable, in composition order.</param>
    /// <param name="cancellationToken">Checked while walking nodes.</param>
    /// <returns>The map.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The lists do not have one item per placement, or two selectable placements share an identity.
    /// </exception>
    /// <exception cref="InvalidDataException">The composition's node offsets are not ascending.</exception>
    /// <exception cref="OperationCanceledException">The build was canceled.</exception>
    public static WorldSceneCompositionMap Create(ModelCompositionResult composition, IReadOnlyList<ulong> elementIds,
        IReadOnlyList<bool> selectable, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(composition);
        ArgumentNullException.ThrowIfNull(elementIds);
        ArgumentNullException.ThrowIfNull(selectable);
        var placements = composition.Placements;
        if (elementIds.Count != placements.Count)
        {
            throw new ArgumentException("Every placement needs exactly one element identity.", nameof(elementIds));
        }

        if (selectable.Count != placements.Count)
        {
            throw new ArgumentException("Every placement needs exactly one selectability flag.", nameof(selectable));
        }

        var document = composition.Document;
        var offsets = new int[placements.Count];
        for (var placement = 0; placement < offsets.Length; placement++)
        {
            offsets[placement] = placements[placement].NodeOffset;
            if (placement > 0 && offsets[placement] < offsets[placement - 1])
            {
                throw new InvalidDataException("Composed placement node offsets must ascend.");
            }
        }

        var identities = new Dictionary<ulong, int>();
        var selectableCopy = new bool[placements.Count];
        for (var placement = 0; placement < placements.Count; placement++)
        {
            selectableCopy[placement] = selectable[placement];
            if (selectable[placement] && !identities.TryAdd(elementIds[placement], placement))
            {
                throw new ArgumentException("Selectable placements must have distinct element identities.",
                    nameof(elementIds));
            }
        }

        var occurrenceNodes = PickOccurrenceNodes(document, cancellationToken);
        var firstOccurrences = new int[placements.Count];
        Array.Fill(firstOccurrences, -1);
        var occurrencePlacements = new int[occurrenceNodes.Count];
        for (var occurrence = 0; occurrence < occurrenceNodes.Count; occurrence++)
        {
            var placement = FindPlacement(offsets, occurrenceNodes[occurrence]);
            occurrencePlacements[occurrence] = placement;
            if (placement >= 0 && firstOccurrences[placement] < 0)
            {
                firstOccurrences[placement] = occurrence;
            }
        }

        return new WorldSceneCompositionMap(document, offsets, [.. elementIds], selectableCopy, firstOccurrences,
            occurrencePlacements, identities.ToFrozenDictionary());
    }

    /// <summary>Gets a placement's element identity.</summary>
    /// <param name="placement">A placement index.</param>
    /// <returns>The full identity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the composition.</exception>
    public ulong GetElementId(int placement)
    {
        if ((uint)placement >= (uint)_elementIds.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(placement));
        }

        return _elementIds[placement];
    }

    /// <summary>Gets whether a placement is selectable.</summary>
    /// <param name="placement">A placement index.</param>
    /// <returns>True when the placement can be selected by identity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the composition.</exception>
    public bool IsSelectable(int placement)
    {
        if ((uint)placement >= (uint)_selectable.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(placement));
        }

        return _selectable[placement];
    }

    /// <summary>Finds the selectable placement of an element identity.</summary>
    /// <param name="elementId">The full identity.</param>
    /// <param name="placement">The placement index when found; otherwise minus one.</param>
    /// <returns>False for an identity no selectable placement has.</returns>
    public bool TryGetPlacement(ulong elementId, out int placement)
    {
        if (_placementsByElement.TryGetValue(elementId, out placement))
        {
            return true;
        }

        placement = -1;
        return false;
    }

    /// <summary>Finds the placement that owns a node of the composed document.</summary>
    /// <param name="nodeIndex">A node index of <see cref="Document" />.</param>
    /// <param name="placement">The placement index when found; otherwise minus one.</param>
    /// <returns>False for an index outside the document.</returns>
    public bool TryGetPlacementOfNode(int nodeIndex, out int placement)
    {
        placement = (uint)nodeIndex < (uint)Document.Nodes.Count ? FindPlacement(_nodeOffsets, nodeIndex) : -1;
        return placement >= 0;
    }

    /// <summary>Finds the first pick occurrence of a placement: the occurrence a selection by identity shows.</summary>
    /// <param name="placement">A placement index.</param>
    /// <param name="occurrence">The occurrence when the placement draws a picked mesh; otherwise minus one.</param>
    /// <returns>False for an index outside the composition or a placement without pickable geometry.</returns>
    public bool TryGetPickOccurrence(int placement, out int occurrence)
    {
        occurrence = (uint)placement < (uint)_firstOccurrences.Length ? _firstOccurrences[placement] : -1;
        return occurrence >= 0;
    }

    /// <summary>Finds the placement of a pick occurrence.</summary>
    /// <param name="occurrence">An occurrence of the picker's domain.</param>
    /// <param name="placement">The placement index when found; otherwise minus one.</param>
    /// <returns>False for an occurrence outside the picker's numbering.</returns>
    public bool TryGetPlacementOfPickOccurrence(int occurrence, out int placement)
    {
        placement = (uint)occurrence < (uint)_occurrencePlacements.Length ? _occurrencePlacements[occurrence] : -1;
        return placement >= 0;
    }

    /// <summary>Tests whether a picker domain numbers this composition the way this map does.</summary>
    /// <param name="domain">The picker's current domain, or null before the picker has prepared one.</param>
    /// <returns>True for a domain over <see cref="Document" /> with exactly <see cref="PickOccurrenceCount" /> targets.</returns>
    public bool MatchesPickDomain(InspectionDomain? domain)
    {
        return domain is not null && ReferenceEquals(domain.CatalogIdentity, Document) &&
               domain.TargetCount == PickOccurrenceCount;
    }

    /// <summary>Lists, in ascending order, the nodes the shared triangle picker numbers for the default scene.</summary>
    /// <param name="document">The composed document.</param>
    /// <param name="cancellationToken">Checked while walking nodes.</param>
    /// <returns>The picked node indices; the list position is the occurrence.</returns>
    /// <remarks>
    ///     Reproduces <see cref="ScenePoseEvaluator" />'s selection: roots of the scene are selected, then, visiting
    ///     nodes breadth first from the parentless ones, every node with a parent takes its parent's selection. A node
    ///     contributes when it is selected, has a mesh and that mesh has a primitive.
    /// </remarks>
    private static List<int> PickOccurrenceNodes(ModelDocument document, CancellationToken cancellationToken)
    {
        var nodes = document.Nodes;
        var parents = new int[nodes.Count];
        Array.Fill(parents, -1);
        for (var node = 0; node < nodes.Count; node++)
        {
            foreach (var child in nodes[node].Children)
            {
                parents[child] = node;
            }
        }

        var order = new List<int>(nodes.Count);
        var pending = new Queue<int>();
        for (var node = 0; node < parents.Length; node++)
        {
            if (parents[node] < 0)
            {
                pending.Enqueue(node);
            }
        }

        while (pending.TryDequeue(out var node))
        {
            if ((order.Count & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            order.Add(node);
            foreach (var child in nodes[node].Children)
            {
                pending.Enqueue(child);
            }
        }

        var selected = new bool[nodes.Count];
        foreach (var root in document.Scenes[document.DefaultSceneIndex].RootNodeIndices)
        {
            selected[root] = true;
        }

        foreach (var node in order)
        {
            if (parents[node] >= 0)
            {
                selected[node] = selected[parents[node]];
            }
        }

        var picked = new List<int>();
        for (var node = 0; node < nodes.Count; node++)
        {
            if (selected[node] && nodes[node].MeshIndex is { } mesh && document.Meshes[mesh].Primitives.Count > 0)
            {
                picked.Add(node);
            }
        }

        return picked;
    }

    /// <summary>Finds the placement whose node range contains a node.</summary>
    /// <param name="offsets">The ascending first nodes of the placements.</param>
    /// <param name="node">The node index.</param>
    /// <returns>The placement, or minus one for a node before the first placement.</returns>
    private static int FindPlacement(int[] offsets, int node)
    {
        var found = Array.BinarySearch(offsets, node);
        if (found >= 0)
        {
            // Equal offsets belong to placements without nodes; the last of them owns the node.
            while (found + 1 < offsets.Length && offsets[found + 1] == node)
            {
                found++;
            }

            return found;
        }

        return ~found - 1;
    }
}
