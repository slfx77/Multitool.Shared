// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Bounds native raw-matrix document worlds against Blender's direct-matrix hierarchy over rest and every clip.</summary>
/// <remarks>
///     Only one phase and one channel's derived buffers are retained at a time. Source controls and clip identities
///     remain unchanged. This is output-space matrix evidence, not skinning, action blending, vertex or pixel fidelity.
///     A clip with a Granny SRT channel that was lowered by measured deviation has no local bound; it is left out of
///     the proof, counted, and named by the node rows, rather than refusing the export.
/// </remarks>
internal sealed class BlendGrannyHierarchyProof
{
    /// <summary>Maximum original-node visits across rest and all clips, checked before allocating phase arrays.</summary>
    internal const int MaximumNodePhaseVisits = 1_048_576;

    /// <summary>Publishes private per-node maxima after every required phase has a finite certificate.</summary>
    /// <param name="errors">Complete output-space absolute matrix-component bounds in original-node order.</param>
    /// <param name="phaseCount">The included rest phase plus every original clip.</param>
    /// <param name="sampledClipCount">The clips left out because a channel was sampled.</param>
    private BlendGrannyHierarchyProof(double[] errors, int phaseCount, int sampledClipCount)
    {
        MaximumAbsoluteComponentErrors = Array.AsReadOnly(errors);
        PhaseCount = phaseCount;
        SampledClipCount = sampledClipCount;
    }

    /// <summary>Maximum complete source-versus-destination matrix-component error for each original node over every phase.</summary>
    internal IReadOnlyList<double> MaximumAbsoluteComponentErrors { get; }

    /// <summary>The original clip count plus one independent true-rest phase.</summary>
    internal int PhaseCount { get; }

    /// <summary>The clips left out of the bound because a Granny SRT channel was sampled, not certified.</summary>
    internal int SampledClipCount { get; }

    /// <summary>Certifies eligible complete scenes without carrying an animated local value into an absent-track clip.</summary>
    /// <param name="document">The structurally validated source with at least one native hierarchy policy.</param>
    /// <param name="parents">Original parent indices gathered once by the caller.</param>
    /// <param name="optionScale">The same output scale used by the package and verified conversion root.</param>
    /// <param name="token">Cancels source scans, local conversion and hierarchy propagation.</param>
    /// <returns>An immutable aggregate only after every original node and phase is bounded.</returns>
    /// <exception cref="NotSupportedException">A layout, animation path, work extent or finite bound is unsupported.</exception>
    internal static BlendGrannyHierarchyProof Analyze(ModelDocument document, IReadOnlyList<int?> parents,
        double optionScale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var phaseCount = (long)document.Animations.Count + 1;
        if (document.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes ||
            phaseCount > MaximumNodePhaseVisits || document.Nodes.Count * phaseCount > MaximumNodePhaseVisits)
        {
            throw new NotSupportedException(
                "Native Blender hierarchy certification exceeds 1,048,576 node-phase visits or 65,536 nodes.");
        }

        var rest = new SceneAffineMatrixEnvelope[document.Nodes.Count];
        for (var index = 0; index < rest.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            if (node.Billboard is not null || BlendBillboardConstraints.IsCameraFacing(node))
            {
                throw Unsupported(index, "camera-facing or billboard transforms require a separate local certificate");
            }

            // The certified native layout stores this exact Float32 matrix on parent-inverse,
            // including when authored TRS is retained beside it as source metadata. No Blender
            // quaternion/scale evaluation is substituted. The all-clip guard below is essential:
            // component or basis animation requires its own distinct destination layout proof.
            rest[index] = SceneAffineMatrixEnvelope.FromMatrix(node.LocalTransform);
        }

        foreach (var clip in document.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (clip.TransformTracks.Count != 0 || clip.EulerRotationTracks.Count != 0 ||
                clip.TransformBases.Count != 0)
            {
                throw new NotSupportedException(
                    "Native Blender hierarchy certification does not yet bound component, Euler or transform-basis animation. Every clip is retained; package execution is refused.");
            }

            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.GrannySrt is null)
                {
                    throw Unsupported(track.NodeIndex,
                        "ordinary matrix animation requires its own destination local certificate");
                }
            }
        }

        var output = BlendRootPrecision.Context(document, optionScale);
        var errors = new double[document.Nodes.Count];
        // Rest has no channel, so it is always bounded.
        _ = Accumulate(document, parents, rest, null, output, errors, token);
        var sampled = 0;
        foreach (var clip in document.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (!Accumulate(document, parents, rest, clip, output, errors, token))
            {
                sampled++;
            }
        }

        return new BlendGrannyHierarchyProof(errors, (int)phaseCount, sampled);
    }

    /// <summary>Constructs one independent rest-or-clip hierarchy and merges its bounds before releasing the phase buffers.</summary>
    /// <param name="document">The unchanged source.</param>
    /// <param name="parents">Its original topology.</param>
    /// <param name="rest">Exact true-rest local envelopes.</param>
    /// <param name="clip">Null for rest, otherwise one complete clip.</param>
    /// <param name="output">The conditional evaluated-root proof enforced by the importer.</param>
    /// <param name="maximumErrors">The private per-original-node aggregate.</param>
    /// <param name="token">Cancels bounded work.</param>
    /// <returns>False, with nothing merged, when a channel of the clip was sampled and has no local bound.</returns>
    private static bool Accumulate(ModelDocument document, IReadOnlyList<int?> parents,
        SceneAffineMatrixEnvelope[] rest, SceneAnimation? clip, SceneHierarchyOutputTransform output,
        double[] maximumErrors, CancellationToken token)
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var nodes = new SceneHierarchyConversionNode[rest.Length];
        for (var index = 0; index < nodes.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            nodes[index] = new SceneHierarchyConversionNode(parents[index], rest[index], 0, [identity, rest[index]],
                document.Nodes[index].WorldComposition);
        }

        if (clip is not null)
        {
            var duration = BlendAnimationAdmission.Duration(clip, token);
            for (var index = 0; index < clip.MatrixTracks.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                var track = clip.MatrixTracks[index];
                var view = new BlendAnimationCurve("matrix-tracks", index, track.NodeIndex, "LocalMatrix", 0, 16,
                    track.Times, [], SceneInterpolation.Linear, SceneAnimationChannelState.Keyed, null,
                    null, null, track.SourcePolicy, track, duration, ClipClock: clip.Clock, TrackClock: track.Clock);
                var local = BlendGrannySrtDestinationCertificate.Analyze(view, token);
                if (!local.Source.IsCertified)
                {
                    return false;
                }

                nodes[track.NodeIndex] = new SceneHierarchyConversionNode(parents[track.NodeIndex],
                    local.SourceRuntimeLocalEnvelope, local.CompleteAbsoluteLocalError,
                    [identity, local.RuntimeLocalEnvelope], SceneWorldComposition.Granny1Pc53);
            }
        }

        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        for (var index = 0; index < proof.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            maximumErrors[index] = Math.Max(maximumErrors[index], proof[index].MaximumAbsoluteComponentError);
        }

        return true;
    }

    /// <summary>Preserves the exact unsupported node identity without suggesting that a missing local proof is a dropped clip.</summary>
    /// <param name="node">The original index.</param>
    /// <param name="reason">The concrete missing proof.</param>
    /// <returns>The refusal propagated to indexed inspectable plan rows.</returns>
    private static NotSupportedException Unsupported(int node, string reason)
    {
        return new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
            $"Node {node}: {reason}. No complete output-space hierarchy bound is established."));
    }
}
