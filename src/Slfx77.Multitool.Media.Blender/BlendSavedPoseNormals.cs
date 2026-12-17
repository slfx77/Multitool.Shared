// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Transports the source vertex normals of one compared draw at a sampled pose and compares every saved corner
///     normal Blender evaluated with the normal of the corner's source vertex.
/// </summary>
/// <remarks>
///     <para>
///         Saved side: the corner normal Blender itself evaluated for the saved file at that time
///         (<c>Mesh.corner_normals</c> of the evaluated mesh, moved into world space by the inverse transpose of the
///         evaluated object matrix in the sampling script), so the comparison states what Blender shows, whatever rule
///         produced it. For the record, the rule Blender 5.1.1 applies on the ordinary route, read from the installed
///         executable and its symbols (C:/dev/tools/Blender5.1.1, read only): the Armature modifier is a deform-only
///         modifier whose deformation entry point, <c>BKE_armature_deform_coords_with_mesh</c>, takes vertex positions
///         and optional 3x3 deformation matrices and no normals, so it moves positions only. The importer stores
///         authored Vertex normals as the free corner attribute <c>custom_normal</c>
///         (<c>mesh_geometry._write_normals</c>), which Blender's own description of that storage mode calls "simple
///         vectors in the local space of the mesh. Values are not necessarily updated automatically later on as the
///         mesh is deformed." A skinned corner therefore keeps its stored mesh-space direction while its vertex moves,
///         and only object-level transforms reach it. Normals Blender derives itself (Flat faces) follow the deformed
///         positions.
///     </para>
///     <para>
///         Source side: the authored vertex normal plus every morph normal displacement at the sampled weights, then,
///         for a skinned draw, the inverse transposes of its joint matrices blended by the vertex weights (zero
///         weights skipped), or for a rigid draw the inverse transpose of its node's world matrix; then the inverse
///         transpose of the package root matrix, the conversion the positions receive. This is the rule the GLB
///         writer's saved-pose normal row measures with; for joint matrices that are rotations with uniform scale it
///         equals the blended skin matrix applied to the normal. All arithmetic is binary64 from the Float32 source
///         values.
///     </para>
///     <para>
///         Correspondence: only an unwelded Vertex-normal draw is compared, whose Blender vertex k is source vertex k
///         (the session checks the stored rest co of every vertex). Each corner names its Blender vertex through the
///         corner vertex index the script read at that time, so a later modifier that reorders a face's corners cannot
///         pair a normal with another vertex. A corner whose source vertex has no direction (zero or not finite after
///         transport, or a singular joint or world matrix) is counted and not compared.
///     </para>
/// </remarks>
internal sealed class BlendSavedPoseNormals
{
    private readonly ModelDocument _source;
    private readonly double[] _root = new double[9];
    private readonly Dictionary<int, (long Stamp, double[]? Values)> _maps = [];
    private double[] _directions = [];
    private long _stamp;

