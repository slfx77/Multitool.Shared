using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Authors bounded IOR captures with independent scalar Fresnel, GGX and sRGB expectations.</summary>
/// <remarks>Every normal is +Z. The optional opposing light and view directions share cosine 0.2,
/// so their half vector is exactly +Z. This admits a small analytic oracle without reading shader constants.
/// The dielectric response follows <see href="https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_materials_ior">KHR_materials_ior</see>
/// and the existing specular-color extension, independently of transmission or volume rendering.</remarks>
internal static class ScenePipelineProbeIorInputs
{
    /// <summary>Creates six dielectric values, an oblique tint, two metal controls and independent RGB/alpha bindings.</summary>
    /// <param name="source">The existing frozen triangle with unmodified positions, colors and normals.</param>
    /// <returns>Ten constant-interior captures, each retaining only one one- or two-texel source image.</returns>
    internal static IReadOnlyList<ScenePipelineSpecularCase> Create(ScenePrimitive source)
    {
        var white = new SceneImage("ior-white", PngExporter.WritePngToMemory(1, 1, [255, 255, 255, 255]));
        var split = new SceneImage("ior-independent-rgb-alpha",
            PngExporter.WritePngToMemory(2, 1, [64, 128, 192, 128, 192, 128, 64, 0]));
        SceneSampler[] samplers = [new(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.Nearest, SceneTextureFilter.Nearest)];
        var primitive = new ScenePrimitive("ior-source-indices",
            source.Vertices.Select(vertex => vertex with { TexCoord = new Vector2(0.25f, 0.5f) }), [0, 1, 2], 0,
            additionalTextureCoordinates: [new SceneTextureCoordinates(Enumerable.Repeat(new Vector2(0.75f, 0.5f), source.Vertices.Count))]);
        // The first material deliberately omits IndexOfRefraction to exercise the real Core default.
        var defaultMaterial = new SceneMaterial("ior-default", new Vector4(0.5f, 0.5f, 0.5f, 1), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, RoughnessFactor = 0.5f,
            OcclusionTexture = new SceneTextureBinding(0, 0), OcclusionStrength = 0
        };
        var tint = new Vector3(0.25f, 2, 0.5f);
        var textureFactor = new Vector3(4, 2, 1);
        var textureColor = new Vector3((float)(Decode(192) * 4), (float)(Decode(128) * 2), (float)Decode(64));
        return
        [
            new("material-ior-default", white, defaultMaterial, samplers, Parameters(), primitive, Expected(1.5, Vector3.One)),
            new("material-ior-one", white, Material(1), samplers, Parameters(), primitive, Expected(1, Vector3.One)),
            new("material-ior-water", white, Material(1.33f), samplers, Parameters(), primitive, Expected(1.33, Vector3.One)),
            new("material-ior-two", white, Material(2), samplers, Parameters(), primitive, Expected(2, Vector3.One)),
            new("material-ior-zero", white, Material(0), samplers, Parameters(), primitive, Expected(0, Vector3.One)),
            new("material-ior-maximum-finite", white, Material(float.MaxValue), samplers, Parameters(), primitive,
                Expected(float.MaxValue, Vector3.One)),
            new("material-ior-zero-oblique-tint-strength", white, Material(0, tint, 0.3f), samplers,
                Parameters(oblique: true), primitive, Expected(0, tint, 0.3, oblique: true)),
            new("material-ior-metal-default", white, Material(1.5f, metallic: 1), samplers, Parameters(), primitive,
                Expected(1.5, Vector3.One, metallic: 1)),
            new("material-ior-metal-zero", white, Material(0, metallic: 1), samplers, Parameters(), primitive,
                Expected(0, Vector3.One, metallic: 1)),
            new("material-ior-two-independent-color-strength-uv", split, Material(2, textureFactor, 0.7f, maps: true),
                samplers, Parameters(), primitive, Expected(2, textureColor, 0.7 * 128 / 255), 8)
        ];
    }

