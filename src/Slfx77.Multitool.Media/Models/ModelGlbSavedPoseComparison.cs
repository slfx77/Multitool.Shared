// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Builds the document the saved-pose check poses as the source: the source in the layer selection the writer
///     writes, with only those declarations taken out that the source-space evaluator refuses and that never move a
///     vertex.
/// </summary>
/// <remarks>
///     <para>
///         The comparison keeps every node index, transform, skin, mesh index, primitive order, vertex order, position,
///         morph position delta and skin influence of the source, and every source clip's channels, so the positions it
///         poses are the source's own. Nothing the writer computes is copied in: no lowered channel, coordinate change,
///         normalized normal or prepared primitive of <see cref="ModelGltfLowering" /> is used.
///     </para>
///     <para>
///         Layer sets: the source is posed through <see cref="ModelGltfLayers.Apply" />, the same visibility selection
///         the writer applies before lowering. It keeps node indices, meshes and clips, prunes the children of
///         unselected branches, removes the meshes of inactive nodes and rebuilds the scenes, so the comparison's
///         default scene holds exactly the roots and draws of the saved default scene. Morph channels of omitted
///         exclusive alternatives are filtered as <see cref="ModelGltfLowering" /> filters them; they target nodes that
///         are not drawn in that scene. Layer choices that the writer expands into separate node instances
///         (<see cref="ModelGltfLayerInstances" />) are not posed here, and are refused.
///     </para>
///     <para>
///         Node roles: <see cref="ModelGltfDrawSelection" /> reads a role only to decide whether the node's own mesh
///         is drawn (null, Transform and Joint are drawn; Helper, Marker, Collision and NoDraw are not), and the
///         writer keeps every node's index, transform and channels. The pose evaluator never reads a role, so a role
///         other than Transform is cleared here; the check pairs only draws the writer emitted, so a suppressed mesh is
///         posed but never compared.
///     </para>
///     <para>
///         Primitives the evaluator refuses for a declaration that positions never read are copied as positions-only
///         primitives: the same vertices with a unit normal where the source normal is not unit length and a color
///         clamped to the unit range, the same indices, normal mode, skin influences and morph position and normal
///         deltas, and no material, tangents, extra texture coordinates, source faces, point identities, attribute
///         streams, primary color stream, normal provenance or non-render purpose. Positions are morphed, skinned and
///         transformed from vertex positions, morph position deltas and influences alone
///         (<c>ScenePositionDeformation</c>), so these values cannot change a compared position. Absolute morph
///         positions are kept, because turning them into deltas is the writer's own lowering, and the evaluator then
///         refuses the comparison.
///     </para>
///     <para>
///         Billboards and legacy presentation are kept: source-space evaluation retains them without applying
///         camera-facing, and the writer stores the same pre-facing rest transform.
///     </para>
/// </remarks>
internal static class ModelGlbSavedPoseComparison
{
    private const float UnitTolerance = 0.0001f;

