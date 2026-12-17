// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers static affine matrices into ordinary glTF helper nodes with measured, bounded rounding.</summary>
internal static class ModelGltfAffineLowering
{
    /// <summary>The largest admitted local linear-component relative reconstruction error.</summary>
    internal const double MaximumRelativeError = 1e-5;

    /// <summary>The document feature resolved after every affected static world position is measured.</summary>
    internal const string PositionFeatureId = "transform/static-world-positions";

    /// <summary>Factors matrix-only nodes without reading pixels, geometry payloads or changing source transforms.</summary>
    /// <param name="source">The structurally validated original node domain.</param>
    /// <param name="limitations">Receives singular, unstable or oversized factorization limitations.</param>
    /// <param name="token">Cancels between constant-work matrix factorizations.</param>
    /// <param name="animatedNodes">Nodes whose rest defaults are admitted by the dedicated animated factorization stage.</param>
    /// <returns>Frozen recipes whose appended helper indices follow source-node order.</returns>
    internal static IReadOnlyDictionary<int, ModelGltfAffineNode> Plan(ModelDocument source,
        ICollection<string> limitations, CancellationToken token, IReadOnlySet<int>? animatedNodes = null)
    {
        var result = new Dictionary<int, ModelGltfAffineNode>();
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[index].Granny2Transform is not null || source.Nodes[index].RigidSkinBinding is not null)
            {
                limitations.Add(ModelGltfGranny2Admission.Limitation);
                continue;
            }

            if (animatedNodes?.Contains(index) == true || !RequiresLowering(source.Nodes[index]))
            {
                continue;
            }

            if (source.Nodes.Count + (long)result.Count >= 65536)
            {
                limitations.Add("Static affine lowering exceeds its 65,536-node measurement domain.");
                break;
            }

            var matrix = source.Nodes[index].LocalTransform;
            if (!ModelGltfAffineFactorization.TryFactor(matrix, out var child, out var parent, out var error))
            {
                limitations.Add("A static matrix is singular, ill-conditioned or has no finite two-TRS factorization.");
                continue;
            }

            var relative = error / LinearMagnitude(matrix);
            if (!double.IsFinite(relative) || relative > MaximumRelativeError)
            {
                limitations.Add("A static matrix exceeds the two-TRS local reconstruction budget.");
                continue;
            }

