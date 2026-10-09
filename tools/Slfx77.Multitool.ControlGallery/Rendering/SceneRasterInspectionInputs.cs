using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Small analytic scenes that distinguish raster coverage from geometric triangle intersection.</summary>
internal static class SceneRasterInspectionInputs
{
    private static readonly Vector2 Center = new(0.5f, 0.53f);

    /// <summary>Builds twenty-one bounded GPU cases without external fixtures or a second alpha implementation.</summary>
    /// <returns>Literal visibility, identity and source-plane expectations for the native inspection shader.</returns>
    internal static SceneRasterInspectionCase[] Create()
    {
        var split = Image("transparent-left-opaque-right", 2, 1, [0, 255]);
        var opaque = Image("opaque", 1, 1, [255]);
        var transparent = Image("transparent", 1, 1, [0]);
        var nearest = Sampler(SceneTextureFilter.Nearest);
        var mask = Material(SceneAlphaMode.Mask);
        var blend = Material(SceneAlphaMode.Blend);
        var front = Triangle("front", 0, 1, new Vector2(0.75f, 0.5f));
        var both = Combine(Triangle("cutout", 0, 1, null), Triangle("behind", -0.5f, 1, new Vector2(0.75f, 0.5f)));
        var authoredMip = new SceneImage("opaque-base-transparent-authored-tail",
            Image("base", 2, 2, [255, 255, 255, 255]).CopyContent(),
            mipLevels: [new SceneImageMipLevel(1, 1, transparent.CopyContent())]);
        var transformed = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(0.5f, 0), Vector2.One) { TextureCoordinateOverride = 1 }
        };
        var transformedPrimitive = Triangle("override", 0, 1, new Vector2(0.125f, 0.5f),
            additional: [new SceneTextureCoordinates(Enumerable.Repeat(new Vector2(0.75f, 0.5f), 3))]);
        return
        [
            new("masked-same-node-depth", Single("masked-same-node-depth", both, mask, split, nearest),
            [new("hole", new Vector2(0.45f, 0.53f), [1], [2], [-0.5f]),
             new("solid", new Vector2(0.60f, 0.53f), [1], [1], [0])]),
            new("opaque-ignores-all-alpha", Single("opaque-ignores-all-alpha",
                Triangle("zero-vertex-alpha", 0, 0, new Vector2(0.5f)), Material(SceneAlphaMode.Opaque, 0), transparent, nearest),
                [Query("covered", [1], [1], [0])]),
            new("blend-factor-zero", Single("blend-factor-zero", front, Material(SceneAlphaMode.Blend, 0), opaque, nearest),
                [Query("transparent", [0], [0], [0])]),
            new("blend-vertex-zero", Single("blend-vertex-zero", Triangle("zero-vertex-alpha", 0, 0, new Vector2(0.5f)),
                blend, opaque, nearest), [Query("transparent", [0], [0], [0])]),
            new("blend-texture-zero", Single("blend-texture-zero", front, blend, transparent, nearest),
                [Query("transparent", [0], [0], [0])]),
            new("transparent-node-next-visible", Pair("transparent-node-next-visible", blend, transparent, opaque, nearest),
                [Query("next-node", [0, 2], [0, 1], [0, -0.5f])]),
            new("opaque-node-cycling", Pair("opaque-node-cycling", Material(SceneAlphaMode.Opaque), opaque, opaque, nearest),
                [Query("both-nodes", [1, 2], [1, 1], [0, -0.5f])], Cycle: true),
            new("transform-override-repeat", Single("transform-override-repeat", transformedPrimitive,
                new SceneMaterial("transformed-mask", Vector4.One, transformed, SceneAlphaMode.Mask), split,
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge,
                    SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)), [Query("wrapped-hole", [0], [0], [0])]),
            new("linear-alpha-cutoff", Single("linear-alpha-cutoff", Triangle("filter-midpoint", 0, 1, new Vector2(0.5f)),
                Material(SceneAlphaMode.Mask, cutoff: 0.6f), split, Sampler(SceneTextureFilter.Linear)),
                [Query("half-alpha-below-cutoff", [0], [0], [0])]),
            new("authored-mip-alpha", Single("authored-mip-alpha", Triangle("minified", 0, 1, null, uvScale: 1024),
                mask, authoredMip, new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat,
                    SceneTextureFilter.NearestMipmapNearest, SceneTextureFilter.Nearest)),
                [Query("authored-transparent-tail", [0], [0], [0])]),
            new("sidedness-reflected", Sidedness(opaque, nearest),
                [Query("material-culling", [1, 2, 0], [1, 1, 0], [0, 0, 0]),
                 Query("posed-front", [1, 0, 0], [1, 0, 0], [0, 0, 0], InspectionTriangleFaces.Front),
                 Query("posed-back", [0, 2, 0], [0, 1, 0], [0, 0, 0], InspectionTriangleFaces.Back)]),
            new("wireframe", Single("wireframe", front, Material(SceneAlphaMode.Opaque), opaque, nearest),
                [Query("interior-miss", [0], [0], [0]),
                 new("bottom-edge", new Vector2(0.5f, 0.95f), [1], [1], [0])], Wireframe: true),
            new("facing-joint-skin", FacingSkin(opaque, nearest),
                [new("faced-skin-off-center", new Vector2(0.60f, 0.53f), [1], [1], [0])]),
            new("typed-camera-plane", TypedFacing("typed-camera-plane", opaque, nearest),
                [new("faced-off-center", new Vector2(0.60f, 0.53f), [1], [1], [0]),
                 new("faced-front", new Vector2(0.60f, 0.53f), [1], [1], [0], InspectionTriangleFaces.Front),
                 new("faced-back", new Vector2(0.60f, 0.53f), [0], [0], [0], InspectionTriangleFaces.Back)]),
            new("typed-reflected-authored-front", TypedFacing("typed-reflected-authored-front", opaque, nearest,
                SceneReflectedFaceRule.AuthoredFront),
                [Query("material-culling", [1, 0], [1, 0], [0, 0]),
                 Query("posed-front", [0, 0], [0, 0], [0, 0], InspectionTriangleFaces.Front),
                 Query("posed-back", [1, 0], [1, 0], [0, 0], InspectionTriangleFaces.Back)]),
            new("typed-reflected-drawn-winding", TypedFacing("typed-reflected-drawn-winding", opaque, nearest,
                SceneReflectedFaceRule.DrawnWinding),
                [Query("material-culling", [0, 2], [0, 1], [0, 0]),
                 Query("posed-front", [0, 2], [0, 1], [0, 0], InspectionTriangleFaces.Front),
                 Query("posed-back", [0, 0], [0, 0], [0, 0], InspectionTriangleFaces.Back)]),
            TwoSidedSkinCase("two-sided-skin-unlit", opaque, nearest, unlit: true, normalMapped: false),
            TwoSidedSkinCase("two-sided-skin-lambert", opaque, nearest, unlit: false, normalMapped: false),
            TwoSidedSkinCase("two-sided-skin-normal-map", opaque, nearest, unlit: false, normalMapped: true),
            RestVisibilityCase("rest-hidden-mesh", opaque, nearest, hiddenParent: false),
            RestVisibilityCase("rest-hidden-parent", opaque, nearest, hiddenParent: true)
        ];
    }

    /// <summary>Separates a static hidden placement from a visible sibling without animation or camera effects.</summary>
    /// <param name="id">Stable source and evidence identity.</param><param name="image">Opaque white source image.</param>
    /// <param name="sampler">Nearest filtering for the shared surface.</param>
    /// <param name="hiddenParent">Hides a meshless ancestor instead of the mesh node itself.</param>
    /// <returns>Two original mesh instances with literal left-miss and right-hit expectations.</returns>
    private static SceneRasterInspectionCase RestVisibilityCase(string id, SceneImage image, SceneSampler sampler,
        bool hiddenParent)
    {
        var scale = Matrix4x4.CreateScale(0.5f);
        var left = scale * Matrix4x4.CreateTranslation(-1, 0, 0);
        var right = scale * Matrix4x4.CreateTranslation(1, 0, 0);
        SceneNode[] nodes = hiddenParent
            ? [new SceneNode("hidden parent", left, [1]) { Visible = false },
                new SceneNode("visible child", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("visible sibling", right, meshIndex: 0)]
            : [new SceneNode("hidden mesh", left, meshIndex: 0) { Visible = false },
                new SceneNode("visible sibling", right, meshIndex: 0)];
        var document = new ModelDocument("native-raster-inspection-probe", id,
            [new SceneDefinition("rest visibility", [0, nodes.Length - 1])], nodes,
            [new SceneMesh("shared triangle", [Triangle("original triangle", 0, 1, new Vector2(0.5f))])],
            [Material(SceneAlphaMode.Opaque)], [image], [sampler], sourceIdentity: id);
        return new SceneRasterInspectionCase(id, document,
            [new("hidden-left", new Vector2(0.25f, 0.53f), [0], [0], [0]),
                new("visible-right", new Vector2(0.75f, 0.53f), [2], [1], [0])]);
    }

    /// <summary>Creates the same explicit world camera for GPU queries and mounted source replacement.</summary>
    /// <param name="wireframe">Whether edges replace filled geometry.</param>
    /// <returns>An orthographic camera with known source Z planes and no inferred game axes.</returns>
    internal static NativeSceneAppearance Appearance(bool wireframe = false) => new(
        new CameraPose(new Vector3(0, 0, 2), -Vector3.UnitZ, Vector3.UnitY),
        CameraLens.Orthographic(2, 0.25f, 8), Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero, wireframe);

    /// <summary>Authors one query at a shared interior pixel, retaining original identity expectations.</summary>
    /// <param name="id">Query suffix.</param><param name="instances">Original instance-plus-one values.</param>
    /// <param name="triangles">Original triangle-plus-one values.</param><param name="z">Known world-plane depths.</param>
    /// <param name="faces">Explicit posed face policy.</param><returns>The complete query.</returns>
    private static SceneRasterInspectionQuery Query(string id, uint[] instances, uint[] triangles, float[] z,
        InspectionTriangleFaces faces = InspectionTriangleFaces.Both) => new(id, Center, instances, triangles, z, faces);

    /// <summary>Creates an explicit white surface, changing only the requested alpha factor and interpretation.</summary>
    /// <param name="mode">Authored alpha mode.</param><param name="alpha">Linear factor alpha.</param>
    /// <param name="cutoff">Mask comparison threshold.</param><returns>A single-sided unlit textured material.</returns>
    private static SceneMaterial Material(SceneAlphaMode mode, float alpha = 1, float cutoff = 0.5f) =>
        new("alpha-surface", new Vector4(1, 1, 1, alpha), new SceneTextureBinding(0, 0), mode, cutoff);

    /// <summary>Creates a clamp sampler with matching explicit magnification and minification filters.</summary>
    /// <param name="filter">Nearest or linear filter.</param><returns>The immutable sampler.</returns>
    private static SceneSampler Sampler(SceneTextureFilter filter) =>
        new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge, filter, filter);

    /// <summary>Encodes independently specified alpha bytes with constant white RGB.</summary>
    /// <param name="id">Image label.</param><param name="width">Pixel width.</param><param name="height">Pixel height.</param>
    /// <param name="alpha">Exactly one alpha value per row-major texel.</param><returns>An owned lossless PNG image.</returns>
    private static SceneImage Image(string id, int width, int height, byte[] alpha)
    {
        if (alpha.Length != width * height) throw new ArgumentException("Alpha dimensions differ.", nameof(alpha));
        var rgba = new byte[alpha.Length * 4];
        for (var index = 0; index < alpha.Length; index++)
        {
            rgba[index * 4] = rgba[index * 4 + 1] = rgba[index * 4 + 2] = 255;
            rgba[index * 4 + 3] = alpha[index];
        }
        return new SceneImage(id, PngExporter.WritePngToMemory(width, height, rgba));
    }

    /// <summary>Authors one front-facing triangle with constant or spatially varying UVs and exact vertex alpha.</summary>
    /// <param name="id">Original primitive label.</param><param name="z">Known world-plane depth.</param>
    /// <param name="alpha">Vertex alpha.</param><param name="constantUv">Constant UV, or null for a left-to-right ramp.</param>
    /// <param name="uvScale">Multiplier for the ramp's texture derivatives.</param><param name="reverse">Reverses winding only.</param>
    /// <param name="additional">Optional independent coordinate sets.</param><returns>Three original vertices and one original triangle.</returns>
    private static ScenePrimitive Triangle(string id, float z, float alpha, Vector2? constantUv,
        float uvScale = 1, bool reverse = false, IEnumerable<SceneTextureCoordinates>? additional = null)
    {
        Vector3[] positions = [new(-0.9f, -0.9f, z), new(0.9f, -0.9f, z), new(0, 0.9f, z)];
        Vector2[] ramp = [new(0, 0.5f), new(1, 0.5f), new(0.5f, 0.5f)];
        return new ScenePrimitive(id, positions.Select((position, index) => new SceneVertex(position, Vector3.UnitZ,
            new Vector4(1, 1, 1, alpha), constantUv ?? ramp[index] * uvScale)), reverse ? [0, 2, 1] : [0, 1, 2], 0,
            additionalTextureCoordinates: additional);
    }

    /// <summary>Places both original triangles inside one primitive and original node, preserving their order.</summary>
    /// <param name="front">Triangle zero, whose cutout must reveal triangle one.</param>
    /// <param name="behind">Triangle one with opaque constant coordinates.</param><returns>One six-vertex primitive.</returns>
    private static ScenePrimitive Combine(ScenePrimitive front, ScenePrimitive behind) =>
        new("two-depths-same-node", front.Vertices.Concat(behind.Vertices), [0, 1, 2, 3, 4, 5], 0);

    /// <summary>Builds a complete one-node scene without filesystem or application dependencies.</summary>
    /// <param name="id">Stable source identity.</param><param name="primitive">Original geometry.</param>
    /// <param name="material">Explicit alpha input.</param><param name="image">Encoded image.</param>
    /// <param name="sampler">Texture sampling policy.</param><returns>The immutable normalized source.</returns>
    private static ModelDocument Single(string id, ScenePrimitive primitive, SceneMaterial material, SceneImage image,
        SceneSampler sampler) => new("native-raster-inspection-probe", id, [new SceneDefinition("one", [0])],
        [new SceneNode("surface", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("triangle", [primitive])],
        [material], [image], [sampler], sourceIdentity: id);

    /// <summary>Creates overlapping independent placements with separate material/image occurrences.</summary>
    /// <param name="id">Stable source identity.</param><param name="material">Shared alpha mode and factors.</param>
    /// <param name="frontImage">Front alpha input.</param><param name="backImage">Back alpha input.</param>
    /// <param name="sampler">Explicit sampler.</param><returns>Two original nodes independently rasterized for cycling.</returns>
    private static ModelDocument Pair(string id, SceneMaterial material, SceneImage frontImage, SceneImage backImage,
        SceneSampler sampler)
    {
        var front = Triangle("front", 0, 1, new Vector2(0.5f));
        var behind = Triangle("behind", -0.5f, 1, new Vector2(0.5f));
        var back = new ScenePrimitive(behind.Name, behind.Vertices, behind.Indices, 1);
        return new ModelDocument("native-raster-inspection-probe", id, [new SceneDefinition("pair", [0, 1])],
            [new SceneNode("front", Matrix4x4.Identity, meshIndex: 0), new SceneNode("behind", Matrix4x4.Identity, meshIndex: 1)],
            [new SceneMesh("front", [front]), new SceneMesh("behind", [back])],
            [material, new SceneMaterial("back", material.BaseColor, new SceneTextureBinding(1, 0), material.AlphaMode)],
            [frontImage, backImage], [sampler], sourceIdentity: id);
    }

    /// <summary>Separates material culling, reflected rigid placement and posed-world face selection.</summary>
    /// <param name="image">Opaque image.</param><param name="sampler">Explicit sampler.</param>
    /// <returns>Ordinary, reflected and reversed-winding original nodes in stable order.</returns>
    private static ModelDocument Sidedness(SceneImage image, SceneSampler sampler) =>
        new("native-raster-inspection-probe", "sidedness-reflected", [new SceneDefinition("three", [0, 1, 2])],
            [new SceneNode("front", Matrix4x4.Identity, meshIndex: 0),
             new SceneNode("reflected", Matrix4x4.CreateScale(-1, 1, 1), meshIndex: 0),
             new SceneNode("back-culled", Matrix4x4.Identity, meshIndex: 1)],
            [new SceneMesh("front", [Triangle("front", 0, 1, new Vector2(0.5f))]),
             new SceneMesh("back", [Triangle("back", 0, 1, new Vector2(0.5f), reverse: true)])],
            [Material(SceneAlphaMode.Opaque)], [image], [sampler], sourceIdentity: "sidedness-reflected");

    /// <summary>Blends a faced joint and an ordinary joint so a rigid post-skin correction cannot reproduce the result.</summary>
    /// <param name="image">Opaque image.</param><param name="sampler">Explicit sampler.</param>
    /// <returns>A lit triangle that opens from a narrow slanted pose into the exact XY plane.</returns>
    private static ModelDocument FacingSkin(SceneImage image, SceneSampler sampler)
    {
        var source = Triangle("joint-facing", 0, 1, new Vector2(0.5f));
        var primitive = new ScenePrimitive(source.Name, source.Vertices, source.Indices, 0,
            skinInfluences: new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1], [0.75f, 0.25f, 0.75f, 0.25f, 0.75f, 0.25f]));
        var edgeOn = new Matrix4x4(0, 0, -1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1);
        var facing = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null);
        return new ModelDocument("native-raster-inspection-probe", "facing-joint-skin", [new SceneDefinition("skin", [0, 3])],
            [new SceneNode("skin", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
             new SceneNode("facing joint", edgeOn) { Billboard = facing }, new SceneNode("ordinary joint", Matrix4x4.Identity),
             new SceneNode("skeleton", Matrix4x4.Identity, [1, 2])],
            [new SceneMesh("skin", [primitive])], [new SceneMaterial("lit skin", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)], [image], [sampler],
            skins: [new SceneSkin("palette", [1, 2], [Matrix4x4.Identity, Matrix4x4.Identity])]);
    }

    /// <summary>Authors a reflected skin whose geometric winding reverses while its authored normal remains +Z.</summary>
    /// <param name="id">Stable source and evidence identity.</param><param name="image">Opaque white base color.</param>
    /// <param name="sampler">Nearest filtering for both color and optional normal data.</param>
    /// <param name="unlit">Whether lighting is bypassed.</param><param name="normalMapped">Whether equal positive tangent-space XYZ perturbs the normal.</param>
    /// <returns>A two-sided source with literal back-facing inspection expectations from the initial +Z camera.</returns>
    private static SceneRasterInspectionCase TwoSidedSkinCase(string id, SceneImage image, SceneSampler sampler,
        bool unlit, bool normalMapped)
    {
        var triangle = Triangle("authored-front", 0, 1, new Vector2(0.5f));
        var tangent = new Vector4(1, 0, 0, 1);
        var primitive = new ScenePrimitive(triangle.Name, triangle.Vertices, triangle.Indices, 0,
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]),
            tangents: normalMapped ? new SceneTangents([tangent, tangent, tangent]) : null);
        var material = new SceneMaterial("two-sided", Vector4.One, new SceneTextureBinding(0, 0),
            doubleSided: true, unlit: unlit)
        {
            NormalTexture = normalMapped ? new SceneTextureBinding(1, 0) : null
        };
        var images = new List<SceneImage> { image };
        if (normalMapped)
            images.Add(new SceneImage("equal-positive-normal", PngExporter.WritePngToMemory(1, 1, [128, 128, 128, 255])));
        var document = new ModelDocument("native-raster-inspection-probe", id, [new SceneDefinition("skin", [0, 1])],
            [new SceneNode("skin", Matrix4x4.CreateTranslation(7, 3, 2), meshIndex: 0, skinIndex: 0),
             new SceneNode("reflected joint", Matrix4x4.CreateScale(-1, 1, 1))],
            [new SceneMesh("skin", [primitive])], [material], images, [sampler], sourceIdentity: id,
            skins: [new SceneSkin("palette", [1], [Matrix4x4.Identity])])
        {
            ReflectedFaces = new SceneReflectedFaces(SceneReflectedFaceRule.AuthoredFront, SceneValueProvenance.Authored,
                "Synthetic single-sided reflection declaration; double-sided visibility has no culled side.")
        };
        return new SceneRasterInspectionCase(id, document,
            [Query("both-sides-visible", [1], [1], [0]),
             Query("geometric-front-miss", [0], [0], [0], InspectionTriangleFaces.Front),
             Query("geometric-back-hit", [1], [1], [0], InspectionTriangleFaces.Back)]);
    }

    /// <summary>Starts an exact edge-on card, then declares camera-plane facing and optional source-specific reflection culling.</summary>
    /// <param name="id">Stable fixture and source identity.</param><param name="image">Opaque white source image.</param>
    /// <param name="sampler">Explicit texture sampler.</param>
    /// <param name="reflectedFaces">An optional culling rule; when supplied, both source windings receive a local X reflection.</param>
    /// <returns>One faced triangle, or two independently culled reflected placements at the literal world plane Z=0.</returns>
    private static ModelDocument TypedFacing(string id, SceneImage image, SceneSampler sampler,
        SceneReflectedFaceRule? reflectedFaces = null)
    {
        // Exact quarter turn about Y: the original triangle lies in X=0 and cannot cover the off-center query.
        // Camera-plane facing restores its XY plane. A local X reflection then reverses its drawn winding.
        var edgeOn = new Matrix4x4(0, 0, -1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1);
        var billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null,
            reflection: reflectedFaces is null ? null : Vector3.UnitX,
            facingProvenance: SceneValueProvenance.Authored, facingEvidence: "Synthetic camera-plane card and optional local X reflection.",
            scheduleProvenance: SceneValueProvenance.Authored, scheduleEvidence: "Apply facing after the exact static quarter turn.");
        var nodes = new List<SceneNode> { new("front", edgeOn, meshIndex: 0) { Billboard = billboard } };
        var meshes = new List<SceneMesh> { new("front", [Triangle("front", 0, 1, new Vector2(0.5f))]) };
        if (reflectedFaces is not null)
        {
            nodes.Add(new SceneNode("reversed", edgeOn, meshIndex: 1) { Billboard = billboard });
            meshes.Add(new SceneMesh("reversed", [Triangle("reversed", 0, 1, new Vector2(0.5f), reverse: true)]));
        }
        return new ModelDocument("native-raster-inspection-probe", id,
            [new SceneDefinition("typed-facing", Enumerable.Range(0, nodes.Count))], nodes, meshes,
            [Material(SceneAlphaMode.Opaque)], [image], [sampler], sourceIdentity: id)
        {
            ReflectedFaces = reflectedFaces is { } rule
                ? new SceneReflectedFaces(rule, SceneValueProvenance.Authored, "Synthetic explicit front-face convention.") : null
        };
    }
}
