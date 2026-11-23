using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Prepares an immutable scene for absolute rest/clip sampling and complete position deformation.</summary>
/// <remarks>
///     Only explicitly authored clip/controller clocks alter sample time. No implicit looping, name lookup, matrix
///     decomposition, skin-weight normalization or normal
///     transformation is performed. Layer evaluation mixes each animated property independently unless
///     a contributing transform basis requires complete affine local-matrix blending for that node.
///     Granny 2 source nodes retain their native frame through world composition and admit only a single
///     full-weight transform contribution; partial or multiple-control native blending is not implemented.
///     Source billboard and reflected-face declarations are retained without applying them here: these matrices and
///     positions precede camera-facing presentation. A renderer must admit and apply that presentation separately.
///     Use this evaluator and its workspaces sequentially. Each workspace
///     belongs to this exact evaluator; its published views expire only after its next successful sample.
///     A Gamebryo Squad rotation under the Xbox 360 estimate policy publishes the unit-normalization center
///     (<see cref="SceneGamebryoSquad" />): the middle of the orientations the VMX128 reciprocal-square-root estimate can
///     reach
///     under its architected relative error of at most 2^-12, which moves the orientation through the outer blend only.
///     The
///     distance from the center to that set is bounded per leaf by the certificate's estimate term
///     (<see cref="Slfx77.Multitool.Core.Models.Export.SceneGamebryoSquadCertificate" />), not by this evaluator.
/// </remarks>
public sealed class ScenePoseEvaluator
{
    /// <summary>The default limit on numeric buffer payload across both workspace banks: 512 MiB.</summary>
    public const long DefaultMaxBufferBytes = 512L * 1024 * 1024;

    private readonly SceneMatrixCurve[][] _matrixCurves;
    private readonly int[] _order;
    private readonly int[] _parents;
    private readonly FrozenSet<int>?[] _replacedSlots;

    /// <summary>Validates all source domains and prepares an iterative parent-before-child traversal.</summary>
    /// <param name="document">Already owned source data; it is retained without mutation or a GLB intermediate.</param>
    /// <param name="cancellationToken">Cancellation observed during validation and preparation.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     Any source graph, value or channel domain is invalid, or a morph uses
    ///     absolute positions. Absolute forms are rejected before pose allocation even when their weight is zero.
    ///     Declared units and basis must already match the legacy coordinate interpretation.
    /// </exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    public ScenePoseEvaluator(ModelDocument document, CancellationToken cancellationToken = default)
        : this(document, false, false, false, cancellationToken)
    {
    }

    /// <summary>Shares pose validation and traversal while selecting explicit source coordinate and bind interpretation.</summary>
    /// <param name="document">The exact immutable source retained by this evaluator.</param>
    /// <param name="sourceSpaceEvaluation">
    ///     Whether units/basis remain uninterpreted and declared joint-local identity binds
    ///     are admitted.
    /// </param>
    /// <param name="retainSourceCoordinates">Whether coordinate interpretation alone is deferred.</param>
    /// <param name="retainSourceMaterials">Whether material interpretation alone is deferred to a separate consumer.</param>
    /// <param name="cancellationToken">Cancels validation and preparation before publication.</param>
    /// <param name="retainSourceGeometry">Whether auxiliary source geometry is structurally validated and retained.</param>
    private ScenePoseEvaluator(ModelDocument document, bool sourceSpaceEvaluation, bool retainSourceCoordinates,
        bool retainSourceMaterials, CancellationToken cancellationToken, bool retainSourceGeometry = false)
    {
        if (retainSourceGeometry)
        {
            SceneValidation.ValidatePoseRetainingSourceGeometry(document, retainSourceCoordinates, cancellationToken);
        }
        else if (retainSourceCoordinates && !sourceSpaceEvaluation)
        {
            SceneValidation.ValidatePoseInSourceCoordinates(document, retainSourceMaterials, cancellationToken);
        }
        else
        {
            SceneValidation.ValidatePose(document, sourceSpaceEvaluation, retainSourceMaterials, cancellationToken);
        }

        UsesSourceCoordinates = retainSourceCoordinates;
        RetainsSourceMaterials = retainSourceMaterials;
        RetainsSourceGeometry = retainSourceGeometry;
        Document = document;
        _parents = new int[document.Nodes.Count];
        Array.Fill(_parents, -1);
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Nodes[node].Granny2Transform is not null)
            {
                HasGranny2Frames = true;
            }

