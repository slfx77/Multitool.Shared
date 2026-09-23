using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares authored vertex normals without welding coincident render vertices or changing other vertex data.</summary>
public static class SceneVertexNormals
{
    /// <summary>Normalizes finite directions and reconstructs zero normals from area-weighted incident triangles.</summary>
    /// <param name="vertices">Exclusively owned vertices; only their normal fields may change after successful preparation.</param>
    /// <param name="indices">Complete indexed triangles in authored winding order; seams retain separate vertex identities.</param>
    /// <param name="cancellationToken">Cancellation checked during preparation and immediately before publishing all normal changes.</param>
    /// <returns>The number of originally zero normals reconstructed from nonzero incident area sums.</returns>
    /// <exception cref="InvalidDataException">Positions or normals are nonfinite, triangles reference invalid vertices,
    /// the index count is incomplete, or an originally zero normal has no nonzero incident area sum.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is observed before publication; input vertices remain unchanged.</exception>
    /// <remarks>Already unit normals within Shared's 0.0001 squared-length tolerance retain their exact float values.
    /// Double differences, cross products and sums avoid Float32 overflow and underflow for finite positions.
    /// Work is O(vertices + triangles) with O(vertices) temporary storage. The final publication pass does not
    /// observe cancellation partway through; callers must retain exclusive access through the complete call.</remarks>
    public static int NormalizeAndRepair(Span<SceneVertex> vertices, ReadOnlySpan<int> indices,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (indices.Length % 3 != 0)
            throw new InvalidDataException("Vertex normal preparation requires complete indexed triangles.");
        var normals = new Vector3[vertices.Length];
        var zeroCount = 0;
        for (var vertex = 0; vertex < vertices.Length; vertex++)
        {
            if ((vertex & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var input = vertices[vertex];
            if (!IsFinite(input.Position) || !IsFinite(input.Normal))
                throw new InvalidDataException("Vertex normal preparation requires finite positions and normals.");
            var normal = input.Normal;
            if (normal == Vector3.Zero) zeroCount++;
            else if (MathF.Abs(normal.LengthSquared() - 1) > 0.0001f)
                normal = Normalize(normal.X, normal.Y, normal.Z);
            normals[vertex] = normal;
        }

        (double X, double Y, double Z)[] sums = zeroCount == 0 ? [] : new (double, double, double)[vertices.Length];
        for (var triangle = 0; triangle < indices.Length; triangle += 3)
        {
            if ((triangle & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var first = indices[triangle];
            var second = indices[triangle + 1];
            var third = indices[triangle + 2];
            if ((uint)first >= (uint)vertices.Length || (uint)second >= (uint)vertices.Length || (uint)third >= (uint)vertices.Length)
                throw new InvalidDataException("A triangle references a vertex outside the supplied vertex array.");
            if (zeroCount == 0) continue;
            var a = vertices[first].Position;
            var b = vertices[second].Position;
            var c = vertices[third].Position;
            var ux = (double)b.X - a.X; var uy = (double)b.Y - a.Y; var uz = (double)b.Z - a.Z;
            var vx = (double)c.X - a.X; var vy = (double)c.Y - a.Y; var vz = (double)c.Z - a.Z;
            var x = uy * vz - uz * vy;
            var y = uz * vx - ux * vz;
            var z = ux * vy - uy * vx;
            if (x == 0 && y == 0 && z == 0) continue;
            for (var corner = 0; corner < 3; corner++)
            {
                var vertex = indices[triangle + corner];
                if (normals[vertex] != Vector3.Zero) continue;
                ref var sum = ref sums[vertex];
                sum.X += x;
                sum.Y += y;
                sum.Z += z;
            }
        }

        if (zeroCount > 0)
        {
            for (var vertex = 0; vertex < normals.Length; vertex++)
            {
                if ((vertex & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                if (normals[vertex] != Vector3.Zero) continue;
                var sum = sums[vertex];
                if (sum.X == 0 && sum.Y == 0 && sum.Z == 0)
                    throw new InvalidDataException($"Vertex {vertex} has no nonzero incident area sum for its missing normal.");
                normals[vertex] = Normalize(sum.X, sum.Y, sum.Z);
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        for (var vertex = 0; vertex < vertices.Length; vertex++)
            vertices[vertex] = vertices[vertex] with { Normal = normals[vertex] };
        return zeroCount;
    }

    /// <summary>Normalizes a nonzero finite direction after rescaling, preserving very small or large source magnitudes.</summary>
    /// <param name="x">The accumulated or authored X component.</param>
    /// <param name="y">The accumulated or authored Y component.</param>
    /// <param name="z">The accumulated or authored Z component.</param>
    /// <returns>A finite Float32 unit direction within the shared validation tolerance.</returns>
    /// <exception cref="InvalidDataException">Arithmetic did not produce a nonzero finite direction.</exception>
    private static Vector3 Normalize(double x, double y, double z)
    {
        var scale = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
        if (scale == 0 || !double.IsFinite(scale))
            throw new InvalidDataException("Vertex normal preparation did not produce a finite nonzero direction.");
        x /= scale;
        y /= scale;
        z /= scale;
        var length = Math.Sqrt(x * x + y * y + z * z);
        return new Vector3((float)(x / length), (float)(y / length), (float)(z / length));
    }

    /// <summary>Checks all source coordinates before any geometry arithmetic or published normal changes.</summary>
    /// <param name="value">The source position or normal.</param><returns>Whether every component is finite.</returns>
    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