    /// <summary>Retains the source and the inverse of the package root's linear part.</summary>
    /// <param name="source">The exact source document whose draws are compared.</param>
    /// <param name="root">The package root matrix, 16 row-major row-vector components.</param>
    /// <exception cref="InvalidOperationException">The root matrix is singular.</exception>
    internal BlendSavedPoseNormals(ModelDocument source, ReadOnlySpan<double> root)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
        if (!Invert(root[0], root[1], root[2], root[4], root[5], root[6], root[8], root[9], root[10], _root))
        {
            throw new InvalidOperationException(
                "The output root matrix is singular, so saved normals cannot be compared.");
        }
    }

    /// <summary>Starts a new sampled time: joint maps of the previous pose are no longer valid.</summary>
    internal void BeginTime()
    {
        _stamp++;
    }

    /// <summary>Compares every corner normal of one draw at the pose the workspace holds.</summary>
    /// <param name="scan">The clip's running scan.</param>
    /// <param name="seconds">The sampled clip time, for the record.</param>
    /// <param name="pose">The source workspace, evaluated at this time.</param>
    /// <param name="instance">The draw's workspace instance.</param>
    /// <param name="corners">The draw's evaluated corner vertex indices, within the draw.</param>
    /// <param name="normals">The draw's world corner normals in the same order.</param>
    /// <param name="token">Cancels the corner traversal.</param>
    /// <exception cref="InvalidDataException">A corner names a vertex the source primitive does not have.</exception>
    internal void Observe(BlendSavedNormalScan scan, float seconds, ScenePoseWorkspace pose, int instance,
        ReadOnlySpan<int> corners, ReadOnlySpan<Vector3> normals, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(pose);
        var draw = pose.Instances[instance];
        var primitive = _source.Meshes[draw.MeshIndex].Primitives[draw.PrimitiveIndex];
        var count = primitive.Vertices.Count;
        if (_directions.Length < count * 3)
        {
            _directions = new double[count * 3];
        }

        Transport(pose, draw, primitive, token);
        for (var corner = 0; corner < corners.Length; corner++)
        {
            if ((corner & 4095) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var vertex = corners[corner];
            if ((uint)vertex >= (uint)count)
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                    "A saved corner of node {0}, primitive {1} names vertex {2}, which its source primitive does " +
                    "not have.", draw.NodeIndex, draw.PrimitiveIndex, vertex));
            }

            double x = _directions[vertex * 3], y = _directions[vertex * 3 + 1], z = _directions[vertex * 3 + 2];
            if (!IsDefined(x, y, z))
            {
                scan.SkipUndefinedSource();
                continue;
            }

            var saved = normals[corner];
            scan.Observe(seconds, instance, corner, vertex, Degrees(x, y, z, saved.X, saved.Y, saved.Z));
        }
    }

    /// <summary>Measures the angle between two directions in binary64, robustly for small angles.</summary>
    /// <returns>The angle in degrees; 180 when the second direction is zero or not finite.</returns>
    internal static double Degrees(double ex, double ey, double ez, double ax, double ay, double az)
    {
        if (!IsDefined(ax, ay, az))
        {
            return 180;
        }

        var x = ey * az - ez * ay;
        var y = ez * ax - ex * az;
        var z = ex * ay - ey * ax;
        var dot = ex * ax + ey * ay + ez * az;
        var degrees = Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
        return double.IsFinite(degrees) ? degrees : 180;
    }

    /// <summary>Fills the source direction of every vertex of a draw in saved world coordinates.</summary>
    private void Transport(ScenePoseWorkspace pose, ScenePoseInstance draw, ScenePrimitive primitive,
        CancellationToken token)
    {
        var weights = pose.GetMorphWeights(draw.NodeIndex).Span;
        var targets = primitive.MorphTargets;
        var skin = primitive.SkinInfluences;
        double[]? maps = null;
        Span<double> rigid = stackalloc double[9];
        if (skin is not null && draw.SkinIndex is { } skinIndex)
        {
            maps = Maps(pose, skinIndex);
        }
        else
        {
            var world = pose.WorldMatrices.Span[draw.NodeIndex];
            Invert(world.M11, world.M12, world.M13, world.M21, world.M22, world.M23, world.M31, world.M32, world.M33,
                rigid);
        }

        for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
        {
            if ((vertex & 4095) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var normal = primitive.Vertices[vertex].Normal;
            double nx = normal.X, ny = normal.Y, nz = normal.Z;
            for (var target = 0; target < Math.Min(weights.Length, targets.Count); target++)
            {
                if (targets[target].NormalDeltas is { } deltas)
                {
                    var delta = deltas[vertex];
                    nx += (double)weights[target] * delta.X;
                    ny += (double)weights[target] * delta.Y;
                    nz += (double)weights[target] * delta.Z;
                }
            }

            double x = 0, y = 0, z = 0;
            if (maps is not null)
            {
                var stride = skin!.InfluencesPerVertex;
                for (var slot = 0; slot < stride; slot++)
                {
                    var weight = (double)skin.Weights[vertex * stride + slot];
                    if (weight is 0d)
                    {
                        continue;
                    }

                    var at = skin.JointIndices[vertex * stride + slot] * 9;
                    x += weight * (maps[at] * nx + maps[at + 1] * ny + maps[at + 2] * nz);
                    y += weight * (maps[at + 3] * nx + maps[at + 4] * ny + maps[at + 5] * nz);
                    z += weight * (maps[at + 6] * nx + maps[at + 7] * ny + maps[at + 8] * nz);
                }
            }
            else
            {
                x = rigid[0] * nx + rigid[1] * ny + rigid[2] * nz;
                y = rigid[3] * nx + rigid[4] * ny + rigid[5] * nz;
                z = rigid[6] * nx + rigid[7] * ny + rigid[8] * nz;
            }

            var r = _root;
            _directions[vertex * 3] = r[0] * x + r[1] * y + r[2] * z;
            _directions[vertex * 3 + 1] = r[3] * x + r[4] * y + r[5] * z;
            _directions[vertex * 3 + 2] = r[6] * x + r[7] * y + r[8] * z;
        }
    }

    /// <summary>Returns the inverses of the joint matrices' linear parts at this time, computed on first use.</summary>
    /// <returns>Nine row-major values per palette joint; a singular joint's are NaN.</returns>
    private double[] Maps(ScenePoseWorkspace pose, int skin)
    {
        _maps.TryGetValue(skin, out var cached);
        if (cached.Values is { } current && cached.Stamp == _stamp)
        {
            return current;
        }

        var palette = pose.GetSkinMatrices(skin).Span;
        var values = cached.Values is { } reused && reused.Length == palette.Length * 9
            ? reused
            : new double[palette.Length * 9];
        for (var joint = 0; joint < palette.Length; joint++)
        {
            var m = palette[joint];
            Invert(m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33, values.AsSpan(joint * 9, 9));
        }

        _maps[skin] = (_stamp, values);
        return values;
    }

    /// <summary>
    ///     Writes the inverse of a row-vector linear part A, row-major, so that a normal moves as the column product
    ///     A^-1 n, which is n times A^-T in the row-vector convention.
    /// </summary>
    /// <returns>False, with NaN written, when A is singular or not finite.</returns>
    private static bool Invert(double a00, double a01, double a02, double a10, double a11, double a12, double a20,
        double a21, double a22, Span<double> output)
    {
        var c00 = a11 * a22 - a12 * a21;
        var c01 = a12 * a20 - a10 * a22;
        var c02 = a10 * a21 - a11 * a20;
        var determinant = a00 * c00 + a01 * c01 + a02 * c02;
        if (!double.IsFinite(determinant) || determinant == 0)
        {
            output[..9].Fill(double.NaN);
            return false;
        }

        output[0] = c00 / determinant;
        output[1] = (a02 * a21 - a01 * a22) / determinant;
        output[2] = (a01 * a12 - a02 * a11) / determinant;
        output[3] = c01 / determinant;
        output[4] = (a00 * a22 - a02 * a20) / determinant;
        output[5] = (a02 * a10 - a00 * a12) / determinant;
        output[6] = c02 / determinant;
        output[7] = (a01 * a20 - a00 * a21) / determinant;
        output[8] = (a00 * a11 - a01 * a10) / determinant;
        return true;
    }

    /// <summary>Whether a direction is finite and not zero.</summary>
    private static bool IsDefined(double x, double y, double z)
    {
        return double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z) && (x != 0 || y != 0 || z != 0);
    }
}