    /// <summary>Builds the comparison document of one source and layer selection.</summary>
    /// <param name="source">The original source document.</param>
    /// <param name="layers">The planned layer selection bound to that document.</param>
    /// <param name="cancellationToken">Cancels node, mesh and clip copying.</param>
    /// <returns>The source itself when it needs no change; otherwise a document with the same indices.</returns>
    /// <exception cref="NotSupportedException">
    ///     The layer selection is unsupported, or its choices are written as separate node instances.
    /// </exception>
    internal static ModelDocument Create(ModelDocument source, ModelGltfLayerPlan layers,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(layers);
        cancellationToken.ThrowIfCancellationRequested();
        if (layers.InstanceChoices.Count != 0)
        {
            throw new NotSupportedException(
                "The layer choices are written as separate node instances, which the comparison does not pose.");
        }

        var layered = source.LayerSets.Count == 0 ? source : ModelGltfLayers.Apply(source, layers, cancellationToken);
        var changed = !ReferenceEquals(layered, source);
        var nodes = new SceneNode[layered.Nodes.Count];
        for (var index = 0; index < nodes.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            nodes[index] = WithoutRole(layered.Nodes[index]);
            changed |= !ReferenceEquals(nodes[index], layered.Nodes[index]);
        }

        var meshes = new SceneMesh[layered.Meshes.Count];
        for (var index = 0; index < meshes.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            meshes[index] = Positions(layered.Meshes[index], cancellationToken);
            changed |= !ReferenceEquals(meshes[index], layered.Meshes[index]);
        }

        var animations = new SceneAnimation[layered.Animations.Count];
        for (var index = 0; index < animations.Length; index++)
        {
            animations[index] = ModelGltfExclusiveMorphs.Filter(layered.Animations[index], layers, cancellationToken);
            changed |= !ReferenceEquals(animations[index], layered.Animations[index]);
        }

        if (!changed)
        {
            return source;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelDocument(layered.SourceFormat, layered.Name, layered.Scenes, nodes, meshes, layered.Materials,
                layered.Images, layered.Samplers, animations, layered.DefaultSceneIndex, layered.SourceIdentity,
                skins: layered.Skins, units: layered.Units, sourceBasis: layered.SourceBasis,
                nativeStates: layered.NativeStates, palettes: layered.Palettes, cameras: layered.Cameras)
            { SourceProvenance = layered.SourceProvenance };
    }

    /// <summary>Returns a node unchanged, or a copy without a role other than Transform.</summary>
    /// <param name="node">One source or layered node.</param>
    /// <returns>The same node when its role is null or Transform; otherwise an equal node with no role.</returns>
    private static SceneNode WithoutRole(SceneNode node)
    {
        if (node.Role is null or SceneNodeRole.Transform)
        {
            return node;
        }

        if (node.LocalLinearTrs is { } linear)
        {
            return new SceneNode(node.Name, linear, node.Children, node.MeshIndex, node.ExtrasJson, node.SkinIndex,
                node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Billboard = node.Billboard, RestPoseProvenance = node.RestPoseProvenance,
                WorldComposition = node.WorldComposition, RigidSkinBinding = node.RigidSkinBinding
            };
        }

        if (node.Granny2Transform is { } granny2)
        {
            return new SceneNode(node.Name, granny2, node.Children, node.MeshIndex, node.ExtrasJson, node.SkinIndex,
                node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Billboard = node.Billboard, RestPoseProvenance = node.RestPoseProvenance,
                WorldComposition = node.WorldComposition, RigidSkinBinding = node.RigidSkinBinding
            };
        }

        return node.LocalTrs is { } trs
            ? new SceneNode(node.Name, trs, node.Children, node.MeshIndex, node.ExtrasJson, node.SkinIndex,
                node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Billboard = node.Billboard, RestPoseProvenance = node.RestPoseProvenance,
                WorldComposition = node.WorldComposition, RigidSkinBinding = node.RigidSkinBinding
            }
            : new SceneNode(node.Name, node.LocalTransform, node.Children, node.MeshIndex, node.ExtrasJson,
                node.SkinIndex, node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Billboard = node.Billboard, RestPoseProvenance = node.RestPoseProvenance,
                WorldComposition = node.WorldComposition, RigidSkinBinding = node.RigidSkinBinding
            };
    }

    /// <summary>Returns a mesh unchanged, or a copy whose refused primitives are positions-only primitives.</summary>
    /// <param name="mesh">One source mesh.</param>
    /// <param name="cancellationToken">Cancels the primitive traversal.</param>
    /// <returns>The same mesh when no primitive needs a copy; otherwise a mesh with the same primitive order.</returns>
    private static SceneMesh Positions(SceneMesh mesh, CancellationToken cancellationToken)
    {
        var primitives = new ScenePrimitive[mesh.Primitives.Count];
        var changed = false;
        for (var index = 0; index < primitives.Length; index++)
        {
            var primitive = mesh.Primitives[index];
            primitives[index] = IsRefused(primitive, cancellationToken) ? Positions(primitive) : primitive;
            changed |= !ReferenceEquals(primitives[index], primitive);
        }

        return changed ? new SceneMesh(mesh.Name, primitives, mesh.ExtrasJson, mesh.MorphWeights) : mesh;
    }

    /// <summary>Copies a primitive as the positions-only primitive described on this type.</summary>
    /// <param name="primitive">One primitive the evaluator would refuse.</param>
    /// <returns>A primitive with the same positions, vertex order, indices, influences and morph deltas.</returns>
    private static ScenePrimitive Positions(ScenePrimitive primitive)
    {
        var vertices = new SceneVertex[primitive.Vertices.Count];
        for (var index = 0; index < vertices.Length; index++)
        {
            var vertex = primitive.Vertices[index];
            vertices[index] = vertex with
            {
                Normal = IsUnit(vertex.Normal) ? vertex.Normal : UnitNormal(vertex.Normal),
                Color = Vector4.Clamp(vertex.Color, Vector4.Zero, Vector4.One)
            };
        }

        // The base tangents are not copied, so tangent deltas, which require them, are not copied either.
        var targets = primitive.MorphTargets.Select(static target => target.TangentDeltas is null
            ? target
            : new SceneMorphTarget(target.Name, target.PositionDeltas, target.NormalDeltas, null,
                target.AbsolutePositions));
        return new ScenePrimitive(primitive.Name, vertices, primitive.Indices, null, primitive.ColorEncoding, targets,
            null, primitive.SkinInfluences, null, null, primitive.NormalMode);
    }

    /// <summary>
    ///     Whether source-space pose validation refuses a primitive for a declaration that no compared position reads.
    /// </summary>
    /// <param name="primitive">One source primitive.</param>
    /// <param name="cancellationToken">Cancels the vertex traversal.</param>
    /// <returns>True for source geometry declarations, non-unit normals or tangents, or out-of-range colors.</returns>
    /// <remarks>
    ///     This mirrors the refusals of <c>SceneSourceGeometryValidation</c> and
    ///     <c>SceneValidation.ValidatePrimitive</c> under source-space evaluation, including its exemption of Granny 2
    ///     four-weight skins from the normal test. A refusal it misses is still caught when the evaluator admits the
    ///     comparison, and is then stated.
    /// </remarks>
    private static bool IsRefused(ScenePrimitive primitive, CancellationToken cancellationToken)
    {
        if (primitive.Faces is not null || primitive.PointIndices is not null || primitive.Attributes.Count != 0 ||
            primitive.PrimaryColorAttributeIndex is not null || primitive.Purpose != ScenePrimitivePurpose.Render ||
            primitive.NormalProvenance is not null)
        {
            return true;
        }

        var normals = primitive.NormalMode == SceneNormalMode.Vertex &&
                      primitive.SkinInfluences?.Granny2FourWeightBytes is null;
        for (var index = 0; index < primitive.Vertices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var vertex = primitive.Vertices[index];
            if ((normals && !IsUnit(vertex.Normal)) || vertex.Color != Vector4.Clamp(vertex.Color, Vector4.Zero,
                    Vector4.One))
            {
                return true;
            }
        }

        if (primitive.Tangents is not { } tangents)
        {
            return false;
        }

        foreach (var tangent in tangents.Values)
        {
            if (!IsUnit(new Vector3(tangent.X, tangent.Y, tangent.Z)) || (tangent.W != 1f && tangent.W != -1f))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a direction has unit length within the pose validator's squared-length tolerance.</summary>
    /// <param name="direction">One finite direction.</param>
    /// <returns>True within 0.0001 of squared length one.</returns>
    private static bool IsUnit(Vector3 direction)
    {
        return MathF.Abs(direction.LengthSquared() - 1) <= UnitTolerance;
    }

    /// <summary>Returns a unit normal for a stored normal the validator refuses; positions never read it.</summary>
    /// <param name="normal">One finite stored normal outside unit length, possibly zero.</param>
    /// <returns>The normal's direction at unit length, or +Z when it has no direction in single precision.</returns>
    private static Vector3 UnitNormal(Vector3 normal)
    {
        var length = Math.Sqrt((double)normal.X * normal.X + (double)normal.Y * normal.Y +
                               (double)normal.Z * normal.Z);
        if (length > 0)
        {
            var unit = new Vector3((float)(normal.X / length), (float)(normal.Y / length), (float)(normal.Z / length));
            if (IsUnit(unit))
            {
                return unit;
            }
        }

        return Vector3.UnitZ;
    }
}
