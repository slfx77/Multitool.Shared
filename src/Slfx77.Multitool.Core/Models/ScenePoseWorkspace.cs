using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Caller-owned double buffers for one evaluator and one selected scene.</summary>
/// <remarks>
///     Output memory is read-only and borrowed until the next successful evaluation. Copy it to retain a
///     historical pose. Failed or canceled evaluations leave the published data and version unchanged.
///     Do not concurrently read and evaluate this workspace; concurrent or reentrant evaluation is rejected.
///     A workspace cannot be used with another evaluator, even for the same source document.
///     No normal or tangent transformation is implied by the position output.
/// </remarks>
public sealed class ScenePoseWorkspace
{
    private int _evaluating;
    private ScenePoseState? _published;
    private ScenePoseState? _spare;
    private ScenePoseState _working;

    /// <summary>Allocates two private banks after the evaluator has checked the numeric payload budget.</summary>
    /// <param name="owner">The sole evaluator allowed to fill this workspace.</param>
    /// <param name="sceneIndex">The exact selected source scene index.</param>
    /// <param name="instances">Selected draw instances in source node/primitive order.</param>
    /// <param name="bufferByteCount">Numeric array payload in both banks, excluding managed headers.</param>
    /// <param name="maximumAnimationLayers">Maximum retained entries per bank, including repeated clip identities.</param>
    /// <param name="cancellationToken">Cancellation checked during allocation.</param>
    internal ScenePoseWorkspace(ScenePoseEvaluator owner, int sceneIndex, ScenePoseInstance[] instances,
        long bufferByteCount, int maximumAnimationLayers, CancellationToken cancellationToken)
    {
        Owner = owner;
        SceneIndex = sceneIndex;
        Instances = Array.AsReadOnly(instances);
        BufferByteCount = bufferByteCount;
        MaxAnimationLayers = maximumAnimationLayers;
        _working = new ScenePoseState(owner.Document, instances, maximumAnimationLayers, owner.HasTransformBases,
            owner.HasMorphTargetTracks, owner.HasPropertyTracks, owner.HasGrannySrtTracks, owner.HasGranny2Frames,
            cancellationToken);
        _spare = new ScenePoseState(owner.Document, instances, maximumAnimationLayers, owner.HasTransformBases,
            owner.HasMorphTargetTracks, owner.HasPropertyTracks, owner.HasGrannySrtTracks, owner.HasGranny2Frames,
            cancellationToken);
    }

    /// <summary>The immutable source document associated with every index in this workspace.</summary>
    public ModelDocument Document => Owner.Document;

    /// <summary>The selected source scene; only its reachable mesh primitives have position outputs.</summary>
    public int SceneIndex { get; }

    /// <summary>Exact draw identities, sorted by source node index and then primitive index.</summary>
    public IReadOnlyList<ScenePoseInstance> Instances { get; }

    /// <summary>Checked numeric payload bytes in both banks, excluding document storage and managed object headers.</summary>
    public long BufferByteCount { get; }

    /// <summary>The bounded number of simultaneous layer entries admitted by this workspace.</summary>
    public int MaxAnimationLayers { get; }

    /// <summary>Whether a complete pose has been published; allocation alone does not sample the source.</summary>
    public bool HasPose => _published is not null;

    /// <summary>The number of successful evaluations; zero before the first publication.</summary>
    public long Version => _published?.Version ?? 0;

    /// <summary>The exact direct clip index, or null before publication, for rest, or for layered evaluation.</summary>
    public int? ClipIndex => _published?.ClipIndex;

    /// <summary>Whether the published result used simultaneous-layer evaluation, even with one or no active layers.</summary>
    public bool IsLayeredPose => _published?.IsLayeredPose == true;

    /// <summary>Borrowed input clip identities, times and weights; empty for rest and copied before layer evaluation.</summary>
    /// <remarks>The list expires after the next successful evaluation, like the pose's numeric views.</remarks>
    public IReadOnlyList<SceneAnimationLayer> AnimationLayers => _published?.AnimationLayers ??
                                                                 (IReadOnlyList<SceneAnimationLayer>)Array
                                                                     .Empty<SceneAnimationLayer>();

    /// <summary>The direct clip-local sampled time, or zero before publication, for rest, or for layered evaluation.</summary>
    public float SampleTimeSeconds => _published?.SampleTimeSeconds ?? 0;

    /// <summary>
    ///     The independent absolute presentation time, published with all pose vectors; zero before publication or for
    ///     rest.
    /// </summary>
    public double PresentationTimeSeconds => _published?.PresentationTimeSeconds ?? 0;

    /// <summary>
    ///     The direct clip's unmodified authored duration, or null when absent, before publication, for rest, or for
    ///     layered evaluation.
    /// </summary>
    public float? AuthoredDurationSeconds => _published?.AuthoredDurationSeconds;

    /// <summary>Borrowed exact-node local matrices for the entire document, or empty before publication.</summary>
    public ReadOnlyMemory<Matrix4x4> LocalMatrices =>
        _published is { } state ? state.LocalMatrices : ReadOnlyMemory<Matrix4x4>.Empty;

    /// <summary>Borrowed exact-node world matrices for the entire document, including joints and non-drawn nodes.</summary>
    public ReadOnlyMemory<Matrix4x4> WorldMatrices =>
        _published is { } state ? state.WorldMatrices : ReadOnlyMemory<Matrix4x4>.Empty;

