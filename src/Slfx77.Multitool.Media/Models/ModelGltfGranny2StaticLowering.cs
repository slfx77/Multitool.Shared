// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares same-index rest geometry without changing retained native sources or their clips.</summary>
internal static class ModelGltfGranny2StaticLowering
{
    /// <summary>Creates ordinary destination representations; their actual output is certified during preparation.</summary>
    /// <param name="source">The complete structurally valid original document.</param>
    /// <param name="draw">The original-source-bound selected geometry.</param>
    /// <param name="token">Cancels preflight and every source copy.</param>
    /// <returns>A destination-only candidate with identical resource and node indices.</returns>
    /// <exception cref="NotSupportedException">Direction behavior, hierarchy policy or storage exceeds the conversion domain.</exception>
    internal static ModelDocument Prepare(ModelDocument source, ModelGltfDrawPlan draw, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        foreach (var clip in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (clip.EulerRotationTracks.Count != 0 || clip.TransformBases.Count != 0 ||
                clip.MorphTracks.Count != 0 || clip.MorphTargetTracks.Count != 0)
            {
                throw new NotSupportedException(
                    "Granny 2 geometry conversion requires separate Euler, basis and morph evidence; complete clips cannot be dropped.");
            }
        }

        if (source.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw new NotSupportedException("Static Granny 2 conversion exceeds the hierarchy node allowance.");
        }

        long bytes = 0;
        foreach (var mesh in source.Meshes)
        {
            foreach (var primitive in mesh.Primitives)
            {
                token.ThrowIfCancellationRequested();
                if (primitive.SkinInfluences?.Granny2FourWeightBytes is null)
                {
                    continue;
                }

                bytes = checked(bytes + primitive.Vertices.Count * 200L + primitive.Indices.Count * 4L);
                if (bytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
                {
                    throw new NotSupportedException(
                        "Static Granny 2 destination geometry exceeds the existing working allowance.");
                }
            }
        }

        foreach (var mesh in draw.UsedMeshIndices)
        {
            foreach (var primitive in draw.KeptPrimitiveIndices[mesh])
            {
                token.ThrowIfCancellationRequested();
                var value = source.Meshes[mesh].Primitives[primitive];
                if (value.MorphTargets.Count != 0 || value.Tangents is not null ||
                    value.NormalMode != SceneNormalMode.Vertex)
                {
                    throw new NotSupportedException(
                        "Static Granny 2 conversion requires authored vertex normals without morphs or tangent bases; these features require separate deformation evidence.");
                }

                foreach (var vertex in value.Vertices)
                {
                    token.ThrowIfCancellationRequested();
                    if (vertex.Normal == Vector3.Zero)
                    {
                        throw new NotSupportedException(
                            "Static Granny 2 conversion cannot reconstruct an absent source normal.");
                    }
                }
            }
        }

        var nodes = new SceneNode[source.Nodes.Count];
        for (var index = 0; index < nodes.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = source.Nodes[index];
            if (node.Presentation is not null || node.Billboard is not null ||
                node.WorldComposition != SceneWorldComposition.Standard)
            {
                throw new NotSupportedException(
                    "Static Granny 2 conversion does not yet combine camera presentation or another native hierarchy policy.");
            }

            if (node.RigidSkinBinding is { } binding)
            {
                var skin = source.Skins[binding.SkinIndex];
                if (source.Nodes[skin.JointNodeIndices[binding.JointIndex]].Granny2Transform is null)
                {
                    throw new NotSupportedException(
                        "Static rigid palette lowering currently requires the selected joint's qualified Granny 2 frame.");
                }

                var inverse = skin.BindMode == SceneSkinBindMode.JointLocalIdentity
                    ? Matrix4x4.Identity
                    : skin.InverseBindMatrices[binding.JointIndex];
                // This is only the ordinary destination candidate. Its complete world is compared with the
                // published original palette world; no generic product replaces the authoritative source.
                nodes[index] = new SceneNode(node.Name, inverse, node.Children, node.MeshIndex, node.ExtrasJson,
                        morphWeights: node.MorphWeights, cameraIndex: node.CameraIndex)
                    { Visible = node.Visible, Role = node.Role, RestPoseProvenance = node.RestPoseProvenance };
                continue;
            }

            nodes[index] = node.Granny2Transform is { } frame
                ? new SceneNode(node.Name, frame.ComposeWorld(Matrix4x4.Identity, token), node.Children, node.MeshIndex,
                        node.ExtrasJson, node.SkinIndex, morphWeights: node.MorphWeights, cameraIndex: node.CameraIndex)
                    { Visible = node.Visible, Role = node.Role, RestPoseProvenance = node.RestPoseProvenance }
                : node;
        }

        var meshes = new SceneMesh[source.Meshes.Count];
        for (var index = 0; index < meshes.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var mesh = source.Meshes[index];
            meshes[index] = new SceneMesh(mesh.Name, mesh.Primitives.Select(primitive => Ordinary(primitive, token)),
                mesh.ExtrasJson, mesh.MorphWeights);
        }

        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, nodes, meshes, source.Materials,
                source.Images, source.Samplers, source.Animations, source.DefaultSceneIndex, source.SourceIdentity,
                source.ExtrasJson, source.Skins, source.Diagnostics, source.Units, source.SourceBasis,
                source.NativeStates, source.LayerSets, source.Palettes, source.Cameras)
            { SourceProvenance = source.SourceProvenance, ReflectedFaces = source.ReflectedFaces };
    }

