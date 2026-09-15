using System.Numerics;
using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Exact 36-DWORD root-constant payload for the explicit native scene lighting profile.</summary>
/// <remarks>The renderer supplies finite, coherent values. The matrix uses System.Numerics row-vector
/// order; light direction is already normalized by the renderer. No intensity, color conversion,
/// normalization or material fallback is introduced by this value type.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal readonly struct SceneShaderConstants
{
    /// <summary>The exact root-constant count, independent of descriptor-table parameters.</summary>
    internal const uint DwordCount = 36;
    /// <summary>The exact native constant payload size.</summary>
    internal const int ByteLength = 144;

    /// <summary>Copies one coherent draw's matrix, material, explicit light and normal-admission flags.</summary>
    /// <param name="viewProjection">World-to-clip row-vector matrix, copied without transposition.</param>
    /// <param name="baseColor">Linear RGBA material factor multiplied by vertex color and sampled texture.</param>
    /// <param name="lightDirectionAndIntensity">Normalized direction toward the light in XYZ; explicit intensity in W.</param>
    /// <param name="ambientColor">Explicit linear RGB ambient contribution; W is reserved and ignored.</param>
    /// <param name="flags">Alpha mode 0/1/2/3, mask cutoff, unlit 0/1 and undefined-normal 0/1.</param>
    /// <param name="maps">Normal enabled, normal XY scale, occlusion enabled and occlusion strength.</param>
    internal SceneShaderConstants(Matrix4x4 viewProjection, Vector4 baseColor,
        Vector4 lightDirectionAndIntensity, Vector4 ambientColor, Vector4 flags, Vector4 maps = default)
    {
        ViewProjection = viewProjection;
        BaseColor = baseColor;
        LightDirectionAndIntensity = lightDirectionAndIntensity;
        AmbientColor = ambientColor;
        Flags = flags;
        Maps = maps;
    }

    /// <summary>Row-major matrix at byte offset zero, occupying sixteen DWORDs.</summary>
    internal readonly Matrix4x4 ViewProjection;
    /// <summary>Linear RGBA material factor at byte offset sixty-four.</summary>
    internal readonly Vector4 BaseColor;
    /// <summary>World light direction and explicit intensity at byte offset eighty.</summary>
    internal readonly Vector4 LightDirectionAndIntensity;
    /// <summary>Linear ambient RGB and reserved W at byte offset ninety-six.</summary>
    internal readonly Vector4 AmbientColor;
    /// <summary>Alpha mode, cutoff, unlit and undefined-normal flags at byte offset one hundred twelve.</summary>
    internal readonly Vector4 Flags;
    /// <summary>Normal enable/scale and occlusion enable/strength at byte offset one hundred twenty-eight.</summary>
    internal readonly Vector4 Maps;
}
