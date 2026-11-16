// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>A synthetic world source for the world viewer probe: four groups, ten entries, maps and scenes.</summary>
/// <remarks>
///     Groups: worlds (a town offering both views, a plain offering only a map, the two map-only raster sampling
///     entries and the map-only tile streaming entry), dungeons (a keep offering both views, with two map-only levels),
///     broken (an entry whose map load fails) and unlinked (a listing without views). Every map but the sampling and
///     tile streaming entries' is a 64 x 64 voxel world of 128 units
///     per voxel (8,192 units square) drawn as a 512-pixel raster, 8 pixels per voxel, with a one-voxel cell grid, a
///     legend of four categories and 40 markers: one with a rotated footprint, one disabled, and an overlapping pair 4
///     units apart. Every scene places nine boxes on nine of those markers with the same element identities, a flat
///     ground for walking and a start pose over the map center; the keep's scene also places the layered model
///     (<see cref="WorldViewerProbeContent.LayeredKey" />) on a tenth marker, so its default-off terrain set and its
///     exclusive group reach the world view. The sampling entries carry no grid, legend or markers:
///     <see cref="WorldViewerProbeSampling.EntryId" /> is a one-texel checkerboard over the same 8,192 units, declared
///     opaque, and <see cref="WorldViewerProbeShapeStress.EntryId" /> the stress source's shape list beside a 2,048 x
///     2,048 checkerboard declared premultiplied. <see cref="WorldViewerProbeTiles.EntryId" /> carries one layer
///     streamed from <see cref="WorldViewerProbeTiles.Source" />, a new source reporting building on every map load, over
///     the same 8,192 units, with no grid, legend or markers. Map coordinates are north-up: world X is map X and world Y
///     is minus map Y. Identities are above 32 bits. Safe for concurrent loads.
/// </remarks>
internal sealed class WorldViewerProbeSource : IWorldDocumentSource
{
    /// <summary>The width and height of every world in units.</summary>
    internal const double WorldSize = 8192;

    /// <summary>The voxel and grid cell size in units.</summary>
    internal const double CellSize = 128;

    /// <summary>The number of markers on every map.</summary>
    internal const int MarkerCount = 40;

    /// <summary>The marker with a rotated footprint.</summary>
    internal const int FootprintMarker = 0;

    /// <summary>The disabled marker.</summary>
    internal const int DisabledMarker = 1;

    /// <summary>The first marker of the overlapping pair; the second is 4 units to its east.</summary>
    internal const int PairFirst = 38;

    /// <summary>The second marker of the overlapping pair.</summary>
    internal const int PairSecond = 39;

    /// <summary>A door marker away from the pair, used for pixel checks.</summary>
    internal const int PixelMarker = 12;

    /// <summary>The voxel color of every map raster.</summary>
    internal static readonly byte[] GroundColor = [40, 40, 40];

    /// <summary>The category identities, in legend order.</summary>
    internal static readonly string[] CategoryIds = ["doors", "npcs", "items", "statics"];

    /// <summary>The category colors as 8-bit RGB, in legend order.</summary>
    internal static readonly byte[][] CategoryColors = [[230, 60, 60], [60, 200, 90], [70, 120, 240], [230, 210, 60]];

    /// <summary>The marker the keep's scene places the layered model on, 1,024 units east of the last box.</summary>
    internal const int LayeredMarker = 11;

    /// <summary>The entry whose scene places the layered model.</summary>
    internal const string LayeredEntryId = "keep";

    /// <summary>The model key no content resolves, placed when <see cref="PlaceMissingModel" /> is set.</summary>
    internal const string MissingKey = "missing";

    /// <summary>The marker the missing model is placed on: boxes stand on markers 2 to 10, the layered model on 11.</summary>
    internal const int MissingMarker = 12;

    /// <summary>The keep scene's motion options: the derived Bethesda defaults' eye height, given explicitly.</summary>
    internal static readonly CameraMotionOptions LayeredMotion = new(Vector3.UnitZ, eyeHeight: 112);

