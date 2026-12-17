// SPDX-License-Identifier: 0BSD
using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.ControlGallery.Worlds;

internal sealed record OregonTrailCatalog(OregonTrailScope[] Sources);
internal sealed record OregonTrailScope(string Id, string Path, string? Error, string? DefaultEdition, OregonTrailEdition[] Editions);
internal sealed record OregonTrailEdition(string Id, string Label, int Width, int Height, int MilesPerPoint, double? MarkerLabelMinimumScale,
    string? DefaultRoute, bool HasHideRoute, OregonTrailRoute[] Routes, OregonTrailStop[] Stops, OregonTrailBinding[] Art);
internal sealed record OregonTrailBinding(int Id, string Slug);
internal sealed record OregonTrailRoute(string Id, string Name, int[][] Points, OregonTrailVisit[] Visits, int MaxMiles)
{
    // Stop mileage continues past the last drawable point on all four CD routes.
    internal int End => Math.Max(MaxMiles, Visits.LastOrDefault()?.Miles ?? 0);
    internal bool Includes(int id) => Visits.Any(v => v.StopId == id);

    internal OregonTrailRoute? Alternate(OregonTrailRoute[] routes, int id)
    {
        static IEnumerable<int> Without(OregonTrailRoute r, int optional) =>
            r.Visits.Where(v => v.StopId != optional).Select(v => v.StopId);
        return routes.FirstOrDefault(r => r.Includes(id) != Includes(id) &&
            Without(this, id).SequenceEqual(Without(r, id)));
    }

    internal int TransferMiles(OregonTrailRoute destination, int miles)
    {
        var target = destination.Visits.ToDictionary(v => v.StopId, v => v.Miles);
        int previous = 0, origin = 0;
        foreach (var stop in Visits)
        {
            if (!target.TryGetValue(stop.StopId, out int end))
            {
                continue;
            }
            if (miles == stop.Miles)
            {
                return end;
            }
            if (miles < stop.Miles && stop.Miles > previous)
            {
                return origin + (int)Math.Round((double)(miles - previous) * (end - origin) / (stop.Miles - previous),
                    MidpointRounding.AwayFromZero);
            }
            previous = stop.Miles;
            origin = end;
        }
        return destination.End;
    }
}
internal sealed record OregonTrailVisit(int StopId, int Miles, ulong MarkerId, string Label, int X, int Y);
internal sealed record OregonTrailStop(int Id, string Name, int[] Illustrations, bool IsCrossing);
internal sealed record OregonTrailImages(Dictionary<string, OregonTrailImageSet> Editions);
internal sealed record OregonTrailImageSet(Dictionary<int, OregonTrailImage> Resources);
internal sealed record OregonTrailImage(string Slug, string Url);

/// <summary>Restores original map layers and artwork from the native Oregon Trail review export.</summary>
internal sealed class OregonTrailReviewSource(string root, OregonTrailScope scope, OregonTrailImages artwork) : IWorldDocumentSource
{
    private readonly ConcurrentDictionary<string, DecodedImage> _images = new(StringComparer.OrdinalIgnoreCase);
    internal sealed record Display(bool Markers = true, string Names = "Auto", int Brightness = 100, string Colors = "Original");
    internal Display Settings { get; set; } = new();
    public long CurrentGeneration => 1;

    internal static DecodedImage Adjust(DecodedImage image, Display settings)
    {
        if (settings.Brightness == 100 && settings.Colors == "Original") return image;
        var bytes = image.Pixels.ToArray();
        for (var i = 0; i < bytes.Length; i += 4)
        {
            double gray = .2126 * bytes[i] + .7152 * bytes[i + 1] + .0722 * bytes[i + 2];
            for (var channel = 0; channel < 3; channel++)
            {
                double value = settings.Colors == "Grayscale" ? gray : bytes[i + channel];
                if (settings.Colors == "High contrast") value = (value - 127.5) * 1.7 + 127.5;
                bytes[i + channel] = (byte)Math.Clamp(Math.Round(value * settings.Brightness / 100), 0, 255);
            }
        }
        return new DecodedImage(image.Width, image.Height, bytes);
    }

