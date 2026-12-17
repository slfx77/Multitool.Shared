using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Defines constant orthographic PBR cases with independent closed-form expected surface radiance.</summary>
/// <remarks>At N=L=V the glTF Appendix B GGX/Smith BRDF reduces to a weighted dielectric/metal mixture
/// with microfacet term 1/(4*pi*roughness^4). Expectations use double arithmetic and the standard sRGB
/// transfer function from the <see href="https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html">glTF 2.0 specification</see>.
/// Input images are the existing frozen gray128, product and alpha128 pixels.</remarks>
internal static class ScenePipelineProbePbrInputs
{
    /// <summary>Creates explicit materials and expected RGB bytes without reading shader or rendered output values.</summary>
    /// <returns>Thirteen independent material cases, each using one existing one-pixel source image.</returns>
    internal static IReadOnlyList<(string Id, SceneMaterial Material, string Image,
        SceneRenderParameters Parameters, Vector3 ExpectedRgb)> Create() =>
    [
        ("material-pbr-diffuse-specular-zero", Material(specular: 0), "gray128", Parameters(),
            Gray(0.5 / Math.PI)),
        ("material-pbr-dielectric", Material(), "gray128", Parameters(), Gray(Aligned(0.5, 0, 0.5, 1))),
        ("material-pbr-metal", Material(metallic: 1), "gray128", Parameters(), Gray(Aligned(0.5, 1, 0.5, 1))),
        ("material-pbr-specular-quarter", Material(specular: 0.25f), "gray128", Parameters(),
            Gray(Aligned(0.5, 0, 0.5, 0.25))),
        ("material-pbr-packed-linear-gb", Material(metallic: 0.8f, roughness: 1,
            metallicRoughness: new SceneTextureBinding(0, 1)), "product", Parameters(intensity: 0.025f),
            Gray(Aligned(0.5, 0.8 * 192 / 255, 64.0 / 255, 1) * 0.025)),
        ("material-pbr-specular-alpha", Material(specularMap: new SceneTextureBinding(0, 2)), "alpha128",
            Parameters(), Gray(Aligned(0.5, 0, 0.5, 128.0 / 255))),
        ("material-pbr-metal-specular-alpha", Material(metallic: 1, specularMap: new SceneTextureBinding(0, 2)),
            "alpha128", Parameters(), Gray(Aligned(0.5, 1, 0.5, 128.0 / 255))),
        ("material-pbr-emissive-linear", Material(color: 0, emission: new Vector3(0.2f, 0.4f, 0.6f)), "gray128",
            Parameters(intensity: 0), Rgb(0.2, 0.4, 0.6)),
        ("material-pbr-emissive-srgb", Material(color: 0, emission: new Vector3(0.5f, 0.25f, 0.75f),
            emissiveMap: new SceneTextureBinding(0, 1)), "product", Parameters(intensity: 0),
            Rgb(Decode(128) * 0.5, Decode(64) * 0.25, Decode(192) * 0.75)),
        ("material-pbr-emissive-light-ao-independent", Material(color: 0, specular: 0,
            emission: new Vector3(0.2f, 0.4f, 0.6f), occlusionStrength: 1), "gray128",
            Parameters(intensity: 3, ambient: 1), Rgb(0.2, 0.4, 0.6)),
        ("material-pbr-zero-roughness-highlight", Material(roughness: 0), "gray128", Parameters(), new Vector3(255)),
        ("material-pbr-grazing-light", Material(), "gray128", Parameters(light: Vector3.UnitX), Vector3.Zero),
        ("material-pbr-away-view", Material(), "gray128", Parameters(forward: Vector3.UnitZ), Vector3.Zero)
    ];

