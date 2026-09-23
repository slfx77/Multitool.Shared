using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Defines small independent pixel oracles for colored dielectric reflection and map binding.</summary>
/// <remarks>At N=L=V and roughness one half, glTF's GGX term is 4/pi. The diffuse term uses
/// the largest weighted Fresnel component, while metals are independent of dielectric parameters.
/// See <see href="https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_materials_specular">KHR_materials_specular</see>.
/// Expected pixels use authored inputs and scalar double arithmetic, never generated shader values.</remarks>
internal static class ScenePipelineProbeSpecularInputs
{
    /// <summary>Creates factor, sRGB, scalar/alpha, metal, ambient and independent coordinate/sampler cases.</summary>
    /// <param name="source">Existing frozen triangle; positions, colors and normals remain unchanged.</param>
    /// <returns>Fourteen captures with constant interior radiance and bounded one- or two-texel source images.</returns>
    internal static IReadOnlyList<ScenePipelineSpecularCase> Create(ScenePrimitive source)
    {
        var white = Image("white", [255, 255, 255, 255]);
        var alphaZero = Image("color-alpha-zero", [128, 64, 192, 0]);
        var alphaFull = Image("color-alpha-full", [128, 64, 192, 255]);
        var alphaHalf = Image("color-alpha-half", [128, 64, 192, 128]);
        var split = Image("red-green-alpha", [255, 0, 0, 0, 0, 255, 0, 255]);
        var factor = new Vector3(0.5f, 2, 1);
        var sampled = new Vector3((float)(Decode(128) * 0.5), (float)(Decode(64) * 2), (float)Decode(192));
        var primitive = Primitive(source);
        SceneSampler[] samplers = [Sampler(SceneTextureWrap.ClampToEdge, SceneTextureFilter.Nearest)];
        SceneSampler[] independentSamplers =
        [
            samplers[0], Sampler(SceneTextureWrap.Repeat, SceneTextureFilter.Linear),
            Sampler(SceneTextureWrap.ClampToEdge, SceneTextureFilter.Linear)
        ];
        return
        [
            new("material-specular-color-white-default", white, Material(), samplers, Parameters(), primitive,
                Expected(Vector3.One)),
            new("material-specular-color-factor", white, Material(new Vector3(0.25f, 1, 4)), samplers,
                Parameters(), primitive, Expected(new Vector3(0.25f, 1, 4))),
            new("material-specular-color-max-diffuse", white, Material(new Vector3(4, 0, 0)), samplers,
                Parameters(), primitive, Expected(new Vector3(4, 0, 0))),
            new("material-specular-color-clamp-before-strength", white, Material(new Vector3(100, 2, 0.5f), 0.25f),
                samplers, Parameters(), primitive, Expected(new Vector3(100, 2, 0.5f), 0.25)),
            new("material-specular-color-srgb-alpha-zero", alphaZero, Material(factor, 0.75f, colorMap: true),
                samplers, Parameters(), primitive, Expected(sampled, 0.75)),
            new("material-specular-color-srgb-alpha-full", alphaFull, Material(factor, 0.75f, colorMap: true),
                samplers, Parameters(), primitive, Expected(sampled, 0.75)),
            new("material-specular-color-separate-alpha-strength", alphaHalf,
                Material(factor, 0.75f, colorMap: true, strengthMap: true), samplers, Parameters(), primitive,
                Expected(sampled, 0.75 * 128 / 255)),
            new("material-specular-color-strength-zero", alphaFull, Material(factor, 0, colorMap: true),
                samplers, Parameters(), primitive, Expected(sampled, 0)),
            new("material-specular-color-metal-unaffected", alphaHalf,
                Material(factor, 0.25f, metallic: 1, colorMap: true, strengthMap: true), samplers, Parameters(), primitive,
                Expected(sampled, 0.25 * 128 / 255, metallic: 1)),
            new("material-specular-color-ambient", white, Material(new Vector3(4, 0.25f, 0.5f), 0.5f), samplers,
                Parameters(direct: 0, ambient: 1), primitive, Expected(new Vector3(4, 0.25f, 0.5f), 0.5, direct: 0, ambient: 1)),
            new("material-specular-color-metal-no-diffuse-ambient", white, Material(new Vector3(4), metallic: 1), samplers,
                Parameters(direct: 0, ambient: 1), primitive, Vector3.Zero),
            new("material-specular-color-uv0-clamp", split,
                Material(new Vector3(4), 0.5f, colorMap: true, strengthMap: true), independentSamplers,
                Parameters(), primitive, Expected(new Vector3(0, 4, 0), 0.5), 8),
            new("material-specular-color-uv1-repeat-linear", split,
                Material(new Vector3(4), 0.5f, colorMap: true, strengthMap: true, colorSet: 1, colorSampler: 1),
                independentSamplers, Parameters(), primitive, Expected(new Vector3(2, 2, 0), 0.5), 8),
            new("material-specular-color-uv1-clamp-control", split,
                Material(new Vector3(4), 0.5f, colorMap: true, strengthMap: true, colorSet: 1, colorSampler: 2),
                independentSamplers, Parameters(), primitive, Expected(new Vector3(0, 4, 0), 0.5), 8)
        ];
    }

