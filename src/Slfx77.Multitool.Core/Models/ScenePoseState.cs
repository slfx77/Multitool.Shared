using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>One private numeric buffer bank; an unpublished bank may be overwritten after a failed sample.</summary>
internal sealed class ScenePoseState
{
    /// <summary>Allocates the already budgeted arrays without publishing a partly constructed state.</summary>
    /// <param name="document">Validated immutable source.</param>
    /// <param name="instances">The selected scene's exact draw instances.</param>
    /// <param name="maximumAnimationLayers">The preflighted capacity of the published layer identities.</param>
    /// <param name="hasTransformBases">Whether complete per-layer component sampling requires node scratch.</param>
    /// <param name="hasMorphTargetTracks">Whether morph layers require an independent accumulated weight per target.</param>
    /// <param name="hasPropertyTracks">Whether typed property values and their mixing weights are allocated.</param>
    /// <param name="hasGrannySrtTracks">Whether native parent arithmetic requires per-node participation flags.</param>
    /// <param name="hasGranny2Frames">Whether the document retains complete Granny 2 rest or sampled frames.</param>
    /// <param name="cancellationToken">Cancellation observed between individual allocations.</param>
    internal ScenePoseState(ModelDocument document, IReadOnlyList<ScenePoseInstance> instances,
        int maximumAnimationLayers,
        bool hasTransformBases, bool hasMorphTargetTracks, bool hasPropertyTracks, bool hasGrannySrtTracks,
        bool hasGranny2Frames,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Properties = hasPropertyTracks ? new ScenePropertyPoseState(document, cancellationToken) : null;
        LocalMatrices = new Matrix4x4[document.Nodes.Count];
        WorldMatrices = new Matrix4x4[document.Nodes.Count];
        Components = new SceneTrs[document.Nodes.Count];
        LayerComponents = new SceneTrs[hasTransformBases ? document.Nodes.Count : 0];
        AnimationLayers = new SceneAnimationLayerBuffer(maximumAnimationLayers);
        var animatedNodeCount = document.Animations.Count == 0 ? 0 : document.Nodes.Count;
        BlendWeights = new ScenePoseBlendWeights[animatedNodeCount];
        LayerTargets = new byte[animatedNodeCount];
        GrannyWorldComposition = new byte[hasGrannySrtTracks ? document.Nodes.Count : 0];
        Granny2Frames = new SceneGranny2Frame?[hasGranny2Frames ? document.Nodes.Count : 0];
        MorphWeights = new float[document.Nodes.Count][];
        MorphTargetBlendWeights = new double[hasMorphTargetTracks ? document.Nodes.Count : 0][];
        var maximumMorphTargets = 0;
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = document.Nodes[node].MeshIndex is { } mesh
                ? document.Meshes[mesh].Primitives[0].MorphTargets.Count
                : 0;
            MorphWeights[node] = new float[count];
            if (hasMorphTargetTracks)
            {
                MorphTargetBlendWeights[node] = new double[count];
            }

            maximumMorphTargets = Math.Max(maximumMorphTargets, count);
        }

        MorphScratch = new float[document.Animations.Count == 0 ? 0 : maximumMorphTargets];
        SkinMatrices = new Matrix4x4[document.Skins.Count][];
        for (var skin = 0; skin < document.Skins.Count; skin++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SkinMatrices[skin] = new Matrix4x4[document.Skins[skin].JointNodeIndices.Count];
        }

        Positions = new Vector3[instances.Count][];
        for (var instance = 0; instance < instances.Count; instance++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var identity = instances[instance];
            Positions[instance] = new Vector3[document.Meshes[identity.MeshIndex].Primitives[identity.PrimitiveIndex]
                .Vertices.Count];
        }
    }

    /// <summary>Local matrices indexed by the original document node.</summary>
    internal Matrix4x4[] LocalMatrices { get; }

    /// <summary>World matrices indexed by the original document node.</summary>
    internal Matrix4x4[] WorldMatrices { get; }

    /// <summary>Working authored components; matrix-only nodes never consume these values.</summary>
    internal SceneTrs[] Components { get; }

    /// <summary>Independent per-layer component samples, allocated only for documents with transform bases.</summary>
    internal SceneTrs[] LayerComponents { get; }

    /// <summary>Working node-targeted morph vectors, including nodes outside the selected scene.</summary>
    internal float[][] MorphWeights { get; }

    /// <summary>Independent per-target layer totals, empty for documents retaining the legacy whole-vector path.</summary>
    internal double[][] MorphTargetBlendWeights { get; }

    /// <summary>Optional typed property bank, published with matrices and deformed positions.</summary>
    internal ScenePropertyPoseState? Properties { get; }

    /// <summary>Inverse-bind times joint-world matrices, in each source palette's order.</summary>
    internal Matrix4x4[][] SkinMatrices { get; }

    /// <summary>World-space positions for each selected instance, preserving its vertex order.</summary>
    internal Vector3[][] Positions { get; }

    /// <summary>Private per-node weights reused across layered samples.</summary>
    internal ScenePoseBlendWeights[] BlendWeights { get; }

    /// <summary>Private per-node transform ownership flags and transient per-layer sampling markers.</summary>
    internal byte[] LayerTargets { get; }

    /// <summary>Reset per sample; a positive typed source contribution selects native parent matrix arithmetic.</summary>
    /// <remarks>Layered local matrices retain Shared's declared elementwise blending, not native Granny layer blending.</remarks>
    internal byte[] GrannyWorldComposition { get; }

    /// <summary>Complete rest or single-control Granny 2 frames, reset per sample and consumed directly by world composition.</summary>
    internal SceneGranny2Frame?[] Granny2Frames { get; }

    /// <summary>Private maximum-width morph channel sampling scratch.</summary>
    internal float[] MorphScratch { get; }

    /// <summary>Copied layer identities published atomically with this bank.</summary>
    internal SceneAnimationLayerBuffer AnimationLayers { get; }

    /// <summary>Whether this bank was sampled through the simultaneous-layer API.</summary>
    internal bool IsLayeredPose { get; set; }

    /// <summary>Index of a directly sampled clip, or null for rest and layered evaluation.</summary>
    internal int? ClipIndex { get; set; }

    /// <summary>Absolute clip-local sample time; zero for rest.</summary>
    internal float SampleTimeSeconds { get; set; }

    /// <summary>Independent absolute presentation time published with this bank; zero for rest.</summary>
    internal double PresentationTimeSeconds { get; set; }

    /// <summary>Unmodified authored clip duration, which does not clamp sample time.</summary>
    internal float? AuthoredDurationSeconds { get; set; }

    /// <summary>Successful publication number assigned immediately before publication.</summary>
    internal long Version { get; set; }
}
