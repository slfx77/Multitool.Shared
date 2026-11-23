// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Worlds;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Maps;

/// <summary>
///     Checks the default map provider (ranked marker hits, then the cell) and the element identity bridge between full
///     64-bit marker identities and dense, domain-scoped inspection occurrences.
/// </summary>
public sealed class MapMarkerInspectionProviderTests
{
    /// <summary>
    ///     Results follow the hit test's ranking exactly, mapped to occurrences: the map marker outranks the nearer object,
    ///     and nearer objects come first.
    /// </summary>
    /// <remarks>Control: ordering by occurrence or by distance alone puts the object marker 10 first.</remarks>
    [Fact]
    public void ResultsFollowTheHitTestRanking()
    {
        var objects = Layer("objects", new MapMarkerStyle { HitPriority = 1, HitRadius = 100 }, Marker(10, 1, 0),
            Marker(11, 5, 0));
        var markers = Layer("markers", new MapMarkerStyle { HitPriority = 2, HitRadius = 100 }, Marker(20, 9, 0));
        var (document, targets) = Build([objects, markers]);
        var provider = new MapMarkerInspectionProvider(document, targets);
        var context = Context(0, 0, 1, "objects", "markers");
        var results = provider.Query(context, TestContext.Current.CancellationToken);
        var hits = MapMarkerHitTest.Query(document, context, TestContext.Current.CancellationToken);
        Assert.Equal(hits.Select(static hit => hit.Marker.Id), results.Select(result => Id(targets, result)));
        Assert.Equal(new ulong[] { 20, 10, 11 }, results.Select(result => Id(targets, result)));
        Assert.All(results, static result => Assert.Equal(InspectionHitKind.MapMarker, result.Kind));
        Assert.Equal(hits.Select(static hit => (double?)hit.Distance),
            results.Select(static result => result.Distance));
        Assert.Same(document.Domain, provider.Domain);
        Assert.Same(targets, provider.Targets);
    }

    /// <summary>
    ///     The cell under the point is returned only when no marker is hit, and only for cells the bridge numbers; the
    ///     appended <see cref="InspectionHitKind.MapCell" /> leaves every existing kind's value unchanged.
    /// </summary>
    /// <remarks>Control: always appending the cell gives two results for the first click.</remarks>
    [Fact]
    public void CellFallbackOnlyOnAMarkerMiss()
    {
        Assert.Equal(5, (int)InspectionHitKind.RasterPixel);
        Assert.Equal(6, (int)InspectionHitKind.MapCell);
        var grid = new MapGrid(default, 100, 100, true);
        var layer = Layer("markers", new MapMarkerStyle { HitRadius = 10 }, Marker(1, 50, 50));
        var cells = new[] { new MapGridCell(0, -1), new MapGridCell(1, -1) };
        var (document, targets) = Build([layer], grid, cells);
        var provider = new MapMarkerInspectionProvider(document, targets);
        var token = TestContext.Current.CancellationToken;
        var marker = Assert.Single(provider.Query(Context(50, 50, 1, "markers"), token));
        Assert.Equal(InspectionHitKind.MapMarker, marker.Kind);
        var cell = Assert.Single(provider.Query(Context(150, 50, 1, "markers"), token));
        Assert.Equal(InspectionHitKind.MapCell, cell.Kind);
        Assert.True(targets.TryGetCell(cell.Target, out var found));
        Assert.Equal(new MapGridCell(1, -1), found);
        Assert.False(targets.TryGetElementId(cell.Target, out _));
        Assert.Empty(provider.Query(Context(550, 50, 1, "markers"), token));
        var explicitCells = new MapMarkerInspectionProvider(document, targets, static _ => null);
        Assert.Empty(explicitCells.Query(Context(150, 50, 1, "markers"), token));
    }

