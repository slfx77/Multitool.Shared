// SPDX-License-Identifier: 0BSD
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Index the stored cells separately from every object, including menu objects without positions.</summary>
internal sealed class AweGridInspection : IInspectionProvider<MapInspectionContext>, IWorldElementTargets
{
    private const int Side = 512;
    private const int Area = Side * Side;
    internal sealed record Entity(int Offset, string Name, string Code, string Class, int Tail,
        int AnimCount, Dictionary<string, string> Properties)
    {
        public string Label => $"{(string.IsNullOrWhiteSpace(Name) ? Code : Name)} · 0x{Offset:X}";
        public string Search { get; } = $"{Name} {Code} {Class} {Offset} 0x{Offset:X} " +
            string.Join(" ", Properties.Select(p => p.Key + " " + p.Value));
    }

    private sealed record Entities(Entity[] Objects);
    private sealed record Mark(int Offset, double X, double Y, int Column, int Row);
    private sealed record Data(Mark[] Markers);
    private readonly Dictionary<ulong, int> _byOffset;
    private readonly Dictionary<int, Mark> _byObject;
    private readonly Mark[] _markers;
    private readonly byte[] _cells;

    public InspectionDomain Domain { get; }
    internal Entity[] Objects { get; }
    internal int MarkerCount => _markers.Length;
    internal string Counts { get; }

    private AweGridInspection(AweReviewWorldSource source, WorldEntry entry, string folder)
    {
        _cells = File.ReadAllBytes(Path.Combine(folder, "cells.bin"));
        if (_cells.Length != Area) throw new InvalidDataException("A complete 512 × 512 grid is required.");
        Counts = string.Join("\n", _cells.GroupBy(c => c).OrderBy(g => g.Key)
            .Select(g => $"Value {g.Key} · {g.Count():N0} cells"));
        Objects = AweReviewWorldSource.Read<Entities>(Path.Combine(folder, entry.Id + ".json")).Objects;
        _markers = AweReviewWorldSource.Read<Data>(Path.Combine(folder, "grid.json")).Markers;
        _byOffset = Objects.Select((item, i) => (item.Offset, i)).ToDictionary(v => (ulong)v.Offset, v => v.i);
        _byObject = _markers.ToDictionary(m => m.Offset);
        Domain = new InspectionDomain(source, source.CurrentGeneration, entry, new object(), new object(), Area + Objects.Length);
    }

    internal static WorldMapPresentation Create(AweReviewWorldSource source, WorldEntry entry, string folder,
        MapRaster raster, CancellationToken token)
    {
        var grid = new AweGridInspection(source, entry, folder);
        token.ThrowIfCancellationRequested();
        var marks = grid._markers.Select(m => new MapMarker((ulong)m.Offset, new MapPoint(m.X, m.Y),
            grid.Objects[grid._byOffset[(ulong)m.Offset]].Label)).ToArray();
        var coordinates = new MapCoordinateSpace(entry.Id, null, "grid cells", new Vector3(-2048, 2048, 0),
            new Vector3(0, -32, 0), new Vector3(32, 0, 0));
        var document = new MapDocument(grid.Domain, coordinates, new MapRectangle(0, 0, Side, Side),
        [
            new MapLayer("cells", entry.Label, [raster], []),
            new MapLayer("objects", "Object markers", [], [])
            {
                Markers = marks,
                MarkerStyle = new MapMarkerStyle { Diameter = 4, MaximumLabels = 0 }
            }
        ]);
        return new WorldMapPresentation(entry, document) { Inspection = grid, Elements = grid, Describe = grid.Describe };
    }

    public bool TryGetTarget(ulong elementId, [NotNullWhen(true)] out InspectionTarget? target)
    {
        target = _byOffset.TryGetValue(elementId, out int index) ? new InspectionTarget(Domain, Area + index) : null;
        return target is not null;
    }

    public bool TryGetElementId(InspectionTarget? target, out ulong elementId)
    {
        elementId = 0;
        if (target?.Domain != Domain || target.OccurrenceIndex < Area) return false;
        elementId = (ulong)Objects[target.OccurrenceIndex - Area].Offset;
        return true;
    }

    public IReadOnlyList<InspectionResult> Query(MapInspectionContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var p = context.Point;
        if (p.X < 0 || p.Y < 0 || p.X >= Side || p.Y >= Side) return [];
        var results = new List<InspectionResult>();
        if (context.VisibleLayers.Contains("objects"))
        {
            for (int i = _markers.Length - 1; i >= 0 && results.Count < 63; --i)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var m = _markers[i];
                var t = context.Tolerance;
                if (p.X >= m.Column - 1 - t && p.X < m.Column + 2 + t &&
                    p.Y >= m.Row - 1 - t && p.Y < m.Row + 2 + t && TryGetTarget((ulong)m.Offset, out var target))
                    results.Add(new InspectionResult(target, InspectionHitKind.MapMarker));
            }
        }
        if (context.VisibleLayers.Contains("cells"))
            results.Add(new InspectionResult(new InspectionTarget(Domain, (int)p.Y * Side + (int)p.X), InspectionHitKind.MapCell));
        return results;
    }

    private MapInspectionDetails Describe(InspectionTarget target)
    {
        if (target.Domain != Domain) throw new ArgumentException("The selected map changed.", nameof(target));
        int index = target.OccurrenceIndex;
        if (index < Area)
        {
            int x = index % Side, y = index / Side;
            byte raw = _cells[index];
            return new MapInspectionDetails($"Cell ({x}, {y})",
            [
                new("Stored index", index.ToString()),
                new("Raw value", $"{raw} (0x{raw:X2})"),
                new("Interpretation", raw switch { 0 => "Empty", <= 4 => "Collision group", _ => "Unknown stored value" }),
                new("World center (X, Y)", $"{(y - 64) * 32 + 16}, {(64 - x) * 32 - 16}")
            ], new MapRectangle(x, y, 1, 1));
        }
        var entity = Objects[index - Area];
        var rows = new List<KeyValuePair<string, string>>
        {
            new("Class", entity.Class), new("Code", entity.Code), new("Offset", $"0x{entity.Offset:X}"),
            new("Animations", entity.AnimCount.ToString()), new("Tail bytes", entity.Tail.ToString())
        };
        MapRectangle? bounds = null;
        if (_byObject.TryGetValue(entity.Offset, out var mark))
        {
            rows.Add(new("Stored cell", $"{mark.Column}, {mark.Row}"));
            bounds = new MapRectangle(mark.Column, mark.Row, 1, 1);
        }
        rows.AddRange(entity.Properties);
        return new MapInspectionDetails(entity.Label, rows, bounds);
    }
}
