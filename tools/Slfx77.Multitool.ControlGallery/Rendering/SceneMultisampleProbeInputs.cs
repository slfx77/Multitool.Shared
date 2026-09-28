using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Authors literal screen-space coverage and compositing controls independently of the native shaders.</summary>
internal static class SceneMultisampleProbeInputs
{
    internal const uint Size = 64;

    /// <summary>Creates six small scenes with transparent or quarter-gray clears and known linear colors.</summary>
    /// <returns>Documents and their explicit background color and coverage.</returns>
    internal static IEnumerable<(string Id, ModelDocument Document, Vector3 Background, float Alpha)> Create()
    {
        var white = new SceneMaterial("white", Vector4.One, doubleSided: true);
        yield return ("opaque-diagonal", Document("opaque-diagonal", [white], [Triangle(0)]), Vector3.Zero, 0);
        var mask = new SceneMaterial("filtered-mask", Vector4.One, new SceneTextureBinding(0, 0),
            alphaMode: SceneAlphaMode.Mask, alphaCutoff: .5f, doubleSided: true);
        var image = new SceneImage("alpha-ramp", PngExporter.WritePngToMemory(2, 1,
            [255, 255, 255, 0, 255, 255, 255, 255]));
        yield return ("mask-filtered", Document("mask-filtered", [mask], [Quad(0, 0, diagonalUv: true)], [image]), Vector3.Zero, 0);
        var blend = new SceneMaterial("half-white", new Vector4(1, 1, 1, .5f),
            alphaMode: SceneAlphaMode.Blend, doubleSided: true);
        yield return ("blend-transparent", Document("blend-transparent", [blend], [Quad(0, 0)]), Vector3.Zero, 0);
        yield return ("blend-quarter", Document("blend-quarter", [blend], [Quad(0, 0)]), new Vector3(.25f), 1);
        var additive = new SceneMaterial("half-gray-add", new Vector4(.5f, .5f, .5f, .5f),
            alphaMode: SceneAlphaMode.Additive, doubleSided: true);
        yield return ("additive-quarter", Document("additive-quarter", [additive], [Quad(0, 0)]), new Vector3(.25f), 1);
        var glass = new SceneMaterial("clear-glass", Vector4.One, doubleSided: true, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, MetallicFactor = 0, RoughnessFactor = 0,
            TransmissionFactor = 1, IndexOfRefraction = 1
        };
        // Glass precedes the rear triangle in source order; correct results require the actual opaque snapshot pass.
        yield return ("transmission-diagonal", Document("transmission-diagonal", [glass, white],
            [Quad(0, .5f), Triangle(1)]), Vector3.Zero, 0);
    }

    /// <summary>Uses a fixed orthographic view and zero lighting so unlit colors and IOR-one transmission have literal oracles.</summary>
    /// <param name="background">Linear clear RGB before its separately supplied alpha.</param>
    /// <returns>The production appearance used for actual live and offscreen frames.</returns>
    internal static NativeSceneAppearance Appearance(Vector3 background) => new(
        new CameraPose(new Vector3(0, 0, 3), -Vector3.UnitZ, Vector3.UnitY),
        CameraLens.Orthographic(2, .1f, 10), background, Vector3.UnitZ, 0, Vector3.Zero);

    /// <summary>Places the hypotenuse through pixel centers with x+y=63 at a 64-pixel square target.</summary>
    /// <param name="material">The original material index.</param>
    /// <returns>One white-coverage triangle whose interior is x+y less than 64 in pixel-edge coordinates.</returns>
    private static ScenePrimitive Triangle(int material) => new("diagonal",
        [Vertex(0, 0, 0, Vector2.Zero), Vertex(0, 1, 0, Vector2.Zero), Vertex(1, 0, 0, Vector2.Zero)],
        [0, 1, 2], material);

    /// <summary>Authors a complete screen rectangle with ordinary or diagonal ramp coordinates.</summary>
    /// <param name="material">The original material index.</param><param name="z">Depth toward the fixed camera.</param>
    /// <param name="diagonalUv">Maps u=(screen-x+screen-y)/2, putting the filtered alpha cutoff on the same diagonal.</param>
    /// <returns>The original indexed quad, without generating tessellation or sample locations.</returns>
    private static ScenePrimitive Quad(int material, float z, bool diagonalUv = false) => new("quad",
        [Vertex(0, 1, z, new(diagonalUv ? .5f : 0, 1)), Vertex(1, 1, z, new(1, 1)),
         Vertex(1, 0, z, new(diagonalUv ? .5f : 1, 0)), Vertex(0, 0, z, Vector2.Zero)], [0, 1, 2, 0, 2, 3], material);

    /// <summary>Converts normalized top-left-origin screen coordinates into the literal orthographic source plane.</summary>
    /// <param name="x">Horizontal screen fraction.</param><param name="y">Vertical screen fraction.</param>
    /// <param name="z">Source depth.</param><param name="uv">Authored texture coordinate.</param>
    /// <returns>An unmodified white vertex with a camera-facing unit normal.</returns>
    private static SceneVertex Vertex(float x, float y, float z, Vector2 uv)
        => new(new Vector3(2 * x - 1, 1 - 2 * y, z), Vector3.UnitZ, Vector4.One, uv);

    /// <summary>Packages source primitives without deriving expected coverage from the production renderer.</summary>
    /// <param name="id">Stable case identity.</param><param name="materials">Original material order.</param>
    /// <param name="primitives">Original draw order.</param><param name="images">Optional two-texel alpha source.</param>
    /// <returns>An owned normalized scene with explicit linear filtering and edge clamp.</returns>
    private static ModelDocument Document(string id, SceneMaterial[] materials, ScenePrimitive[] primitives, SceneImage[]? images = null)
        => new("multisample-probe", id, [new SceneDefinition(id, [0])],
            [new SceneNode("source", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh(id, primitives)],
            materials, images, [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.Linear, SceneTextureFilter.Linear)], sourceIdentity: id);
}
