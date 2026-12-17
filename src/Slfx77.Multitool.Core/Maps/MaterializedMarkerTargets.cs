// SPDX-License-Identifier: 0BSD

using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>
///     Dense inspection occurrences for a fully materialized element list: the markers of a map whose markers are all in
///     its layers (an Arena level, a Fallout map, a Tactics mission), or the placed instances of a scene, plus optional
///     selectable grid cells.
/// </summary>
/// <remarks>
///     Occurrences are positions, never derived from the identities: every materialized marker of the first layer, then
///     of the next layer, and so on (or the element list in its given order), followed by the supplied cells. The full
///     64-bit identity is kept per occurrence, so both directions are exact for any identity, including identities above
///     <see cref="int.MaxValue" /> and identities that share their low 32 bits. The numbering is immutable for the
///     lifetime of <see cref="Domain" />, so an occurrence retained in selection history always names the same element;
///     a new document or source generation gets a new domain and a new bridge. Targets of any other domain, including a
///     stale domain of an earlier generation, and unknown identities are rejected. Size the domain with
///     <see cref="Count" /> (or the element count) before building the document. This bridge copies one identity per
///     element; adapters with streamed markers implement <see cref="IWorldElementTargets" /> over their own indexes
///     instead. Immutable and safe for concurrent reads.
/// </remarks>
public sealed class MaterializedMarkerTargets : IWorldElementTargets
{
    private readonly FrozenDictionary<MapGridCell, int> _cellOccurrences;
    private readonly MapGridCell[] _cells;
    private readonly ulong[] _elementIds;
    private readonly FrozenDictionary<ulong, int> _elementOccurrences;

    /// <summary>Numbers the materialized markers of the layers and the supplied cells.</summary>
    /// <param name="domain">The document's domain; its target count must be at least <see cref="Count" />.</param>
    /// <param name="layers">The document's layers, in document order.</param>
    /// <param name="cells">Optional selectable cells, typically the cells that exist in the source.</param>
    /// <exception cref="ArgumentNullException">The domain or layers are null, or a layer is null.</exception>
    /// <exception cref="ArgumentException">A marker identity or a cell repeats.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The domain has fewer targets than the markers and cells.</exception>
    public MaterializedMarkerTargets(InspectionDomain domain, IReadOnlyList<MapLayer> layers,
        IReadOnlyList<MapGridCell>? cells = null)
        : this(domain, MarkerIds(layers), cells, nameof(layers))
    {
    }

    /// <summary>Numbers a validated element list and cell list.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="elementIds">The owned element identities in occurrence order.</param>
    /// <param name="cells">The optional cells.</param>
    /// <param name="elementsParameter">The public argument name for element errors.</param>
    private MaterializedMarkerTargets(InspectionDomain domain, ulong[] elementIds, IReadOnlyList<MapGridCell>? cells,
        string elementsParameter)
    {
        ArgumentNullException.ThrowIfNull(domain);
        _cells = cells is null ? [] : [.. cells];
        if (domain.TargetCount < (long)elementIds.Length + _cells.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(domain), "The inspection domain has too few targets.");
        }

        var elements = new Dictionary<ulong, int>(elementIds.Length);
        for (var occurrence = 0; occurrence < elementIds.Length; occurrence++)
        {
            if (!elements.TryAdd(elementIds[occurrence], occurrence))
            {
                throw new ArgumentException("Element identities must be unique within one domain.",
                    elementsParameter);
            }
        }

        var cellOccurrences = new Dictionary<MapGridCell, int>(_cells.Length);
        for (var index = 0; index < _cells.Length; index++)
        {
            if (!cellOccurrences.TryAdd(_cells[index], elementIds.Length + index))
            {
                throw new ArgumentException("Map grid cells must not repeat.", nameof(cells));
            }
        }

