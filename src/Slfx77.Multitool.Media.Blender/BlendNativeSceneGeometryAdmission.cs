// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reserves complete primitive preparation and one scene geometry analysis before proportional allocation.</summary>
/// <param name="RetainedBytes">Conservative lane, owner, phase-publication and current palette scratch reservation.</param>
/// <param name="PlacementCount">Every original node/primitive pair, including repeated mesh placements.</param>
/// <param name="VertexCount">Every original vertex at each retained placement, without welding or sampling.</param>
internal readonly record struct BlendNativeSceneGeometryAdmission(
    long RetainedBytes,
    int PlacementCount,
    int VertexCount)
{
    /// <summary>
    ///     Checks all geometry domains and charges lowering visits before any prepared lane or placement arrays are
    ///     allocated.
    /// </summary>
    /// <param name="owner">The exact original document, layout and persistent resource owner.</param>
    /// <param name="token">Cancels primitive, placement and original animation admission.</param>
    /// <returns>A finite reservation for the entire supported scene, or an explicit refusal.</returns>
    /// <exception cref="NotSupportedException">A geometry profile or persistent work/storage allowance is unsupported.</exception>
    internal static BlendNativeSceneGeometryAdmission Measure(BlendNativeHierarchyPreparation owner,
        CancellationToken token)
    {
        return Measure(owner.Source, owner.ChargeWork, token);
    }

    /// <summary>Admits the geometry shared by the matrix and editable armature representations.</summary>
    internal static BlendNativeSceneGeometryAdmission Measure(ModelDocument source, Action<int> chargeWork, CancellationToken token)
    {
        var phases = checked(source.Animations.Count + 1);
        // Phase accumulation, immutable result records, publication arrays and retained palette references overlap.
        var bytes = 16_384L + phases * 160L + source.Skins.Count * 16L;
        Spend(chargeWork, source.Meshes.Count, token);
        foreach (var primitives in source.Meshes.Select(static mesh => mesh.Primitives))
        {
            Spend(chargeWork, primitives.Count, token);
            foreach (var primitive in primitives)
            {
                token.ThrowIfCancellationRequested();
                RequirePrimitive(primitive);
                bytes += 4096L + primitive.Vertices.Count * 128L;
                if (primitive.SkinInfluences is { } influences)
                {
                    // The exact package lowerer traverses every original slot and keeps per-vertex admission scratch.
                    Spend(chargeWork, (long)primitive.Vertices.Count + influences.JointIndices.Count, token);
                    bytes += influences.JointIndices.Count * 32L;
                }

                RequireReservation(bytes);
            }
        }

        var placements = 0;
        var vertices = 0;
        Spend(chargeWork, source.Nodes.Count, token);
        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }

            foreach (var primitive in source.Meshes[mesh].Primitives)
            {
                Spend(chargeWork, 1, token);
                if (node.SkinIndex is not null != primitive.SkinInfluences is not null)
                {
                    throw new NotSupportedException(
                        "Native geometry requires an exact skin placement or an unskinned primitive without influence lanes.");
                }

                Spend(chargeWork, primitive.Vertices.Count, token);
                placements++;
                vertices = checked(vertices + primitive.Vertices.Count);
                // Includes the prepared raw owner and placement entry, plus array and fixed query overhead.
                bytes += 1024;
                RequireReservation(bytes);
            }
        }

        Spend(chargeWork, phases, token);
        token.ThrowIfCancellationRequested();
        return new BlendNativeSceneGeometryAdmission(bytes, placements, vertices);
    }

    /// <summary>Refuses geometry interpretations that the current exact original-vertex comparison does not execute.</summary>
    private static void RequirePrimitive(ScenePrimitive primitive)
    {
        if (primitive.NormalMode != SceneNormalMode.Vertex || primitive.MorphTargets.Count != 0 ||
            primitive.PointIndices is not null)
        {
            throw new NotSupportedException(
                "Complete native scene geometry requires original Vertex normals without morphs or point remapping.");
        }

        if (primitive.SkinInfluences is { } influences &&
            (influences.InfluencesPerVertex != 4 || influences.Granny2FourWeightBytes is null))
        {
            throw new NotSupportedException(
                "Complete native scene geometry does not yet compare ordinary skin arithmetic; original four-byte skin inputs are required.");
        }
    }

    /// <summary>Bounds the aggregate estimate even before the existing owner's other retained buffers are added.</summary>
    private static void RequireReservation(long bytes)
    {
        if (bytes > 256L * 1024 * 1024)
        {
            throw SceneBoundResourceFailure.Create(
                "Complete Blender geometry preparation exceeds its 256 MiB scene allowance.");
        }
    }

    /// <summary>Admits complete traversal blocks atomically while retaining charges from unsuccessful preparation.</summary>
    private static void Spend(Action<int> chargeWork, long count, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (count > SceneSourcePoseBounds.MaximumWorkItems)
        {
            throw SceneBoundResourceFailure.Create(
                "Complete Blender geometry preparation exceeds its persistent work allowance.");
        }

        chargeWork((int)count);
    }
}
