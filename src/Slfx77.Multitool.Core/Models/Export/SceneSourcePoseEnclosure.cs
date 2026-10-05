// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains complete source-space pose ranges for one document, clip and inclusive output-time window.</summary>
/// <remarks>These source ranges do not establish destination interpolation, normal transport or pixel fidelity.
/// They cover stored Float32 output instants and do not admit morph/property sampling or deformation.
/// Any ordinary animated local ranges retain the supplying callback's whole-window correctness premise.</remarks>
public sealed class SceneSourcePoseEnclosure
{
    private readonly ReadOnlyMemory<int> _parents;

    /// <summary>Publishes exclusively owned result arrays after all source operations and cancellation checks finish.</summary>
    /// <param name="document">The exact validated source document.</param>
    /// <param name="animationIndex">The original clip identity, or null for the unchanged rest pose.</param>
    /// <param name="startSeconds">Inclusive output-time start.</param><param name="stopSeconds">Inclusive output-time end.</param>
    /// <param name="locals">Complete stored local matrix ranges.</param><param name="worlds">Complete stored world ranges.</param>
    /// <param name="skins">Immutable complete palettes in original skin/joint order.</param>
    /// <param name="frames">Current native frame ranges, including absent-track rest frames.</param>
    /// <param name="parents">The same source evaluator's immutable validated parent buffer, shared without copying.</param>
    /// <remarks>Arrays are transferred by the internal producer and never borrowed from public callers.
    /// Wrapping takes O(1) time and space; all arrays and palette wrappers are already complete.</remarks>
    internal SceneSourcePoseEnclosure(ModelDocument document, int? animationIndex, float startSeconds, float stopSeconds,
        SceneAffineMatrixEnvelope[] locals, SceneAffineMatrixEnvelope[] worlds,
        IReadOnlyList<SceneAffineMatrixEnvelope>[] skins, SceneGranny2FrameBounds?[] frames, ReadOnlyMemory<int> parents)
    {
        Document = document;
        AnimationIndex = animationIndex;
        StartSeconds = startSeconds;
        StopSeconds = stopSeconds;
        LocalMatrices = Array.AsReadOnly(locals);
        WorldMatrices = Array.AsReadOnly(worlds);
        SkinMatrices = Array.AsReadOnly(skins);
        NativeFrames = Array.AsReadOnly(frames);
        _parents = parents;
    }

    /// <summary>The unchanged source identity; declared units and basis remain uninterpreted.</summary>
    public ModelDocument Document { get; }
    /// <summary>The original animation index, or null for rest.</summary>
    public int? AnimationIndex { get; }
    /// <summary>The inclusive stored Float32 output-time start.</summary>
    public float StartSeconds { get; }
    /// <summary>The inclusive stored Float32 output-time end.</summary>
    public float StopSeconds { get; }
    /// <summary>Stored local outputs in original node order, including executed native local composites.</summary>
    public IReadOnlyList<SceneAffineMatrixEnvelope> LocalMatrices { get; }
    /// <summary>Complete source worlds in original node order, including rigid palette replacements.</summary>
    public IReadOnlyList<SceneAffineMatrixEnvelope> WorldMatrices { get; }
    /// <summary>Complete skin composites in original skin and joint order.</summary>
    public IReadOnlyList<IReadOnlyList<SceneAffineMatrixEnvelope>> SkinMatrices { get; }
    /// <summary>Current native frames, with null entries for nodes without a native frame.</summary>
    public IReadOnlyList<SceneGranny2FrameBounds?> NativeFrames { get; }

    /// <summary>Reads a validated original parent for a node already admitted by an internal point query.</summary>
    /// <param name="nodeIndex">The original node index within this enclosure's immutable document.</param>
    /// <returns>The parent index, or minus one for an original root.</returns>
    internal int GetParentIndex(int nodeIndex) => _parents.Span[nodeIndex];
}
