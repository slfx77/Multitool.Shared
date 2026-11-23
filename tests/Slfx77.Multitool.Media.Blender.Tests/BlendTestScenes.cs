// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Small deterministic scenes for the row, package and plan tests, built only from the published Scene*
///     contracts.
/// </summary>
/// <remarks>
///     Every document declares NIF units (<see cref="NifUnits" />) and a Z-up basis (<see cref="ZUp" />) unless a
///     caller supplies others, so root-scale and basis assertions have a known source. Every array is created per call, so
///     no
///     test can observe another test's mutation.
/// </remarks>
internal static class BlendTestScenes
{
    /// <summary>The adapter format identifier every fixture declares.</summary>
    public const string SourceFormat = "nif";

    /// <summary>The exact source identity the rich fixture declares.</summary>
    public const string SourceIdentity = "meshes/test/rich.nif";

    /// <summary>Meters per NIF unit: 0.5625 inch, the Gamebryo convention the fixtures declare.</summary>
    public const double NifMetersPerUnit = 0.0142875;

    /// <summary>The missing-image reason the fixtures record.</summary>
    public const string MissingReason = "not found in any archive";

    /// <summary>A native payload whose key order, null and escaped character must survive byte for byte.</summary>
    public const string UnusualNativePayload = "{\"z\":1,\"a\":[1,2],\"m\":{\"y\":true,\"b\":null,\"s\":\"\\u00e9\"}}";

    /// <summary>The declared NIF units.</summary>
    public static SceneUnits NifUnits { get; } =
        new(NifMetersPerUnit, SceneValueProvenance.ReverseEngineered, "Gamebryo unit of 0.5625 inch (test fixture).");

    /// <summary>A right-handed Z-up, Y-forward source basis (the NIF convention).</summary>
    public static SceneSourceBasis ZUp { get; } =
        new(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored);

    /// <summary>A right-handed Y-up, Z-forward source basis (the glTF convention).</summary>
    public static SceneSourceBasis YUp { get; } =
        new(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored);

    /// <summary>The quad's triangulation: two counter-clockwise triangles over the four corners.</summary>
    public static int[] QuadIndices => [0, 1, 2, 0, 2, 3];

    /// <summary>A unit quad in the XY plane with +Z normals, distinct colors and corner texture coordinates.</summary>
    /// <returns>Four vertices in corner order (0,0), (1,0), (1,1), (0,1).</returns>
    public static SceneVertex[] QuadVertices()
    {
        return
        [
            new SceneVertex(new Vector3(0, 0, 0), Vector3.UnitZ, new Vector4(1, 0, 0, 1), new Vector2(0, 0)),
            new SceneVertex(new Vector3(1, 0, 0), Vector3.UnitZ, new Vector4(0, 1, 0, 1), new Vector2(1, 0)),
            new SceneVertex(new Vector3(1, 1, 0), Vector3.UnitZ, new Vector4(0, 0, 1, 1), new Vector2(1, 1)),
            new SceneVertex(new Vector3(0, 1, 0), Vector3.UnitZ, new Vector4(1, 1, 1, 0.5f), new Vector2(0, 1))
        ];
    }