    /// <summary>Hidden categories, disabled markers and hidden layers are not inspected, as they are not drawn.</summary>
    [Fact]
    public void FiltersOfTheContextApply()
    {
        var disabled = new MapMarker(3, default, "off", flags: MapMarkerStates.Disabled);
        var layer = Layer("a", new MapMarkerStyle { HitRadius = 100 }, Marker(1, 0, 0, 0), Marker(2, 1, 0, 1),
            disabled);
        var (document, targets) = Build([layer]);
        var provider = new MapMarkerInspectionProvider(document, targets);
        var token = TestContext.Current.CancellationToken;
        var filtered = new MapInspectionContext(default, 0, new HashSet<string> { "a" })
        {
            Scale = 1, VisibleCategories = new HashSet<string> { "static" }
        };
        Assert.Equal(new ulong[] { 2 }, provider.Query(filtered, token).Select(result => Id(targets, result)));
        var shown = new MapInspectionContext(default, 0, new HashSet<string> { "a" })
        {
            Scale = 1, VisibleCategories = new HashSet<string> { "static" }, IncludeDisabled = true
        };
        Assert.Equal(new ulong[] { 3, 2 }, provider.Query(shown, token).Select(result => Id(targets, result)));
        Assert.Empty(provider.Query(Context(0, 0, 1), token));
    }

    /// <summary>
    ///     Identities above <see cref="int.MaxValue" />, at the top of the 64-bit range, and identities that share their
    ///     low 32 bits all keep distinct positional occurrences and come back exactly from a click.
    /// </summary>
    /// <remarks>
    ///     Control: an occurrence derived by narrowing the identity to 32 bits collides the two fold-packed identities
    ///     of record 0x42 and overflows the others.
    /// </remarks>
    [Fact]
    public void IdentitiesAboveInt32AndSharedLowBitsRoundTripExactly()
    {
        var ids = new[]
        {
            (ulong)int.MaxValue + 1, 0xFFFF_FFFF_FFFF_FFFEUL, ulong.MaxValue, 0x1_0000_0042UL, 0x2_0000_0042UL
        };
        var layer = Layer("markers", ids.Select(static (id, index) => Marker(id, index * 100, 0)).ToArray());
        var (document, targets) = Build([layer]);
        var provider = new MapMarkerInspectionProvider(document, targets);
        var token = TestContext.Current.CancellationToken;
        for (var index = 0; index < ids.Length; index++)
        {
            var result = Assert.Single(provider.Query(Context(index * 100, 0, 1, "markers"), token));
            Assert.Equal(index, result.Target.OccurrenceIndex);
            Assert.Equal(ids[index], Id(targets, result));
            Assert.True(targets.TryGetTarget(ids[index], out var target));
            Assert.Equal(result.Target, target);
        }

        var elements = MaterializedMarkerTargets.FromElements(Domain(ids.Length), ids);
        Assert.All(ids, id =>
        {
            Assert.True(elements.TryGetTarget(id, out var target));
            Assert.True(elements.TryGetElementId(target, out var back));
            Assert.Equal(id, back);
        });
        Assert.False(elements.TryGetTarget(0x42, out _));
    }

    /// <summary>
    ///     One source object placed twice (its record identity with a fold index packed above it) gives two selectable,
    ///     distinct occurrences that survive selection history; an exactly repeated identity is rejected.
    /// </summary>
    /// <remarks>Control: keying occurrences by the record identity alone merges the two placements.</remarks>
    [Fact]
    public void DuplicatePlacementsStayDistinctThroughHistory()
    {
        const ulong record = 0x0010_ABCD;
        const ulong second = (1UL << 32) | record;
        var layer = Layer("objects", Marker(record, 0, 0), Marker(second, 500, 0));
        var (document, targets) = Build([layer]);
        var provider = new MapMarkerInspectionProvider(document, targets);
        var selection = new InspectionSelection(32, MapMarkerHitTest.MaximumResults);
        selection.Bind(document.Domain);
        var token = TestContext.Current.CancellationToken;
        foreach (var x in new[] { 0, 500 })
        {
            var query = selection.BeginQuery();
            Assert.True(selection.TryApply(query, provider.Query(Context(x, 0, 1, "objects"), token),
                InspectionMissBehavior.ClearSelection, token));
        }

        Assert.True(targets.TryGetElementId(selection.SelectedTarget, out var current));
        Assert.Equal(second, current);
        Assert.True(selection.Back());
        Assert.True(targets.TryGetElementId(selection.SelectedTarget, out var previous));
        Assert.Equal(record, previous);
        Assert.Throws<ArgumentException>(() => MaterializedMarkerTargets.FromElements(Domain(2), [record, record]));
        Assert.Throws<ArgumentException>(() =>
            new MaterializedMarkerTargets(Domain(3), [layer, Layer("copy", Marker(record, 9, 9))]));
    }