        Domain = domain;
        _elementIds = elementIds;
        _elementOccurrences = elements.ToFrozenDictionary();
        _cellOccurrences = cellOccurrences.ToFrozenDictionary();
    }

    /// <summary>Gets the number of element occurrences, which come first.</summary>
    public int MarkerCount => _elementIds.Length;

    /// <summary>Gets the number of cell occurrences, which follow the elements.</summary>
    public int CellCount => _cells.Length;

    /// <summary>Gets the exact domain of the occurrences.</summary>
    public InspectionDomain Domain { get; }

    /// <inheritdoc />
    /// <summary>Looks up a materialized element identity and creates its target in this bridge's exact domain.</summary>
    /// <param name="elementId">The full element identity to look up.</param>
    /// <param name="target">The matching domain occurrence, or null when the identity was not materialized.</param>
    /// <returns>True when the element belongs to this bridge; cell occurrences are resolved separately.</returns>
    public bool TryGetTarget(ulong elementId, [NotNullWhen(true)] out InspectionTarget? target)
    {
        target = _elementOccurrences.TryGetValue(elementId, out var occurrence)
            ? new InspectionTarget(Domain, occurrence)
            : null;
        return target is not null;
    }

    /// <inheritdoc />
    /// <summary>Resolves an element occurrence only when its target belongs to this exact domain.</summary>
    /// <param name="target">The target to resolve, or null.</param>
    /// <param name="elementId">The full element identity on success; zero on failure.</param>
    /// <returns>False for a null target, another domain, a cell occurrence or an occurrence beyond the materialized elements.</returns>
    public bool TryGetElementId(InspectionTarget? target, out ulong elementId)
    {
        elementId = 0;
        if (target is null || !ReferenceEquals(target.Domain, Domain) || target.OccurrenceIndex >= _elementIds.Length)
        {
            return false;
        }

        elementId = _elementIds[target.OccurrenceIndex];
        return true;
    }

    /// <summary>Counts the occurrences a bridge over these layers and cells needs; size the domain with it.</summary>
    /// <param name="layers">The document's layers.</param>
    /// <param name="cells">Optional selectable cells.</param>
    /// <returns>The materialized markers of every layer plus the cells.</returns>
    /// <exception cref="ArgumentNullException">The layers are null or contain null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The total does not fit a 32-bit occurrence index.</exception>
    public static int Count(IReadOnlyList<MapLayer> layers, IReadOnlyList<MapGridCell>? cells = null)
    {
        ArgumentNullException.ThrowIfNull(layers);
        long total = cells?.Count ?? 0;
        foreach (var layer in layers)
        {
            ArgumentNullException.ThrowIfNull(layer, nameof(layers));
            total += layer.Markers.Count;
        }

        return total <= int.MaxValue ? (int)total : throw new ArgumentOutOfRangeException(nameof(layers));
    }

    /// <summary>
    ///     Numbers an explicit element list, such as the identities of a scene's placed instances, in its given order.
    /// </summary>
    /// <param name="domain">The domain; its target count must be at least the number of elements.</param>
    /// <param name="elementIds">The element identities; each must appear once.</param>
    /// <returns>The bridge.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">An identity repeats.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The domain has fewer targets than the elements.</exception>
    public static MaterializedMarkerTargets FromElements(InspectionDomain domain, IReadOnlyList<ulong> elementIds)
    {
        ArgumentNullException.ThrowIfNull(elementIds);
        return new MaterializedMarkerTargets(domain, [.. elementIds], null, nameof(elementIds));
    }

    /// <summary>Finds the occurrence of a cell supplied at construction.</summary>
    /// <param name="cell">The cell.</param>
    /// <param name="target">The occurrence when the cell was supplied; otherwise null.</param>
    /// <returns>True when the cell is selectable.</returns>
    public bool TryGetCellTarget(MapGridCell cell, [NotNullWhen(true)] out InspectionTarget? target)
    {
        target = _cellOccurrences.TryGetValue(cell, out var occurrence)
            ? new InspectionTarget(Domain, occurrence)
            : null;
        return target is not null;
    }

    /// <summary>Finds the cell behind an occurrence.</summary>
    /// <param name="target">An occurrence, possibly of another domain.</param>
    /// <param name="cell">The cell when found; otherwise the default cell.</param>
    /// <returns>False for a null target, another domain, or an element occurrence.</returns>
    public bool TryGetCell(InspectionTarget? target, out MapGridCell cell)
    {
        cell = default;
        if (target is null || !ReferenceEquals(target.Domain, Domain))
        {
            return false;
        }

        var index = target.OccurrenceIndex - _elementIds.Length;
        if (index < 0 || index >= _cells.Length)
        {
            return false;
        }

        cell = _cells[index];
        return true;
    }

    /// <summary>Copies the materialized marker identities of the layers in drawing order.</summary>
    /// <param name="layers">The layers.</param>
    /// <returns>The identities.</returns>
    private static ulong[] MarkerIds(IReadOnlyList<MapLayer> layers)
    {
        var ids = new ulong[Count(layers)];
        var occurrence = 0;
        foreach (var marker in layers.SelectMany(static layer => layer.Markers))
        {
            ids[occurrence++] = marker.Id;
        }

        return ids;
    }
}