    /// <summary>Encodes singles as little-endian bytes, the attribute-stream storage order.</summary>
    /// <param name="values">The values in tuple-major order.</param>
    /// <returns>Four bytes per value.</returns>
    public static byte[] FloatBytes(params float[] values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(index * sizeof(float)), values[index]);
        }

        return bytes;
    }

    /// <summary>The unit quad as one primitive, by default also declared as one four-corner source n-gon.</summary>
    /// <param name="colorEncoding">The declared vertex-color encoding.</param>
    /// <param name="faces">Whether the quad is declared as a source n-gon; face-domain attributes require it.</param>
    /// <param name="additionalUvSets">The number of extra UV sets (UV1 onward), each a distinct scale of UV0.</param>
    /// <param name="attributes">Typed source streams; their counts must match the declared domains.</param>
    /// <param name="normalMode">Authored vertex normals or flat shading.</param>
    /// <param name="normalProvenance">Optional normal provenance; it must agree with the normal mode.</param>
    /// <param name="morphTargets">Morph targets over the four vertices.</param>
    /// <param name="materialIndex">An optional material index.</param>
    /// <param name="skinInfluences">Optional vertex-major skin influences over the four vertices.</param>
    /// <param name="corners">The n-gon's corner order; null uses 0, 1, 2, 3.</param>
    /// <param name="points">Whether explicit source point identities 0..3 are declared.</param>
    /// <param name="name">The primitive label.</param>
    /// <returns>A structurally valid primitive.</returns>
    public static ScenePrimitive Quad(SceneColorEncoding colorEncoding = SceneColorEncoding.FloatingPoint,
        bool faces = true,
        int additionalUvSets = 0, IEnumerable<SceneAttributeStream>? attributes = null,
        SceneNormalMode normalMode = SceneNormalMode.Vertex, SceneNormalProvenance? normalProvenance = null,
        IEnumerable<SceneMorphTarget>? morphTargets = null, int? materialIndex = null,
        SceneSkinInfluences? skinInfluences = null, IEnumerable<int>? corners = null, bool points = false,
        string name = "quad")
    {
        var vertices = QuadVertices();
        var uvSets = Enumerable.Range(1, additionalUvSets)
            .Select(set => new SceneTextureCoordinates(vertices.Select(vertex => vertex.TexCoord * (set + 1))))
            .ToArray();
        return new ScenePrimitive(name, vertices, QuadIndices, materialIndex, colorEncoding, morphTargets,
            skinInfluences: skinInfluences, additionalTextureCoordinates: uvSets, normalMode: normalMode)
        {
            Faces = faces ? new SceneFaceList([4], corners?.ToArray() ?? [0, 1, 2, 3]) : null,
            PointIndices = points ? new ScenePointIndices(4, [0, 1, 2, 3]) : null,
            Attributes = attributes?.ToArray() ?? [],
            NormalProvenance = normalProvenance
        };
    }

    /// <summary>A one-node document instancing one mesh with the supplied primitive (the quad by default).</summary>
    /// <param name="primitive">The only primitive; null uses <see cref="Quad" />.</param>
    /// <param name="billboard">Optional exact billboard state on the node.</param>
    /// <param name="presentation">Optional node presentation.</param>
    /// <param name="nodeTransform">The node's local matrix; null is identity.</param>
    /// <param name="images">Optional images.</param>
    /// <param name="basis">The source basis; null is <see cref="ZUp" />.</param>
    /// <param name="units">The source units; null is <see cref="NifUnits" />.</param>
    /// <param name="materials">Optional materials.</param>
    /// <param name="samplers">Optional samplers.</param>
    /// <returns>A structurally valid document named "single".</returns>
    public static ModelDocument Single(ScenePrimitive? primitive = null, SceneBillboard? billboard = null,
        SceneNodePresentation? presentation = null, Matrix4x4? nodeTransform = null,
        IEnumerable<SceneImage>? images = null,
        SceneSourceBasis? basis = null, SceneUnits? units = null, IEnumerable<SceneMaterial>? materials = null,
        IEnumerable<SceneSampler>? samplers = null)
    {
        var node = new SceneNode("node", nodeTransform ?? Matrix4x4.Identity, meshIndex: 0, presentation: presentation)
        {
            Billboard = billboard
        };
        return Document("single", [node], [new SceneMesh("mesh", [primitive ?? Quad()])], materials, images, samplers,
            units: units, basis: basis);
    }

    /// <summary>The smallest document: one node instancing one single-triangle mesh, with no extras of any kind.</summary>
    /// <returns>A document without images, materials, skins, layer sets, animations or presentation.</returns>
    public static ModelDocument Minimal()
    {
        return Document("minimal", [new SceneNode("minimal", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("minimal", [new ScenePrimitive("triangle", TriangleVertices(), [0, 1, 2])])]);
    }

    /// <summary>The minimal document plus one empty one-second clip.</summary>
    /// <returns>A document with exactly one animation.</returns>
    public static ModelDocument Animated()
    {
        return Document("animated",
            [new SceneNode("minimal", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("minimal", [new ScenePrimitive("triangle", TriangleVertices(), [0, 1, 2])])],
            animations:
            [
                new SceneAnimation("clip", [],
                    transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, [0f, 1f],
                            [0f, 0f, 0f, 1f, 0f, 0f])
                    ], durationSeconds: 1)
            ]);
    }

    /// <summary>Two quad nodes grouped as mutually exclusive LOD sets: lod0 (node 0, default on) and lod1 (node 1, off).</summary>
    /// <returns>A document with the two layer sets in that order, both in the exclusive group "lod".</returns>
    public static ModelDocument WithLayerSets()
    {
        SceneNode[] nodes =
        [
            new("lod0", Matrix4x4.Identity, meshIndex: 0),
            new("lod1", Matrix4x4.CreateTranslation(2, 0, 0), meshIndex: 0)
        ];
        SceneLayerSet[] sets =
        [
            new("lod0", "LOD 0", [0], true, "nif.lod", "lod"),
            new("lod1", "LOD 1", [1], false, "nif.lod", "lod")
        ];
        return Document("layered", nodes, [new SceneMesh("lod", [Quad()])], layerSets: sets);
    }

    /// <summary>A skinned quad (one influence per vertex on joint 0) and a separate joint node with one palette entry.</summary>
    /// <param name="inverseBind">The joint's inverse bind matrix, or null for no inverse binds (joint-local identity).</param>
    /// <param name="bindMode">The skin's bind mode.</param>
    /// <param name="weights">The four per-vertex weights; null uses 1 everywhere.</param>
    /// <param name="jointPosition">The joint node's translation; null is the origin.</param>
    /// <returns>A document with node 0 skinned by skin 0 whose only joint is node 1.</returns>
    public static ModelDocument Skinned(Matrix4x4? inverseBind,
        SceneSkinBindMode bindMode = SceneSkinBindMode.InverseBind,
        IReadOnlyList<float>? weights = null, Vector3? jointPosition = null)
    {
        var laneWeights = weights?.ToArray() ?? [1f, 1f, 1f, 1f];
        if (laneWeights.Length != 4)
        {
            throw new ArgumentException("The skinned quad needs exactly one weight per vertex.", nameof(weights));
        }

        var influences = new SceneSkinInfluences(1, [0, 0, 0, 0], laneWeights);
        SceneNode[] nodes =
        [
            new("skinned", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
            new("joint", Matrix4x4.CreateTranslation(jointPosition ?? Vector3.Zero))
        ];
        Matrix4x4[] binds = inverseBind is { } bind ? [bind] : [];
        var skin = new SceneSkin("skin", [1], binds) { BindMode = bindMode };
        return Document("skinned", nodes,
            [new SceneMesh("skinned", [Quad(faces: false, skinInfluences: influences, name: "skinned")])],
            skins: [skin]);
    }

    /// <summary>
    ///     A texture layer of the given role sampling image 0 through sampler 0 on the given UV set, replacing the
    ///     accumulator.
    /// </summary>
    /// <param name="role">The layer role.</param>
    /// <param name="uvSet">The texture-coordinate set.</param>
    /// <returns>The layer.</returns>
    public static SceneTextureLayer Layer(SceneTextureLayerRole role, int uvSet = 0)
    {
        return new SceneTextureLayer(role, new SceneTextureBinding(0, 0) { TextureCoordinateSet = uvSet },
            SceneTextureSwizzle.Identity,
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
            Vector4.One, Vector4.One);
    }

    /// <summary>An unlit Lambert source material with the given layers, lowered through the shared derivation.</summary>
    /// <param name="name">The material name.</param>
    /// <param name="layers">The ordered layers; they bind image 0 and sampler 0.</param>
    /// <returns>A material whose portable fields agree with its source.</returns>
    public static SceneMaterial Layered(string name, params SceneTextureLayer[] layers)
    {
        return SceneMaterial.FromSource(name,
            new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, layers));
    }

    /// <summary>A source material of the given lighting model without layers.</summary>
    /// <param name="model">The source lighting model.</param>
    /// <param name="unlit">Whether the source is unlit.</param>
    /// <returns>The source values.</returns>
    public static SceneMaterialSource Source(SceneLightingModel model, bool unlit)
    {
        return new SceneMaterialSource(Vector4.One, unlit, model);
    }

    /// <summary>A plain material whose only declared state is the supplied render state.</summary>
    /// <param name="name">The material name.</param>
    /// <param name="state">The render state.</param>
    /// <returns>The material.</returns>
    public static SceneMaterial WithState(string name, SceneRenderState state)
    {
        return new SceneMaterial(name, Vector4.One) { RenderState = state };
    }

    /// <summary>A material blending with the same D3D-named factors for color and alpha.</summary>
    /// <param name="name">The material name.</param>
    /// <param name="source">
    ///     The source factor: ZERO, ONE, SRC_COLOR, INV_SRC_COLOR, SRC_ALPHA, INV_SRC_ALPHA, DST_COLOR,
    ///     INV_DST_COLOR, DST_ALPHA, INV_DST_ALPHA or SRC_ALPHA_SATURATE.
    /// </param>
    /// <param name="destination">The destination factor, from the same names.</param>
    /// <param name="operation">The blend operation.</param>
    /// <param name="clamp">Whether the equation clamps its output (the D3D fixed-function default is unclamped here).</param>
    /// <param name="enabled">Whether blending is enabled.</param>
    /// <returns>The material.</returns>
    public static SceneMaterial Blended(string name, string source, string destination,
        SceneBlendOperation operation = SceneBlendOperation.Add, bool clamp = false, bool enabled = true)
    {
        var equation = new SceneBlendEquation(Factor(source), Factor(destination), operation, clamp);
        return WithState(name, new SceneRenderState(new SceneBlendState(equation, equation, enabled)));
    }

    /// <summary>The quad using material 0, with one PNG image and one repeat sampler for layer bindings.</summary>
    /// <param name="material">The only material.</param>
    /// <param name="additionalUvSets">Extra UV sets for layers on UV1 onward.</param>
    /// <returns>A document with one material, one image and one sampler.</returns>
    public static ModelDocument WithMaterial(SceneMaterial material, int additionalUvSets = 0)
    {
        return Single(Quad(additionalUvSets: additionalUvSets, materialIndex: 0), materials: [material],
            images: [PngImage("texture")], samplers: [RepeatSampler()]);
    }

    /// <summary>One mesh with one quad primitive per material, primitive i using material i.</summary>
    /// <param name="materials">The materials in index order.</param>
    /// <returns>A document with those materials, one PNG image and one repeat sampler.</returns>
    public static ModelDocument WithMaterials(params SceneMaterial[] materials)
    {
        var primitives = materials.Select((_, index) =>
            Quad(materialIndex: index, name: "quad-" + index.ToString(CultureInfo.InvariantCulture))).ToArray();
        return Document("materials", [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", primitives)],
            materials, [PngImage("texture")], [RepeatSampler()]);
    }

    /// <summary>A source image whose original is a 1x1 PNG (a container Blender reads).</summary>
    /// <param name="name">The image name; the bytes do not depend on it, so two such images share one digest.</param>
    /// <returns>The image.</returns>
    public static SceneImage PngImage(string name)
    {
        return new SceneImage(name, new SceneImageSource("png", OnePixel(),
            new SceneImagePayload("png", BlendTestPng.Create(200, 120, 40)),
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>A source image whose original is an uncompressed 1x1 DDS, optionally a cube map.</summary>
    /// <param name="name">The image name.</param>
    /// <param name="cube">Whether the descriptor and payload declare a cube map.</param>
    /// <returns>The image.</returns>
    public static SceneImage DdsImage(string name, bool cube = false)
    {
        return new SceneImage(name, new SceneImageSource("dds", OnePixel(cube), new SceneImagePayload("dds", Dds(cube)),
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>A DDX original Blender cannot read, with the reader's lossless DDS standard payload.</summary>
    /// <param name="name">The image name.</param>
    /// <returns>The image.</returns>
    public static SceneImage DdxStandardImage(string name)
    {
        var descriptor = OnePixel();
        return new SceneImage(name, new SceneImageSource("ddx", descriptor, new SceneImagePayload("ddx", Ddx()),
            standardPayload: new SceneStandardImagePayload(new SceneImagePayload("dds", Dds(false)), descriptor,
                "Untiled into an uncompressed DDS without changing texels.", "synthetic test fixture"),
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>A DDX original Blender cannot read with no lossless payload, only a heuristic recovery derivation.</summary>
    /// <param name="name">The image name.</param>
    /// <returns>The image.</returns>
    public static SceneImage DdxRecoveredImage(string name)
    {
        return new SceneImage(name, new SceneImageSource("ddx", OnePixel(), new SceneImagePayload("ddx", Ddx()),
            derivation: new SceneImageDerivation("ddx-recovery", [],
                reason: "Unrecognized tiling recovered heuristically.",
                payload: new SceneImagePayload("png", BlendTestPng.Create(90, 90, 90)), descriptor: OnePixel()),
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>A palettized original in a container Blender cannot read, with a lossless RGBA PNG standard payload.</summary>
    /// <param name="name">The image name.</param>
    /// <returns>The image.</returns>
    public static SceneImage IndexedImage(string name)
    {
        var descriptor = new SceneTextureDescriptor(1, 1, pixelFormatNamespace: "multitool",
            pixelFormatCode: "indexed8",
            bitsPerPixel: 8);
        return new SceneImage(name, new SceneImageSource("img", descriptor,
            new SceneImagePayload("img", [0, 10, 20, 30, 255]),
            standardPayload: new SceneStandardImagePayload(
                new SceneImagePayload("png", BlendTestPng.Create(10, 20, 30)), OnePixel(),
                "Palette expanded to RGBA without changing any texel.", "synthetic test fixture"),
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>A referenced DDS whose bytes were not found.</summary>
    /// <param name="name">The image name.</param>
    /// <returns>The image, with <see cref="MissingReason" />.</returns>
    public static SceneImage MissingImage(string name)
    {
        return new SceneImage(name, new SceneImageSource("dds", new SceneTextureDescriptor(), null,
            missingReason: MissingReason,
            origin: SceneImageOrigin.SourceReference));
    }

    /// <summary>A document exercising every carrier the package writes, named "rich".</summary>
    /// <param name="corners">Mesh 0's n-gon corner order; null uses 0, 1, 2, 3.</param>
    /// <returns>
    ///     Nodes: 0 quad (mesh 0, child 1), 1 morph (mesh 1, extras {"z":1,"a":[1,2]}), 2 skinned (mesh 2, skin 0),
    ///     3 joint (TRS), 4 billboard (resolved, no mesh). Meshes: 0 = the quad as a four-corner n-gon with point indices,
    ///     UV0 to UV2, attributes bmt_extra (vertex Float32 x2) and bmt_face_flags (face UInt16), material 0;
    ///     1 = the quad with an absolute morph (+Z) then a relative one (+0.25 Z), rest weights 0.25 and 0.5;
    ///     2 = the quad with sixteen-bit colors and six influences per vertex (lane 0 weight 1 on joint 0).
    ///     Images: 0 and 1 the same PNG original, 2 a legacy PNG, 3 missing, 4 a DDX with a DDS standard payload.
    ///     One layered material, one sampler, one joint-local identity skin over node 3, layer sets lod0 and lod1,
    ///     two bmt.nif.block native states (the first with <see cref="UnusualNativePayload" />), NIF units, Z-up,
    ///     <see cref="SourceFormat" /> and <see cref="SourceIdentity" />.
    /// </returns>
    public static ModelDocument Rich(IEnumerable<int>? corners = null)
    {
        var vertices = QuadVertices();
        SceneAttributeStream[] attributes =
        [
            new("bmt_extra", "custom", SceneAttributeDomain.Vertex, SceneAttributeComponentType.Float32, 2, 4,
                FloatBytes(0, 1, 2, 3, 4, 5, 6, 7)),
            new("bmt_face_flags", "flags", SceneAttributeDomain.Face, SceneAttributeComponentType.UInt16, 1, 1, [1, 0])
        ];
        var quad = Quad(additionalUvSets: 2, attributes: attributes,
            normalProvenance: new SceneNormalProvenance(SceneNormalProvenanceKind.Authored), materialIndex: 0,
            corners: corners, points: true, name: "rich-quad");
        var morph = Quad(faces: false, name: "rich-morph", morphTargets:
        [
            new SceneMorphTarget("lift", [],
                absolutePositions: vertices.Select(vertex => vertex.Position + Vector3.UnitZ)),
            new SceneMorphTarget("raise", vertices.Select(_ => new Vector3(0, 0, 0.25f)))
        ]);
        var skinned = Quad(SceneColorEncoding.UnsignedShortNormalized, false, name: "rich-skinned",
            skinInfluences: new SceneSkinInfluences(6, Enumerable.Repeat(0, 24),
                Enumerable.Range(0, 24).Select(index => index % 6 == 0 ? 1f : 0f)));
        SceneMesh[] meshes =
        [
            new("quad", [quad]),
            new("morph", [morph], morphWeights: [0.25f, 0.5f]),
            new("skinned", [skinned])
        ];
        SceneNode[] nodes =
        [
            new("quad", Matrix4x4.Identity, [1], 0),
            new("morph", Matrix4x4.CreateTranslation(2, 0, 0), meshIndex: 1, extrasJson: "{\"z\":1,\"a\":[1,2]}"),
            new("skinned", Matrix4x4.CreateTranslation(0, 2, 0), meshIndex: 2, skinIndex: 0),
            new("joint", new SceneTrs(new Vector3(0, 2, 1), Quaternion.Identity, Vector3.One)),
            new("billboard", Matrix4x4.CreateTranslation(0, 0, 3))
            {
                Billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                    front: Vector3.UnitY, up: Vector3.UnitZ)
            }
        ];
        SceneImage[] images =
        [
            PngImage("albedo"),
            PngImage("albedo-copy"),
            new("legacy", BlendTestPng.Create(0, 64, 255)),
            MissingImage("absent"),
            DdxStandardImage("ddx")
        ];
        SceneLayerSet[] layerSets =
        [
            new("lod0", "LOD 0", [0], true, "nif.lod", "lod"),
            new("lod1", "LOD 1", [1], false, "nif.lod", "lod")
        ];
        SceneNativeState[] nativeStates =
        [
            new(new SceneElementRef(SceneElementKind.Node, 0), "bmt.nif.block", 1, UnusualNativePayload),
            new(new SceneElementRef(SceneElementKind.Document), "bmt.nif.block", 1,
                "{\"block\":\"NiNode\",\"index\":0}")
        ];
        var skin = new SceneSkin("rig", [3], []) { BindMode = SceneSkinBindMode.JointLocalIdentity };
        return Document("rich", nodes, meshes, [Layered("rich-material", Layer(SceneTextureLayerRole.BaseColor))],
            images,
            [RepeatSampler()], skins: [skin], nativeStates: nativeStates, layerSets: layerSets,
            sourceIdentity: SourceIdentity);
    }

    /// <summary>Builds a document whose single scene's roots are every node no other node lists as a child.</summary>
    private static ModelDocument Document(string name, SceneNode[] nodes, IEnumerable<SceneMesh> meshes,
        IEnumerable<SceneMaterial>? materials = null, IEnumerable<SceneImage>? images = null,
        IEnumerable<SceneSampler>? samplers = null, IEnumerable<SceneAnimation>? animations = null,
        IEnumerable<SceneSkin>? skins = null, SceneUnits? units = null, SceneSourceBasis? basis = null,
        IEnumerable<SceneNativeState>? nativeStates = null, IEnumerable<SceneLayerSet>? layerSets = null,
        string? sourceIdentity = null)
    {
        var roots = Enumerable.Range(0, nodes.Length).Where(index => !nodes.Any(node => node.Children.Contains(index)))
            .ToArray();
        return new ModelDocument(SourceFormat, name, [new SceneDefinition("scene", roots)], nodes, meshes, materials,
            images,
            samplers, animations, sourceIdentity: sourceIdentity, skins: skins, units: units ?? NifUnits,
            sourceBasis: basis ?? ZUp, nativeStates: nativeStates, layerSets: layerSets);
    }

    /// <summary>One counter-clockwise triangle with +Z normals.</summary>
    private static SceneVertex[] TriangleVertices()
    {
        return
        [
            new SceneVertex(new Vector3(0, 0, 0), Vector3.UnitZ, Vector4.One, new Vector2(0, 0)),
            new SceneVertex(new Vector3(1, 0, 0), Vector3.UnitZ, Vector4.One, new Vector2(1, 0)),
            new SceneVertex(new Vector3(0, 1, 0), Vector3.UnitZ, Vector4.One, new Vector2(0, 1))
        ];
    }

    /// <summary>A repeat sampler with automatic filtering.</summary>
    private static SceneSampler RepeatSampler()
    {
        return new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
    }

    /// <summary>A 1x1 descriptor, optionally declaring a cube map.</summary>
    private static SceneTextureDescriptor OnePixel(bool? isCube = null)
    {
        return new SceneTextureDescriptor(1, 1, isCube: isCube);
    }

    /// <summary>Maps a D3D blend-factor name onto the affine term constant + scale * input.</summary>
    private static SceneBlendTerm Factor(string name)
    {
        return name switch
        {
            "ZERO" => SceneBlendTerm.Zero,
            "ONE" => SceneBlendTerm.One,
            "SRC_COLOR" => Term(0, 1, SceneBlendInput.SourceColor),
            "INV_SRC_COLOR" => Term(1, -1, SceneBlendInput.SourceColor),
            "SRC_ALPHA" => Term(0, 1, SceneBlendInput.SourceAlpha),
            "INV_SRC_ALPHA" => Term(1, -1, SceneBlendInput.SourceAlpha),
            "DST_COLOR" => Term(0, 1, SceneBlendInput.DestinationColor),
            "INV_DST_COLOR" => Term(1, -1, SceneBlendInput.DestinationColor),
            "DST_ALPHA" => Term(0, 1, SceneBlendInput.DestinationAlpha),
            "INV_DST_ALPHA" => Term(1, -1, SceneBlendInput.DestinationAlpha),
            "SRC_ALPHA_SATURATE" => Term(0, 1, SceneBlendInput.SourceAlphaSaturate),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown D3D blend-factor name.")
        };
    }

    /// <summary>The same constant and scale in every component.</summary>
    private static SceneBlendTerm Term(float constant, float scale, SceneBlendInput input)
    {
        return new SceneBlendTerm(new Vector4(constant), new Vector4(scale), input);
    }

    /// <summary>A structurally valid uncompressed A8R8G8B8 DDS: one texel, or six faces of one texel for a cube map.</summary>
    private static byte[] Dds(bool cube)
    {
        var faces = cube ? 6 : 1;
        var bytes = new byte[128 + 4 * faces];
        var span = bytes.AsSpan();
        "DDS "u8.CopyTo(span);
        var header = span[4..];
        BinaryPrimitives.WriteUInt32LittleEndian(header[..], 124); // dwSize
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], 0x100F); // CAPS | HEIGHT | WIDTH | PITCH | PIXELFORMAT
        BinaryPrimitives.WriteUInt32LittleEndian(header[8..], 1); // dwHeight
        BinaryPrimitives.WriteUInt32LittleEndian(header[12..], 1); // dwWidth
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], 4); // dwPitchOrLinearSize
        BinaryPrimitives.WriteUInt32LittleEndian(header[72..], 32); // ddspf.dwSize
        BinaryPrimitives.WriteUInt32LittleEndian(header[76..], 0x41); // DDPF_RGB | DDPF_ALPHAPIXELS
        BinaryPrimitives.WriteUInt32LittleEndian(header[84..], 32); // dwRGBBitCount
        BinaryPrimitives.WriteUInt32LittleEndian(header[88..], 0x00FF0000); // red mask
        BinaryPrimitives.WriteUInt32LittleEndian(header[92..], 0x0000FF00); // green mask
        BinaryPrimitives.WriteUInt32LittleEndian(header[96..], 0x000000FF); // blue mask
        BinaryPrimitives.WriteUInt32LittleEndian(header[100..], 0xFF000000); // alpha mask
        BinaryPrimitives.WriteUInt32LittleEndian(header[104..], cube ? 0x1008u : 0x1000u); // TEXTURE (| COMPLEX)
        BinaryPrimitives.WriteUInt32LittleEndian(header[108..], cube ? 0xFE00u : 0u); // CUBEMAP | all six faces
        for (var face = 0; face < faces; face++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(span[(128 + 4 * face)..], 0xFF804020u + (uint)face);
        }

        return bytes;
    }

    /// <summary>Opaque DDX-shaped bytes (the "3XDO" magic, then filler); nothing in these tests decodes them.</summary>
    private static byte[] Ddx()
    {
        return [0x33, 0x58, 0x44, 0x4F, 0, 0, 0, 1, 0x11, 0x22, 0x33, 0x44];
    }
}