    /// <summary>Retains explicit IOR and dielectric factors without changing the existing material interpretation.</summary>
    /// <param name="ior">Finite zero or a value at least one.</param><param name="color">Linear specular tint, or white.</param>
    /// <param name="strength">Independent dielectric strength.</param><param name="metallic">Metal mixture.</param>
    /// <param name="maps">Samples RGB from UV1 and strength alpha independently from UV0.</param>
    /// <returns>A lit normalized material retaining an explicit zero-strength AO binding for the existing image-ownership assertion.</returns>
    private static SceneMaterial Material(float ior, Vector3? color = null, float strength = 1, float metallic = 0, bool maps = false) =>
        new("analytic-ior", new Vector4(0.5f, 0.5f, 0.5f, 1), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness, IndexOfRefraction = ior, RoughnessFactor = 0.5f,
            MetallicFactor = metallic, SpecularColorFactor = color ?? Vector3.One, SpecularFactor = strength,
            SpecularColorTexture = maps ? new SceneTextureBinding(0, 0) { TextureCoordinateSet = 1 } : null,
            SpecularTexture = maps ? new SceneTextureBinding(0, 0) : null,
            OcclusionTexture = new SceneTextureBinding(0, 0), OcclusionStrength = 0
        };

    /// <summary>Uses constant orthographic view directions and subdued intensity so high-IOR reflection does not clip.</summary>
    /// <param name="oblique">Uses opposing light/view directions with a shared cosine of 0.2.</param>
    /// <returns>Existing native parameters with identity clip geometry and no ambient contribution.</returns>
    private static SceneRenderParameters Parameters(bool oblique = false)
    {
        var cosine = oblique ? 0.2f : 1;
        var sine = oblique ? (float)Math.Sqrt(0.96) : 0;
        return new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, new Vector3(sine, 0, -cosine),
            Vector3.Zero, new Vector3(sine, 0, cosine), oblique ? 0.08f : 0.35f, Vector3.Zero, perspective: false);
    }

    /// <summary>Calculates independently authored Fresnel energy using the analytic common half-vector and separable Smith factors.</summary>
    /// <param name="ior">Actual dielectric index; zero uses unit normal-incidence reflectance.</param>
    /// <param name="color">Linear factor times the separately decoded optional RGB texture.</param>
    /// <param name="strength">Factor times the separately sampled optional alpha texture.</param>
    /// <param name="metallic">Metal fraction, whose reflectance depends only on base color.</param>
    /// <param name="oblique">Whether the shared normal cosine is 0.2 rather than one.</param>
    /// <returns>Independent output RGB bytes, with specular-color clamping before scalar strength and the unchanged grazing mix.</returns>
    private static Vector3 Expected(double ior, Vector3 color, double strength = 1, double metallic = 0, bool oblique = false)
    {
        var ratio = ior == 0 ? 1 : (ior - 1) / (ior + 1);
        var reflectance = ratio * ratio;
        var cosine = oblique ? 0.2 : 1;
        var grazing = Math.Pow(1 - cosine, 5);
        var red = strength * (Math.Min(reflectance * color.X, 1) * (1 - grazing) + grazing);
        var green = strength * (Math.Min(reflectance * color.Y, 1) * (1 - grazing) + grazing);
        var blue = strength * (Math.Min(reflectance * color.Z, 1) * (1 - grazing) + grazing);
        const double alphaSquared = 0.0625; // Authored roughness 0.5 to the fourth power.
        var distribution = 1 / (Math.PI * alphaSquared); // N.H=1 in both profiles.
        var smith = 2 * cosine / (cosine + Math.Sqrt(alphaSquared + (1 - alphaSquared) * cosine * cosine));
        var reflection = distribution * smith * smith / (4 * cosine * cosine);
        var incident = cosine * (oblique ? 0.08 : 0.35);
        var diffuse = (1 - metallic) * (1 - Math.Max(red, Math.Max(green, blue))) * 0.5 / Math.PI;
        var metal = metallic * (0.5 + 0.5 * grazing) * reflection;
        return new Vector3(Encode((diffuse + metal + (1 - metallic) * red * reflection) * incident),
            Encode((diffuse + metal + (1 - metallic) * green * reflection) * incident),
            Encode((diffuse + metal + (1 - metallic) * blue * reflection) * incident));
    }

    /// <summary>Decodes a literal authored RGB byte before any linear factor is applied.</summary>
    /// <param name="value">The source sRGB byte.</param><returns>Its standard linear intensity.</returns>
    private static double Decode(byte value)
    {
        var encoded = value / 255.0;
        return encoded <= 0.04045 ? encoded / 12.92 : Math.Pow((encoded + 0.055) / 1.055, 2.4);
    }

    /// <summary>Quantizes independent linear radiance using the standard sRGB output transfer.</summary>
    /// <param name="linear">Finite radiance before SDR clamping.</param><returns>The expected nearest byte.</returns>
    private static int Encode(double linear)
    {
        linear = Math.Clamp(linear, 0, 1);
        var encoded = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        return (int)Math.Round(encoded * 255, MidpointRounding.AwayFromZero);
    }
}