    /// <summary>Copies raw slots into an ordinary candidate while retaining original source attributes and provenance.</summary>
    /// <param name="source">The immutable source primitive.</param>
    /// <param name="token">Cancels traversal and publication.</param>
    /// <returns>The original ordinary primitive or a destination-only four-slot copy.</returns>
    private static ScenePrimitive Ordinary(ScenePrimitive source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (source.SkinInfluences is not { Granny2FourWeightBytes: not null } skin)
        {
            return source;
        }

        var positive = new HashSet<int>();
        for (var vertex = 0; vertex < source.Vertices.Count; vertex++)
        {
            token.ThrowIfCancellationRequested();
            if (!ModelGltfSignedLanes.Classify(skin, vertex, positive).Valid)
            {
                throw new NotSupportedException(
                    "Static Granny 2 GLB conversion requires positive total weight and distinct positive joint slots; duplicate-slot conversion is not implemented.");
            }
        }

        return new ScenePrimitive(source.Name, source.Vertices, source.Indices, source.MaterialIndex,
            source.ColorEncoding, source.MorphTargets, source.ExtrasJson,
            new SceneSkinInfluences(skin.InfluencesPerVertex, skin.JointIndices, skin.Weights), source.Tangents,
            source.AdditionalTextureCoordinates, source.NormalMode)
        {
            Faces = source.Faces, PointIndices = source.PointIndices, Attributes = source.Attributes,
            PrimaryColorAttributeIndex = source.PrimaryColorAttributeIndex, Purpose = source.Purpose,
            NormalProvenance = source.NormalProvenance
        };
    }

    /// <summary>Reserves source-indexed evidence keys before numerical preparation.</summary>
    /// <param name="source">The original native source.</param>
    /// <param name="savedPose">The saved-pose clip selection admission made for this source.</param>
    /// <param name="token">Cancels feature enumeration.</param>
    /// <returns>Explicit pending rest geometry bounds and nonexecuting source retention rows.</returns>
    /// <remarks>
    ///     No per-clip geometry row is reserved: clip positions and normals are measured in the saved file and reported
    ///     in the document's saved-pose rows (<see cref="ModelGlbSavedPoseFidelity" /> and
    ///     <see cref="ModelGlbSavedNormalFidelity" />), which admission plans separately. The retention text claims
    ///     that measurement only when the selection samples a clip, and says that clip positions and normals are not
    ///     measured when clips are written and none is sampled.
    /// </remarks>
    internal static IEnumerable<ModelFidelityRow> Rows(ModelDocument source, ModelGlbSavedPoseSelection savedPose,
        CancellationToken token)
    {
        var clips = savedPose.WrittenClips.Count == 0
            ? " No clip normal, native lighting or pixel equivalence is implied, and a clip normal that becomes " +
              "undefined where a clip's transform is singular is not detected."
            : savedPose.IsUnmeasured
                ? " Clip positions are not measured in the saved file; the saved-pose row states why. Clip normals " +
                  "are not measured either, as the saved-pose normal row states. No native lighting or pixel " +
                  "equivalence is implied."
                : " Clip positions of the sampled clips are measured in the saved file and reported in the " +
                  "saved-pose row, which names any written clip that is not sampled; their normal directions are " +
                  "measured at the same times and reported in the saved-pose normal row, where a source normal " +
                  "that is undefined at a sampled time is counted, not compared. No native lighting or pixel " +
                  "equivalence is implied.";
        foreach (var row in ModelGltfGranny2Admission.Rows(source, token))
        {
            yield return new ModelFidelityRow(row.Target, row.FeatureId, ModelFidelityOutcome.Metadata,
                source.Animations.Count == 0 ? "granny2.static-source-retained" : "granny2.animated-source-retained",
                "Original Granny 2 flags, precision, frame bits, curves, clocks, palette bindings, ordered byte " +
                "influences and unnormalized local normals are retained as nonexecuting source metadata. Separate " +
                "rest position and normal rows qualify ordinary rest output." + clips);
        }

        foreach (var feature in new[] { "position", "normal", "normal-length" })
        {
            yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document),
                "transform/granny2-static-" + feature, null, "granny2.static-" + feature,
                "The actual native static deformation must be compared with the complete written destination before publication; no animation or pixel equivalence is implied.");
        }
    }
}
