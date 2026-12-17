// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>
///     The default map inspection provider: ranked marker hits from <see cref="MapMarkerHitTest" />, then the grid cell
///     under the point when no marker is hit.
/// </summary>
/// <remarks>
///     This reproduces the World tab's click order (dangling references, then map markers, then placed objects, all
///     through the style hit priorities, then the cell) with the shared ranking, so the first result is the World tab's
///     pick and repeated clicks cycle through the rest. Layer, category, scale and disabled filters come from the
///     <see cref="MapInspectionContext" />, as the view draws with the same values. Full 64-bit marker identities become
///     occurrences through an <see cref="IWorldElementTargets" />, one element at a time, so streamed marker sources need
///     no materialized world; a hit whose element the bridge does not know is rejected (not selectable), and a repeated
///     occurrence is kept once. The cell fallback applies only when no marker result remains.
/// </remarks>
public sealed class MapMarkerInspectionProvider : IInspectionProvider<MapInspectionContext>
{
    private readonly Func<MapGridCell, InspectionTarget?>? _cellTarget;

    /// <summary>Binds a document to its element bridge and an optional cell resolver.</summary>
    /// <param name="document">The map document; its grid supplies the cell fallback.</param>
    /// <param name="targets">The element bridge of the document's domain.</param>
    /// <param name="cellTarget">
    ///     Optional resolver from a grid cell to its occurrence, returning null for cells that are not selectable. When
    ///     null and <paramref name="targets" /> is a <see cref="MaterializedMarkerTargets" />, its cells are used.
    /// </param>
    /// <exception cref="ArgumentNullException">The document or bridge is null.</exception>
    /// <exception cref="ArgumentException">The bridge belongs to another domain.</exception>
    public MapMarkerInspectionProvider(MapDocument document, IWorldElementTargets targets,
        Func<MapGridCell, InspectionTarget?>? cellTarget = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(targets);
        if (!ReferenceEquals(targets.Domain, document.Domain))
        {
            throw new ArgumentException("The element bridge must use the document's exact inspection domain.",
                nameof(targets));
        }

        Document = document;
        Targets = targets;
        _cellTarget = cellTarget ?? MaterializedCells(targets);
    }

    /// <summary>Gets the inspected document.</summary>
    public MapDocument Document { get; }

    /// <summary>Gets the element bridge, which views also use to find the marker behind a selected occurrence.</summary>
    public IWorldElementTargets Targets { get; }

    /// <summary>Gets the document's exact inspection domain.</summary>
    public InspectionDomain Domain => Document.Domain;

    /// <summary>Returns ranked marker results, or the cell under the point when no marker is hit.</summary>
    /// <param name="context">The point, tolerance, visible layers and categories, scale and disabled filter.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>At most <see cref="MapMarkerHitTest.MaximumResults" /> results, best first, one per occurrence.</returns>
    /// <exception cref="ArgumentNullException">The context is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     The bridge or cell resolver returned an occurrence of another domain, or a marker source returned invalid data.
    /// </exception>
    /// <exception cref="OperationCanceledException">The query was canceled.</exception>
    public IReadOnlyList<InspectionResult> Query(MapInspectionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var hits = MapMarkerHitTest.Query(Document, context, cancellationToken);
        var results = new List<InspectionResult>(hits.Count);
        var occurrences = new HashSet<int>();
        foreach (var hit in hits)
        {
            if (!Targets.TryGetTarget(hit.Marker.Id, out var target))
            {
                continue;
            }

            RequireDomain(target);
            if (occurrences.Add(target.OccurrenceIndex))
            {
                results.Add(new InspectionResult(target, InspectionHitKind.MapMarker, hit.Distance));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (results.Count == 0 && Document.Grid is { } grid && _cellTarget is { } resolve &&
            grid.TryGetCell(context.Point, out var cell) && resolve(cell) is { } cellTarget)
        {
            RequireDomain(cellTarget);
            results.Add(new InspectionResult(cellTarget, InspectionHitKind.MapCell));
        }

        return results.AsReadOnly();
    }

    /// <summary>Uses the cells of a materialized bridge as the default cell resolver.</summary>
    /// <param name="targets">The element bridge.</param>
    /// <returns>A resolver over the bridge's cells, or null when the bridge is not materialized.</returns>
    private static Func<MapGridCell, InspectionTarget?>? MaterializedCells(IWorldElementTargets targets)
    {
        if (targets is not MaterializedMarkerTargets materialized)
        {
            return null;
        }

        return cell => materialized.TryGetCellTarget(cell, out var target) ? target : null;
    }

    /// <summary>Rejects an occurrence of another domain before it reaches a selection controller.</summary>
    /// <param name="target">The occurrence.</param>
    /// <exception cref="InvalidDataException">The occurrence belongs to another domain.</exception>
    private void RequireDomain(InspectionTarget target)
    {
        if (!ReferenceEquals(target.Domain, Domain))
        {
            throw new InvalidDataException("A map element bridge returned an occurrence of another domain.");
        }
    }
}
