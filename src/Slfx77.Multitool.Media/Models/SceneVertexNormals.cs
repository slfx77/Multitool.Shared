// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares authored vertex normals without welding coincident render vertices or changing other vertex data.</summary>
public static class SceneVertexNormals
{
    /// <summary>Normalizes finite directions and reconstructs zero normals from area-weighted incident triangles.</summary>
    /// <param name="vertices">Exclusively owned vertices; only their normal fields may change after successful preparation.</param>
    /// <param name="indices">Complete indexed triangles in authored winding order; seams retain separate vertex identities.</param>
    /// <param name="cancellationToken">
    ///     Cancellation checked during preparation and immediately before publishing all normal
    ///     changes.
    /// </param>
    /// <returns>The number of originally zero normals reconstructed from nonzero incident area sums.</returns>
    /// <exception cref="InvalidDataException">
    ///     Positions or normals are nonfinite, triangles reference invalid vertices,
    ///     the index count is incomplete, or an originally zero normal has no nonzero incident area sum.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    ///     Cancellation is observed before publication; input vertices remain
    ///     unchanged.
    /// </exception>
    /// <remarks>
    ///     Already unit normals within Shared's 0.0001 squared-length tolerance retain their exact float values.
    ///     Double differences, cross products and sums avoid Float32 overflow and underflow for finite positions.
    ///     Work is O(vertices + triangles) with O(vertices) temporary storage. The final publication pass does not
    ///     observe cancellation partway through; callers must retain exclusive access through the complete call.
    /// </remarks>
    public static int NormalizeAndRepair(Span<SceneVertex> vertices, ReadOnlySpan<int> indices,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (indices.Length % 3 != 0)
        {
            throw new InvalidDataException("Vertex normal preparation requires complete indexed triangles.");
        }

        var normals = new Vector3[vertices.Length];
        var zeroCount = 0;
        for (var vertex = 0; vertex < vertices.Length; vertex++)
        {
            if ((vertex & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var input = vertices[vertex];
            if (!IsFinite(input.Position) || !IsFinite(input.Normal))
            {
                throw new InvalidDataException("Vertex normal preparation requires finite positions and normals.");
            }

            var normal = input.Normal;
            if (normal == Vector3.Zero)
            {
                zeroCount++;
            }
            else if (MathF.Abs(normal.LengthSquared() - 1) > 0.0001f)
            {
                normal = SceneMissingNormalAccumulator.Normalize(normal.X, normal.Y, normal.Z);
            }

            normals[vertex] = normal;
        }

        var missing = zeroCount == 0 ? null : new SceneMissingNormalAccumulator(vertices.Length, false);
        for (var triangle = 0; triangle < indices.Length; triangle += 3)
        {
            if ((triangle & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var first = indices[triangle];
            var second = indices[triangle + 1];
            var third = indices[triangle + 2];
            if ((uint)first >= (uint)vertices.Length || (uint)second >= (uint)vertices.Length ||
                (uint)third >= (uint)vertices.Length)
            {
                throw new InvalidDataException("A triangle references a vertex outside the supplied vertex array.");
            }

            missing?.AddTriangle(first, vertices[first], second, vertices[second], third, vertices[third]);
        }

        if (zeroCount > 0)
        {
            for (var vertex = 0; vertex < normals.Length; vertex++)
            {
                if ((vertex & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (normals[vertex] != Vector3.Zero)
                {
                    continue;
                }

                if (!missing!.TryGetNormal(vertex, out var normal))
                {
                    throw new InvalidDataException(
                        $"Vertex {vertex} has no nonzero incident area sum for its missing normal.");
                }

                normals[vertex] = normal;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        for (var vertex = 0; vertex < vertices.Length; vertex++)
        {
            vertices[vertex] = vertices[vertex] with { Normal = normals[vertex] };
        }

        return zeroCount;
    }

    /// <summary>Measures reconstructible missing directions without allocating or modifying source vertex buffers.</summary>
    /// <param name="vertices">Borrowed immutable source vertices, including exact authored nonzero normals.</param>
    /// <param name="indices">Complete indexed source triangles; coincident vertices retain independent identities.</param>
    /// <param name="reverseWinding">Whether only reconstructed directions follow reversed, clockwise source fronts.</param>
    /// <param name="cancellationToken">Cancels validation, area accumulation and reconstruction before any result is returned.</param>
    /// <returns>
    ///     Scratch normals in source vertex order, with only originally zero lanes filled; null when a missing
    ///     normal has no nonzero incident area sum. With no missing directions, returns an all-zero scratch array.
    /// </returns>
    /// <exception cref="ArgumentNullException">A source collection is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     Positions or normals are nonfinite, triangle references are invalid,
    ///     the index count is incomplete, or accumulated arithmetic cannot produce a finite direction.
    /// </exception>
    /// <exception cref="OperationCanceledException">The operation is canceled without modifying either source collection.</exception>
    /// <remarks>
    ///     Work is O(vertices + triangles), with O(vertices) scratch normals and double-precision area sums.
    ///     No authored nonzero normal is normalized or copied into the result; this is a missing-direction recipe only.
    /// </remarks>
    internal static Vector3[]? ReconstructMissing(IReadOnlyList<SceneVertex> vertices, IReadOnlyList<int> indices,
        bool reverseWinding, CancellationToken cancellationToken)
    {
        return ReconstructMissing(vertices, indices, reverseWinding, false, out _, cancellationToken);
    }

    /// <summary>
    ///     Optionally fills unused zero-normal slots for strict interchange while reconstructing only referenced
    ///     geometry.
    /// </summary>
    /// <param name="vertices">Borrowed finite source vertices, retaining the complete authored vertex domain.</param>
    /// <param name="indices">Validated triangle references; even degenerate triangles mark their vertices as used.</param>
    /// <param name="reverseWinding">Whether reconstructed directions follow reversed output triangles.</param>
    /// <param name="fillUnreferenced">
    ///     Whether a zero normal with no index reference may receive UnitY solely for format
    ///     validity.
    /// </param>
    /// <param name="unreferencedCount">
    ///     The number of filled unused slots; callers must disclose these as placeholders, not
    ///     reconstruction.
    /// </param>
    /// <param name="cancellationToken">Cancels validation and scans before any scratch result is published.</param>
    /// <returns>Scratch directions or null when a referenced missing normal has no nonzero incident area sum.</returns>
    /// <remarks>
    ///     The optional policy does not weld seams, remove vertices or infer an unused direction from another vertex.
    ///     All public native preparation behavior remains strict. Work and scratch storage remain O(vertices + indices) and
    ///     O(vertices).
    /// </remarks>
    internal static Vector3[]? ReconstructMissing(IReadOnlyList<SceneVertex> vertices, IReadOnlyList<int> indices,
        bool reverseWinding, bool fillUnreferenced, out int unreferencedCount, CancellationToken cancellationToken)
    {
        unreferencedCount = 0;
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);
        cancellationToken.ThrowIfCancellationRequested();
        if (indices.Count % 3 != 0)
        {
            throw new InvalidDataException("Vertex normal preparation requires complete indexed triangles.");
        }

        var zeroCount = 0;
        for (var vertex = 0; vertex < vertices.Count; vertex++)
        {
            if ((vertex & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var input = vertices[vertex];
            if (!IsFinite(input.Position) || !IsFinite(input.Normal))
            {
                throw new InvalidDataException("Vertex normal preparation requires finite positions and normals.");
            }

            if (input.Normal == Vector3.Zero)
            {
                zeroCount++;
            }
        }

        var missing = zeroCount == 0 ? null : new SceneMissingNormalAccumulator(vertices.Count, reverseWinding);
        var referenced = missing is not null && fillUnreferenced ? new bool[vertices.Count] : null;
        for (var triangle = 0; triangle < indices.Count; triangle += 3)
        {
            if ((triangle & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var first = indices[triangle];
            var second = indices[triangle + 1];
            var third = indices[triangle + 2];
            if ((uint)first >= (uint)vertices.Count || (uint)second >= (uint)vertices.Count ||
                (uint)third >= (uint)vertices.Count)
            {
                throw new InvalidDataException("A triangle references a vertex outside the supplied vertex array.");
            }

            if (referenced is not null)
            {
                referenced[first] = referenced[second] = referenced[third] = true;
            }

            missing?.AddTriangle(first, vertices[first], second, vertices[second], third, vertices[third]);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var normals = new Vector3[vertices.Count];
        if (missing is not null)
        {
            for (var vertex = 0; vertex < vertices.Count; vertex++)
            {
                if ((vertex & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (vertices[vertex].Normal != Vector3.Zero)
                {
                    continue;
                }

                if (referenced is not null && !referenced[vertex])
                {
                    normals[vertex] = Vector3.UnitY;
                    unreferencedCount++;
                    continue;
                }

                if (!missing.TryGetNormal(vertex, out normals[vertex]))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return null;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return normals;
    }

    /// <summary>Checks all source coordinates before any geometry arithmetic or published normal changes.</summary>
    /// <param name="value">The source position or normal.</param>
    /// <returns>Whether every component is finite.</returns>
    private static bool IsFinite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }
}
