// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>
///     Resolves the probe scenes' two model keys: "box", a lit two-unit cube centered on its origin, and "layered", a
///     cube with a ground slab in a default-off terrain layer set, two cubes in an exclusive group and an empty
///     ceiling set.
/// </summary>
/// <remarks>
///     The same documents are returned every time, so a composition must share them among their placements. The
///     layered model is what a classic world reader produces: a default-off <c>scene.terrain</c> set that holds the
///     ground, and an exclusive group whose first alternative is default-on, so the world view must lower it (every
///     set drawn, the group at its default) before the native scene stack admits it. Its ground slab also keeps its
///     source as an XnGine reader does (one four-corner face, point identities, a plane-ordinal face stream, authored
///     normal provenance and quantized normals of squared length 1.006) and samples a source-form image (a native
///     original beside a standard PNG of one green texel), and the model carries composition-shaped extras, so the world
///     view must also lower its source forms and images (<see cref="WorldSceneSourceLowering" />).
/// </remarks>
internal sealed class WorldViewerProbeContent : IWorldSceneContentProvider
{
    /// <summary>The model key the probe scenes place nine times.</summary>
    internal const string BoxKey = "box";

    /// <summary>The model key the keep's scene places once: a body, a ground slab and two exclusive alternatives.</summary>
    internal const string LayeredKey = "layered";

    /// <summary>The layered model's body node, in no layer set.</summary>
    internal const int LayeredBodyNode = 1;

    /// <summary>The layered model's ground slab node, the only member of its default-off terrain set.</summary>
    internal const int LayeredGroundNode = 2;

    /// <summary>The layered model's first alternative node, the default-on member of its exclusive group.</summary>
    internal const int LayeredVariantANode = 3;

    /// <summary>The layered model's second alternative node, the default-off member of its exclusive group.</summary>
    internal const int LayeredVariantBNode = 4;

    /// <summary>The identity of the layered model's terrain set.</summary>
    internal const string TerrainSetId = "scene.terrain";

    /// <summary>The identity of the layered model's default-on alternative.</summary>
    internal const string VariantASetId = "variant:0";

    /// <summary>The identity of the layered model's default-off alternative.</summary>
    internal const string VariantBSetId = "variant:1";

    /// <summary>
    ///     The identity of the layered model's set with no members, as a reader that keeps its ceilings in the meshes
    ///     declares <c>scene.ceilings</c>: lowered and drawn like any set without alternatives, but given no switch.
    /// </summary>
    internal const string EmptySetId = "scene.ceilings";

    /// <summary>The layered model's ground slab half extent in model units (6, so 384 world units at the scene's scale of 64).</summary>
    internal const float GroundExtent = 6;

    /// <summary>The local x offset of each alternative cube, positive for the first.</summary>
    internal const float VariantOffset = 3;

    /// <summary>The ground slab's stored normal length, as an XnGine reader keeps a quantized plane normal.</summary>
    internal const float QuantizedNormalLength = 1.003f;

    /// <summary>The layered model's extras, shaped like a composed model's metadata.</summary>
    internal const string LayeredExtras = "{\"multitoolComposition\":{\"version\":2,\"sources\":[],\"placements\":[]}}";