    /// <summary>The exact evaluator identity checked before any working data is modified.</summary>
    internal ScenePoseEvaluator Owner { get; }

    /// <summary>Returns sampled material factors, retaining unknown ambient values and authored defaults.</summary>
    /// <param name="materialIndex">The exact document material index.</param>
    /// <returns>An independent value snapshot from the published pose.</returns>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The material index is outside the document.</exception>
    public SceneMaterialPose GetMaterial(int materialIndex)
    {
        if ((uint)materialIndex >= (uint)Document.Materials.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(materialIndex));
        }

        var state = RequirePublished();
        return state.Properties?.Material(materialIndex) ??
               ScenePropertyPoseState.GetMaterialDefault(Document.Materials[materialIndex]);
    }

    /// <summary>Returns one ordered texture occurrence's transform without changing its binding or coordinates.</summary>
    /// <param name="materialIndex">The exact document material index.</param>
    /// <param name="layerIndex">The ordinal in that material's original Layers collection.</param>
    /// <returns>The sampled transform, including its unchanged coordinate-set override.</returns>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A material or layer index is outside the document.</exception>
    public SceneTextureTransform GetTextureLayerTransform(int materialIndex, int layerIndex)
    {
        if ((uint)materialIndex >= (uint)Document.Materials.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(materialIndex));
        }

        if ((uint)layerIndex >= (uint)Document.Materials[materialIndex].Layers.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(layerIndex));
        }

        var state = RequirePublished();
        return state.Properties?.Layer(materialIndex, layerIndex) ??
               ScenePropertyPoseState.GetLayerDefault(Document.Materials[materialIndex], layerIndex);
    }

    /// <summary>Returns local visibility before ancestor, scene-selection or flipbook rules.</summary>
    /// <param name="nodeIndex">The exact document node index.</param>
    /// <returns>Sampled binary visibility, or the authored local rest value when no property bank is needed.</returns>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The node index is outside the document.</exception>
    public bool IsNodeVisible(int nodeIndex)
    {
        if ((uint)nodeIndex >= (uint)Document.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        return RequirePublished().Properties?.IsVisible(nodeIndex) ?? Document.Nodes[nodeIndex].Visible;
    }

    /// <summary>Returns a borrowed, complete morph vector for the exact document node.</summary>
    /// <param name="nodeIndex">A source node index; nodes without morph targets return empty memory.</param>
    /// <returns>Weights valid until the next successful evaluation.</returns>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The node index is outside the source document.</exception>
    public ReadOnlyMemory<float> GetMorphWeights(int nodeIndex)
    {
        if ((uint)nodeIndex >= (uint)Document.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        return RequirePublished().MorphWeights[nodeIndex];
    }

    /// <summary>Returns the actual published composed matrices for one complete skin palette.</summary>
    /// <param name="skinIndex">The exact document skin index, independent of selected draw instances.</param>
    /// <returns>Borrowed matrices in the skin's unchanged joint-palette order, valid until the next successful evaluation.</returns>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The skin index is outside the source document.</exception>
    /// <remarks>
    ///     The matrices already include the skin's bind interpretation and each joint's current composition
    ///     policy. No palette is recomputed or copied. Copy the returned memory to retain a historical pose; failed or
    ///     canceled evaluations preserve the current borrowed view and version. Access takes constant time and space.
    /// </remarks>
    public ReadOnlyMemory<Matrix4x4> GetSkinMatrices(int skinIndex)
    {
        if ((uint)skinIndex >= (uint)Document.Skins.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(skinIndex));
        }

        return RequirePublished().SkinMatrices[skinIndex];
    }

    /// <summary>Returns world-space positions after morphing and complete linear skinning or rigid transformation.</summary>
    /// <param name="instanceIndex">An index into <see cref="Instances" />, not a source node or mesh index.</param>
    /// <returns>Borrowed positions in the original primitive's vertex order.</returns>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The instance index is outside the selected draw domain.</exception>
    public ReadOnlyMemory<Vector3> GetWorldPositions(int instanceIndex)
    {
        if ((uint)instanceIndex >= (uint)Instances.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(instanceIndex));
        }

        return RequirePublished().Positions[instanceIndex];
    }

    /// <summary>Admits one evaluation without exposing its private bank.</summary>
    /// <returns>The unpublished working bank.</returns>
    /// <exception cref="InvalidOperationException">Another evaluation is already using this workspace.</exception>
    internal ScenePoseState BeginEvaluation()
    {
        if (Interlocked.CompareExchange(ref _evaluating, 1, 0) != 0)
        {
            throw new InvalidOperationException("A pose workspace cannot be evaluated concurrently or reentrantly.");
        }

        return _working;
    }

    /// <summary>Publishes one completed bank and recycles only a bank whose borrowed view has expired.</summary>
    internal void Publish()
    {
        _working.Version = checked(Version + 1);
        var previous = _published ?? _spare!;
        _published = _working;
        _working = previous;
        _spare = null;
    }

    /// <summary>Releases admission after either publication or failure.</summary>
    internal void EndEvaluation()
    {
        Volatile.Write(ref _evaluating, 0);
    }

    /// <summary>Requires a complete bank before returning a sampled value or borrowed buffer view.</summary>
    /// <returns>The current fully published state.</returns>
    /// <exception cref="InvalidOperationException">The caller has not successfully sampled this workspace.</exception>
    private ScenePoseState RequirePublished()
    {
        return _published ?? throw new InvalidOperationException("No complete pose has been published.");
    }
}
