// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>An immutable collision wireframe in the prepared scene's world coordinate system.</summary>
public sealed class NativeSceneCollisionOverlay
{
    private readonly Vector3[] _vertices;

    /// <summary>Copies the supplied line pairs and their linear display color.</summary>
    /// <param name="vertices">Consecutive pairs of finite positions in the scene's displayed world.</param>
    /// <param name="color">Linear RGB with each component in the range zero to one.</param>
    public NativeSceneCollisionOverlay(ReadOnlySpan<Vector3> vertices, Vector3 color)
    {
        if (vertices.Length < 2 || (vertices.Length & 1) != 0 || vertices.Length > int.MaxValue / 12)
        {
            throw new ArgumentException("The collision wireframe requires a bounded list of line pairs.", nameof(vertices));
        }
        foreach (var vertex in vertices)
        {
            if (!IsFinite(vertex))
            {
                throw new ArgumentException("The collision wireframe contains a non-finite position.", nameof(vertices));
            }
        }
        if (!IsFinite(color) || Vector3.Min(color, Vector3.Zero) != Vector3.Zero ||
            Vector3.Max(color, Vector3.One) != Vector3.One)
        {
            throw new ArgumentOutOfRangeException(nameof(color));
        }

        _vertices = vertices.ToArray();
        Color = color;
    }

    internal ReadOnlySpan<Vector3> Vertices => _vertices;

    internal int ByteLength => _vertices.Length * 12;

    internal Vector3 Color { get; }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
