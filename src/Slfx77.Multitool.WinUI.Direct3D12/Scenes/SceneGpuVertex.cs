using System.Numerics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Explicit 152-byte native input retaining full Float32 geometry, authored tangent basis and per-map UVs.</summary>
/// <remarks>No source colors, indices, influences or coincident vertices are quantized or merged.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal readonly struct SceneGpuVertex
{
    /// <summary>The complete input-assembler stride in bytes.</summary>
    internal const int Stride = NativeSceneVertexLayout.Stride;

    /// <summary>Copies a coherent posed position and normal alongside unmodified source attributes.</summary>
    /// <param name="position">Position in the shared pose's world coordinates.</param>
    /// <param name="normal">Prepared world normal, or the explicit undefined/unlit zero sentinel.</param>
    /// <param name="color">Unquantized source linear RGBA.</param>
    /// <param name="texCoord">Unmodified first source UV set, used when no map-specific coordinates are supplied.</param>
    /// <param name="tangent">World tangent before independent shader normalization, or the zero sentinel.</param>
    /// <param name="bitangent">World bitangent before independent shader normalization, or the zero sentinel.</param>
    /// <param name="textureCoordinates">Optional authored coordinates selected independently by each material binding.</param>
    internal SceneGpuVertex(Vector3 position, Vector3 normal, Vector4 color, Vector2 texCoord,
        Vector3 tangent = default, Vector3 bitangent = default, SceneGpuTextureCoordinates? textureCoordinates = null)
    {
        Position = position;
        Normal = normal;
        Color = color;
        TexCoord = textureCoordinates?.BaseColor ?? texCoord;
        Tangent = tangent;
        Bitangent = bitangent;
        NormalTexCoord = textureCoordinates?.Normal ?? texCoord;
        OcclusionTexCoord = textureCoordinates?.Occlusion ?? texCoord;
        MetallicRoughnessTexCoord = textureCoordinates?.MetallicRoughness ?? texCoord;
        SpecularTexCoord = textureCoordinates?.Specular ?? texCoord;
        EmissiveTexCoord = textureCoordinates?.Emissive ?? texCoord;
        SpecularColorTexCoord = textureCoordinates?.SpecularColor ?? texCoord;
        TransmissionTexCoord = textureCoordinates?.Transmission ?? texCoord;
        ClearcoatTexCoord = textureCoordinates?.Clearcoat ?? texCoord;
        ClearcoatRoughnessTexCoord = textureCoordinates?.ClearcoatRoughness ?? texCoord;
        ClearcoatNormalTexCoord = textureCoordinates?.ClearcoatNormal ?? texCoord;
    }

    /// <summary>Packs one rigid vertex using the authored local basis and the exact sampled world matrix.</summary>
    /// <param name="source">The source vertex whose authored normal defines the local bitangent.</param>
    /// <param name="position">Already evaluated position from this same sample.</param>
    /// <param name="normal">Already evaluated world normal, retained without modification.</param>
    /// <param name="authoredTangent">Authored xyz direction and bitangent handedness in w.</param>
    /// <param name="sampledWorld">The exact sample's local-to-world transform; only its linear part affects the basis.</param>
    /// <param name="textureCoordinates">Optional coordinates selected independently of the unchanged authored basis.</param>
    /// <returns>A vertex with independently transformed tangent and bitangent, without normalization or orthogonalization.</returns>
    /// <remarks>
    ///     This factory does not evaluate skinning or morphs. Callers admit only rigid bases; the shader
    ///     safely normalizes each direction and handles double-sided orientation.
    /// </remarks>
    internal static SceneGpuVertex FromRigidBasis(in SceneVertex source, Vector3 position, Vector3 normal,
        Vector4 authoredTangent, in Matrix4x4 sampledWorld, SceneGpuTextureCoordinates? textureCoordinates = null)
    {
        var tangent = new Vector3(authoredTangent.X, authoredTangent.Y, authoredTangent.Z);
        var bitangent = Vector3.Cross(source.Normal, tangent) * authoredTangent.W;
        return new SceneGpuVertex(position, normal, source.Color, source.TexCoord,
            Vector3.TransformNormal(tangent, sampledWorld), Vector3.TransformNormal(bitangent, sampledWorld),
            textureCoordinates);
    }

    /// <summary>World position at byte offset zero.</summary>
    internal readonly Vector3 Position;

    /// <summary>World normal at byte offset twelve.</summary>
    internal readonly Vector3 Normal;

    /// <summary>Linear RGBA at byte offset twenty-four.</summary>
    internal readonly Vector4 Color;

    /// <summary>Base-color coordinates at byte offset forty.</summary>
    internal readonly Vector2 TexCoord;

    /// <summary>Authored world tangent at byte offset forty-eight; zero when no authored basis is staged.</summary>
    internal readonly Vector3 Tangent;

    /// <summary>Authored world bitangent at byte offset sixty; zero when no authored basis is staged.</summary>
    internal readonly Vector3 Bitangent;

    /// <summary>Normal-map coordinates at byte offset seventy-two.</summary>
    internal readonly Vector2 NormalTexCoord;

    /// <summary>Occlusion coordinates at byte offset eighty.</summary>
    internal readonly Vector2 OcclusionTexCoord;

    /// <summary>Metallic-roughness coordinates at byte offset eighty-eight.</summary>
    internal readonly Vector2 MetallicRoughnessTexCoord;

    /// <summary>Specular-strength coordinates at byte offset ninety-six.</summary>
    internal readonly Vector2 SpecularTexCoord;

    /// <summary>Emissive coordinates at byte offset one hundred four.</summary>
    internal readonly Vector2 EmissiveTexCoord;

    /// <summary>Specular-color coordinates at byte offset one hundred twelve.</summary>
    internal readonly Vector2 SpecularColorTexCoord;

    /// <summary>Transmission coordinates at byte offset one hundred twenty.</summary>
    internal readonly Vector2 TransmissionTexCoord;

    /// <summary>Clearcoat-strength coordinates at byte offset one hundred twenty-eight.</summary>
    internal readonly Vector2 ClearcoatTexCoord;

    /// <summary>Clearcoat-roughness coordinates at byte offset one hundred thirty-six.</summary>
    internal readonly Vector2 ClearcoatRoughnessTexCoord;

    /// <summary>Independent clearcoat-normal coordinates at byte offset one hundred forty-four.</summary>
    internal readonly Vector2 ClearcoatNormalTexCoord;
}