    /// <summary>Creates one lit PBR surface; the zero-strength AO binding keeps the existing single-image ownership check active.</summary>
    /// <param name="color">Linear gray base factor.</param><param name="metallic">Metallic multiplier.</param>
    /// <param name="roughness">Perceptual roughness multiplier.</param><param name="specular">Dielectric specular strength.</param>
    /// <param name="metallicRoughness">Optional packed linear G/B binding.</param><param name="specularMap">Optional alpha-strength binding.</param>
    /// <param name="emission">Linear RGB emission multiplier.</param><param name="emissiveMap">Optional sRGB emissive binding.</param>
    /// <param name="occlusionStrength">Explicit AO strength; defaults to no effect.</param>
    /// <returns>An immutable material whose image indices refer to the case's single frozen image.</returns>
    private static SceneMaterial Material(float color = 0.5f, float metallic = 0, float roughness = 0.5f,
        float specular = 1, SceneTextureBinding? metallicRoughness = null, SceneTextureBinding? specularMap = null,
        Vector3 emission = default, SceneTextureBinding? emissiveMap = null, float occlusionStrength = 0) =>
        new("analytic-pbr", new Vector4(color, color, color, 1), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            MetallicFactor = metallic, RoughnessFactor = roughness, SpecularFactor = specular,
            MetallicRoughnessTexture = metallicRoughness, SpecularTexture = specularMap,
            EmissiveFactor = emission, EmissiveTexture = emissiveMap,
            OcclusionTexture = new SceneTextureBinding(0, 0), OcclusionStrength = occlusionStrength
        };

    /// <summary>Uses identity clip coordinates and a constant orthographic view direction across the complete triangle.</summary>
    /// <param name="intensity">Direct light intensity.</param><param name="ambient">Uniform ambient irradiance.</param>
    /// <param name="light">Surface-to-light direction, defaulting to +Z.</param>
    /// <param name="forward">Camera forward direction, defaulting to -Z so the view direction is +Z.</param>
    /// <returns>The production parameter object with explicit orthographic shading.</returns>
    private static SceneRenderParameters Parameters(float intensity = 1, float ambient = 0,
        Vector3? light = null, Vector3? forward = null) =>
        new(Matrix4x4.Identity, Vector3.Zero, forward ?? -Vector3.UnitZ, Vector3.Zero,
            light ?? Vector3.UnitZ, intensity, new Vector3(ambient), perspective: false);

    /// <summary>Evaluates the normal-incidence dielectric/metal BRDF mixture from glTF's Appendix B.</summary>
    /// <param name="color">One linear base-color component.</param><param name="metallic">The effective metallic value.</param>
    /// <param name="roughness">The positive effective perceptual roughness.</param><param name="specular">Effective dielectric specular strength.</param>
    /// <returns>One linear component under unit-intensity frontal light, before transfer encoding.</returns>
    private static double Aligned(double color, double metallic, double roughness, double specular)
    {
        var microfacet = 1 / (4 * Math.PI * Math.Pow(roughness, 4));
        var reflectance = 0.04 * specular;
        var dielectric = (1 - reflectance) * color / Math.PI + reflectance * microfacet;
        return (1 - metallic) * dielectric + metallic * color * microfacet;
    }

    /// <summary>Encodes equal linear components into expected RGB byte values.</summary>
    /// <param name="linear">Finite linear gray radiance.</param><returns>The expected gray byte in all three components.</returns>
    private static Vector3 Gray(double linear) => new(Encode(linear));

    /// <summary>Encodes independently specified linear components without changing their channel order.</summary>
    /// <param name="red">Linear red radiance.</param><param name="green">Linear green radiance.</param><param name="blue">Linear blue radiance.</param>
    /// <returns>Expected red, green and blue byte values.</returns>
    private static Vector3 Rgb(double red, double green, double blue) => new(Encode(red), Encode(green), Encode(blue));

    /// <summary>Applies standard sRGB encoding and nearest-byte quantization to clamped finite linear radiance.</summary>
    /// <param name="linear">A finite linear component; the normalized target clamps values above one.</param>
    /// <returns>The expected byte in the range 0 through 255.</returns>
    private static int Encode(double linear)
    {
        if (!double.IsFinite(linear)) throw new ArgumentOutOfRangeException(nameof(linear));
        linear = Math.Clamp(linear, 0, 1);
        var encoded = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        return (int)Math.Round(encoded * 255, MidpointRounding.AwayFromZero);
    }

    /// <summary>Decodes a frozen sRGB image component using the specified transfer curve.</summary>
    /// <param name="value">An input byte from the existing frozen one-pixel image.</param>
    /// <returns>The corresponding linear RGB component.</returns>
    private static double Decode(byte value)
    {
        var encoded = value / 255.0;
        return encoded <= 0.04045 ? encoded / 12.92 : Math.Pow((encoded + 0.055) / 1.055, 2.4);
    }
}