    /// <summary>Authors one lit surface without deriving material interpretation from numeric factors.</summary>
    /// <param name="color">Linear specular color factor; null retains white.</param>
    /// <param name="strength">Independent dielectric strength.</param><param name="metallic">Metal/dielectric mixture.</param>
    /// <param name="colorMap">Whether RGB comes from the sRGB image view.</param>
    /// <param name="strengthMap">Whether strength also samples the independent linear alpha binding.</param>
    /// <param name="colorSet">Coordinate set for the color binding only.</param>
    /// <param name="colorSampler">Sampler index for the color binding only.</param>
    /// <returns>An immutable material; zero-strength AO retains the existing capture's explicit image ownership check.</returns>
    private static SceneMaterial Material(Vector3? color = null, float strength = 1, float metallic = 0,
        bool colorMap = false, bool strengthMap = false, int colorSet = 0, int colorSampler = 0) =>
        new("analytic-specular-color", new Vector4(0.5f, 0.5f, 0.5f, 1), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, RoughnessFactor = 0.5f,
            MetallicFactor = metallic, SpecularFactor = strength, SpecularColorFactor = color ?? Vector3.One,
            SpecularColorTexture = colorMap ? new SceneTextureBinding(0, colorSampler) { TextureCoordinateSet = colorSet } : null,
            SpecularTexture = strengthMap ? new SceneTextureBinding(0, 0) : null,
            OcclusionTexture = new SceneTextureBinding(0, 0), OcclusionStrength = 0
        };

    /// <summary>Retains source geometry while assigning different UV0 and UV1 coordinates.</summary>
    /// <param name="source">Frozen source geometry.</param><returns>UV0 selects green; repeated linear UV1 averages red and green.</returns>
    private static ScenePrimitive Primitive(ScenePrimitive source) =>
        new("specular-independent-bindings", source.Vertices.Select(vertex => vertex with { TexCoord = new Vector2(0.75f, 0.5f) }),
            [0, 1, 2], 0, additionalTextureCoordinates:
            [new SceneTextureCoordinates(Enumerable.Repeat(new Vector2(1.5f, 0.5f), source.Vertices.Count))]);

    /// <summary>Encodes one or two explicitly authored RGBA texels with the existing PNG exporter.</summary>
    /// <param name="name">Stable input label.</param><param name="rgba">Bounded row-major pixels.</param>
    /// <returns>An owned encoded image, with no alpha conversion or color preprocessing.</returns>
    private static SceneImage Image(string name, byte[] rgba) => new(name, PngExporter.WritePngToMemory(rgba.Length / 4, 1, rgba));

    /// <summary>Sets explicit level-zero filtering and wrapping for the selected map role.</summary>
    /// <param name="wrap">Independent U addressing mode.</param><param name="filter">Both minification and magnification filters.</param>
    /// <returns>The authored sampler; V always clamps.</returns>
    private static SceneSampler Sampler(SceneTextureWrap wrap, SceneTextureFilter filter) =>
        new(wrap, SceneTextureWrap.ClampToEdge, filter, filter);

    /// <summary>Uses identity clip coordinates and N=L=V=+Z across the complete triangle.</summary>
    /// <param name="direct">Direct intensity.</param><param name="ambient">Diffuse-only ambient intensity, without an environment map.</param>
    /// <returns>Production orthographic parameters with no animation or camera-dependent interior variation.</returns>
    private static SceneRenderParameters Parameters(float direct = 1, float ambient = 0) =>
        new(Matrix4x4.Identity, Vector3.Zero, -Vector3.UnitZ, Vector3.Zero, Vector3.UnitZ,
            direct, new Vector3(ambient), perspective: false);

    /// <summary>Computes independent normal-incidence radiance from the extension's energy partition and glTF BRDF.</summary>
    /// <param name="color">Linear color after the authored factor and optional sRGB texture.</param>
    /// <param name="strength">Effective factor times independent alpha strength.</param><param name="metallic">Metal fraction.</param>
    /// <param name="direct">Direct intensity.</param><param name="ambient">Explicit diffuse-only ambient control.</param>
    /// <returns>Expected RGB bytes after sRGB encoding; specular color saturates before scalar strength is applied.</returns>
    private static Vector3 Expected(Vector3 color, double strength = 1, double metallic = 0, double direct = 1, double ambient = 0)
    {
        var red = Math.Min(0.04 * color.X, 1) * strength;
        var green = Math.Min(0.04 * color.Y, 1) * strength;
        var blue = Math.Min(0.04 * color.Z, 1) * strength;
        var energy = 1 - Math.Max(red, Math.Max(green, blue));
        var common = (1 - metallic) * energy * 0.5 * (direct / Math.PI + ambient) + metallic * direct * 2 / Math.PI;
        var reflection = (1 - metallic) * direct * 4 / Math.PI;
        return new Vector3(Encode(common + red * reflection), Encode(common + green * reflection), Encode(common + blue * reflection));
    }

    /// <summary>Decodes an authored sRGB byte before any factor or interpolation is applied.</summary>
    /// <param name="value">Encoded RGB component.</param><returns>The corresponding linear component.</returns>
    private static double Decode(byte value)
    {
        var encoded = value / 255.0;
        return encoded <= 0.04045 ? encoded / 12.92 : Math.Pow((encoded + 0.055) / 1.055, 2.4);
    }

    /// <summary>Applies the standard sRGB transfer and nearest-byte quantization to finite output radiance.</summary>
    /// <param name="value">Analytic linear radiance.</param><returns>The clamped output byte.</returns>
    private static int Encode(double value)
    {
        value = Math.Clamp(value, 0, 1);
        var encoded = value <= 0.0031308 ? 12.92 * value : 1.055 * Math.Pow(value, 1 / 2.4) - 0.055;
        return (int)Math.Round(encoded * 255, MidpointRounding.AwayFromZero);
    }
}