    public ValueTask<WorldCatalog> LoadCatalogAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = scope.Editions.Select(ed => new WorldEntry(ed.Id, ed.Label, WorldEntryKind.Exterior, "trail", WorldCapabilities.Map2D, CurrentGeneration)).ToArray();
        return ValueTask.FromResult(new WorldCatalog(CurrentGeneration, entries.Length == 0 ? [] : [new WorldCatalogGroup("trail", "The Oregon Trail")], entries));
    }

    public ValueTask<WorldScenePresentation?> LoadSceneAsync(WorldEntry entry, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<WorldScenePresentation?>(null);

    public async ValueTask<WorldMapPresentation?> LoadMapAsync(WorldEntry entry, CancellationToken cancellationToken = default)
    {
        var edition = scope.Editions.Single(ed => ed.Id == entry.Id);
        return await Task.Run(() =>
        {
            var image = Image(edition, 0x3B60, "trail_map", cancellationToken) ?? throw new InvalidDataException("Trail map image unavailable.");
            var settings = Settings;
            image = Adjust(image, settings);
            var bounds = new MapRectangle(0, 0, edition.Width, edition.Height);
            var layers = new List<MapLayer> { new("original", "Trail map", [new MapRaster(image, bounds)], []) };
            var markers = new MapMarkerStyle { LabelMinimumScale = settings.Names switch { "On" => 0, "Off" => double.PositiveInfinity, _ => edition.MarkerLabelMinimumScale ?? double.PositiveInfinity } };
            foreach (var route in edition.Routes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var points = route.Points.Select(p => new MapPoint(p[0], p[1])).ToArray();
                MapShape[] shapes =
                [
                    new(MapShapeKind.Polyline, points, new Vector4(0, 0, 0, 1), strokeWidth: 5),
                    new(MapShapeKind.Polyline, points, Vector4.One, strokeWidth: 2)
                ];
                layers.Add(new MapLayer(route.Id, route.Name, [], shapes, visible: route.Id == edition.DefaultRoute)
                {
                    ExclusiveGroupId = "route",
                    MarkerStyle = markers,
                    Markers = !settings.Markers ? [] : route.Visits.Select(v => new MapMarker(v.MarkerId, new MapPoint(v.X, v.Y), v.Label)).ToArray()
                });
            }
            if (edition.HasHideRoute) layers.Add(new MapLayer("route-none", "Hide route", [], [], visible: false) { ExclusiveGroupId = "route" });
            var grid = new List<MapShape>();
            var gridColor = new Vector4(1, 1, 1, .33f);
            for (int x = 0; x <= edition.Width; x += 16)
                grid.Add(new MapShape(MapShapeKind.Polyline, [new MapPoint(x, 0), new MapPoint(x, edition.Height)], gridColor));
            for (int y = 0; y <= edition.Height; y += 16)
                grid.Add(new MapShape(MapShapeKind.Polyline, [new MapPoint(0, y), new MapPoint(edition.Width, y)], gridColor));
            layers.Add(new MapLayer("review-grid", "Reference grid", [], grid, visible: false));
            var domain = new InspectionDomain(this, CurrentGeneration, entry, edition, scope, edition.Routes.Sum(r => r.Visits.Length));
            return new WorldMapPresentation(entry, new MapDocument(domain, new MapCoordinateSpace(entry.Id, null, "pixels"), bounds, layers));
        }, cancellationToken).ConfigureAwait(false);
    }

    internal DecodedImage? Image(OregonTrailEdition edition, int id, string prefix, CancellationToken token)
    {
        if (!artwork.Editions[edition.Id].Resources.TryGetValue(id, out var art) || !art.Slug.StartsWith(prefix, StringComparison.Ordinal) ||
            !edition.Art.Any(a => a.Id == id && a.Slug == art.Slug)) return null;
        var path = Path.GetFullPath(art.Url.TrimStart('/'), root);
        var relative = Path.GetRelativePath(root, path);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidDataException("Invalid trail artwork path.");
        token.ThrowIfCancellationRequested();
        return _images.GetOrAdd(path, file =>
        {
            using var input = File.OpenRead(file);
            return ImageFrameDecoder.Decode(input, 4096 * 4096, 4096, token);
        });
    }

    internal static T Read<T>(string path) where T : class
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, JsonSerializerOptions.Web) ?? throw new InvalidDataException(path);
    }

    internal static DecodedImage Travel(DecodedImage landscape, DecodedImage foreground, DecodedImage wagon, int miles, bool night, bool overcast)
    {
        const int width = 300, height = 68;
        var pixels = new byte[width * height * 4];
        byte[] sky = night ? [28, 40, 80, 255] : overcast ? [200, 200, 200, 255] : [99, 215, 250, 255];
        byte[] key = [58, 250, 0, 255];
        for (var i = 0; i < pixels.Length; i += 4) (i < 32 * width * 4 ? sky : key).CopyTo(pixels, i);
        Draw(landscape, 0, 17, width, miles / 3);
        Draw(foreground, 0, 61, width, miles);
        Draw(wagon, 221, 34, wagon.Width, 0);
        return new DecodedImage(width, height, pixels);

        void Draw(DecodedImage layer, int left, int top, int count, int offset)
        {
            var source = layer.Pixels.Span;
            for (int y = 0; y < layer.Height && y + top < height; y++)
                for (int x = 0; x < count && x + left < width; x++)
                {
                    int index = (y * layer.Width + (x + offset) % layer.Width) * 4;
                    if (source[index + 3] != 0) source.Slice(index, 4).CopyTo(pixels.AsSpan(((top + y) * width + left + x) * 4, 4));
                }
        }
    }
}
