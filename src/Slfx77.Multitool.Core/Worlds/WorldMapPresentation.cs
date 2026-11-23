// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>The loaded map of one world catalog entry, with how the map view inspects, describes and shows it.</summary>
/// <remarks>
///     The document's inspection domain must carry the entry's source generation, so element identities and their
///     occurrences are scoped to one loaded source. Everything beyond the entry and the document is optional. Without
///     <see cref="Elements" />, a document whose
///     domain was sized with <see cref="MaterializedMarkerTargets.Count" /> numbers its materialized markers through a
///     <see cref="MaterializedMarkerTargets" />; without <see cref="Inspection" />, a
///     <see cref="MapMarkerInspectionProvider" /> over those elements answers clicks and hovers. The host resolves
///     both through <see cref="ResolveElements" /> and <see cref="ResolveInspection" />, once per presentation.
/// </remarks>
public sealed class WorldMapPresentation
{
    private readonly IWorldElementTargets? _elements;
    private readonly IInspectionProvider<MapInspectionContext>? _inspection;
    private readonly Lazy<IWorldElementTargets?> _resolvedElements;
    private readonly Lazy<IInspectionProvider<MapInspectionContext>?> _resolvedInspection;

    /// <summary>Pairs an entry with its loaded map.</summary>
    /// <param name="entry">The catalog entry, which must offer a map.</param>
    /// <param name="document">The entry's map document, whose domain carries the entry's source generation.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The entry does not offer a map, or the document's domain belongs to another source generation.
    /// </exception>
    public WorldMapPresentation(WorldEntry entry, MapDocument document)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(document);
        if (!entry.HasMap2D)
        {
            throw new ArgumentException("The world catalog entry does not offer a map.", nameof(entry));
        }

        if (document.Domain.SourceGeneration != entry.SourceGeneration)
        {
            throw new ArgumentException("The map document belongs to another source generation than its entry.",
                nameof(document));
        }

        Entry = entry;
        Document = document;
        _resolvedElements = new Lazy<IWorldElementTargets?>(CreateElements);
        _resolvedInspection = new Lazy<IInspectionProvider<MapInspectionContext>?>(CreateInspection);
    }

    /// <summary>Gets the catalog entry.</summary>
    public WorldEntry Entry { get; }

    /// <summary>Gets the map document.</summary>
    public MapDocument Document { get; }

    /// <summary>Gets the optional inspection provider; null uses <see cref="MapMarkerInspectionProvider" />.</summary>
    /// <exception cref="ArgumentException">The provider uses another domain than the document.</exception>
    public IInspectionProvider<MapInspectionContext>? Inspection
    {
        get => _inspection;
        init
        {
            if (value is not null && !ReferenceEquals(value.Domain, Document.Domain))
            {
                throw new ArgumentException("The map provider must use the document's exact inspection domain.",
                    nameof(Inspection));
            }

            _inspection = value;
        }
    }

    /// <summary>Gets the optional property lookup for the inspection panel over the document's occurrences.</summary>
    public Func<InspectionTarget, MapInspectionDetails>? Describe { get; init; }

    /// <summary>Gets the optional one-line hover text, the World tab's status line, over the same occurrences.</summary>
    public Func<InspectionTarget, string?>? DescribeHover { get; init; }

    /// <summary>
    ///     Gets the optional element bridge of the document's domain; null numbers the materialized markers with a
    ///     <see cref="MaterializedMarkerTargets" />.
    /// </summary>
    /// <exception cref="ArgumentException">The bridge uses another domain than the document.</exception>
    public IWorldElementTargets? Elements
    {
        get => _elements;
        init
        {
            if (value is not null && !ReferenceEquals(value.Domain, Document.Domain))
            {
                throw new ArgumentException("The element bridge must use the document's exact inspection domain.",
                    nameof(Elements));
            }

            _elements = value;
        }
    }

    /// <summary>Gets the optional view options of this map; null uses the host's options.</summary>
    public MapViewOptions? ViewOptions { get; init; }

    /// <summary>Gets the element bridge the host uses: <see cref="Elements" />, or the materialized default.</summary>
    /// <returns>
    ///     The bridge, or null when no bridge is supplied and the domain has fewer targets than the materialized
    ///     markers.
    /// </returns>
    public IWorldElementTargets? ResolveElements()
    {
        return _resolvedElements.Value;
    }

    /// <summary>Gets the provider the host uses: <see cref="Inspection" />, or the marker provider over the elements.</summary>
    /// <returns>The provider, or null when neither a provider nor an element bridge is available.</returns>
    public IInspectionProvider<MapInspectionContext>? ResolveInspection()
    {
        return _resolvedInspection.Value;
    }

    /// <summary>Creates the default element bridge once.</summary>
    /// <returns>The bridge, or null.</returns>
    private IWorldElementTargets? CreateElements()
    {
        if (Elements is { } elements)
        {
            return elements;
        }

        return Document.Domain.TargetCount >= MaterializedMarkerTargets.Count(Document.Layers)
            ? new MaterializedMarkerTargets(Document.Domain, Document.Layers)
            : null;
    }

    /// <summary>Creates the default provider once.</summary>
    /// <returns>The provider, or null.</returns>
    private IInspectionProvider<MapInspectionContext>? CreateInspection()
    {
        if (Inspection is { } inspection)
        {
            return inspection;
        }

        return ResolveElements() is { } elements ? new MapMarkerInspectionProvider(Document, elements) : null;
    }
}
