// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Replays the private Oblivion Mobile map documents through Shared's world viewer.</summary>
internal sealed class OblivionReviewWorldSource(string directory, string build) : IWorldDocumentSource
{
    public long CurrentGeneration => 1;

    private sealed record Catalog(int Tile, Edition[] Sources, Dictionary<string, Level> Worlds, string TileHash);
    private sealed record Edition(string Build, Entry[] Entries);
    private sealed record Entry(string Id, string Label, string Detail, long? ContentCount, string Key);
    private sealed record Level(double[] Bounds, double[] Frame, Category[] Legend, Layer[] Layers);
    private sealed record Category(string Id, string Label, float[] Color, bool VisibleByDefault);
    private sealed record Layer(string Id, string Label, bool Visible, string? Exclusive, MapMarkerStyle Style,
        Raster[] Rasters, Shape[] Shapes, Marker[] Markers);
    private sealed record Raster(double[] Bounds, int Width, int Height, int[] Ids, string Sha256);
    private sealed record Shape(string Kind, double[][] Points, float[] Stroke, float[]? Fill, float StrokeWidth);
    private sealed record Marker(string Id, double[] Pos, string Label, int Category, double[]? Footprint,
        string Title, string[][] Fields);

    private Catalog? _catalog;
    private byte[]? _tiles;
    private readonly Dictionary<string, Level> _levels = new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    private static MapRectangle Bounds(double[] b) => new(b[0], b[1], b[2], b[3]);
    private static MapPoint Point(double[] p) => new(p[0], p[1]);
    private static Vector4 Color(float[] channels) => new(channels[0], channels[1], channels[2], channels[3]);
    private static string Hash(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static MapCoordinateSpace Frame(string id) =>
        new(id, null, "oblivion-mobile.screen-pixel", Vector3.Zero, new(1f / 32, -1f / 32, 0), new(1f / 16, 1f / 16, 0));

    private GZipStream Open(string name) =>
        new(File.OpenRead(Path.Combine(directory, name)), CompressionMode.Decompress);

    public async ValueTask<WorldCatalog> LoadCatalogAsync(CancellationToken cancellationToken = default)
    {
        using var stream = Open("maps.gz");
        var catalog = await JsonSerializer.DeserializeAsync<Catalog>(stream, Json, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("Missing mobile map catalog.");
        var source = catalog.Sources.Single(s => s.Build == build);
        var entries = new List<WorldEntry>(source.Entries.Length);
        _catalog = catalog;
        _levels.Clear();
        foreach (var entry in source.Entries)
        {
            var level = catalog.Worlds[entry.Key];
            _levels.Add(entry.Id, level);
            entries.Add(new WorldEntry(entry.Id, entry.Label, WorldEntryKind.Level, build, WorldCapabilities.Map2D, CurrentGeneration)
            {
                Detail = entry.Detail,
                ContentCount = entry.ContentCount,
                Coordinates = Frame(entry.Id),
                DefaultFrame = Bounds(level.Frame)
            });
        }
        return new WorldCatalog(CurrentGeneration, [new WorldCatalogGroup(build, "Levels")], entries);
    }

    public async ValueTask<WorldMapPresentation?> LoadMapAsync(WorldEntry entry, CancellationToken cancellationToken = default)
    {
        var catalog = _catalog ?? throw new InvalidOperationException("Open the catalog first.");
        var level = _levels[entry.Id];
        return await Task.Run(() =>
        {
            if (_tiles is null)
            {
                using var input = Open("tiles.gz");
                using var buffer = new MemoryStream();
                input.CopyTo(buffer);
                var bytes = buffer.ToArray();
                if (Hash(bytes) != catalog.TileHash)
                {
                    throw new InvalidDataException("The mobile tile library has changed.");
                }
                _tiles = bytes;
            }
            return Build(entry, level, catalog.Tile, _tiles, cancellationToken);
        }, cancellationToken).ConfigureAwait(false);
    }

    private WorldMapPresentation Build(WorldEntry entry, Level level, int tile, byte[] pixels, CancellationToken token)
    {
        MapRaster Read(Raster raster)
        {
            var rgba = new byte[checked(raster.Width * raster.Height * 4)];
            int index = 0;
            for (int y = 0; y < raster.Height; y += tile)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < raster.Width; x += tile)
                {
                    int start = checked(raster.Ids[index++] * tile * tile * 4);
                    int length = Math.Min(tile, raster.Width - x) * 4;
                    for (int j = 0; j < tile && y + j < raster.Height; j++)
                    {
                        Buffer.BlockCopy(pixels, start + j * tile * 4, rgba, ((y + j) * raster.Width + x) * 4, length);
                    }
                }
            }
            if (Hash(rgba) != raster.Sha256)
            {
                throw new InvalidDataException("Mobile map raster differs from the desktop capture.");
            }
            return new MapRaster(new DecodedImage(raster.Width, raster.Height, rgba), Bounds(raster.Bounds));
        }

        var descriptions = new Dictionary<ulong, Marker>();
        MapMarker Mark(Marker m)
        {
            var id = ulong.Parse(m.Id, System.Globalization.CultureInfo.InvariantCulture);
            descriptions.Add(id, m);
            return new MapMarker(id, Point(m.Pos), m.Label, m.Category,
                footprint: m.Footprint is { } f ? new MapMarkerFootprint(f[0], f[1], f[2], f[3]) : null);
        }

        var layers = level.Layers.Select(layer => new MapLayer(layer.Id, layer.Label, layer.Rasters.Select(Read).ToArray(),
            layer.Shapes.Select(s => new MapShape(Enum.Parse<MapShapeKind>(s.Kind), s.Points.Select(Point).ToArray(),
                Color(s.Stroke), s.Fill is null ? null : Color(s.Fill), s.StrokeWidth)).ToArray(), layer.Visible)
        {
            Markers = layer.Markers.Select(Mark).ToArray(),
            MarkerStyle = layer.Style,
            ExclusiveGroupId = layer.Exclusive
        }).ToArray();
        var legend = new MapLegend(level.Legend.Select(c =>
            new MapCategory(c.Id, c.Label, Color(c.Color), c.VisibleByDefault)).ToArray());
        var domain = new InspectionDomain(this, CurrentGeneration, entry, new object(), new object(), descriptions.Count);
        var document = new MapDocument(domain, Frame(entry.Id), Bounds(level.Bounds), layers, legend);
        var targets = new MaterializedMarkerTargets(domain, layers);
        return new WorldMapPresentation(entry, document)
        {
            Elements = targets,
            Describe = target =>
            {
                if (!targets.TryGetElementId(target, out var id))
                {
                    throw new ArgumentException("Select a marker on this map.", nameof(target));
                }
                var m = descriptions[id];
                return new MapInspectionDetails(m.Title, m.Fields.Select(f =>
                    new KeyValuePair<string, string>(f[0], f[1])).ToArray());
            }
        };
    }

    public ValueTask<WorldScenePresentation?> LoadSceneAsync(WorldEntry entry, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<WorldScenePresentation?>(null);
}