    /// <summary>
    ///     The keep scene's walk body: its eye where <see cref="LayeredMotion" /> stands it, but a 40-unit step and a 16-unit
    ///     radius where the derived body would step 39.2 on 24, so the presenter can only report it by using it. The keep
    ///     supplies no collision of its own, so the view walks its geometry with this body.
    /// </summary>
    internal static readonly SceneWalkBody LayeredWalkBody = new(112, 40, 16, 8, .05f);

    /// <summary>The uniform scale of every placed model: a two-unit cube becomes 128 units.</summary>
    internal const float PlacementScale = 64;

    /// <summary>The markers that also stand in the scenes as boxes.</summary>
    internal static readonly int[] BoxMarkers = [2, 3, 4, 5, 6, 7, 8, 9, 10];

    /// <summary>The shared north-up frame of every map and scene.</summary>
    internal static readonly MapCoordinateSpace Frame =
        new("world-viewer-probe", null, "units", Vector3.Zero, Vector3.UnitX, -Vector3.UnitY);

    private const long Generation = 1;
    private const ulong IdentityBase = 0x1_0000_0000;
    private static readonly MapLegend Legend = new(CategoryIds.Select((id, index) => new MapCategory(id,
        CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id), Color(index))).ToArray());

    private static readonly MapMarkerStyle MarkerStyle = new()
    {
        Diameter = 16, HitRadius = 20, MinimumHitRadius = 12, FootprintMinimumScale = .07, LabelMinimumScale = .05,
        MaximumLabels = 250, HitPriority = 2
    };

    private readonly WorldViewerProbeGround _ground = new();
    private readonly Lazy<WorldViewerProbeShapeStress.ShapeList> _shapes;
    private int _mapLoads;
    private int _sceneLoads;

    /// <summary>Creates the source.</summary>
    /// <param name="shapeListPath">The stress entry's plain-text shape list, or null for the synthetic list.</param>
    /// <remarks>The list is read on the stress entry's first map load; a malformed file fails that load.</remarks>
    internal WorldViewerProbeSource(string? shapeListPath = null)
    {
        _shapes = new Lazy<WorldViewerProbeShapeStress.ShapeList>(() => WorldViewerProbeShapeStress.Load(shapeListPath));
        ShapeListNamed = shapeListPath is not null;
    }

    /// <summary>
    ///     Gets whether the stress entry's shape list is a file named on the command line, whose offscreen frame cost the
    ///     stress stage gates, rather than the synthetic list, whose cost it only records.
    /// </summary>
    internal bool ShapeListNamed { get; }

    /// <summary>Gets the content provider shared by every scene.</summary>
    internal WorldViewerProbeContent Content { get; } = new();

    /// <summary>Gets the number of map loads.</summary>
    internal int MapLoads => Volatile.Read(ref _mapLoads);

    /// <summary>Gets the number of scene loads.</summary>
    internal int SceneLoads => Volatile.Read(ref _sceneLoads);

    /// <summary>
    ///     Gets or sets whether the scenes loaded from now on also place a model no content resolves
    ///     (<see cref="MissingKey" /> on <see cref="MissingMarker" />), so the town composes 9 of its 10 placements and the
    ///     presenter notes the missing one. Set on the UI thread before the scene loads; off by default.
    /// </summary>
    internal bool PlaceMissingModel { get; set; }

    /// <summary>Gets the fixed generation.</summary>
    public long CurrentGeneration => Generation;

    /// <summary>Gets the element identity of a marker; above 32 bits.</summary>
    /// <param name="index">The marker index.</param>
    /// <returns>The identity.</returns>
    internal static ulong MarkerId(int index)
    {
        return IdentityBase + (ulong)index + 1;
    }

    /// <summary>Gets a marker's map position: the center of a voxel, never on a grid line.</summary>
    /// <param name="index">The marker index.</param>
    /// <returns>The position.</returns>
    internal static MapPoint MarkerPosition(int index)
    {
        return index switch
        {
            PairFirst => new MapPoint(4032, 4032),
            PairSecond => new MapPoint(4036, 4032),
            _ => new MapPoint(576 + index % 8 * 1024, 576 + index / 8 * 1536)
        };
    }

    /// <summary>Gets the placement transform of a marker's model: scaled by <see cref="PlacementScale" />, standing on the ground at the marker.</summary>
    /// <param name="index">The marker index.</param>
    /// <returns>The row-vector transform from model space into scene coordinates.</returns>
    internal static Matrix4x4 PlacementTransform(int index)
    {
        var position = MarkerPosition(index);
        return Matrix4x4.CreateScale(PlacementScale) *
               Matrix4x4.CreateTranslation((float)position.X, -(float)position.Y, PlacementScale);
    }

    /// <summary>Maps a point of the layered model's own space into scene coordinates.</summary>
    /// <param name="local">The model-space point.</param>
    /// <returns>The scene point.</returns>
    internal static Vector3 LayeredScenePoint(Vector3 local)
    {
        return Vector3.Transform(local, PlacementTransform(LayeredMarker));
    }

    /// <summary>Creates one marker.</summary>
    /// <param name="index">The marker index.</param>
    /// <returns>The marker.</returns>
    internal static MapMarker Marker(int index)
    {
        var category = index is PairFirst or PairSecond ? 0 : index % 4;
        var label = string.Create(CultureInfo.InvariantCulture, $"Marker {index + 1:00}");
        return index switch
        {
            FootprintMarker => new MapMarker(MarkerId(index), MarkerPosition(index), label, category, Math.PI / 6,
                new MapMarkerFootprint(-200, -100, 200, 100)),
            DisabledMarker => new MapMarker(MarkerId(index), MarkerPosition(index), label, category,
                flags: MapMarkerStates.Disabled),
            _ => new MapMarker(MarkerId(index), MarkerPosition(index), label, category)
        };
    }

    /// <summary>Lists the four groups and ten entries.</summary>
    /// <param name="cancellationToken">Checked before building.</param>
    /// <returns>The catalog.</returns>
    public ValueTask<WorldCatalog> LoadCatalogAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const WorldCapabilities both = WorldCapabilities.Map2D | WorldCapabilities.Scene3D;
        var frame = new MapRectangle(0, 0, WorldSize, WorldSize);
        return ValueTask.FromResult(new WorldCatalog(Generation,
        [
            new WorldCatalogGroup("worlds", "Worlds"), new WorldCatalogGroup("dungeons", "Dungeons"),
            new WorldCatalogGroup("broken", "Broken"), new WorldCatalogGroup("unlinked", "Unlinked")
        ],
        [
            new WorldEntry("town", "Probe Town", WorldEntryKind.Exterior, "worlds", both, Generation)
                { Detail = "TOWN", ContentCount = MarkerCount, Coordinates = Frame, DefaultFrame = frame },
            new WorldEntry("plain", "Open Plain", WorldEntryKind.Wilderness, "worlds", WorldCapabilities.Map2D,
                Generation),
            new WorldEntry("keep", "Probe Keep", WorldEntryKind.Interior, "dungeons", both, Generation)
                { Detail = "KEEP_01" },
            new WorldEntry("keep-l1", "Level 1", WorldEntryKind.Level, "dungeons", WorldCapabilities.Map2D,
                Generation) { ParentId = "keep" },
            new WorldEntry("keep-l2", "Level 2", WorldEntryKind.Level, "dungeons", WorldCapabilities.Map2D,
                Generation) { ParentId = "keep" },
            new WorldEntry("fails", "Broken Map", WorldEntryKind.Other, "broken", WorldCapabilities.Map2D,
                Generation),
            new WorldEntry("nowhere", "Unlinked Place", WorldEntryKind.Other, "unlinked", WorldCapabilities.None,
                Generation),
            new WorldEntry(WorldViewerProbeSampling.EntryId, "Sampling Check", WorldEntryKind.Other, "worlds",
                WorldCapabilities.Map2D, Generation) { Detail = "SAMPLING" },
            new WorldEntry(WorldViewerProbeShapeStress.EntryId, "Shape Stress", WorldEntryKind.Other, "worlds",
                WorldCapabilities.Map2D, Generation) { Detail = "SHAPES" },
            new WorldEntry(WorldViewerProbeTiles.EntryId, "Tile Streaming", WorldEntryKind.Other, "worlds",
                WorldCapabilities.Map2D, Generation) { Detail = "TILES" }
        ]));
    }

    /// <summary>Builds an entry's map, or fails for the broken entry.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Checked before building.</param>
    /// <returns>The map, or null for an entry without one.</returns>
    /// <exception cref="InvalidDataException">The entry is the broken one, or the stress entry's shape list is malformed.</exception>
    public ValueTask<WorldMapPresentation?> LoadMapAsync(WorldEntry entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _mapLoads);
        if (string.Equals(entry.Id, "fails", StringComparison.Ordinal))
            throw new InvalidDataException("Synthetic load failure.");
        if (!entry.HasMap2D) return ValueTask.FromResult<WorldMapPresentation?>(null);
        if (string.Equals(entry.Id, WorldViewerProbeSampling.EntryId, StringComparison.Ordinal))
            return ValueTask.FromResult<WorldMapPresentation?>(Plain(entry, WorldViewerProbeSampling.Layers(),
                new MapRectangle(0, 0, WorldSize, WorldSize)));
        if (string.Equals(entry.Id, WorldViewerProbeShapeStress.EntryId, StringComparison.Ordinal))
            return ValueTask.FromResult<WorldMapPresentation?>(Plain(entry,
                WorldViewerProbeShapeStress.Layers(_shapes.Value), _shapes.Value.Bounds));
        if (string.Equals(entry.Id, WorldViewerProbeTiles.EntryId, StringComparison.Ordinal))
            return ValueTask.FromResult<WorldMapPresentation?>(Plain(entry, WorldViewerProbeTiles.Layers(),
                new MapRectangle(0, 0, WorldSize, WorldSize)));
        var pixels = new byte[512 * 512 * 4];
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            pixels[offset] = GroundColor[0];
            pixels[offset + 1] = GroundColor[1];
            pixels[offset + 2] = GroundColor[2];
            pixels[offset + 3] = 255;
        }

        MapLayer[] layers =
        [
            new MapLayer("ground", "Ground",
                [new MapRaster(new DecodedImage(512, 512, pixels), new MapRectangle(0, 0, WorldSize, WorldSize))], []),
            new MapLayer("markers", "Markers", [], [])
            {
                Markers = Enumerable.Range(0, MarkerCount).Select(Marker).ToArray(), MarkerStyle = MarkerStyle
            }
        ];
        var domain = new InspectionDomain(this, Generation, new object(), new object(), new object(),
            MaterializedMarkerTargets.Count(layers));
        var document = new MapDocument(domain, Frame, new MapRectangle(0, 0, WorldSize, WorldSize), layers, Legend,
            new MapGrid(new MapPoint(0, 0), CellSize, CellSize, false, .05));
        var elements = new MaterializedMarkerTargets(domain, document.Layers);
        return ValueTask.FromResult<WorldMapPresentation?>(new WorldMapPresentation(entry, document)
        {
            Elements = elements, ViewOptions = MapViewOptions.WorldMap,
            Describe = target => Describe(elements, target),
            DescribeHover = target => elements.TryGetElementId(target, out var id)
                ? string.Create(CultureInfo.InvariantCulture, $"Probe element {id:X}")
                : null
        });
    }

    /// <summary>Presents a sampling entry's layers with no grid, legend or markers, under the world map's view options.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="layers">The layers.</param>
    /// <param name="bounds">The map bounds.</param>
    /// <returns>The map.</returns>
    private WorldMapPresentation Plain(WorldEntry entry, MapLayer[] layers, MapRectangle bounds)
    {
        var domain = new InspectionDomain(this, Generation, new object(), new object(), new object(), 0);
        return new WorldMapPresentation(entry, new MapDocument(domain, Frame, bounds, layers))
            { ViewOptions = MapViewOptions.WorldMap };
    }

    /// <summary>
    ///     Builds an entry's scene: nine boxes on the box markers, a flat ground and a start pose; the keep's scene also
    ///     places the layered model on <see cref="LayeredMarker" />, and with <see cref="PlaceMissingModel" /> set every
    ///     scene also places the missing model on <see cref="MissingMarker" />.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Checked before building.</param>
    /// <returns>The scene, or null for an entry without one.</returns>
    public ValueTask<WorldScenePresentation?> LoadSceneAsync(WorldEntry entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _sceneLoads);
        if (!entry.HasScene3D) return ValueTask.FromResult<WorldScenePresentation?>(null);
        var instances = BoxMarkers.Select(static index => new WorldSceneInstance(MarkerId(index),
            WorldViewerProbeContent.BoxKey, PlacementTransform(index), new Bounds3(-Vector3.One, Vector3.One),
            index % 4)).ToList();
        var layered = string.Equals(entry.Id, LayeredEntryId, StringComparison.Ordinal);
        if (layered)
        {
            var extent = WorldViewerProbeContent.GroundExtent;
            instances.Add(new WorldSceneInstance(MarkerId(LayeredMarker), WorldViewerProbeContent.LayeredKey,
                PlacementTransform(LayeredMarker), new Bounds3(new Vector3(-extent, -extent, -1), new Vector3(extent)),
                LayeredMarker % 4));
        }

        if (PlaceMissingModel)
        {
            instances.Add(new WorldSceneInstance(MarkerId(MissingMarker), MissingKey, PlacementTransform(MissingMarker),
                new Bounds3(-Vector3.One, Vector3.One), MissingMarker % 4));
        }

        var scene = new WorldSceneDocument(Frame, Vector3.UnitZ,
            new SceneUnits(1.8288 / 128, SceneValueProvenance.ReverseEngineered, "128 units per 6 feet"),
            new Bounds3(new Vector3(0, -(float)WorldSize, 0), new Vector3((float)WorldSize, 0, 1024)), Legend)
        {
            Instances = instances, Collision = layered ? null : _ground, Content = Content,
            // The presenter remains opt-out by default; the town's live framing check opts in explicitly.
            PreferredAspectRatio = entry.Id == "town" ? 1d : null,
            MotionOptions = layered ? LayeredMotion : null, WalkBody = layered ? LayeredWalkBody : null,
            // Off the town map's default frame center (4096, 4096), which a carried 2D focus would put the eye over, so
            // the probe can tell a scene opened at its start pose from a carried focus.
            StartPose = new CameraPose(new Vector3(2048, -6144, 600), new Vector3(0, 1, -.3f), Vector3.UnitZ)
        };
        return ValueTask.FromResult<WorldScenePresentation?>(new WorldScenePresentation(entry, scene)
        {
            DescribeElement = id => new MapInspectionDetails(
                string.Create(CultureInfo.InvariantCulture, $"Box {id:X}"),
                [new KeyValuePair<string, string>("Element", id.ToString("X", CultureInfo.InvariantCulture))])
        });
    }

    /// <summary>Describes a marker occurrence for the inspection card.</summary>
    /// <param name="elements">The map's element bridge.</param>
    /// <param name="target">The occurrence.</param>
    /// <returns>The marker's label and category.</returns>
    private static MapInspectionDetails Describe(MaterializedMarkerTargets elements, InspectionTarget target)
    {
        if (!elements.TryGetElementId(target, out var id)) return new MapInspectionDetails("Cell", []);
        var marker = Marker((int)(id - IdentityBase - 1));
        return new MapInspectionDetails(marker.Label,
        [
            new KeyValuePair<string, string>("Category", CategoryIds[marker.CategoryIndex]),
            new KeyValuePair<string, string>("Element", id.ToString("X", CultureInfo.InvariantCulture))
        ]);
    }

    /// <summary>Converts a category's 8-bit color to straight-alpha components.</summary>
    /// <param name="index">The category index.</param>
    /// <returns>The color.</returns>
    private static Vector4 Color(int index)
    {
        var color = CategoryColors[index];
        return new Vector4(color[0] / 255f, color[1] / 255f, color[2] / 255f, 1);
    }
}