    /// <summary>
    ///     Occurrences of a stale domain (the same source reloaded at a newer generation) or a foreign domain are
    ///     rejected by the bridge and the provider, and unknown elements resolve to nothing.
    /// </summary>
    /// <remarks>Control: comparing occurrence indexes without the domain would accept the stale target.</remarks>
    [Fact]
    public void StaleForeignAndMissingElementsAreRejected()
    {
        var layer = Layer("a", Marker(0x1_0000_0001, 0, 0), Marker(7, 50, 0));
        var source = new object();
        var catalog = new object();
        var older = new InspectionDomain(source, 1, catalog, catalog, catalog, 3);
        var newer = new InspectionDomain(source, 2, catalog, catalog, catalog, 3);
        var stale = new MaterializedMarkerTargets(older, [layer], [new MapGridCell(0, 0)]);
        var current = new MaterializedMarkerTargets(newer, [layer], [new MapGridCell(0, 0)]);
        Assert.True(stale.TryGetTarget(7, out var staleTarget));
        Assert.Equal(1, staleTarget.OccurrenceIndex);
        Assert.False(current.TryGetElementId(staleTarget, out _));
        Assert.True(stale.TryGetCellTarget(new MapGridCell(0, 0), out var staleCell));
        Assert.False(current.TryGetCell(staleCell, out _));
        Assert.False(current.TryGetTarget(8, out var missing));
        Assert.Null(missing);
        var document = new MapDocument(newer, new MapCoordinateSpace("world", null, "units"),
            new MapRectangle(-100, -100, 200, 200), [layer]);
        Assert.Throws<ArgumentException>(() => new MapMarkerInspectionProvider(document, stale));
        Assert.Throws<ArgumentNullException>(() => new MapMarkerInspectionProvider(document, null!));
        var token = TestContext.Current.CancellationToken;
        var skipping = new MapMarkerInspectionProvider(document, new FilteringTargets(current, 7, null));
        Assert.Equal(new[] { 0 }, skipping.Query(Context(25, 0, .1, "a"), token)
            .Select(static result => result.Target.OccurrenceIndex));
        var misdirected = new MapMarkerInspectionProvider(document, new FilteringTargets(current, null, older));
        Assert.Throws<InvalidDataException>(() => misdirected.Query(Context(0, 0, 1, "a"), token));
    }

    /// <summary>
    ///     A streaming bridge resolves only the elements a click touches: over a virtual lattice of 1.6 billion markers
    ///     with identities above <see cref="int.MaxValue" />, a click queries one small area and resolves only its hits.
    /// </summary>
    /// <remarks>Control: a bridge that materializes the world first would resolve 1.6 billion identities.</remarks>
    [Fact]
    public void StreamedMarkersResolveLazily()
    {
        var lattice = new LatticeSource();
        var domain = Domain(LatticeSource.Side * LatticeSource.Side);
        var targets = new LatticeTargets(domain);
        var document = new MapDocument(domain, new MapCoordinateSpace("world", null, "units"),
            new MapRectangle(0, 0, LatticeSource.Side * 10, LatticeSource.Side * 10),
            [new MapLayer("objects", "Objects", [], []) { MarkerSource = lattice }]);
        var provider = new MapMarkerInspectionProvider(document, targets);
        var results = provider.Query(Context(123_450, 6_780, 1, "objects"), TestContext.Current.CancellationToken);
        Assert.Equal(5, results.Count);
        Assert.Equal(LatticeSource.Encode(12_345, 678), Id(targets, results[0]));
        Assert.True(LatticeSource.Encode(12_345, 678) > int.MaxValue);
        Assert.Equal(results.Count, targets.Resolved);
        Assert.InRange(lattice.Returned, results.Count, 9);
        Assert.All(results, result =>
        {
            Assert.True(targets.TryGetElementId(result.Target, out var id));
            Assert.True(targets.TryGetTarget(id, out var again));
            Assert.Equal(result.Target, again);
        });
    }

