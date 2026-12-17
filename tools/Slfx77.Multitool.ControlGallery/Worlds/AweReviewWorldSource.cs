// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models.Import;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Loads the native-exported review fixtures through the same world host as AWE.</summary>
internal sealed class AweReviewWorldSource(string directory, string source) : IWorldDocumentSource
{
    internal AweReviewLevel LevelOptions { get; set; } = new();
    internal AweReviewLevel.Story? Story { get; } = source == "genius" &&
        File.Exists(Path.Combine(directory, "level1", "world.glb")) &&
        File.Exists(Path.Combine(directory, "level1", "story.json"))
        ? Read<AweReviewLevel.Story>(Path.Combine(directory, "level1", "story.json")) : null;

    public long CurrentGeneration => 1;
    internal sealed record Item(string Id, string Source, string Kind, string Path, string Name, string Detail, int Marked = 0);
    internal sealed record Body(int Offset, string Name, int X, int Y, double Depth, string? Image);
    internal sealed record Room(int Width, int Height, bool Background, Body[] Layers, string[] Grids)
    {
        public IEnumerable<Body> Ordered(bool reverse) => Layers.Where(b => b.Image is not null)
            .OrderBy(b => reverse ? -b.Depth : b.Depth).ThenBy(b => b.Offset);
    }

    internal sealed record Display(string Id, bool Reverse, IReadOnlySet<string>? Visible);
    internal Display Options { get; set; } = new("", false, null);

    internal static T Read<T>(string path)
    {
        using var file = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(file, JsonSerializerOptions.Web) ?? throw new InvalidDataException(path);
    }

    public ValueTask<WorldCatalog> LoadCatalogAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = Read<Item[]>(Path.Combine(directory, "catalog.json")).Where(item => item.Source == source)
            .OrderByDescending(item => item.Source == "nightmare" && item.Id == "sbhappy")
            .Select(item => new WorldEntry(item.Id, item.Name, WorldEntryKind.Level, source,
                item.Kind == "level" ? WorldCapabilities.Scene3D : WorldCapabilities.Map2D, 1)
                { Detail = item.Path + " · " + item.Detail }).ToArray();
        var group = source switch { "genius" => "Levels", "employee" or "lights" => "Scenes", _ => "Gen4 grids" };
        return ValueTask.FromResult(new WorldCatalog(1, [new WorldCatalogGroup(source, group)], entries));
    }

    public async ValueTask<WorldMapPresentation?> LoadMapAsync(WorldEntry entry, CancellationToken cancellationToken = default)
    {
        if (!entry.HasMap2D) return null;
        return await Task.Run(() => BuildMap(entry, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    private WorldMapPresentation BuildMap(WorldEntry entry, CancellationToken token)
    {
        string folder = Path.Combine(directory, entry.Id);
        var layers = new List<MapLayer>();
        MapRaster Raster(string file, int x = 0, int y = 0, MapRectangle? placement = null)
        {
            using var input = File.OpenRead(Path.Combine(folder, file));
            var img = ImageFrameDecoder.Decode(input, 4096 * 4096, 4096, token);
            return new MapRaster(img, placement ?? new MapRectangle(x, y, img.Width, img.Height));
        }
        MapRectangle bounds;
        if (source is "employee" or "lights")
        {
            var room = Read<Room>(Path.Combine(folder, "scene.json"));
            bounds = new MapRectangle(0, 0, room.Width, room.Height);
            var options = Options;
            bool Visible(string id, bool defaultValue = true) =>
                options.Id == entry.Id && options.Visible is not null ? options.Visible.Contains(id) : defaultValue;
            if (room.Background)
            {
                layers.Add(new MapLayer("background", "Background", [Raster("background.png")], [], visible: Visible("background")));
            }
            foreach (var body in room.Ordered(options.Reverse))
            {
                var id = "body-" + body.Offset;
                var name = Path.GetFileName(body.Name);
                var parent = Path.GetFileName(Path.GetDirectoryName(body.Name));
                var caption = string.IsNullOrEmpty(parent) ? name : $"{name} · {parent}";
                layers.Add(new MapLayer(id, $"{caption} · {body.Depth:g}", [Raster(body.Image!, body.X, body.Y)], [],
                    visible: Visible(id)));
            }
            foreach (var grid in room.Grids)
                layers.Add(new MapLayer(grid, Path.GetFileNameWithoutExtension(grid), [Raster(grid, placement: bounds)], [], visible: Visible(grid, false)));
        }
        else
        {
            return AweGridInspection.Create(this, entry, folder, Raster(entry.Id + ".png"), token);
        }
        var domain = new InspectionDomain(this, 1, entry, new object(), new object(), 0);
        var document = new MapDocument(domain, new MapCoordinateSpace(entry.Id, null, "pixels"), bounds, layers);
        return new WorldMapPresentation(entry, document);
    }

    public async ValueTask<WorldScenePresentation?> LoadSceneAsync(WorldEntry entry, CancellationToken cancellationToken = default)
    {
        if (!entry.HasScene3D) return null;
        var selection = LevelOptions;
        var story = entry.Id == "level1" ? Story : null;
        var file = story is null ? "preserved.glb" : "world.glb";
        var bytes = await File.ReadAllBytesAsync(Path.Combine(directory, entry.Id, file), cancellationToken)
            .ConfigureAwait(false);
        return await Task.Run(() =>
        {
            var model = SceneGlbImporter.Read(bytes, entry.Id, cancellationToken: cancellationToken);
            if (story is not null) model = selection.Preview(model, story, cancellationToken);
            var workspace = new ScenePresentationWorkspace(model, model.DefaultSceneIndex, cancellationToken);
            var bounds = workspace.MeasureRestPreviewBounds(ScenePoseEvaluator.DefaultMaxBufferBytes, cancellationToken)
                ?? throw new InvalidDataException("The level has no renderable bounds.");
            var scene = new WorldSceneDocument(new MapCoordinateSpace(entry.Id, null, "scene units"),
                Vector3.UnitY, model.Units ?? SceneUnits.Unknown, bounds)
            {
                Instances = [new WorldSceneInstance(0, entry.Id, Matrix4x4.Identity, bounds)],
                Content = new LevelContent(entry.Id, model),
                StartPose = new CameraPose(new Vector3(13600, 3000, 1800), Vector3.Normalize(new Vector3(-1, -.8f, -.76f)), Vector3.UnitY)
            };
            return new WorldScenePresentation(entry, scene);
        }, cancellationToken).ConfigureAwait(false);
    }

    private sealed class LevelContent(string id, ModelDocument model) : IWorldSceneContentProvider
    {
        public ValueTask<ModelDocument?> LoadModelAsync(string modelKey, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(modelKey == id ? model : null);
        }

        public ValueTask<DecodedImage?> LoadSpriteAsync(string spriteKey, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<DecodedImage?>(null);
        }
    }
}