    // A 1 x 1 opaque green PNG: the ground texture's standard payload.
    private static readonly byte[] GroundPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x01,
        0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x44, 0x41,
        0x54, 0x78, 0xDA, 0x63, 0x60, 0xF8, 0xCF, 0xF0, 0x1F, 0x00, 0x04, 0x01, 0x01, 0xFF, 0xAE, 0xB5, 0x55, 0xF5, 0x00, 0x00,
        0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
    ];

    private static readonly Vector4 BoxColor = new(.85f, .62f, .32f, 1);
    private static readonly Vector4 GroundColor = new(.2f, .8f, .2f, 1);
    private static readonly Vector4 VariantAColor = new(.85f, .2f, .2f, 1);
    private static readonly Vector4 VariantBColor = new(.2f, .3f, .9f, 1);
    private static readonly ModelDocument Box = CreateBox();
    private static readonly ModelDocument Layered = CreateLayered();
    private int _modelLoads;

    /// <summary>Gets the number of model loads requested.</summary>
    internal int ModelLoads => Volatile.Read(ref _modelLoads);

    /// <summary>Loads the cube or the layered model for its key.</summary>
    /// <param name="modelKey">The key.</param>
    /// <param name="cancellationToken">Checked before loading.</param>
    /// <returns>The model, or null for any other key.</returns>
    public ValueTask<ModelDocument?> LoadModelAsync(string modelKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref _modelLoads);
        if (string.Equals(modelKey, BoxKey, StringComparison.Ordinal)) return ValueTask.FromResult<ModelDocument?>(Box);
        if (string.Equals(modelKey, LayeredKey, StringComparison.Ordinal))
            return ValueTask.FromResult<ModelDocument?>(Layered);
        return ValueTask.FromResult<ModelDocument?>(null);
    }

    /// <summary>Resolves no sprites; the probe scenes have no billboards.</summary>
    /// <param name="spriteKey">The key.</param>
    /// <param name="cancellationToken">Checked before loading.</param>
    /// <returns>Null.</returns>
    public ValueTask<DecodedImage?> LoadSpriteAsync(string spriteKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<DecodedImage?>(null);
    }

    /// <summary>Builds the cube: six faces of two counterclockwise triangles with outward normals.</summary>
    /// <returns>The model.</returns>
    private static ModelDocument CreateBox()
    {
        return new ModelDocument("world-viewer-probe", "box", [new SceneDefinition("box", [0])],
            [new SceneNode("box", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("box", [Cube("box", BoxColor, 0)])],
            [new SceneMaterial("box", BoxColor, doubleSided: true, unlit: false)],
            sourceIdentity: "world-viewer-probe:box");
    }

    /// <summary>
    ///     Builds the layered model: a root over a body cube, a green ground slab one unit below the body (the terrain
    ///     set, default-off), a red cube three units east (the group's default-on alternative) and a blue cube three
    ///     units west (its default-off alternative).
    /// </summary>
    /// <returns>The model.</returns>
    private static ModelDocument CreateLayered()
    {
        return new ModelDocument("world-viewer-probe", "layered", [new SceneDefinition("layered", [0])],
            [
                new SceneNode("layered", Matrix4x4.Identity,
                    [LayeredBodyNode, LayeredGroundNode, LayeredVariantANode, LayeredVariantBNode]),
                new SceneNode("body", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("ground", Matrix4x4.Identity, meshIndex: 1),
                new SceneNode("variant-a", Matrix4x4.CreateTranslation(VariantOffset, 0, 0), meshIndex: 2),
                new SceneNode("variant-b", Matrix4x4.CreateTranslation(-VariantOffset, 0, 0), meshIndex: 3)
            ],
            [
                new SceneMesh("body", [Cube("body", BoxColor, 0)]),
                new SceneMesh("ground", [Quantized(Slab("ground", GroundColor, 1, GroundExtent, -1))]),
                new SceneMesh("variant-a", [Cube("variant-a", VariantAColor, 2)]),
                new SceneMesh("variant-b", [Cube("variant-b", VariantBColor, 3)])
            ],
            [
                new SceneMaterial("body", BoxColor, doubleSided: true, unlit: false),
                new SceneMaterial("ground", GroundColor, new SceneTextureBinding(0, 1), doubleSided: true,
                    unlit: false),
                new SceneMaterial("variant-a", VariantAColor, doubleSided: true, unlit: false),
                new SceneMaterial("variant-b", VariantBColor, doubleSided: true, unlit: false)
            ],
            // Two equal samplers, the ground bound to the second, as a classic reader keeps one per sub-model: the
            // world lowering merges them and the ground must still draw through the remapped binding.
            [GroundImage()],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)
            ],
            sourceIdentity: "world-viewer-probe:layered", extrasJson: LayeredExtras,
            layerSets:
            [
                new SceneLayerSet(TerrainSetId, "terrain", [LayeredGroundNode], false, "world-viewer-probe.scene"),
                new SceneLayerSet(VariantASetId, "Variant A", [LayeredVariantANode], true, "world-viewer-probe.variant",
                    "variant"),
                new SceneLayerSet(VariantBSetId, "Variant B", [LayeredVariantBNode], false,
                    "world-viewer-probe.variant", "variant"),
                new SceneLayerSet(EmptySetId, "ceilings", [], true, "world-viewer-probe.scene")
            ]);
    }

    /// <summary>Builds a two-unit cube centered on the origin: six faces of two counterclockwise triangles with outward normals.</summary>
    /// <param name="name">The primitive name.</param>
    /// <param name="color">The vertex color.</param>
    /// <param name="materialIndex">The material.</param>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Cube(string name, Vector4 color, int materialIndex)
    {
        (Vector3 Normal, Vector3 U, Vector3 V)[] faces =
        [
            (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ), (-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY),
            (Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX), (-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ),
            (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY), (-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX)
        ];
        var vertices = new List<SceneVertex>();
        var indices = new List<int>();
        foreach (var (normal, u, v) in faces)
        {
            var first = vertices.Count;
            vertices.Add(new SceneVertex(normal - u - v, normal, color, Vector2.Zero));
            vertices.Add(new SceneVertex(normal + u - v, normal, color, Vector2.UnitX));
            vertices.Add(new SceneVertex(normal + u + v, normal, color, Vector2.One));
            vertices.Add(new SceneVertex(normal - u + v, normal, color, Vector2.UnitY));
            indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
        }

        return new ScenePrimitive(name, vertices, indices, materialIndex);
    }

    /// <summary>
    ///     Keeps a slab as an XnGine reader keeps a plane: one four-corner face over its vertices, point identities, a
    ///     plane-ordinal face stream, authored normal provenance and its normals at the quantized length.
    /// </summary>
    /// <param name="slab">The slab.</param>
    /// <returns>The primitive with its source forms.</returns>
    private static ScenePrimitive Quantized(ScenePrimitive slab)
    {
        var vertices =
            slab.Vertices.Select(static vertex => vertex with { Normal = vertex.Normal * QuantizedNormalLength });
        return new ScenePrimitive(slab.Name, vertices, slab.Indices, slab.MaterialIndex)
        {
            Faces = new SceneFaceList([4], [0, 1, 2, 3]),
            PointIndices = new ScenePointIndices(4, [0, 1, 2, 3]),
            Attributes =
            [
                new SceneAttributeStream("xngine.plane", "xngine.plane-ordinal", SceneAttributeDomain.Face,
                    SceneAttributeComponentType.Int32, 1, 1, new byte[4])
            ],
            NormalProvenance = new SceneNormalProvenance(SceneNormalProvenanceKind.Authored)
        };
    }

    /// <summary>
    ///     The ground's texture as a classic reader keeps it: the original in its native container, with a standard PNG
    ///     payload of one green texel beside it (what the GLB writer copies and the world view must draw).
    /// </summary>
    /// <returns>The image.</returns>
    private static SceneImage GroundImage()
    {
        var descriptor = new SceneTextureDescriptor(1, 1, alphaMeaning: SceneAlphaMeaning.Opaque);
        var standard = new SceneStandardImagePayload(new SceneImagePayload("png", GroundPng), descriptor,
            "decoded to PNG", "world-viewer probe");
        return new SceneImage("ground", new SceneImageSource("probe.texture", descriptor,
            new SceneImagePayload("probe.texture", [1, 0, 0, 0]), standardPayload: standard,
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>Builds a horizontal square: two counterclockwise triangles facing up.</summary>
    /// <param name="name">The primitive name.</param>
    /// <param name="color">The vertex color.</param>
    /// <param name="materialIndex">The material.</param>
    /// <param name="extent">The half extent on both axes.</param>
    /// <param name="height">The z of the square.</param>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Slab(string name, Vector4 color, int materialIndex, float extent, float height)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(-extent, -extent, height), Vector3.UnitZ, color, Vector2.Zero),
            new(new Vector3(extent, -extent, height), Vector3.UnitZ, color, Vector2.UnitX),
            new(new Vector3(extent, extent, height), Vector3.UnitZ, color, Vector2.One),
            new(new Vector3(-extent, extent, height), Vector3.UnitZ, color, Vector2.UnitY)
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        return new ScenePrimitive(name, vertices, indices, materialIndex);
    }
}
