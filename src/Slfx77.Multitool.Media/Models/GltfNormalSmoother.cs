// Owned AWE adaptation under the repository's 0BSD license; see NOTICE.md for source provenance.

using System.Numerics;
using System.Runtime.InteropServices;
using SharpGLTF.Schema2;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Averages normals at quantized coincident positions within each glTF primitive.</summary>
/// <remarks>
///     Split vertices keep their positions, UVs, colors, indices and identities. Every duplicate
///     vertex contributes its authored normal once; primitives never share smoothing groups.
/// </remarks>
public static class GltfNormalSmoother
{
    /// <summary>Positions are quantized to this many units per axis before grouping.</summary>
    private const float PositionQuantum = 1024f;

    /// <summary>Smooths normals in place without welding vertices or changing non-normal attributes.</summary>
    /// <param name="model">An exclusively owned graph with readable positions and writable matching normal accessors.</param>
    /// <param name="cancellationToken">Cancellation observed while visiting meshes, primitives, groups and vertices.</param>
    /// <exception cref="ArgumentNullException"><paramref name="model" /> is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested; earlier normal changes can remain.</exception>
    /// <remarks>
    ///     Each axis uses MathF.Round(position * 1024), including its midpoint-to-even behavior.
    ///     Groups with one vertex or a summed normal length at most 0.001 retain their authored normals.
    ///     Primitives missing positions or normals are skipped. Work and temporary storage are O(vertices)
    ///     per primitive, with expected constant-time dictionary lookup. Bounds are refreshed after any
    ///     mutation, including cancellation; SharpGLTF's synchronous bounds refresh cannot be interrupted.
    ///     Callers must retain exclusive access until this method returns or throws.
    /// </remarks>
    public static void SmoothNormals(ModelRoot model, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var mesh in model.LogicalMeshes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var primitive in mesh.Primitives)
            {
                cancellationToken.ThrowIfCancellationRequested();
                SmoothPrimitive(primitive, cancellationToken);
            }
        }
    }

    /// <summary>Groups one primitive's vertices and updates its normals while keeping accessor bounds current.</summary>
    /// <param name="primitive">The primitive whose split vertices may share a smoothing group.</param>
    /// <param name="cancellationToken">Cancellation checked during grouping, summation and normal writes.</param>
    private static void SmoothPrimitive(MeshPrimitive primitive, CancellationToken cancellationToken)
    {
        var positionAccessor = primitive.GetVertexAccessor("POSITION");
        var normalAccessor = primitive.GetVertexAccessor("NORMAL");
        if (positionAccessor is null || normalAccessor is null)
        {
            return;
        }

        var positions = positionAccessor.AsVector3Array();
        var normals = normalAccessor.AsVector3Array();
        if (positions.Count == 0)
        {
            return;
        }

        var groups = new Dictionary<(int X, int Y, int Z), List<int>>();
        for (var i = 0; i < positions.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var p = positions[i];
            var key = (
                (int)MathF.Round(p.X * PositionQuantum),
                (int)MathF.Round(p.Y * PositionQuantum),
                (int)MathF.Round(p.Z * PositionQuantum));

            ref var list = ref CollectionsMarshal.GetValueRefOrAddDefault(groups, key, out var exists);
            if (!exists)
            {
                list = [];
            }

            list!.Add(i);
        }

        var modified = false;
        try
        {
            foreach (var group in groups.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (group.Count <= 1)
                {
                    continue;
                }

                var sum = Vector3.Zero;
                foreach (var index in group)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    sum += normals[index];
                }

                // Back-to-back faces can cancel; retaining their normals is preferable to a zero average.
                var length = sum.Length();
                if (length <= 0.001f)
                {
                    continue;
                }

                sum /= length;
                foreach (var index in group)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    normals[index] = sum;
                    modified = true;
                }
            }
        }
        finally
        {
            if (modified)
            {
                // Required after in-place writes, including partial writes interrupted by cancellation.
                normalAccessor.UpdateBounds();
            }
        }
    }
}
