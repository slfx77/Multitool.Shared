using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Defines linear emissive-strength cases with independently calculated sRGB pixel expectations.</summary>
internal static class ScenePipelineProbeEmissiveInputs
{
    /// <summary>Creates Lambert and metallic-roughness cases, including zero, fractional and above-one emission.</summary>
    /// <returns>Sixteen cases using existing frozen images and the production render parameters.</returns>
    internal static IEnumerable<(string Id, SceneMaterial Material, string Image,
        SceneRenderParameters Parameters, Vector3 ExpectedRgb)> Create()
    {
        var factor = new Vector3(0.1f, 0.2f, 0.3f);
        (string Id, float Strength, bool Map, string Image, Vector3 Factor, Vector3 Expected)[] cases =
        [
            ("zero", 0, false, "gray128", factor, Vector3.Zero),
            ("quarter", 0.25f, false, "gray128", factor, Rgb(0.025, 0.05, 0.075)),
            ("default", 1, false, "gray128", factor, Rgb(0.1, 0.2, 0.3)),
            ("triple", 3, false, "gray128", factor, Rgb(0.3, 0.6, 0.9)),
            ("mapped-zero", 0, true, "product", factor, Vector3.Zero),
            ("mapped-quarter", 0.25f, true, "product", factor,
                Rgb(Decode(128) * 0.025, Decode(64) * 0.05, Decode(192) * 0.075)),
            ("mapped-triple", 3, true, "product", factor,
                Rgb(Decode(128) * 0.3, Decode(64) * 0.6, Decode(192) * 0.9)),
            ("maximum-sdr-clamp", float.MaxValue, true, "gray128", new Vector3(1, 0, 0), new Vector3(255, 0, 0))
        ];
        foreach (var model in new[] { SceneLightingModel.Lambert, SceneLightingModel.MetallicRoughness })
        foreach (var item in cases)
        {
            var id = "material-emissive-strength-" + (model == SceneLightingModel.Lambert ? "lambert-" : "pbr-") + item.Id;
            var material = new SceneMaterial(id, new Vector4(0, 0, 0, 1), unlit: false)
            {
                LightingModel = model, SpecularFactor = model == SceneLightingModel.Lambert ? 1 : 0,
                EmissiveFactor = item.Factor, EmissiveStrength = item.Strength,
                EmissiveTexture = item.Map ? new SceneTextureBinding(0, 1) : null,
                OcclusionTexture = new SceneTextureBinding(0, 0), OcclusionStrength = 1
            };
            var parameters = new SceneRenderParameters(Matrix4x4.Identity, Vector3.Zero, -Vector3.UnitZ,
                Vector3.Zero, Vector3.UnitZ, 3, Vector3.One, perspective: false);
            yield return (id, material, item.Image, parameters, item.Expected);
        }
    }

    /// <summary>Encodes independent linear channel expectations for the existing normalized sRGB target.</summary>
    /// <param name="red">Linear red radiance.</param><param name="green">Linear green radiance.</param>
    /// <param name="blue">Linear blue radiance.</param><returns>Quantized RGB bytes.</returns>
    private static Vector3 Rgb(double red, double green, double blue) => new(Encode(red), Encode(green), Encode(blue));

    /// <summary>Applies the standard sRGB transfer curve after the SDR target's normalized clamp.</summary>
    /// <param name="linear">Finite expected radiance.</param><returns>The nearest sRGB byte value.</returns>
    private static int Encode(double linear)
    {
        linear = Math.Clamp(linear, 0, 1);
        var encoded = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        return (int)Math.Round(encoded * 255, MidpointRounding.AwayFromZero);
    }

    /// <summary>Decodes a frozen image channel independently of the native texture path.</summary>
    /// <param name="value">The authored sRGB byte.</param><returns>Linear radiance.</returns>
    private static double Decode(byte value)
    {
        var encoded = value / 255.0;
        return encoded <= 0.04045 ? encoded / 12.92 : Math.Pow((encoded + 0.055) / 1.055, 2.4);
    }
}