            result.Add(index,
                new ModelGltfAffineNode(source.Nodes.Count + result.Count, child, parent, error, relative));
        }

        return new ReadOnlyDictionary<int, ModelGltfAffineNode>(result);
    }

    /// <summary>Identifies matrix-only inputs rejected by either the pinned graph library or glTF validator.</summary>
    /// <param name="node">The original node with its authored representation intact.</param>
    /// <returns>Whether a separate affine lowering recipe is required.</returns>
    internal static bool RequiresLowering(SceneNode node)
    {
        return node.LocalTrs is null && !ModelGltfMatrixAdmission.IsValid(node.LocalTransform);
    }

    /// <summary>Reports float32 reconstruction independently from the pending static geometry measurement.</summary>
    /// <param name="index">The original node index.</param>
    /// <param name="recipe">The measured factorization, or null for unsupported source matrices.</param>
    /// <param name="granny2Candidate">Whether the factored matrix is a flags-aware native destination candidate.</param>
    /// <returns>A source-indexed approximation or explicit unsupported row.</returns>
    internal static ModelFidelityRow NodeRow(int index, ModelGltfAffineNode? recipe, bool granny2Candidate = false)
    {
        var retained = granny2Candidate
            ? "The flags-aware destination candidate matrix is retained in multitoolAffineTransforms; original frame fields are retained separately in multitoolGranny2StaticSources"
            : "The original matrix is retained in multitoolAffineTransforms";
        return recipe is null
            ? new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "transform/matrix",
                ModelFidelityOutcome.Degraded,
                "transform.affine-factorization-unsupported",
                "The original matrix is retained by the input. A bounded, finite two-TRS factorization is unavailable; this item cannot be published by the GLB writer.")
            : new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "transform/matrix",
                ModelFidelityOutcome.Approximated,
                "transform.affine-two-trs",
                FormattableString.Invariant(
                    $"The original node retains its mesh, skin, children and animation identity beneath helper {recipe.HelperNodeIndex}. Two stored TRS transforms reproduce its affine matrix with maximum absolute element error {recipe.MaximumElementError:R}. {retained}; static geometry is measured separately. This local bound does not establish animated or normal-direction error."),
                new ModelFidelityBounds("local linear matrix maximum element error / largest source linear element",
                    "ratio",
                    MaximumRelativeError, recipe.RelativeElementError));
    }

    /// <summary>Creates the fixed document-level measurement row before or after bounded static preparation.</summary>
    /// <param name="options">The requested output multiplier, also scaling the position budget.</param>
    /// <param name="observed">The actual static displacement, or null before preparation.</param>
    /// <returns>A pending or measured approximation in the explicitly arithmetic output coordinate domain.</returns>
    internal static ModelFidelityRow PositionRow(ModelConvertOptions options, double? observed = null)
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), PositionFeatureId,
            observed is null ? null : ModelFidelityOutcome.Approximated,
            observed is null ? "transform.affine-static-pending" : "transform.affine-static-measured",
            "Static node origins and selected instance positions, including default morphs and every skin influence, are compared before and after helper insertion. The declared unit factor and output multiplier are applied once. Unknown source units remain unverified; this is an arithmetic output-coordinate bound, not an animation, normal or rendered-image guarantee.",
            new ModelFidelityBounds("static output position displacement from affine helper rounding",
                "output-coordinate units",
                0.0005 * options.Scale, observed));
    }

    /// <summary>Rewrites only hierarchy edges and matrix representations while retaining original node and palette indices.</summary>
    /// <param name="source">Prepared geometry and resource bindings before coordinate conversion.</param>
    /// <param name="recipes">Source-indexed recipes produced from the original node matrices.</param>
    /// <param name="token">Cancels hierarchy copying and helper insertion.</param>
    /// <returns>A derived document with the same geometry, skins and standard animation channels.</returns>
    internal static ModelDocument Apply(ModelDocument source, IReadOnlyDictionary<int, ModelGltfAffineNode> recipes,
        CancellationToken token)
    {
        if (recipes.Count == 0)
        {
            return source;
        }

        var nodes = new List<SceneNode>(checked(source.Nodes.Count + recipes.Count));
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = source.Nodes[index];
            var children = Map(node.Children, recipes, token);
            if (node.RigidSkinBinding is not null && recipes.ContainsKey(index))
            {
                throw new NotSupportedException(
                    "An affine helper cannot replace an explicit rigid palette binding before source lowering.");
            }

            if (node.Granny2Transform is { } granny2)
            {
                if (recipes.ContainsKey(index))
                {
                    throw new NotSupportedException(ModelGltfGranny2Admission.Limitation);
                }

                nodes.Add(new SceneNode(node.Name, granny2, children, node.MeshIndex, node.ExtrasJson,
                    node.SkinIndex, node.Presentation, node.MorphWeights, node.CameraIndex)
                {
                    Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                    RestPoseProvenance = node.RestPoseProvenance, WorldComposition = node.WorldComposition,
                    RigidSkinBinding = node.RigidSkinBinding
                });
                continue;
            }

            var trs = recipes.TryGetValue(index, out var recipe) ? recipe.Child : node.LocalTrs;
            nodes.Add(trs is { } value
                ? new SceneNode(node.Name, value, children, node.MeshIndex, node.ExtrasJson,
                    node.SkinIndex, node.Presentation, node.MorphWeights, node.CameraIndex)
                {
                    Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                    WorldComposition = node.WorldComposition, RigidSkinBinding = node.RigidSkinBinding
                }
                : new SceneNode(node.Name, node.LocalTransform, children, node.MeshIndex, node.ExtrasJson,
                    node.SkinIndex, node.Presentation, node.MorphWeights, node.CameraIndex)
                {
                    Visible = node.Visible, Role = node.Role, Billboard = node.Billboard,
                    WorldComposition = node.WorldComposition, RigidSkinBinding = node.RigidSkinBinding
                });
        }

        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!recipes.TryGetValue(index, out var recipe))
            {
                continue;
            }

            if (recipe.HelperNodeIndex != nodes.Count)
            {
                throw new InvalidDataException("Affine helper indices do not match their planned source domain.");
            }

            nodes.Add(new SceneNode("multitool affine/" + index.ToString(CultureInfo.InvariantCulture), recipe.Parent,
                [index]));
        }

        var scenes = new List<SceneDefinition>(source.Scenes.Count);
        foreach (var scene in source.Scenes)
        {
            token.ThrowIfCancellationRequested();
            scenes.Add(new SceneDefinition(scene.Name, Map(scene.RootNodeIndices, recipes, token), scene.ExtrasJson));
        }

        return new ModelDocument(source.SourceFormat, source.Name, scenes, nodes, source.Meshes, source.Materials,
                source.Images, source.Samplers, source.Animations, source.DefaultSceneIndex, source.SourceIdentity,
                source.ExtrasJson, source.Skins, source.Diagnostics, source.Units, source.SourceBasis,
                source.NativeStates, source.LayerSets, source.Palettes, source.Cameras)
            { SourceProvenance = source.SourceProvenance };
    }

    /// <summary>Redirects ordered ancestry edges through existing helper parents without changing child identities.</summary>
    /// <param name="indices">Source children or scene roots.</param>
    /// <param name="recipes">The unique source-node to helper mapping.</param>
    /// <param name="token">Cancels per edge.</param>
    /// <returns>The complete ordered mapped index array.</returns>
    private static int[] Map(IReadOnlyList<int> indices, IReadOnlyDictionary<int, ModelGltfAffineNode> recipes,
        CancellationToken token)
    {
        var result = new int[indices.Count];
        for (var index = 0; index < result.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            result[index] = recipes.TryGetValue(indices[index], out var recipe)
                ? recipe.HelperNodeIndex
                : indices[index];
        }

        return result;
    }

    /// <summary>Measures the scale of the actual source linear map without including a potentially huge translation.</summary>
    /// <param name="matrix">The finite nonsingular original affine matrix.</param>
    /// <returns>The largest absolute linear component, positive for every admitted input.</returns>
    private static double LinearMagnitude(Matrix4x4 matrix)
    {
        ReadOnlySpan<float> values = stackalloc float[9]
        {
            matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23,
            matrix.M31, matrix.M32, matrix.M33
        };
        double maximum = 0;
        foreach (var value in values)
        {
            maximum = Math.Max(maximum, Math.Abs((double)value));
        }

        return maximum;
    }
}