    /// <summary>
    ///     The materialized bridge numbers markers in drawing order, then the cells, and round-trips both directions.
    /// </summary>
    /// <remarks>Control: numbering cells first, or by marker identity, breaks the expected occurrences.</remarks>
    [Fact]
    public void MaterializedBridgeRoundTrips()
    {
        var first = Layer("first", Marker(30, 0, 0), Marker(10, 1, 0));
        var second = Layer("second", Marker(20, 2, 0));
        var cells = new[] { new MapGridCell(4, 5) };
        Assert.Equal(4, MaterializedMarkerTargets.Count([first, second], cells));
        Assert.Equal(3, MaterializedMarkerTargets.Count([first, second]));
        var domain = Domain(6);
        var targets = new MaterializedMarkerTargets(domain, [first, second], cells);
        Assert.Same(domain, targets.Domain);
        Assert.Equal(3, targets.MarkerCount);
        Assert.Equal(1, targets.CellCount);
        foreach (var (id, occurrence) in new[] { (30UL, 0), (10UL, 1), (20UL, 2) })
        {
            Assert.True(targets.TryGetTarget(id, out var target));
            Assert.Equal(new InspectionTarget(domain, occurrence), target);
            Assert.True(targets.TryGetElementId(target, out var back));
            Assert.Equal(id, back);
            Assert.False(targets.TryGetCell(target, out _));
        }

        Assert.True(targets.TryGetCellTarget(new MapGridCell(4, 5), out var cellTarget));
        Assert.Equal(3, cellTarget.OccurrenceIndex);
        Assert.False(targets.TryGetCellTarget(new MapGridCell(5, 4), out var missingCell));
        Assert.Null(missingCell);
        Assert.False(targets.TryGetElementId(null, out _));
        Assert.False(targets.TryGetElementId(new InspectionTarget(Domain(6), 0), out _));
        Assert.False(targets.TryGetElementId(new InspectionTarget(domain, 5), out _));
    }

