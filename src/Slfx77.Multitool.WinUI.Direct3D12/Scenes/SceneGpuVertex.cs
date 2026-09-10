using System.Numerics;
using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Explicit 48-byte native input retaining full Float32 position, normal, linear color and UV.</summary>
/// <remarks>No source colors, indices, influences or coincident vertices are quantized or merged.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal readonly struct SceneGpuVertex
{
    /// <summary>The complete input-assembler stride in bytes.</summary>
    internal const int Stride = 48;

    /// <summary>Copies a coherent posed position and normal alongside unmodified source attributes.</summary>
    /// <param name="position">Position in the shared pose's world coordinates.</param>
    /// <param name="normal">Prepared world normal, or the explicit undefined/unlit zero sentinel.</param>
    /// <param name="color">Unquantized source linear RGBA.</param>
    /// <param name="texCoord">Unmodified first source UV set.</param>
    internal SceneGpuVertex(Vector3 position, Vector3 normal, Vector4 color, Vector2 texCoord)
    {
        Position = position;
        Normal = normal;
        Color = color;
        TexCoord = texCoord;
    }

    /// <summary>World position at byte offset zero.</summary>
    internal readonly Vector3 Position;
    /// <summary>World normal at byte offset twelve.</summary>
    internal readonly Vector3 Normal;
    /// <summary>Linear RGBA at byte offset twenty-four.</summary>
    internal readonly Vector4 Color;
    /// <summary>First UV set at byte offset forty.</summary>
    internal readonly Vector2 TexCoord;
}
