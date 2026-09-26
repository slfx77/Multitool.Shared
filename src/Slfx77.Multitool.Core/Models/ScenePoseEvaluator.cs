using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Prepares an immutable scene for absolute rest/clip sampling and complete position deformation.</summary>
/// <remarks>
/// Only explicitly authored clip/controller clocks alter sample time. No implicit looping, name lookup, matrix decomposition, skin-weight normalization or normal
/// transformation is performed. Layer evaluation mixes each animated property independently unless
/// a contributing transform basis requires complete affine local-matrix blending for that node.
/// Use this evaluator and its workspaces sequentially. Each workspace
/// belongs to this exact evaluator; its published views expire only after its next successful sample.
/// </remarks>
public sealed class ScenePoseEvaluator
{
    private readonly int[] _parents;
    private readonly int[] _order;
    private readonly SceneMatrixCurve[][] _matrixCurves;

    /// <summary>The default limit on numeric buffer payload across both workspace banks: 512 MiB.</summary>
    public const long DefaultMaxBufferBytes = 512L * 1024 * 1024;

    /// <summary>Validates all source domains and prepares an iterative parent-before-child traversal.</summary>
    /// <param name="document">Already owned source data; it is retained without mutation or a GLB intermediate.</param>
    /// <param name="cancellationToken">Cancellation observed during validation and preparation.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">Any source graph, value or channel domain is invalid, or a morph uses
    /// absolute positions. Absolute forms are rejected before pose allocation even when their weight is zero.</exception>
    /// <exception cref="NotSupportedException">A source rotation policy requires an unimplemented hardware estimate.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    public ScenePoseEvaluator(ModelDocument document, CancellationToken cancellationToken = default)
    {
        SceneValidation.ValidatePose(document, cancellationToken);
        RequireSupportedAnimation(document, cancellationToken);
        Document = document;
        _parents = new int[document.Nodes.Count];
        Array.Fill(_parents, -1);
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[node].Children) _parents[child] = node;
        }
        _order = new int[document.Nodes.Count];
        var pending = new Queue<int>();
        for (var node = 0; node < _parents.Length; node++) if (_parents[node] < 0) pending.Enqueue(node);
        var cursor = 0;
        while (pending.TryDequeue(out var node))
        {
            cancellationToken.ThrowIfCancellationRequested();
            _order[cursor++] = node;
            foreach (var child in document.Nodes[node].Children) pending.Enqueue(child);
        }
        _matrixCurves = new SceneMatrixCurve[document.Animations.Count][];
        for (var clip = 0; clip < document.Animations.Count; clip++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Animations[clip].TransformBases.Count != 0) HasTransformBases = true;
            if (document.Animations[clip].MorphTargetTracks.Count != 0) HasMorphTargetTracks = true;
            if (document.Animations[clip].PropertyTracks.Count != 0) HasPropertyTracks = true;
            var tracks = document.Animations[clip].MatrixTracks;
            _matrixCurves[clip] = new SceneMatrixCurve[tracks.Count];
            for (var track = 0; track < tracks.Count; track++)
                _matrixCurves[clip][track] = new SceneMatrixCurve(tracks[track], document.Animations[clip].Clock is not null, cancellationToken);
        }
    }

    /// <summary>Rejects source interpolation whose hardware behavior has no implemented evaluator.</summary>
    /// <param name="document">The structurally valid source, including every retained clip.</param>
    /// <param name="cancellationToken">Cancels between immutable clip declarations.</param>
    /// <exception cref="NotSupportedException">A rotation requires an unverified hardware normalization estimate.</exception>
    private static void RequireSupportedAnimation(ModelDocument document, CancellationToken cancellationToken)
    {
        for (var index = 0; index < document.Animations.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var clip = document.Animations[index];
            foreach (var track in clip.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (track.Interpolation == SceneInterpolation.GamebryoSquad &&
                    track.GamebryoSquadPolicy == SceneGamebryoSquadPolicy.Xbox360Estimate)
                    throw new NotSupportedException("Gamebryo Squad requires an unimplemented Xbox 360 normalization estimate.");
            }
        }
    }

    /// <summary>The validated immutable source, with unchanged identities and authored data.</summary>
    public ModelDocument Document { get; }

    /// <summary>Whether workspace budgeting and allocation include complete per-layer component scratch.</summary>
    internal bool HasTransformBases { get; }

    /// <summary>Whether layered morph participation needs independent totals for each target.</summary>
    internal bool HasMorphTargetTracks { get; }

    /// <summary>Whether pose banks retain typed material, layer and local visibility output.</summary>
    internal bool HasPropertyTracks { get; }

    /// <summary>Returns the already validated source parent for internal geometric queries without copying the hierarchy.</summary>
    /// <param name="nodeIndex">An original node index already admitted by the calling query.</param>
    /// <returns>The original parent index, or minus one for a root.</returns>
    internal int GetParentIndex(int nodeIndex) => _parents[nodeIndex];

    /// <summary>Creates unpopulated double buffers using the default numeric payload budget.</summary>
    /// <param name="sceneIndex">Exact source scene selecting reachable draw instances.</param>
    /// <param name="cancellationToken">Cancellation observed during preflight and allocation.</param>
    /// <returns>A caller-owned workspace requiring a successful rest or clip sample before reading positions.</returns>
    public ScenePoseWorkspace CreateWorkspace(int sceneIndex, CancellationToken cancellationToken = default) =>
        CreateWorkspace(sceneIndex, DefaultMaxBufferBytes, cancellationToken);

    /// <summary>Checks numeric payload sizes before allocating any per-instance pose banks.</summary>
    /// <param name="sceneIndex">Exact source scene; matrices still cover all document nodes and joint ancestors.</param>
    /// <param name="maxBufferBytes">Nonnegative limit on both banks' numeric arrays; excludes managed headers and source/preparation storage.</param>
    /// <param name="cancellationToken">Cancellation checked during preflight and allocation.</param>
    /// <param name="maximumAnimationLayers">Optional layer capacity, defaulting to the source clip count; animated documents require at least one.</param>
    /// <returns>A workspace whose exact numeric payload is reported by <see cref="ScenePoseWorkspace.BufferByteCount"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scene index or budget is invalid.</exception>
    /// <exception cref="InvalidOperationException">The required numeric payload exceeds the caller's budget.</exception>
    /// <exception cref="OverflowException">The selected instance domain or byte count is not representable.</exception>
    /// <exception cref="OperationCanceledException">Creation was canceled.</exception>
    [SuppressMessage("Design", "CA1068:CancellationToken parameters must come last",
        Justification = "The published positional order is retained for existing callers; the optional layer capacity follows the token.")]
    public ScenePoseWorkspace CreateWorkspace(int sceneIndex, long maxBufferBytes, CancellationToken cancellationToken = default,
        int? maximumAnimationLayers = null)
    {
        if ((uint)sceneIndex >= (uint)Document.Scenes.Count) throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        ArgumentOutOfRangeException.ThrowIfNegative(maxBufferBytes);
        var layerCapacity = maximumAnimationLayers ?? Document.Animations.Count;
        ArgumentOutOfRangeException.ThrowIfNegative(layerCapacity, nameof(maximumAnimationLayers));
        if (layerCapacity == 0 && Document.Animations.Count != 0)
            throw new ArgumentOutOfRangeException(nameof(maximumAnimationLayers), "Animated documents require at least one layer slot.");
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = BaseBufferBytes(layerCapacity, cancellationToken);
        RequireBudget(bytes, maxBufferBytes);
        var selected = new bool[Document.Nodes.Count];
        foreach (var root in Document.Scenes[sceneIndex].RootNodeIndices) selected[root] = true;
        foreach (var node in _order)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_parents[node] >= 0) selected[node] = selected[_parents[node]];
        }
        var count = 0;
        for (var node = 0; node < Document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!selected[node] || Document.Nodes[node].MeshIndex is not { } mesh) continue;
            count = checked(count + Document.Meshes[mesh].Primitives.Count);
            foreach (var primitive in Document.Meshes[mesh].Primitives)
                bytes = checked(bytes + 2L * Unsafe.SizeOf<Vector3>() * primitive.Vertices.Count);
            RequireBudget(bytes, maxBufferBytes);
        }
        var instances = new ScenePoseInstance[count];
        var cursor = 0;
        for (var node = 0; node < Document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!selected[node] || Document.Nodes[node].MeshIndex is not { } mesh) continue;
            for (var primitive = 0; primitive < Document.Meshes[mesh].Primitives.Count; primitive++)
                instances[cursor++] = new ScenePoseInstance(node, mesh, primitive, Document.Nodes[node].SkinIndex);
        }
        return new ScenePoseWorkspace(this, sceneIndex, instances, bytes, layerCapacity, cancellationToken);
    }

    /// <summary>Restores every authored local matrix, authored morph defaults and complete rest-pose positions.</summary>
    /// <param name="workspace">Workspace created by this exact evaluator.</param>
    /// <param name="cancellationToken">Cancellation checked throughout sampling and immediately before publication.</param>
    /// <exception cref="ArgumentException">The workspace belongs to another evaluator.</exception>
    /// <exception cref="InvalidOperationException">The workspace is already being evaluated.</exception>
    /// <exception cref="ArithmeticException">Composition or deformation produces a non-finite result.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the previous pose is unchanged.</exception>
    public void EvaluateRest(ScenePoseWorkspace workspace, CancellationToken cancellationToken = default) =>
        Evaluate(workspace, null, 0, 0, cancellationToken);

    /// <summary>Samples one exact clip at a finite nonnegative absolute time, without implicit looping or duration clamping.</summary>
    /// <param name="workspace">Workspace created by this exact evaluator.</param>
    /// <param name="clipIndex">Original animation index; duplicate display names are immaterial.</param>
    /// <param name="absoluteSeconds">Clip-local input before explicit clip/controller clocks; standard channels hold endpoints and matrix policies remain explicit.</param>
    /// <param name="cancellationToken">Cancellation checked throughout sampling and immediately before publication.</param>
    /// <exception cref="ArgumentOutOfRangeException">The clip index or time is invalid.</exception>
    /// <exception cref="ArgumentException">The workspace belongs to another evaluator.</exception>
    /// <exception cref="InvalidOperationException">The workspace is already being evaluated.</exception>
    /// <exception cref="ArithmeticException">A sampled rotation is undefined or composition/deformation is non-finite.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the previous pose is unchanged.</exception>
    public void EvaluateClip(ScenePoseWorkspace workspace, int clipIndex, float absoluteSeconds,
        CancellationToken cancellationToken = default) =>
        EvaluateClip(workspace, clipIndex, absoluteSeconds, absoluteSeconds, cancellationToken);

    /// <summary>Samples clip channels at one time while atomically retaining an independent presentation clock.</summary>
    /// <param name="workspace">Workspace created by this exact evaluator.</param>
    /// <param name="clipIndex">Original animation index, independent of display names.</param>
    /// <param name="absoluteSeconds">Finite nonnegative clip-local time; channel endpoint policies remain unchanged.</param>
    /// <param name="presentationSeconds">Finite nonnegative absolute presentation time, without implicit looping or clamping.</param>
    /// <param name="cancellationToken">Cancellation checked throughout sampling and immediately before publication.</param>
    /// <exception cref="ArgumentOutOfRangeException">The clip index or either time is invalid.</exception>
    /// <exception cref="ArgumentException">The workspace belongs to another evaluator.</exception>
    /// <exception cref="InvalidOperationException">The workspace is already being evaluated.</exception>
    /// <exception cref="ArithmeticException">A sampled rotation is undefined or composition/deformation is non-finite.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; both times and the previous vectors remain unchanged.</exception>
    public void EvaluateClip(ScenePoseWorkspace workspace, int clipIndex, float absoluteSeconds,
        double presentationSeconds, CancellationToken cancellationToken = default)
    {
        if ((uint)clipIndex >= (uint)Document.Animations.Count) throw new ArgumentOutOfRangeException(nameof(clipIndex));
        if (!float.IsFinite(absoluteSeconds) || absoluteSeconds < 0) throw new ArgumentOutOfRangeException(nameof(absoluteSeconds));
        if (!double.IsFinite(presentationSeconds) || presentationSeconds < 0) throw new ArgumentOutOfRangeException(nameof(presentationSeconds));
        Evaluate(workspace, clipIndex, absoluteSeconds, presentationSeconds, cancellationToken);
    }

    /// <summary>Validates simultaneous layer domains and conflicting transform ownership before allocating pose or GPU resources.</summary>
    /// <param name="document">An immutable source whose topology and channels have passed <see cref="SceneValidation.Validate"/>.</param>
    /// <param name="layers">Stable clip identities, independent times and normal weights.</param>
    /// <param name="cancellationToken">Cancellation checked during layer and track traversal.</param>
    /// <exception cref="ArgumentNullException">The document or layers are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A clip index, time or weight is invalid.</exception>
    /// <exception cref="NotSupportedException">Positive layers drive both a matrix and transform components on one node.</exception>
    /// <remarks>Uses one temporary ownership byte per source node; does not sample channels or mutate the source.</remarks>
    public static void ValidateLayers(ModelDocument document, IReadOnlyList<SceneAnimationLayer> layers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layers);
        cancellationToken.ThrowIfCancellationRequested();
        ScenePoseLayerValidation.Validate(document, layers, new byte[document.Nodes.Count], cancellationToken);
    }

    /// <summary>Samples simultaneous clips with independent times and normal per-property blending, then publishes atomically.</summary>
    /// <param name="workspace">Workspace created by this evaluator with capacity for every supplied layer.</param>
    /// <param name="layers">Ordered immutable values; repeated clip indices and zero weights retain their source identity.</param>
    /// <param name="presentationSeconds">Finite nonnegative presentation clock shared by the complete mixed pose.</param>
    /// <param name="cancellationToken">Cancellation checked while copying, sampling, deforming and before publication.</param>
    /// <exception cref="ArgumentException">The workspace belongs to another evaluator.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The capacity, clip identity, time or weight is invalid.</exception>
    /// <exception cref="NotSupportedException">Positive layers mix matrix and component ownership on one node.</exception>
    /// <exception cref="ArithmeticException">A channel, transform or deformation is not finite and representable.</exception>
    /// <exception cref="OperationCanceledException">Evaluation was canceled; the previous published pose remains unchanged.</exception>
    /// <remarks>
    /// Each property uses its own contributing weights. Totals below one blend with authored rest;
    /// larger totals normalize. Rotations use sequential shortest-path spherical interpolation in
    /// input order; matrices blend all elements without decomposition. Skin weights are unchanged.
    /// If any positive layer supplies a transform basis for a node, every layer driving that node's
    /// components or basis contributes its complete sampled local matrix, including authored components
    /// without channels. These matrices use one weight per contributing layer and authored rest residual.
    /// No implicit looping, additive blending or previous-frame accumulation occurs.
    /// </remarks>
    public void EvaluateLayers(ScenePoseWorkspace workspace, IReadOnlyList<SceneAnimationLayer> layers,
        double presentationSeconds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(layers);
        if (!ReferenceEquals(workspace.Owner, this)) throw new ArgumentException("The pose workspace belongs to another evaluator.", nameof(workspace));
        if (!double.IsFinite(presentationSeconds) || presentationSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(presentationSeconds));
        if (layers.Count > workspace.MaxAnimationLayers)
            throw new ArgumentOutOfRangeException(nameof(layers), $"Pose workspace admits at most {workspace.MaxAnimationLayers} animation layers.");
        cancellationToken.ThrowIfCancellationRequested();
        var state = workspace.BeginEvaluation();
        try
        {
            var count = layers.Count;
            for (var index = 0; index < count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                state.AnimationLayers.Set(index, layers[index]);
            }
            state.AnimationLayers.Count = count;
            ScenePoseLayerValidation.Validate(Document, state.AnimationLayers, state.LayerTargets, cancellationToken);
            Reset(state, cancellationToken);
            if (Document.Animations.Count != 0) ScenePoseLayerMixer.Apply(Document, _matrixCurves, state, cancellationToken);
            ComposeWorlds(state, cancellationToken);
            Deform(state, workspace.Instances, cancellationToken);
            state.ClipIndex = null;
            state.SampleTimeSeconds = 0;
            state.PresentationTimeSeconds = presentationSeconds;
            state.AuthoredDurationSeconds = null;
            state.IsLayeredPose = true;
            cancellationToken.ThrowIfCancellationRequested();
            workspace.Publish();
        }
        finally { workspace.EndEvaluation(); }
    }

    /// <summary>Counts both banks' node, morph, layer, scratch and joint numeric arrays using checked arithmetic.</summary>
    /// <param name="layerCapacity">Maximum copied layer identities in each bank.</param>
    /// <param name="cancellationToken">Cancellation checked across the source domains.</param>
    /// <returns>Numeric bytes before selected-instance position buffers are added.</returns>
    private long BaseBufferBytes(int layerCapacity, CancellationToken cancellationToken)
    {
        var bytes = checked(2L * Document.Nodes.Count * (2 * Unsafe.SizeOf<Matrix4x4>() + Unsafe.SizeOf<SceneTrs>()));
        if (HasPropertyTracks)
            bytes = checked(bytes + 2 * ScenePropertyPoseState.BufferBytes(Document, cancellationToken));
        bytes = checked(bytes + 2L * layerCapacity * Unsafe.SizeOf<SceneAnimationLayer>());
        if (HasTransformBases)
            bytes = checked(bytes + 2L * Document.Nodes.Count * Unsafe.SizeOf<SceneTrs>());
        var maximumMorphTargets = 0;
        foreach (var node in Document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (node.MeshIndex is { } mesh)
            {
                bytes = checked(bytes + 2L * sizeof(float) * Document.Meshes[mesh].Primitives[0].MorphTargets.Count);
                if (HasMorphTargetTracks)
                    bytes = checked(bytes + 2L * sizeof(double) * Document.Meshes[mesh].Primitives[0].MorphTargets.Count);
                maximumMorphTargets = Math.Max(maximumMorphTargets, Document.Meshes[mesh].Primitives[0].MorphTargets.Count);
            }
        }
        if (Document.Animations.Count != 0)
            bytes = checked(bytes + 2L * Document.Nodes.Count * (Unsafe.SizeOf<ScenePoseBlendWeights>() + sizeof(byte))
                + 2L * sizeof(float) * maximumMorphTargets);
        foreach (var skin in Document.Skins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bytes = checked(bytes + 2L * Unsafe.SizeOf<Matrix4x4>() * skin.JointNodeIndices.Count);
        }
        return bytes;
    }

    /// <summary>Rejects an over-budget workspace before its numeric banks are allocated.</summary>
    /// <param name="bytes">Checked numeric payload required so far.</param>
    /// <param name="limit">Caller-selected payload budget.</param>
    private static void RequireBudget(long bytes, long limit)
    {
        if (bytes > limit) throw new InvalidOperationException($"Pose workspace requires {bytes} numeric buffer bytes, exceeding the {limit} byte limit.");
    }

    /// <summary>Fills an unpublished bank and swaps it only after all work and the final cancellation check succeed.</summary>
    /// <param name="workspace">Exact owner-associated workspace.</param>
    /// <param name="clipIndex">A validated source clip index, or null for rest.</param>
    /// <param name="seconds">Validated absolute time.</param>
    /// <param name="presentationSeconds">Validated independent presentation time, or zero for rest.</param>
    /// <param name="cancellationToken">Cancellation throughout evaluation.</param>
    private void Evaluate(ScenePoseWorkspace workspace, int? clipIndex, float seconds, double presentationSeconds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        if (!ReferenceEquals(workspace.Owner, this)) throw new ArgumentException("The pose workspace belongs to another evaluator.", nameof(workspace));
        cancellationToken.ThrowIfCancellationRequested();
        var state = workspace.BeginEvaluation();
        try
        {
            Reset(state, cancellationToken);
            if (clipIndex is { } clip) ApplyClip(state, clip, seconds, cancellationToken);
            ComposeWorlds(state, cancellationToken);
            Deform(state, workspace.Instances, cancellationToken);
            state.ClipIndex = clipIndex;
            state.SampleTimeSeconds = seconds;
            state.PresentationTimeSeconds = presentationSeconds;
            state.AuthoredDurationSeconds = clipIndex is { } index ? Document.Animations[index].DurationSeconds : null;
            state.IsLayeredPose = false;
            state.AnimationLayers.Count = clipIndex.HasValue ? 1 : 0;
            if (clipIndex is { } layerClip) state.AnimationLayers.Set(0, new SceneAnimationLayer(layerClip, seconds));
            cancellationToken.ThrowIfCancellationRequested();
            workspace.Publish();
        }
        finally { workspace.EndEvaluation(); }
    }

    /// <summary>Restores exact local matrices and authored components, without decomposing matrix-only nodes.</summary>
    /// <param name="state">Unpublished destination bank.</param>
    /// <param name="cancellationToken">Cancellation observed per source node.</param>
    private void Reset(ScenePoseState state, CancellationToken cancellationToken)
    {
        state.Properties?.Reset(cancellationToken);
        for (var node = 0; node < Document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            state.LocalMatrices[node] = Document.Nodes[node].LocalTransform;
            state.Components[node] = Document.Nodes[node].LocalTrs.GetValueOrDefault();
            var destination = state.MorphWeights[node];
            if (SceneMorphDefaults.Get(Document, node) is not { } defaults) Array.Clear(destination);
            else for (var target = 0; target < destination.Length; target++)
            {
                if ((target & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                destination[target] = defaults[target];
            }
        }
    }

    /// <summary>Samples complete node-targeted channels; full matrix channels remain independent of component channels.</summary>
    /// <param name="state">Unpublished destination.</param>
    /// <param name="clipIndex">Exact validated clip.</param>
    /// <param name="seconds">Finite absolute time.</param>
    /// <param name="cancellationToken">Cancellation observed during channel work.</param>
    private void ApplyClip(ScenePoseState state, int clipIndex, float seconds, CancellationToken cancellationToken)
    {
        state.Properties?.ApplyClip(Document.Animations[clipIndex], seconds, cancellationToken);
        var clip = Document.Animations[clipIndex];
        var clipSeconds = clip.Clock?.Map(seconds) ?? seconds;
        Span<float> vector = stackalloc float[3];
        foreach (var track in clip.TransformTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (track.State == SceneAnimationChannelState.NotDriven) continue;
            var components = state.Components[track.NodeIndex];
            var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
            if (track.Property == SceneTransformProperty.Rotation)
                components = components with { Rotation = ScenePoseChannel.SampleRotation(track, trackSeconds, cancellationToken) };
            else
            {
                ScenePoseChannel.SampleTransform(track, trackSeconds, vector, cancellationToken);
                var value = new Vector3(vector[0], vector[1], vector[2]);
                components = track.Property == SceneTransformProperty.Translation
                    ? components with { Translation = value } : components with { Scale = value };
            }
            state.Components[track.NodeIndex] = components;
            state.LocalMatrices[track.NodeIndex] = components.ToMatrix();
        }
        foreach (var track in clip.EulerRotationTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
            var components = state.Components[track.NodeIndex] with
            {
                Rotation = ScenePoseChannel.SampleEulerRotation(track, trackSeconds, cancellationToken)
            };
            state.Components[track.NodeIndex] = components;
            state.LocalMatrices[track.NodeIndex] = components.ToMatrix();
        }
        foreach (var basis in clip.TransformBases)
        {
            cancellationToken.ThrowIfCancellationRequested();
            state.LocalMatrices[basis.NodeIndex] = state.Components[basis.NodeIndex].ToMatrix() * basis.PostTransform;
        }
        for (var track = 0; track < clip.MatrixTracks.Count; track++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var channel = clip.MatrixTracks[track];
            var trackSeconds = channel.Clock?.Map(clipSeconds) ?? clipSeconds;
            state.LocalMatrices[channel.NodeIndex] = _matrixCurves[clipIndex][track].Sample(trackSeconds);
        }
        foreach (var track in clip.MorphTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
            ScenePoseChannel.SampleMorph(track, trackSeconds,
                state.MorphWeights[track.NodeIndex], cancellationToken);
        }
        foreach (var track in clip.MorphTargetTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
            track.Weight.Sample(trackSeconds, vector[..1], cancellationToken);
            state.MorphWeights[track.NodeIndex][track.TargetIndex] = vector[0];
        }
    }

    /// <summary>Composes the complete source forest, then forms every exact inverse-bind/joint-world palette.</summary>
    /// <param name="state">Unpublished bank with sampled local matrices.</param>
    /// <param name="cancellationToken">Cancellation checked per node and joint.</param>
    private void ComposeWorlds(ScenePoseState state, CancellationToken cancellationToken)
    {
        foreach (var node in _order)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var world = _parents[node] < 0 ? state.LocalMatrices[node]
                : state.LocalMatrices[node] * state.WorldMatrices[_parents[node]];
            if (!SceneValidation.IsFiniteAffine(world)) throw new ArithmeticException("Pose composition produced a non-finite affine transform.");
            state.WorldMatrices[node] = world;
        }
        for (var skinIndex = 0; skinIndex < Document.Skins.Count; skinIndex++)
        {
            var skin = Document.Skins[skinIndex];
            for (var joint = 0; joint < skin.JointNodeIndices.Count; joint++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var matrix = skin.InverseBindMatrices[joint] * state.WorldMatrices[skin.JointNodeIndices[joint]];
                if (!SceneValidation.IsFiniteAffine(matrix)) throw new ArithmeticException("A posed skin matrix is not finite and affine.");
                state.SkinMatrices[skinIndex][joint] = matrix;
            }
        }
    }

    /// <summary>Deforms each selected instance independently, retaining every source vertex and influence slot.</summary>
    /// <param name="state">Unpublished matrices, morph weights and position output.</param>
    /// <param name="instances">Exact selected draw identities.</param>
    /// <param name="cancellationToken">Cancellation checked during vertices, targets and influence traversal.</param>
    private void Deform(ScenePoseState state, IReadOnlyList<ScenePoseInstance> instances, CancellationToken cancellationToken)
    {
        for (var instance = 0; instance < instances.Count; instance++)
        {
            var identity = instances[instance];
            var primitive = Document.Meshes[identity.MeshIndex].Primitives[identity.PrimitiveIndex];
            var weights = state.MorphWeights[identity.NodeIndex];
            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                if ((vertex & 255) == 0) cancellationToken.ThrowIfCancellationRequested();
                var position = Morph(primitive, vertex, weights, cancellationToken);
                position = identity.SkinIndex is { } skin
                    ? Skin(position, primitive.SkinInfluences!, vertex, state.SkinMatrices[skin], cancellationToken)
                    : Vector3.Transform(position, state.WorldMatrices[identity.NodeIndex]);
                if (!SceneValidation.IsFinite(position)) throw new ArithmeticException("Position deformation produced a non-finite result.");
                state.Positions[instance][vertex] = position;
            }
        }
    }

    /// <summary>Adds ordered relative target deltas to the original vertex before any skin or world transformation.</summary>
    /// <param name="primitive">Immutable source primitive.</param>
    /// <param name="vertex">Exact source vertex index.</param>
    /// <param name="weights">This node instance's complete target weights.</param>
    /// <param name="cancellationToken">Cancellation checked during large target domains.</param>
    /// <returns>The finite morphed local position.</returns>
    private static Vector3 Morph(ScenePrimitive primitive, int vertex, float[] weights, CancellationToken cancellationToken)
    {
        var source = primitive.Vertices[vertex].Position;
        double x = source.X, y = source.Y, z = source.Z;
        for (var target = 0; target < weights.Length; target++)
        {
            if ((target & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var delta = primitive.MorphTargets[target].PositionDeltas[vertex];
            x += (double)weights[target] * delta.X;
            y += (double)weights[target] * delta.Y;
            z += (double)weights[target] * delta.Z;
        }
        var result = new Vector3((float)x, (float)y, (float)z);
        if (!SceneValidation.IsFinite(result)) throw new ArithmeticException("Morph deformation produced a non-finite position.");
        return result;
    }

    /// <summary>Accumulates the complete linear weighted world position without applying the mesh node transform again.</summary>
    /// <param name="position">Morphed position in the source primitive's domain.</param>
    /// <param name="influences">Unmodified source slots and weights.</param>
    /// <param name="vertex">Exact source vertex index.</param>
    /// <param name="palette">Inverse-bind times joint-world matrices for this instance's skin.</param>
    /// <param name="cancellationToken">Cancellation checked during the complete influence vector.</param>
    /// <returns>The weighted world position; the caller checks its finite representability.</returns>
    private static Vector3 Skin(Vector3 position, SceneSkinInfluences influences, int vertex,
        Matrix4x4[] palette, CancellationToken cancellationToken)
    {
        double x = 0, y = 0, z = 0;
        var offset = vertex * influences.InfluencesPerVertex;
        for (var slot = 0; slot < influences.InfluencesPerVertex; slot++)
        {
            if ((slot & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var weight = influences.Weights[offset + slot];
            if (weight == 0) continue;
            var matrix = palette[influences.JointIndices[offset + slot]];
            x += weight * ((double)position.X * matrix.M11 + (double)position.Y * matrix.M21 + (double)position.Z * matrix.M31 + matrix.M41);
            y += weight * ((double)position.X * matrix.M12 + (double)position.Y * matrix.M22 + (double)position.Z * matrix.M32 + matrix.M42);
            z += weight * ((double)position.X * matrix.M13 + (double)position.Y * matrix.M23 + (double)position.Z * matrix.M33 + matrix.M43);
        }
        return new Vector3((float)x, (float)y, (float)z);
    }
}