            foreach (var child in document.Nodes[node].Children)
            {
                _parents[child] = node;
            }
        }

        _order = new int[document.Nodes.Count];
        var pending = new Queue<int>();
        for (var node = 0; node < _parents.Length; node++)
        {
            if (_parents[node] < 0)
            {
                pending.Enqueue(node);
            }
        }

        var cursor = 0;
        while (pending.TryDequeue(out var node))
        {
            cancellationToken.ThrowIfCancellationRequested();
            _order[cursor++] = node;
            foreach (var child in document.Nodes[node].Children)
            {
                pending.Enqueue(child);
            }
        }

        _matrixCurves = new SceneMatrixCurve[document.Animations.Count][];
        _replacedSlots = new FrozenSet<int>?[document.Animations.Count];
        for (var clip = 0; clip < document.Animations.Count; clip++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Animations[clip].TransformBases.Count != 0)
            {
                HasTransformBases = true;
            }

            if (document.Animations[clip].MorphTargetTracks.Count != 0)
            {
                HasMorphTargetTracks = true;
            }

            if (document.Animations[clip].PropertyTracks.Count != 0)
            {
                HasPropertyTracks = true;
            }

            _replacedSlots[clip] = ReplacedSlots(document, document.Animations[clip], cancellationToken);
            var tracks = document.Animations[clip].MatrixTracks;
            _matrixCurves[clip] = new SceneMatrixCurve[tracks.Count];
            for (var track = 0; track < tracks.Count; track++)
            {
                if (tracks[track].GrannySrt is not null)
                {
                    HasGrannySrtTracks = true;
                }

                _matrixCurves[clip][track] = new SceneMatrixCurve(tracks[track],
                    document.Animations[clip].Clock is not null, cancellationToken);
            }
        }
    }

    /// <summary>Whether explicit evaluation retains source coordinates for subsequent pose-based presentation.</summary>
    internal bool UsesSourceCoordinates { get; }

    /// <summary>Whether material retention was explicitly selected for subsequent ordinary pose-based presentation.</summary>
    internal bool RetainsSourceMaterials { get; }

    /// <summary>
    ///     Whether structurally checked auxiliary geometry was explicitly retained for subsequent pose-based
    ///     presentation.
    /// </summary>
    internal bool RetainsSourceGeometry { get; }

    /// <summary>The validated immutable source, with unchanged identities and authored data.</summary>
    public ModelDocument Document { get; }

    /// <summary>Whether workspace budgeting and allocation include complete per-layer component scratch.</summary>
    internal bool HasTransformBases { get; }

    /// <summary>Whether layered morph participation needs independent totals for each target.</summary>
    internal bool HasMorphTargetTracks { get; }

    /// <summary>Whether pose banks retain typed material, layer and local visibility output.</summary>
    internal bool HasPropertyTracks { get; }

    /// <summary>Whether pose banks require per-node native parent-composition flags.</summary>
    internal bool HasGrannySrtTracks { get; }

    /// <summary>Whether both banks retain complete Granny 2 rest and sampled frames for exact world dispatch.</summary>
    internal bool HasGranny2Frames { get; }

    /// <summary>Shares the immutable validated parent buffer with source enclosures without retaining curve preparations.</summary>
    internal ReadOnlyMemory<int> ParentIndices => _parents;

    /// <summary>Prepares ordinary geometry while retaining structurally valid source materials by identity.</summary>
    /// <param name="document">The immutable source, including material values and render-state declarations.</param>
    /// <param name="cancellationToken">Cancels validation and traversal preparation.</param>
    /// <returns>An ordinary pose evaluator that defers material interpretation to a separate consumer.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">Material structure or an ordinary pose domain is invalid.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     No property-animation track is required. This factory does not establish material preparation or renderer
    ///     support; the caller must admit both separately. Unit, basis, skin and relative-morph guards remain unchanged.
    /// </remarks>
    public static ScenePoseEvaluator CreateRetainingSourceMaterials(ModelDocument document,
        CancellationToken cancellationToken = default)
    {
        return new ScenePoseEvaluator(document, false, false, true, cancellationToken);
    }

    /// <summary>Prepares ordinary poses while retaining structurally valid auxiliary geometry and source materials.</summary>
    /// <param name="document">The exact immutable source, including its ordered attribute, point and face declarations.</param>
    /// <param name="useSourceCoordinates">Whether unit and basis interpretation is deferred without changing coordinates.</param>
    /// <param name="cancellationToken">Cancels source validation and traversal preparation.</param>
    /// <returns>An evaluator retaining the source document and its auxiliary declarations by identity.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">A source declaration or ordinary numerical pose domain is invalid.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     Attribute bits and topology remain uninterpreted; this factory does not map authored face corners to
    ///     rendering triangles or establish material preparation, shader, renderer or export support. Vertex color,
    ///     normal, index, relative-morph, skin and joint-bind guards remain unchanged. The caller separately admits
    ///     every consumed source declaration and supplies camera/query values in the selected coordinate domain.
    /// </remarks>
    public static ScenePoseEvaluator CreateRetainingSourceGeometry(ModelDocument document,
        bool useSourceCoordinates = false, CancellationToken cancellationToken = default)
    {
        return new ScenePoseEvaluator(document, false, useSourceCoordinates, true, cancellationToken, true);
    }

    /// <summary>Prepares numerical pose evaluation in the exact document's uninterpreted source coordinate domain.</summary>
    /// <param name="source">The original immutable document, retained by identity without cloning or coordinate changes.</param>
    /// <param name="cancellationToken">Cancels complete pose validation and traversal preparation.</param>
    /// <returns>An evaluator whose frames, worlds, palettes and positions use the original document-space numbers.</returns>
    /// <exception cref="ArgumentNullException">The source document is null.</exception>
    /// <exception cref="InvalidDataException">A non-coordinate pose domain is invalid or requires unsupported interpretation.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     Declared units and basis remain attached to the same source object but are not applied, normalized or replaced.
    ///     The caller must perform any output unit/basis conversion explicitly after evaluation. Declared joint-local
    ///     identity skins use the exact stored joint world directly, retaining empty or authored identity bind storage
    ///     without manufacturing an inverse-bind multiplication. Source materials are structurally validated and retained,
    ///     including unresolved reader preparation; numerical poses do not establish material readiness for rendering or
    ///     export.
    ///     All other pose validation,
    ///     relative-morph requirements, native frame/skin arithmetic, index identities, budgets and publication rules are
    ///     identical to the ordinary constructor. This factory does not establish renderer or interchange-format support.
    /// </remarks>
    public static ScenePoseEvaluator CreateSourceSpace(ModelDocument source,
        CancellationToken cancellationToken = default)
    {
        return new ScenePoseEvaluator(source, true, true, false, cancellationToken);
    }

    /// <summary>Prepares ordinary pose evaluation using the document's exact source coordinate numbers.</summary>
    /// <param name="source">The immutable source retained by identity, including its units and basis metadata.</param>
    /// <param name="cancellationToken">Cancels validation and traversal preparation.</param>
    /// <returns>An evaluator that defers only unit and basis interpretation.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="InvalidDataException">A domain other than unit or basis interpretation fails ordinary pose admission.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     No coordinates or declarations are changed. The caller supplies camera and query values in the same
    ///     source coordinates. Unlike <see cref="CreateSourceSpace" />, ordinary material and skin admission remain
    ///     intact, including rejection of joint-local identity binds. Renderer capability checks remain separate.
    /// </remarks>
    public static ScenePoseEvaluator CreateInSourceCoordinates(ModelDocument source,
        CancellationToken cancellationToken = default)
    {
        return CreateInSourceCoordinates(source, false, cancellationToken);
    }

    /// <summary>Prepares ordinary source-coordinate geometry with explicit source-material retention.</summary>
    /// <param name="source">The immutable source retained by identity without coordinate conversion.</param>
    /// <param name="retainSourceMaterials">
    ///     Whether materials require structural validation while interpretation remains
    ///     caller-owned.
    /// </param>
    /// <param name="cancellationToken">Cancels validation and traversal preparation.</param>
    /// <returns>An evaluator deferring coordinate interpretation and, when requested, material interpretation.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="InvalidDataException">Material structure or another ordinary pose domain is invalid.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    /// <remarks>
    ///     Retention does not require property-animation tracks or establish material preparation or rendering support.
    ///     The caller must admit rendering separately. Ordinary skin and relative-morph guards remain unchanged,
    ///     including rejection of joint-local identity binds.
    /// </remarks>
    public static ScenePoseEvaluator CreateInSourceCoordinates(ModelDocument source, bool retainSourceMaterials,
        CancellationToken cancellationToken = default)
    {
        return new ScenePoseEvaluator(source, false, true, retainSourceMaterials, cancellationToken);
    }

    /// <summary>Returns the already validated source parent for internal geometric queries without copying the hierarchy.</summary>
    /// <param name="nodeIndex">An original node index already admitted by the calling query.</param>
    /// <returns>The original parent index, or minus one for a root.</returns>
    internal int GetParentIndex(int nodeIndex)
    {
        return _parents[nodeIndex];
    }

    /// <summary>Creates unpopulated double buffers using the default numeric payload budget.</summary>
    /// <param name="sceneIndex">Exact source scene selecting reachable draw instances.</param>
    /// <param name="cancellationToken">Cancellation observed during preflight and allocation.</param>
    /// <returns>A caller-owned workspace requiring a successful rest or clip sample before reading positions.</returns>
    public ScenePoseWorkspace CreateWorkspace(int sceneIndex, CancellationToken cancellationToken = default)
    {
        return CreateWorkspace(sceneIndex, DefaultMaxBufferBytes, cancellationToken);
    }

    /// <summary>Checks numeric payload sizes before allocating any per-instance pose banks.</summary>
    /// <param name="sceneIndex">Exact source scene; matrices still cover all document nodes and joint ancestors.</param>
    /// <param name="maxBufferBytes">
    ///     Nonnegative limit on both banks' numeric arrays; excludes managed headers and
    ///     source/preparation storage.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked during preflight and allocation.</param>
    /// <param name="maximumAnimationLayers">
    ///     Optional layer capacity, defaulting to the source clip count; animated documents
    ///     require at least one.
    /// </param>
    /// <returns>A workspace whose exact numeric payload is reported by <see cref="ScenePoseWorkspace.BufferByteCount" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scene index or budget is invalid.</exception>
    /// <exception cref="InvalidOperationException">The required numeric payload exceeds the caller's budget.</exception>
    /// <exception cref="OverflowException">The selected instance domain or byte count is not representable.</exception>
    /// <exception cref="OperationCanceledException">Creation was canceled.</exception>
    [SuppressMessage("Design", "CA1068:CancellationToken parameters must come last",
        Justification =
            "The published positional order is retained for existing callers; the optional layer capacity follows the token.")]
    public ScenePoseWorkspace CreateWorkspace(int sceneIndex, long maxBufferBytes,
        CancellationToken cancellationToken = default,
        int? maximumAnimationLayers = null)
    {
        if ((uint)sceneIndex >= (uint)Document.Scenes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(maxBufferBytes);
        var layerCapacity = maximumAnimationLayers ?? Document.Animations.Count;
        ArgumentOutOfRangeException.ThrowIfNegative(layerCapacity, nameof(maximumAnimationLayers));
        if (layerCapacity == 0 && Document.Animations.Count != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumAnimationLayers),
                "Animated documents require at least one layer slot.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var bytes = BaseBufferBytes(layerCapacity, cancellationToken);
        RequireBudget(bytes, maxBufferBytes);
        var selected = new bool[Document.Nodes.Count];
        foreach (var root in Document.Scenes[sceneIndex].RootNodeIndices)
        {
            selected[root] = true;
        }

        foreach (var node in _order)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_parents[node] >= 0)
            {
                selected[node] = selected[_parents[node]];
            }
        }

        var count = 0;
        for (var node = 0; node < Document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!selected[node] || Document.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            count = checked(count + Document.Meshes[mesh].Primitives.Count);
            foreach (var primitive in Document.Meshes[mesh].Primitives)
            {
                bytes = checked(bytes + 2L * Unsafe.SizeOf<Vector3>() * primitive.Vertices.Count);
            }

            RequireBudget(bytes, maxBufferBytes);
        }

        var instances = new ScenePoseInstance[count];
        var cursor = 0;
        for (var node = 0; node < Document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!selected[node] || Document.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            for (var primitive = 0; primitive < Document.Meshes[mesh].Primitives.Count; primitive++)
            {
                instances[cursor++] = new ScenePoseInstance(node, mesh, primitive, Document.Nodes[node].SkinIndex);
            }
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
    public void EvaluateRest(ScenePoseWorkspace workspace, CancellationToken cancellationToken = default)
    {
        Evaluate(workspace, null, 0, 0, cancellationToken);
    }

    /// <summary>Samples one exact clip at a finite nonnegative absolute time, without implicit looping or duration clamping.</summary>
    /// <param name="workspace">Workspace created by this exact evaluator.</param>
    /// <param name="clipIndex">Original animation index; duplicate display names are immaterial.</param>
    /// <param name="absoluteSeconds">
    ///     Clip-local input before explicit clip/controller clocks; standard channels hold endpoints
    ///     and matrix policies remain explicit.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked throughout sampling and immediately before publication.</param>
    /// <exception cref="ArgumentOutOfRangeException">The clip index or time is invalid.</exception>
    /// <exception cref="ArgumentException">The workspace belongs to another evaluator.</exception>
    /// <exception cref="InvalidOperationException">The workspace is already being evaluated.</exception>
    /// <exception cref="ArithmeticException">A sampled rotation is undefined or composition/deformation is non-finite.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the previous pose is unchanged.</exception>
    public void EvaluateClip(ScenePoseWorkspace workspace, int clipIndex, float absoluteSeconds,
        CancellationToken cancellationToken = default)
    {
        EvaluateClip(workspace, clipIndex, absoluteSeconds, absoluteSeconds, cancellationToken);
    }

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
    /// <exception cref="OperationCanceledException">
    ///     Sampling was canceled; both times and the previous vectors remain
    ///     unchanged.
    /// </exception>
    public void EvaluateClip(ScenePoseWorkspace workspace, int clipIndex, float absoluteSeconds,
        double presentationSeconds, CancellationToken cancellationToken = default)
    {
        if ((uint)clipIndex >= (uint)Document.Animations.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(clipIndex));
        }

        if (!float.IsFinite(absoluteSeconds) || absoluteSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteSeconds));
        }

        if (!double.IsFinite(presentationSeconds) || presentationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(presentationSeconds));
        }

        Evaluate(workspace, clipIndex, absoluteSeconds, presentationSeconds, cancellationToken);
    }

    /// <summary>
    ///     Validates simultaneous layer domains and conflicting transform ownership before allocating pose or GPU
    ///     resources.
    /// </summary>
    /// <param name="document">
    ///     An immutable source whose topology and channels have passed
    ///     <see cref="SceneValidation.Validate" />.
    /// </param>
    /// <param name="layers">Stable clip identities, independent times and normal weights.</param>
    /// <param name="cancellationToken">Cancellation checked during layer and track traversal.</param>
    /// <exception cref="ArgumentNullException">The document or layers are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A clip index, time or weight is invalid.</exception>
    /// <exception cref="NotSupportedException">
    ///     Positive layers conflict on transform ownership or request unsupported Granny 2
    ///     blending.
    /// </exception>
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
    /// <exception cref="NotSupportedException">
    ///     Positive layers conflict on transform ownership or request unsupported Granny 2
    ///     blending.
    /// </exception>
    /// <exception cref="ArithmeticException">A channel, transform or deformation is not finite and representable.</exception>
    /// <exception cref="OperationCanceledException">Evaluation was canceled; the previous published pose remains unchanged.</exception>
    /// <remarks>
    ///     Each property uses its own contributing weights. Totals below one blend with authored rest;
    ///     larger totals normalize. Rotations use sequential shortest-path spherical interpolation in
    ///     input order; matrices blend all elements without decomposition. Skin weights are unchanged.
    ///     If any positive layer supplies a transform basis for a node, every layer driving that node's
    ///     components or basis contributes its complete sampled local matrix, including authored components
    ///     without channels. These matrices use one weight per contributing layer and authored rest residual.
    ///     A linear-slot node (<see cref="SceneNode.LocalLinearTrs" />) uses its stored translation, slot and scale as
    ///     rest: a total rotation weight of at least one replaces the whole slot with the mixed rotation, a smaller
    ///     positive total blends the slot's nine linear elements toward that rotation's matrix, no rotation weight
    ///     keeps the slot exact, and a complete layer matrix keeps the slot unless that layer samples the rotation.
    ///     A positive Granny 1 SRT matrix contribution selects its native parent-matrix arithmetic for that node;
    ///     local matrix mixing remains the Shared policy above, not native Granny layer blending.
    ///     Granny 2 source nodes instead require one full-weight transform contribution and retain its native frame;
    ///     unsupported partial or multiple-control blending is rejected before publication.
    ///     No implicit looping, additive blending or previous-frame accumulation occurs.
    /// </remarks>
    public void EvaluateLayers(ScenePoseWorkspace workspace, IReadOnlyList<SceneAnimationLayer> layers,
        double presentationSeconds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(layers);
        if (!ReferenceEquals(workspace.Owner, this))
        {
            throw new ArgumentException("The pose workspace belongs to another evaluator.", nameof(workspace));
        }

        if (!double.IsFinite(presentationSeconds) || presentationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(presentationSeconds));
        }

        if (layers.Count > workspace.MaxAnimationLayers)
        {
            throw new ArgumentOutOfRangeException(nameof(layers),
                $"Pose workspace admits at most {workspace.MaxAnimationLayers} animation layers.");
        }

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
            if (Document.Animations.Count != 0)
            {
                ScenePoseLayerMixer.Apply(Document, _matrixCurves, state, cancellationToken);
            }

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
        finally
        {
            workspace.EndEvaluation();
        }
    }

    /// <summary>Counts both banks' node, morph, layer, scratch and joint numeric arrays using checked arithmetic.</summary>
    /// <param name="layerCapacity">Maximum copied layer identities in each bank.</param>
    /// <param name="cancellationToken">Cancellation checked across the source domains.</param>
    /// <returns>Numeric bytes before selected-instance position buffers are added.</returns>
    private long BaseBufferBytes(int layerCapacity, CancellationToken cancellationToken)
    {
        var bytes = checked(2L * Document.Nodes.Count * (2 * Unsafe.SizeOf<Matrix4x4>() + Unsafe.SizeOf<SceneTrs>()));
        if (HasPropertyTracks)
        {
            bytes = checked(bytes + 2 * ScenePropertyPoseState.BufferBytes(Document, cancellationToken));
        }

        bytes = checked(bytes + 2L * layerCapacity * Unsafe.SizeOf<SceneAnimationLayer>());
        if (HasTransformBases)
        {
            bytes = checked(bytes + 2L * Document.Nodes.Count * Unsafe.SizeOf<SceneTrs>());
        }

        if (HasGrannySrtTracks)
        {
            bytes = checked(bytes + 2L * Document.Nodes.Count * sizeof(byte));
        }

        if (HasGranny2Frames)
        {
            bytes = checked(bytes + 2L * Document.Nodes.Count * Unsafe.SizeOf<SceneGranny2Frame?>());
        }

        var maximumMorphTargets = 0;
        foreach (var node in Document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (node.MeshIndex is { } mesh)
            {
                bytes = checked(bytes + 2L * sizeof(float) * Document.Meshes[mesh].Primitives[0].MorphTargets.Count);
                if (HasMorphTargetTracks)
                {
                    bytes =
                        checked(bytes + 2L * sizeof(double) * Document.Meshes[mesh].Primitives[0].MorphTargets.Count);
                }

                maximumMorphTargets = Math.Max(maximumMorphTargets,
                    Document.Meshes[mesh].Primitives[0].MorphTargets.Count);
            }
        }

        if (Document.Animations.Count != 0)
        {
            bytes = checked(bytes + 2L * Document.Nodes.Count * (Unsafe.SizeOf<ScenePoseBlendWeights>() + sizeof(byte))
                                  + 2L * sizeof(float) * maximumMorphTargets);
        }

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
        if (bytes > limit)
        {
            throw new InvalidOperationException(
                $"Pose workspace requires {bytes} numeric buffer bytes, exceeding the {limit} byte limit.");
        }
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
        if (!ReferenceEquals(workspace.Owner, this))
        {
            throw new ArgumentException("The pose workspace belongs to another evaluator.", nameof(workspace));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var state = workspace.BeginEvaluation();
        try
        {
            Reset(state, cancellationToken);
            if (clipIndex is { } clip)
            {
                ApplyClip(state, clip, seconds, cancellationToken);
            }

            ComposeWorlds(state, cancellationToken);
            Deform(state, workspace.Instances, cancellationToken);
            state.ClipIndex = clipIndex;
            state.SampleTimeSeconds = seconds;
            state.PresentationTimeSeconds = presentationSeconds;
            state.AuthoredDurationSeconds = clipIndex is { } index ? Document.Animations[index].DurationSeconds : null;
            state.IsLayeredPose = false;
            state.AnimationLayers.Count = clipIndex.HasValue ? 1 : 0;
            if (clipIndex is { } layerClip)
            {
                state.AnimationLayers.Set(0, new SceneAnimationLayer(layerClip, seconds));
            }

            cancellationToken.ThrowIfCancellationRequested();
            workspace.Publish();
        }
        finally
        {
            workspace.EndEvaluation();
        }
    }

    /// <summary>Restores exact local matrices and explicit component bases, without decomposing matrix-only nodes.</summary>
    /// <param name="state">Unpublished destination bank.</param>
    /// <param name="cancellationToken">Cancellation observed per source node.</param>
    /// <remarks>
    ///     A linear-slot node starts from its stored translation and scale. Its placeholder rotation never reaches a
    ///     published local: only a clip that samples the node's rotation composes the components without the stored
    ///     slot, and the node's last recompose in that clip follows the sample.
    /// </remarks>
    private void Reset(ScenePoseState state, CancellationToken cancellationToken)
    {
        state.Properties?.Reset(cancellationToken);
        for (var node = 0; node < Document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            state.LocalMatrices[node] = Document.Nodes[node].LocalTransform;
            if (state.GrannyWorldComposition.Length != 0)
            {
                state.GrannyWorldComposition[node] = 0;
            }

            if (state.Granny2Frames.Length != 0)
            {
                state.Granny2Frames[node] = Document.Nodes[node].Granny2Transform;
            }

            state.Components[node] = SceneComponentBase.Seed(Document.Nodes[node]);
            var destination = state.MorphWeights[node];
            if (SceneMorphDefaults.Get(Document, node) is not { } defaults)
            {
                Array.Clear(destination);
            }
            else
            {
                for (var target = 0; target < destination.Length; target++)
                {
                    if ((target & 1023) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    destination[target] = defaults[target];
                }
            }
        }
    }

    /// <summary>Samples complete node-targeted channels; full matrix channels remain independent of component channels.</summary>
    /// <param name="state">Unpublished destination.</param>
    /// <param name="clipIndex">Exact validated clip.</param>
    /// <param name="seconds">Finite absolute time.</param>
    /// <param name="cancellationToken">Cancellation observed during channel work.</param>
    /// <remarks>
    ///     A linear-slot node keeps its stored slot unless this clip samples its rotation. The decision is made once
    ///     per clip, so the node's last recompose follows all of its component writes whatever the track order.
    /// </remarks>
    private void ApplyClip(ScenePoseState state, int clipIndex, float seconds, CancellationToken cancellationToken)
    {
        state.Properties?.ApplyClip(Document.Animations[clipIndex], seconds, cancellationToken);
        var clip = Document.Animations[clipIndex];
        var clipSeconds = clip.Clock?.Map(seconds) ?? seconds;
        Span<float> vector = stackalloc float[3];
        foreach (var track in clip.TransformTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (track.State == SceneAnimationChannelState.NotDriven)
            {
                continue;
            }

            var components = state.Components[track.NodeIndex];
            var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
            if (track.Property == SceneTransformProperty.Rotation)
            {
                components = components with
                {
                    Rotation = ScenePoseChannel.SampleRotation(track, trackSeconds, cancellationToken)
                };
            }
            else
            {
                ScenePoseChannel.SampleTransform(track, trackSeconds, vector, cancellationToken);
                var value = new Vector3(vector[0], vector[1], vector[2]);
                components = track.Property == SceneTransformProperty.Translation
                    ? components with { Translation = value }
                    : components with { Scale = value };
            }

            state.Components[track.NodeIndex] = components;
            state.LocalMatrices[track.NodeIndex] = SceneComponentBase.Compose(Document.Nodes[track.NodeIndex],
                components, ReplacesSlot(clipIndex, track.NodeIndex));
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
            state.LocalMatrices[track.NodeIndex] = SceneComponentBase.Compose(Document.Nodes[track.NodeIndex],
                components, ReplacesSlot(clipIndex, track.NodeIndex));
        }

        foreach (var basis in clip.TransformBases)
        {
            cancellationToken.ThrowIfCancellationRequested();
            state.LocalMatrices[basis.NodeIndex] = SceneComponentBase.Compose(Document.Nodes[basis.NodeIndex],
                state.Components[basis.NodeIndex], ReplacesSlot(clipIndex, basis.NodeIndex)) * basis.PostTransform;
        }

        for (var track = 0; track < clip.MatrixTracks.Count; track++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var channel = clip.MatrixTracks[track];
            var trackSeconds = channel.Clock?.Map(clipSeconds) ?? clipSeconds;
            if (channel.Granny2Srt is { } granny2)
            {
                var frame = granny2.SampleFrame(trackSeconds, cancellationToken);
                state.Granny2Frames[channel.NodeIndex] = frame;
                state.LocalMatrices[channel.NodeIndex] = frame.ToLocalMatrix(cancellationToken);
            }
            else
            {
                state.LocalMatrices[channel.NodeIndex] =
                    _matrixCurves[clipIndex][track].Sample(trackSeconds, cancellationToken);
            }

            if (channel.GrannySrt is not null)
            {
                state.GrannyWorldComposition[channel.NodeIndex] = 1;
            }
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

    /// <summary>Lists the linear-slot nodes whose stored slot one clip replaces with a sampled rotation.</summary>
    /// <param name="document">The validated source whose node forms select linear-slot targets.</param>
    /// <param name="clip">One validated clip; translation, scale, matrix and basis channels never replace a slot.</param>
    /// <param name="cancellationToken">Cancellation checked per transform and Euler track.</param>
    /// <returns>
    ///     The nodes driven by a keyed or constant quaternion rotation or by any Euler rotation, or null when the clip
    ///     replaces no slot.
    /// </returns>
    private static FrozenSet<int>? ReplacedSlots(ModelDocument document, SceneAnimation clip,
        CancellationToken cancellationToken)
    {
        var nodes = new HashSet<int>();
        foreach (var track in clip.TransformTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (track.Property == SceneTransformProperty.Rotation &&
                track.State != SceneAnimationChannelState.NotDriven &&
                document.Nodes[track.NodeIndex].LocalLinearTrs is not null)
            {
                nodes.Add(track.NodeIndex);
            }
        }

        foreach (var node in clip.EulerRotationTracks.Select(static track => track.NodeIndex))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Nodes[node].LocalLinearTrs is not null)
            {
                nodes.Add(node);
            }
        }

        return nodes.Count == 0 ? null : nodes.ToFrozenSet();
    }

    /// <summary>Reports whether one clip replaces a linear-slot node's stored slot with a sampled rotation.</summary>
    /// <param name="clipIndex">A validated source clip index.</param>
    /// <param name="node">A validated source node index.</param>
    /// <returns>True only for a linear-slot node that the clip drives with a rotation sample.</returns>
    private bool ReplacesSlot(int clipIndex, int node)
    {
        return _replacedSlots[clipIndex]?.Contains(node) == true;
    }

    /// <summary>Composes the complete source forest, then forms every palette using its declared bind interpretation.</summary>
    /// <param name="state">Unpublished bank with sampled local matrices.</param>
    /// <param name="cancellationToken">Cancellation checked per node and joint.</param>
    private void ComposeWorlds(ScenePoseState state, CancellationToken cancellationToken)
    {
        foreach (var node in _order)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var world = state.LocalMatrices[node];
            if (Document.Nodes[node].RigidSkinBinding is { } rigid)
            {
                world = ComposeSkinMatrix(state, Document.Skins[rigid.SkinIndex], rigid.JointIndex, cancellationToken);
            }
            else if (state.Granny2Frames.Length != 0 && state.Granny2Frames[node] is { } granny2)
            {
                var parent = _parents[node] >= 0 ? state.WorldMatrices[_parents[node]] : Matrix4x4.Identity;
                world = granny2.ComposeWorld(parent, cancellationToken);
            }
            else if (_parents[node] >= 0)
            {
                var useNativeComposition = Document.Nodes[node].WorldComposition == SceneWorldComposition.Granny1Pc53 ||
                                           (state.GrannyWorldComposition.Length != 0 &&
                                            state.GrannyWorldComposition[node] != 0);
                world = useNativeComposition
                    ? SceneGrannySrtMath.ComposeWorld(state.LocalMatrices[node], state.WorldMatrices[_parents[node]])
                    : state.LocalMatrices[node] * state.WorldMatrices[_parents[node]];
            }

            if (!SceneValidation.IsFiniteAffine(world))
            {
                throw new ArithmeticException("Pose composition produced a non-finite affine transform.");
            }

            state.WorldMatrices[node] = world;
        }

        for (var skinIndex = 0; skinIndex < Document.Skins.Count; skinIndex++)
        {
            var skin = Document.Skins[skinIndex];
            for (var joint = 0; joint < skin.JointNodeIndices.Count; joint++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                state.SkinMatrices[skinIndex][joint] = ComposeSkinMatrix(state, skin, joint, cancellationToken);
            }
        }
    }

    /// <summary>Uses the same sampled source frame for rigid attachments and complete vertex-skin palettes.</summary>
    /// <param name="state">The unpublished bank with the selected joint's world already composed.</param>
    /// <param name="skin">An admitted palette retaining its authored bind interpretation.</param>
    /// <param name="joint">The exact index within that palette.</param>
    /// <param name="cancellationToken">Cancellation passed to source-specific composite arithmetic.</param>
    /// <returns>The complete finite skin-composite matrix without an extra local-to-parent multiplication.</returns>
    /// <exception cref="ArithmeticException">The composite is not finite and affine.</exception>
    private static Matrix4x4 ComposeSkinMatrix(ScenePoseState state, SceneSkin skin, int joint,
        CancellationToken cancellationToken)
    {
        var node = skin.JointNodeIndices[joint];
        return SceneSkinComposition.Compose(skin, joint, state.WorldMatrices[node],
            state.Granny2Frames.Length != 0 ? state.Granny2Frames[node] : null, cancellationToken);
    }

    /// <summary>Deforms each selected instance independently, retaining every source vertex and influence slot.</summary>
    /// <param name="state">Unpublished matrices, morph weights and position output.</param>
    /// <param name="instances">Exact selected draw identities.</param>
    /// <param name="cancellationToken">Cancellation checked during vertices, targets and influence traversal.</param>
    private void Deform(ScenePoseState state, IReadOnlyList<ScenePoseInstance> instances,
        CancellationToken cancellationToken)
    {
        for (var instance = 0; instance < instances.Count; instance++)
        {
            var identity = instances[instance];
            var primitive = Document.Meshes[identity.MeshIndex].Primitives[identity.PrimitiveIndex];
            var weights = state.MorphWeights[identity.NodeIndex];
            for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
            {
                if ((vertex & 255) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var position = ScenePositionDeformation.Morph(primitive, vertex, weights, cancellationToken);
                position = identity.SkinIndex is { } skin
                    ? ScenePositionDeformation.Skin(position, primitive.SkinInfluences!, vertex,
                        state.SkinMatrices[skin], cancellationToken)
                    : Vector3.Transform(position, state.WorldMatrices[identity.NodeIndex]);
                if (!SceneValidation.IsFinite(position))
                {
                    throw new ArithmeticException("Position deformation produced a non-finite result.");
                }

                state.Positions[instance][vertex] = position;
            }
        }
    }
}
