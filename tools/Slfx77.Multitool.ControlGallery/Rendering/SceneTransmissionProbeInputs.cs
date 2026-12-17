using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Authors real rear geometry and independent literal pixel expectations for thin surface transmission.</summary>
internal static class SceneTransmissionProbeInputs
{
    internal const int Width = 257;
    internal const int Height = 129;

    /// <summary>Uses a fixed orthographic camera, green clear color and no illumination of the front sheet.</summary>
    internal static NativeSceneAppearance Appearance() => new(
        new CameraPose(new Vector3(0, 0, 3), -Vector3.UnitZ, Vector3.UnitY),
        CameraLens.Orthographic(2, 0.1f, 10), new Vector3(0, 0.25f, 0), Vector3.UnitZ, 0, Vector3.Zero);

    /// <summary>Uses independently authored nonzero RGB over a transparent clear for straight-alpha capture checks.</summary>
    internal static NativeSceneAppearance TransparentAppearance() => new(
        new CameraPose(new Vector3(0, 0, 3), -Vector3.UnitZ, Vector3.UnitY),
        CameraLens.Orthographic(2, 0.1f, 10), new Vector3(0.25f, 0.5f, 1), Vector3.UnitZ, 0, Vector3.Zero);

    /// <summary>Authors independent base and transmission UV controls over one shared two-texel image and white rear geometry.</summary>
    /// <param name="baseOffset">Explicit base-map U translation, independent of the other map.</param>
    /// <param name="transmissionOffset">Explicit transmission-map U translation.</param>
    /// <returns>An ordinary static control document whose colors do not depend on property sampling.</returns>
    internal static ModelDocument MappedSheet(float baseOffset, float transmissionOffset)
    {
        var material = new SceneMaterial("independent mapped sheet", Vector4.One,
            new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new(baseOffset, 0), Vector2.One) }, doubleSided: true, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = 1, MetallicFactor = 0, RoughnessFactor = 0, IndexOfRefraction = 1,
            TransmissionTexture = new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new(transmissionOffset, 0), Vector2.One) }
        };
        return Case("animated-map-control", material, white: true,
            map: [255, 255, 255, 255, 0, 255, 255, 255]).Document;
    }

    /// <summary>Authors no visible opaque rear; the out-of-view marker gives clear-only controls the same drawable source shape.</summary>
    internal static ModelDocument Transparent(string id, bool sheet, bool blend = false)
    {
        SceneMaterial[] materials = [Unlit("offscreen-marker", 1, 0, 0), Sheet(1, alpha: blend ? 0.5f : 1, blend: blend)];
        var primitives = new List<ScenePrimitive> { Rectangle("offscreen-marker", 2, 0, 3, 1, 0, 0) };
        if (sheet) primitives.Add(Rectangle("transmission-sheet", 0.125f, 0.125f, 0.875f, 0.875f, 0.5f, 1));
        return new ModelDocument("native-transmission-probe", id, [new SceneDefinition(id, [0])],
            [new SceneNode("original-node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh(id, primitives)], materials);
    }

    /// <summary>Creates opaque rear bands, tinted sheets, independent red-channel maps, mask holes and a nearer occluder.</summary>
    internal static SceneTransmissionProbeCase[] Create() =>
    [
        Case("rear-bands", null, samples: [Pixel(64, 64, 255, 0, 0), Pixel(192, 64, 0, 0, 255)]),
        Case("zero", Sheet(0), samples: [Pixel(64, 64, 0, 0, 0), Pixel(192, 64, 0, 0, 0)]),
        Case("full", Sheet(1), samples: [Pixel(64, 64, 255, 0, 0), Pixel(192, 64, 0, 0, 255)]),
        Case("full-alpha-zero", Sheet(1, alpha: 0), samples: [Pixel(64, 64, 255, 0, 0), Pixel(192, 64, 0, 0, 255)]),
        Case("half", Sheet(0.5f), white: true, samples: [Pixel(96, 64, 188, 188, 188)]),
        Case("half-alpha-low", Sheet(0.5f, alpha: 0.1f), white: true, samples: [Pixel(96, 64, 188, 188, 188)]),
        Case("tint", Sheet(1, tint: new Vector3(0.25f, 1, 0.0625f)), white: true,
            samples: [Pixel(96, 64, 137, 255, 71)]),
        Case("map-red", Sheet(1, transmissionMap: true), white: true, map: [255, 0, 0, 0],
            samples: [Pixel(96, 64, 255, 255, 255)]),
        Case("map-green", Sheet(1, transmissionMap: true), white: true, map: [0, 255, 0, 255],
            samples: [Pixel(96, 64, 0, 0, 0)]),
        Case("map-red-half", Sheet(1, transmissionMap: true), white: true, map: [128, 255, 255, 0],
            samples: [Pixel(96, 64, 188, 188, 188)]),
        Case("metal", Sheet(1, metal: 1), white: true, samples: [Pixel(96, 64, 0, 0, 0)]),
        Case("stripes-rear", null, stripes: true),
        Case("stripes-sharp", Sheet(1, ior: 1.5f), stripes: true),
        Case("stripes-rough", Sheet(1, roughness: 1, ior: 1.5f), stripes: true),
        Case("stripes-ior-one", Sheet(1, roughness: 1), stripes: true),
        Case("mask", Sheet(0.5f, mask: true), white: true,
            map: [255, 255, 255, 0, 255, 255, 255, 255],
            samples: [Pixel(64, 64, 255, 255, 255), Pixel(192, 64, 188, 188, 188)]),
        Case("foreground", Sheet(1), foreground: true,
            samples: [Pixel(128, 64, 0, 255, 0), Pixel(64, 64, 255, 0, 0), Pixel(192, 64, 0, 0, 255)]),
        Overlap()
    ];

    /// <summary>Places clear glass in front of a tinted sheet so its overlap must reveal the original white opaque snapshot.</summary>
    /// <returns>A farther tint remains visible on the left while a nearer full-transmission sheet exposes white on the right.</returns>
    private static SceneTransmissionProbeCase Overlap()
    {
        const string id = "overlap-tint-clear";
        SceneMaterial[] materials =
        [
            Sheet(1, tint: new Vector3(0.25f, 1, 0.0625f)),
            Sheet(1),
            Unlit("original-white-rear", 1, 1, 1)
        ];
        ScenePrimitive[] primitives =
        [
            Rectangle("farther-tint", 0.125f, 0.125f, 0.875f, 0.875f, 0.5f, 0),
            Rectangle("nearer-clear", 0.5f, 0.125f, 0.875f, 0.875f, 0.75f, 1),
            Rectangle("original-white-rear", 0, 0, 1, 1, 0, 2)
        ];
        var document = new ModelDocument("native-transmission-probe", id, [new SceneDefinition(id, [0])],
            [new SceneNode("original-node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh(id, primitives)], materials, sourceIdentity: id);
        return new(id, document, [Pixel(64, 64, 137, 255, 71), Pixel(192, 64, 255, 255, 255)]);
    }

    /// <summary>Authors a lit opaque or masked dielectric without introducing alpha blending.</summary>
    private static SceneMaterial Sheet(float factor, float alpha = 1, Vector3? tint = null, float metal = 0,
        float roughness = 0, float ior = 1, bool transmissionMap = false, bool mask = false, bool blend = false) =>
        new("transmission-sheet", new Vector4(tint ?? Vector3.One, alpha),
            texture: mask ? new SceneTextureBinding(0, 0) : null,
            alphaMode: mask ? SceneAlphaMode.Mask : blend ? SceneAlphaMode.Blend : SceneAlphaMode.Opaque, doubleSided: true, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, TransmissionFactor = factor,
            TransmissionTexture = transmissionMap ? new SceneTextureBinding(0, 0) : null,
            MetallicFactor = metal, RoughnessFactor = roughness, IndexOfRefraction = ior
        };

    /// <summary>Places the sheet before rear draws in source order so passing pixels require the real opaque scene pass.</summary>
    private static SceneTransmissionProbeCase Case(string id, SceneMaterial? sheet, bool white = false,
        bool stripes = false, bool foreground = false, byte[]? map = null, SceneTransmissionProbePixel[]? samples = null)
    {
        var materials = new List<SceneMaterial>();
        var primitives = new List<ScenePrimitive>();
        // <summary>Appends the supplied material and a rectangle referencing its newly assigned material index.</summary>
        void Quad(string name, float left, float top, float right, float bottom, float z, SceneMaterial material)
        {
            var index = materials.Count;
            materials.Add(material);
            primitives.Add(Rectangle(name, left, top, right, bottom, z, index));
        }
        if (foreground) Quad("near-green", 0.4f, 0.35f, 0.6f, 0.65f, 1, Unlit("green", 0, 1, 0));
        if (sheet is not null) Quad("front-sheet", 0.125f, 0.125f, 0.875f, 0.875f, 0.5f, sheet);
        if (stripes)
        {
            // Sixty-four independently authored opaque strips: four physical pixels per stripe at this size.
            for (var index = 0; index < 64; index++)
            {
                var value = index % 2;
                Quad("rear-stripe-" + index, index / 64f, 0, (index + 1) / 64f, 1, 0,
                    Unlit("stripe-" + index, value, value, value));
            }
        }
        else if (white) Quad("rear-white", 0, 0, 1, 1, 0, Unlit("white", 1, 1, 1));
        else
        {
            Quad("rear-red", 0, 0, 0.5f, 1, 0, Unlit("red", 1, 0, 0));
            Quad("rear-blue", 0.5f, 0, 1, 1, 0, Unlit("blue", 0, 0, 1));
        }
        SceneImage[] images = map is null ? [] : [new SceneImage(id + "-map", PngExporter.WritePngToMemory(map.Length / 4, 1, map))];
        var document = new ModelDocument("native-transmission-probe", id, [new SceneDefinition(id, [0])],
            [new SceneNode("original-node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh(id, primitives)], materials,
            images, [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
                SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)], sourceIdentity: id);
        return new(id, document, samples ?? []);
    }

    /// <summary>Uses full-alpha unlit geometry so expected rear colors do not depend on a BRDF implementation.</summary>
    private static SceneMaterial Unlit(string name, float red, float green, float blue) =>
        new(name, new Vector4(red, green, blue, 1), doubleSided: true);

    /// <summary>Converts normalized screen bounds into explicit orthographic world positions with unit-square UVs.</summary>
    private static ScenePrimitive Rectangle(string name, float left, float top, float right, float bottom, float z, int material)
    {
        var aspect = Width / (float)Height;
        // <summary>Converts normalized screen coordinates into the captured orthographic aspect and depth, retaining the supplied UV coordinates.</summary>
        SceneVertex Vertex(float x, float y, float u, float v) =>
            new(new Vector3((2 * x - 1) * aspect, 1 - 2 * y, z), Vector3.UnitZ, Vector4.One, new Vector2(u, v));
        return new ScenePrimitive(name,
            [Vertex(left, bottom, 0, 1), Vertex(right, bottom, 1, 1), Vertex(right, top, 1, 0), Vertex(left, top, 0, 0)],
            [0, 1, 2, 0, 2, 3], material);
    }

    /// <summary>Records a literal opaque sRGB pixel, allowing two RGB bytes for native filtering and quantization.</summary>
    private static SceneTransmissionProbePixel Pixel(int x, int y, byte red, byte green, byte blue) =>
        new(x, y, red, green, blue);
}

/// <summary>One immutable synthetic scene and its independent literal interior pixel expectations.</summary>
internal sealed record SceneTransmissionProbeCase(string Id, ModelDocument Document, SceneTransmissionProbePixel[] Pixels);

/// <summary>One physical top-left-origin screen location and expected opaque sRGB color.</summary>
internal readonly record struct SceneTransmissionProbePixel(int X, int Y, byte Red, byte Green, byte Blue);