    /// <summary>Repeated cells and undersized domains are rejected.</summary>
    [Fact]
    public void MaterializedBridgeRejectsRepeatsAndUndersizedDomains()
    {
        var first = Layer("first", Marker(1, 0, 0));
        Assert.Throws<ArgumentException>(() =>
            new MaterializedMarkerTargets(Domain(4), [first], [new MapGridCell(0, 0), new MapGridCell(0, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MaterializedMarkerTargets(Domain(1), [first], [new MapGridCell(0, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => MaterializedMarkerTargets.FromElements(Domain(1), [1, 2]));
        Assert.Throws<ArgumentNullException>(() => new MaterializedMarkerTargets(null!, [first]));
    }

    /// <summary>
    ///     Results are valid input for the shared selection controller: a second click on the same overlap cycles to
    ///     the next marker, as the World tab's 3D picks do.
    /// </summary>
    [Fact]
    public void ResultsCycleThroughTheSelectionController()
    {
        var layer = Layer("a", new MapMarkerStyle { HitRadius = 100 }, Marker(1, 0, 0), Marker(2, 3, 0));
        var (document, targets) = Build([layer]);
        var provider = new MapMarkerInspectionProvider(document, targets);
        var selection = new InspectionSelection(32, MapMarkerHitTest.MaximumResults);
        selection.Bind(document.Domain);
        var token = TestContext.Current.CancellationToken;
        foreach (var expected in new ulong[] { 1, 2, 1 })
        {
            var query = selection.BeginQuery();
            Assert.True(selection.TryApply(query, provider.Query(Context(0, 0, 1, "a"), token),
                InspectionMissBehavior.ClearSelection, token));
            Assert.True(targets.TryGetElementId(selection.SelectedTarget, out var id));
            Assert.Equal(expected, id);
        }
    }

    /// <summary>Builds a document whose domain is sized for its materialized markers and cells.</summary>
    /// <param name="layers">The layers.</param>
    /// <param name="grid">The optional grid.</param>
    /// <param name="cells">The selectable cells.</param>
    /// <returns>The document and its bridge.</returns>
    private static (MapDocument Document, MaterializedMarkerTargets Targets) Build(MapLayer[] layers,
        MapGrid? grid = null, MapGridCell[]? cells = null)
    {
        var domain = Domain(MaterializedMarkerTargets.Count(layers, cells));
        var legend = new MapLegend([
            new MapCategory("actor", "Actor", Vector4.One), new MapCategory("static", "Static", Vector4.One)
        ]);
        var document = new MapDocument(domain, new MapCoordinateSpace("world", null, "units"),
            new MapRectangle(-1000, -1000, 2000, 2000), layers, legend, grid);
        return (document, new MaterializedMarkerTargets(domain, layers, cells));
    }

    /// <summary>Creates a fresh domain.</summary>
    /// <param name="count">The occurrence count.</param>
    /// <returns>The domain.</returns>
    private static InspectionDomain Domain(int count)
    {
        return new InspectionDomain(new object(), 1, new object(), new object(), new object(), count);
    }

    /// <summary>Maps a result back to its marker identity.</summary>
    /// <param name="targets">The bridge.</param>
    /// <param name="result">The result.</param>
    /// <returns>The identity.</returns>
    private static ulong Id(IWorldElementTargets targets, InspectionResult result)
    {
        Assert.True(targets.TryGetElementId(result.Target, out var id));
        return id;
    }

    /// <summary>Creates a context with a known scale and zero tolerance.</summary>
    /// <param name="x">The point's X.</param>
    /// <param name="y">The point's Y.</param>
    /// <param name="scale">The view scale.</param>
    /// <param name="visible">The visible layers.</param>
    /// <returns>A context.</returns>
    private static MapInspectionContext Context(double x, double y, double scale, params string[] visible)
    {
        return new MapInspectionContext(new MapPoint(x, y), 0, new HashSet<string>(visible)) { Scale = scale };
    }

    /// <summary>Creates a layer with the default style.</summary>
    /// <param name="id">The layer identity.</param>
    /// <param name="markers">The markers.</param>
    /// <returns>A layer.</returns>
    private static MapLayer Layer(string id, params MapMarker[] markers)
    {
        return Layer(id, MapMarkerStyle.Default, markers);
    }

    /// <summary>Creates a layer with a style.</summary>
    /// <param name="id">The layer identity.</param>
    /// <param name="style">The style.</param>
    /// <param name="markers">The markers.</param>
    /// <returns>A layer.</returns>
    private static MapLayer Layer(string id, MapMarkerStyle style, params MapMarker[] markers)
    {
        return new MapLayer(id, id, [], []) { Markers = markers, MarkerStyle = style };
    }

    /// <summary>Creates a marker.</summary>
    /// <param name="id">The identity.</param>
    /// <param name="x">The X position.</param>
    /// <param name="y">The Y position.</param>
    /// <param name="category">The legend ordinal.</param>
    /// <returns>A marker.</returns>
    private static MapMarker Marker(ulong id, double x, double y, int category = -1)
    {
        return new MapMarker(id, new MapPoint(x, y), "m", category);
    }

    /// <summary>A bridge over a materialized one that can forget one element or answer with another domain.</summary>
    /// <param name="inner">The bridge whose occurrences are reused.</param>
    /// <param name="skipped">An identity reported as unknown.</param>
    /// <param name="foreign">A domain to return occurrences of instead of the inner bridge's own.</param>
    private sealed class FilteringTargets(
        MaterializedMarkerTargets inner,
        ulong? skipped,
        InspectionDomain? foreign) : IWorldElementTargets
    {
        /// <summary>Gets the inner bridge's domain.</summary>
        public InspectionDomain Domain => inner.Domain;

        /// <summary>Resolves through the inner bridge unless the identity is skipped or the domain misdirected.</summary>
        /// <param name="elementId">The identity.</param>
        /// <param name="target">The occurrence.</param>
        /// <returns>Whether the element is resolved.</returns>
        bool IWorldElementTargets.TryGetTarget(ulong elementId, [NotNullWhen(true)] out InspectionTarget? target)
        {
            target = null;
            if (elementId == skipped || !inner.TryGetTarget(elementId, out var resolved))
            {
                return false;
            }

            target = foreign is null ? resolved : new InspectionTarget(foreign, resolved.OccurrenceIndex);
            return true;
        }

        /// <summary>Maps an occurrence back through the inner bridge.</summary>
        /// <param name="target">The occurrence.</param>
        /// <param name="elementId">The identity.</param>
        /// <returns>Whether the occurrence is an element of the inner bridge.</returns>
        bool IWorldElementTargets.TryGetElementId(InspectionTarget? target, out ulong elementId)
        {
            return inner.TryGetElementId(target, out elementId);
        }
    }

    /// <summary>
    ///     A virtual square lattice of markers ten units apart, generated only inside each queried area, with identities
    ///     that set the top bit and pack the column and row.
    /// </summary>
    private sealed class LatticeSource : IMapMarkerSource
    {
        /// <summary>The number of columns and of rows.</summary>
        internal const int Side = 40_000;

        /// <summary>Gets the number of markers returned so far.</summary>
        internal int Returned { get; private set; }

        /// <summary>Gets the fixed generation.</summary>
        public long Generation => 1;

        /// <summary>Gets zero, as lattice markers have no footprint.</summary>
        public double MaximumFootprintRadius => 0;

        /// <summary>Appends the lattice points inside the area.</summary>
        /// <param name="area">The queried area.</param>
        /// <param name="results">The caller's collection.</param>
        /// <param name="cancellationToken">Cancels the query.</param>
        void IMapMarkerSource.Query(MapRectangle area, ICollection<MapMarker> results,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var firstColumn = Math.Max(0, (int)Math.Ceiling(area.X / 10));
            var lastColumn = Math.Min(Side - 1, (int)Math.Floor(area.Right / 10));
            var firstRow = Math.Max(0, (int)Math.Ceiling(area.Y / 10));
            var lastRow = Math.Min(Side - 1, (int)Math.Floor(area.Bottom / 10));
            for (var row = firstRow; row <= lastRow; row++)
            for (var column = firstColumn; column <= lastColumn; column++)
            {
                results.Add(new MapMarker(Encode(column, row), new MapPoint(column * 10, row * 10), ""));
                Returned++;
            }
        }

        /// <summary>Encodes a lattice point's identity.</summary>
        /// <param name="column">The column.</param>
        /// <param name="row">The row.</param>
        /// <returns>The identity, always above <see cref="int.MaxValue" />.</returns>
        internal static ulong Encode(int column, int row)
        {
            return (1UL << 63) | ((ulong)column << 20) | (uint)row;
        }
    }

    /// <summary>
    ///     A streaming bridge that computes a lattice point's occurrence from its identity, one element at a time,
    ///     without enumerating the lattice.
    /// </summary>
    /// <param name="domain">The bridge's domain, sized for the whole lattice.</param>
    private sealed class LatticeTargets(InspectionDomain domain) : IWorldElementTargets
    {
        /// <summary>Gets the number of identities resolved so far.</summary>
        internal int Resolved { get; private set; }

        /// <summary>Gets the bridge's domain.</summary>
        public InspectionDomain Domain => domain;

        /// <summary>Decodes the column and row and numbers the point row by row.</summary>
        /// <param name="elementId">The identity.</param>
        /// <param name="target">The occurrence.</param>
        /// <returns>Whether the identity names a lattice point.</returns>
        public bool TryGetTarget(ulong elementId, [NotNullWhen(true)] out InspectionTarget? target)
        {
            Resolved++;
            target = null;
            var column = (elementId >> 20) & 0x7FF_FFFF_FFFF;
            var row = elementId & 0xF_FFFF;
            if (elementId >> 63 == 0 || column >= LatticeSource.Side || row >= LatticeSource.Side)
            {
                return false;
            }

            target = new InspectionTarget(domain, (int)(row * LatticeSource.Side + column));
            return true;
        }

        /// <summary>Recomputes the identity of an occurrence of this domain.</summary>
        /// <param name="target">The occurrence.</param>
        /// <param name="elementId">The identity.</param>
        /// <returns>Whether the occurrence belongs to this domain.</returns>
        public bool TryGetElementId(InspectionTarget? target, out ulong elementId)
        {
            elementId = 0;
            if (target is null || !ReferenceEquals(target.Domain, domain))
            {
                return false;
            }

            elementId = LatticeSource.Encode(target.OccurrenceIndex % LatticeSource.Side,
                target.OccurrenceIndex / LatticeSource.Side);
            return true;
        }
    }
}
