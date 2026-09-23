using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Defines contrasting two-texel inputs and independent byte expectations for each material coordinate slot.</summary>
internal static class ScenePipelineProbeUvInputs
{
    /// <summary>Creates six nearest-sampled cases with different left and right texels and a constant authored tangent basis.</summary>
    /// <returns>One case for each map role; emissive deliberately selects UV2 instead of UV1.</returns>
    /// <remarks>Normal expectations are sRGB-encoded 1/sqrt(3) and 1/sqrt(255²+2).
    /// AO expectations encode 32/255 and 192/255. The PBR cases use the normal-incidence
    /// glTF BRDF: dielectric (1-0.04s)*0.5/pi+0.04s/(4*pi*r^4), metal 0.5/(4*pi*r^4).
    /// These expectations do not read shader output; byte tolerance is applied only to fenced GPU samples.</remarks>
    internal static IReadOnlyList<(string Id, SceneImage Image, Func<int, SceneMaterial> Material,
        SceneRenderParameters Parameters, Vector3 LeftRgb, Vector3 RightRgb, int Set)> Create() =>
    [
        ("uv-base", Image("red-green", [192, 16, 32, 255, 16, 192, 32, 255]),
            set => new("base", Vector4.One, Binding(set)), Parameters(),
            new Vector3(192, 16, 32), new Vector3(16, 192, 32), 1),
        ("uv-normal", Image("normal", [128, 128, 128, 255, 128, 128, 255, 255]),
            set => new("normal", Vector4.One, unlit: false) { NormalTexture = Binding(set) },
            Parameters(light: -Vector3.UnitX), new Vector3(200), new Vector3(13), 1),
        ("uv-occlusion", Image("occlusion", [32, 0, 0, 255, 192, 0, 0, 255]),
            set => new("occlusion", Vector4.One, unlit: false) { OcclusionTexture = Binding(set) },
            Parameters(direct: 0, ambient: 1), new Vector3(99), new Vector3(225), 1),
        ("uv-metallic-roughness", Image("metallic-roughness", [0, 255, 0, 255, 0, 128, 255, 255]),
            set => new("metallic-roughness", new Vector4(0.5f, 0.5f, 0.5f, 1), unlit: false)
            {
                LightingModel = SceneLightingModel.MetallicRoughness,
                MetallicFactor = 1, RoughnessFactor = 1, MetallicRoughnessTexture = Binding(set)
            }, Parameters(), new Vector3(110), new Vector3(207), 1),
        ("uv-specular", Image("specular", [128, 128, 128, 0, 128, 128, 128, 255]),
            set => new("specular", new Vector4(0.5f, 0.5f, 0.5f, 1), unlit: false)
            {
                LightingModel = SceneLightingModel.MetallicRoughness,
                RoughnessFactor = 0.5f, SpecularTexture = Binding(set)
            }, Parameters(), new Vector3(111), new Vector3(125), 1),
        ("uv-emissive", Image("emissive", [32, 32, 32, 255, 192, 192, 192, 255]),
            set => new("emissive", new Vector4(0, 0, 0, 1), unlit: false)
            {
                EmissiveFactor = Vector3.One, EmissiveTexture = Binding(set)
            }, Parameters(direct: 0), new Vector3(32), new Vector3(192), 2)
    ];

    /// <summary>Creates one mixed-role surface whose base and emissive slots must sample different texels.</summary>
    /// <returns>The explicit material, source image, lighting and independently encoded combined radiance.</returns>
    /// <remarks>The expected byte is sRGB(decode(32)+0.25*decode(192)) = 107.</remarks>
    internal static (SceneMaterial Material, SceneImage Image, SceneRenderParameters Parameters, Vector3 Expected) Mixed() =>
        (new SceneMaterial("base-uv0-emissive-uv2", Vector4.One, Binding(0), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, SpecularFactor = 0,
            EmissiveTexture = Binding(2), EmissiveFactor = new Vector3(0.25f)
        }, Image("mixed", [32, 32, 32, 255, 192, 192, 192, 255]),
            Parameters(direct: 0, ambient: 1), new Vector3(107));

    /// <summary>Retains the frozen triangle and authors independent constant UV sets, including an unreferenced UV3.</summary>
    /// <param name="source">The unchanged frozen triangle's positions, normals and colors.</param>
    /// <param name="primaryRight">Whether UV0 selects the right reference texel instead of the left control texel.</param>
    /// <param name="selectedSet">The tested additional set; UV1 stays on the left when UV2 is selected.</param>
    /// <returns>A new rigid primitive with the same source geometry and authored T=+Y, B=-X basis.</returns>
    internal static ScenePrimitive Primitive(ScenePrimitive source, bool primaryRight, int selectedSet)
    {
        var left = new Vector2(0.25f, 0.5f);
        var right = new Vector2(0.75f, 0.5f);
        var tangent = new Vector4(0, 1, 0, 1);
        return new ScenePrimitive("independent-coordinate-sets",
            source.Vertices.Select(vertex => vertex with { TexCoord = primaryRight ? right : left }), [0, 1, 2], 0,
            tangents: new SceneTangents([tangent, tangent, tangent]),
            additionalTextureCoordinates:
            [
                new SceneTextureCoordinates(Enumerable.Repeat(selectedSet == 1 ? right : left, 3)),
                new SceneTextureCoordinates(Enumerable.Repeat(right, 3)),
                new SceneTextureCoordinates([new(0.1f, 0.2f), new(0.3f, 0.4f), new(0.6f, 0.8f)])
            ]);
    }

    /// <summary>Binds the case's one image and nearest/clamp sampler to the explicitly selected coordinate set.</summary>
    /// <param name="set">A zero-based authored set index.</param><returns>The unchanged image/sampler identity plus its UV selection.</returns>
    private static SceneTextureBinding Binding(int set) => new(0, 0) { TextureCoordinateSet = set };

    /// <summary>Encodes exactly two explicit RGBA texels through the existing PNG exporter.</summary>
    /// <param name="name">The independent case label.</param><param name="rgba">Left then right RGBA values.</param>
    /// <returns>The bounded, owned two-by-one image.</returns>
    private static SceneImage Image(string name, byte[] rgba) => new(name, PngExporter.WritePngToMemory(2, 1, rgba));

    /// <summary>Uses fixed orthographic geometry so all interior pixels share the analytic lighting configuration.</summary>
    /// <param name="direct">Direct light intensity.</param><param name="ambient">Uniform ambient intensity.</param>
    /// <param name="light">Surface-to-light direction; null uses the authored +Z normal.</param>
    /// <returns>The existing production parameters without camera motion or time-dependent values.</returns>
    private static SceneRenderParameters Parameters(float direct = 1, float ambient = 0, Vector3? light = null) =>
        new(Matrix4x4.Identity, Vector3.Zero, -Vector3.UnitZ, Vector3.Zero,
            light ?? Vector3.UnitZ, direct, new Vector3(ambient), perspective: false);
}
