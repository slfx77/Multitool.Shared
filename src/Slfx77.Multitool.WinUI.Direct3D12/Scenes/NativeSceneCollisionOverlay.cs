// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>An immutable collision wireframe in the prepared scene's world coordinate system.</summary>
public sealed class NativeSceneCollisionOverlay
{
    private readonly Vector3[] _vertices;
    private readonly NativeSceneCollisionColorRun[] _runs;

    /// <summary>Copies the supplied line pairs and their linear display color.</summary>
    /// <param name="vertices">Consecutive pairs of finite positions in the scene's displayed world.</param>
    /// <param name="color">Linear RGB with each component in the range zero to one.</param>
    public NativeSceneCollisionOverlay(ReadOnlySpan<Vector3> vertices, Vector3 color)
    {
        ValidateVertices(vertices);
        ValidateColor(color, nameof(color));
        _vertices = vertices.ToArray();
        _runs = [new NativeSceneCollisionColorRun(vertices.Length, color)];
    }

    private NativeSceneCollisionOverlay(Vector3[] vertices, NativeSceneCollisionColorRun[] runs)
    {
        _vertices = vertices;
        _runs = runs;
    }

    /// <summary>Copies ordered line pairs and the contiguous color runs that cover them.</summary>
    /// <param name="vertices">Consecutive pairs of finite positions in the scene's displayed world.</param>
    /// <param name="runs">Linear colors and vertex counts for successive runs, covering all pairs exactly once.</param>
    /// <returns>The immutable wireframe snapshot.</returns>
    public static NativeSceneCollisionOverlay FromColorRuns(ReadOnlySpan<Vector3> vertices,
        ReadOnlySpan<NativeSceneCollisionColorRun> runs)
    {
        ValidateVertices(vertices);
        var remaining = vertices.Length;
        foreach (var run in runs)
        {
            if (run.VertexCount < 2 || (run.VertexCount & 1) != 0 || run.VertexCount > remaining)
            {
                throw new ArgumentException("Each collision color run must contain complete line pairs.", nameof(runs));
            }

            ValidateColor(run.Color, nameof(runs));
            remaining -= run.VertexCount;
        }

        if (remaining != 0)
        {
            throw new ArgumentException("Collision color runs must cover all vertices.", nameof(runs));
        }

        return new NativeSceneCollisionOverlay(vertices.ToArray(), runs.ToArray());
    }

    internal ReadOnlySpan<Vector3> Vertices => _vertices;

    internal int ByteLength => _vertices.Length * 12;

    internal ReadOnlySpan<NativeSceneCollisionColorRun> ColorRuns => _runs;

    private static void ValidateVertices(ReadOnlySpan<Vector3> vertices)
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
    }

    private static void ValidateColor(Vector3 color, string parameterName)
    {
        if (!IsFinite(color) || Vector3.Min(color, Vector3.Zero) != Vector3.Zero ||
            Vector3.Max(color, Vector3.One) != Vector3.One)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
