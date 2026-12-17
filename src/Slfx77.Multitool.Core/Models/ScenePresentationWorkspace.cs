using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Caller-owned visibility and camera presentation for one immutable document and selected scene.</summary>
/// <remarks>
///     Two bounded matrix banks retain final node transforms and orthogonal world corrections;
///     source pose buffers are never modified. Affected skins have bounded position double buffers.
///     Serialize updates, pose sampling and reads.
///     Failed/canceled updates preserve the previous publication. Local versions are not source leases
///     or proof that a native frame was displayed. Billboard translation uses the current sampled pivot.
///     Numeric property poses retain original material declarations; presentation admission does not establish renderer
///     support.
///     Typed facing runs after pose sampling and inherited presentation; animated orthogonal bases and declared
///     reflections and billboard-presented skin joints are supported. Mesh-facing skins, sky-presented joints,
///     camera-presented joint ancestry outside the selected scene and sampled shear/singular axes remain unsupported.
///     Legacy presentation retains its narrower basis-preserving animation and proper-handed conventions.
///     Source layer sets are drawn through one <see cref="SceneLayerVisibility" />: its node answer is ANDed into
///     the published visibility as a separate term and is not inherited, so a shown descendant under a hidden listed
///     ancestor stays visible, while authored and animated visibility still pass to children.
/// </remarks>
public sealed class ScenePresentationWorkspace
{
    /// <summary>
    ///     Default conservative bound for owned numeric arrays, skin-bank reference tables and constructor scratch: 64
    ///     MiB.
    /// </summary>
    public const long DefaultMaximumBytes = 64L * 1024 * 1024;

    private readonly bool[]? _authoredVisible;
    private readonly bool[] _billboard;
    private readonly bool[] _cameraSkins;
    private readonly bool[] _flipbook;
    private readonly SceneLayerVisibility? _layers;
    private readonly int[] _order;
    private readonly int[] _parents;
    private readonly bool _retainSourceGeometry;
    private readonly bool _retainSourceMaterials;
    private readonly bool[] _selected;
    private readonly ScenePresentationSkinBuffers? _skins;
    private readonly bool[] _sky;
    private readonly bool _useSourceCoordinates;
    private Matrix4x4[] _corrections;
    private int _updating;
    private bool[] _visible;
    private Matrix4x4[] _workingCorrections;
    private bool[] _workingVisible;
    private Matrix4x4[] _workingWorld;
    private Matrix4x4[] _world;

    /// <summary>Validates presentation and allocates bounded matrix storage with the default budget.</summary>
    /// <param name="document">The unchanged source snapshot.</param>
    /// <param name="sceneIndex">The selected source scene.</param>
    /// <param name="cancellationToken">Cancellation checked during validation, traversal and allocation.</param>
    public ScenePresentationWorkspace(ModelDocument document, int sceneIndex,
        CancellationToken cancellationToken = default)
        : this(document, sceneIndex, DefaultMaximumBytes, cancellationToken)
    {
    }

    /// <summary>Admits represented effects and budgets node and affected-skin double buffers before publication.</summary>
    /// <param name="document">The immutable source, retained without modifying its nodes or geometry.</param>
    /// <param name="sceneIndex">The exact source scene whose subtree presentation is enabled.</param>
    /// <param name="maximumBytes">
    ///     Nonnegative conservative numeric storage limit, excluding managed headers, source and
    ///     general validation storage.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked throughout bounded work.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scene or budget is invalid.</exception>
    /// <exception cref="InvalidDataException">The original document is malformed.</exception>
    /// <exception cref="InvalidOperationException">The presentation storage budget is exceeded.</exception>
    /// <exception cref="NotSupportedException">A selected effect would lose skin, animation, scale or shear behavior.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    public ScenePresentationWorkspace(ModelDocument document, int sceneIndex, long maximumBytes,
        CancellationToken cancellationToken = default)
        : this(document, sceneIndex, maximumBytes, false, false, false, null, cancellationToken)
    {
    }

    /// <summary>Shares presentation preparation while retaining the exact evaluator's coordinate contract.</summary>
    /// <param name="document">The exact source document.</param>
    /// <param name="sceneIndex">The selected source scene.</param>
    /// <param name="maximumBytes">The conservative storage budget.</param>
    /// <param name="useSourceCoordinates">Whether only unit and basis interpretation is deferred.</param>
    /// <param name="retainSourceMaterials">Whether the pose explicitly defers material interpretation to a separate consumer.</param>
    /// <param name="retainSourceGeometry">Whether the pose explicitly retains structurally checked auxiliary geometry.</param>
    /// <param name="layers">
    ///     The shared layer state of this document, or null to draw the source defaults of any layer sets it declares.
    /// </param>
    /// <param name="cancellationToken">Cancels validation, traversal and allocation.</param>
    private ScenePresentationWorkspace(ModelDocument document, int sceneIndex, long maximumBytes,
        bool useSourceCoordinates, bool retainSourceMaterials, bool retainSourceGeometry,
        SceneLayerVisibility? layers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        if ((uint)sceneIndex >= (uint)document.Scenes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        }

        if (layers is not null && !ReferenceEquals(layers.Document, document))
        {
            throw new ArgumentException("The layer state belongs to another document.", nameof(layers));
        }

        cancellationToken.ThrowIfCancellationRequested();
        // Four matrix banks, traversal and visibility masks, plus bounded group/index/DFS scratch.
        // Reserve conservatively per node; no frame-count-sized allocation occurs before membership is checked.
        BufferByteCount = checked(384L * document.Nodes.Count);
        if (BufferByteCount > maximumBytes)
        {
            throw new InvalidOperationException("Scene presentation storage budget exceeded.");
        }

        if (retainSourceGeometry)
        {
            SceneValidation.ValidatePoseRetainingSourceGeometry(document, useSourceCoordinates, cancellationToken);
        }
        else if (useSourceCoordinates)
        {
            SceneValidation.ValidatePoseInSourceCoordinates(document, retainSourceMaterials, cancellationToken);
        }
        else
        {
            SceneValidation.ValidatePose(document, false, retainSourceMaterials, cancellationToken);
        }

        Document = document;
        SceneIndex = sceneIndex;
        _useSourceCoordinates = useSourceCoordinates;
        _retainSourceMaterials = retainSourceMaterials;
        _retainSourceGeometry = retainSourceGeometry;
        var count = document.Nodes.Count;
        _parents = new int[count];
        Array.Fill(_parents, -1);
        _order = new int[count];
        _selected = new bool[count];
        _sky = new bool[count];
        _billboard = new bool[count];
        _flipbook = new bool[count];
        _cameraSkins = new bool[count];
        _visible = new bool[count];
        _workingVisible = new bool[count];
        _world = new Matrix4x4[count];
        _corrections = new Matrix4x4[count];
        _workingWorld = new Matrix4x4[count];
        _workingCorrections = new Matrix4x4[count];
        if (document.LayerSets.Count != 0)
        {
            _layers = layers ?? new SceneLayerVisibility(document);
            _authoredVisible = new bool[count];
        }

        PrepareHierarchy(cancellationToken);
        ValidateFlipbooks(cancellationToken);
        ValidateEffects(cancellationToken);
        if (HasCameraAffectedSkins)
        {
            _skins = new ScenePresentationSkinBuffers(document, _selected, _cameraSkins,
                maximumBytes - BufferByteCount, cancellationToken);
            BufferByteCount = checked(BufferByteCount + _skins.BufferByteCount);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>The exact source document retained by this presentation.</summary>
    public ModelDocument Document { get; }

    /// <summary>The original scene index selecting effect masks and geometry.</summary>
    public int SceneIndex { get; }

    /// <summary>Whether selected sky or billboard nodes require a camera; visibility and flipbook presentation alone do not.</summary>
    public bool RequiresCamera { get; private set; }

    /// <summary>Whether a selected skin must be deformed again using billboard-presented joint matrices.</summary>
    public bool HasCameraAffectedSkins { get; private set; }

    /// <summary>
    ///     A conservative bound on owned numeric payload including constructor scratch, excluding headers and source
    ///     validation.
    /// </summary>
    public long BufferByteCount { get; }

    /// <summary>
    ///     Whether selected indexed geometry remains after excluding camera-dependent skins and sky, billboard and
    ///     flipbook subtrees.
    /// </summary>
    public bool HasFrameableGeometry { get; private set; }

    /// <summary>Whether the selected scene contains indexed non-sky geometry, including billboard and flipbook subtrees.</summary>
    public bool HasPreviewGeometry { get; private set; }

    /// <summary>The borrowed exact pose of the last successful update, or null before publication.</summary>
    public ScenePoseWorkspace? Pose { get; private set; }

    /// <summary>The exact local pose version sampled by the last successful update.</summary>
    public long PoseVersion { get; private set; }

    /// <summary>
    ///     The immutable camera of the last successful update, or null before publication or after an update without a
    ///     camera.
    /// </summary>
    public CameraFrame? Camera { get; private set; }

    /// <summary>Successful presentation updates, including camera changes without pose changes.</summary>
    public long Version { get; private set; }

    /// <summary>
    ///     The layer state whose node answer this presentation publishes, or null when the document declares no layer
    ///     set.
    /// </summary>
    public SceneLayerVisibility? Layers => _layers;

    /// <summary>The <see cref="SceneLayerVisibility.Version" /> read by the last successful update, or 0 without layers.</summary>
    public int LayersVersion { get; private set; }

    /// <summary>Prepares presentation in the coordinate interpretation explicitly admitted by the pose's evaluator.</summary>
    /// <param name="pose">The validated pose layout; a published sample is not required.</param>
    /// <param name="cancellationToken">Cancels validation, traversal and allocation.</param>
    /// <returns>A presentation retaining the exact pose document and selected scene.</returns>
    /// <remarks>
    ///     Source coordinates stay unchanged, including their metadata. Explicit material and auxiliary-geometry retention
    ///     carry forward without establishing rendering support. Ordinary skin and effect admission still applies, and broader
    ///     numerical source evaluation alone does not grant material retention for presentation.
    /// </remarks>
    public static ScenePresentationWorkspace CreateForPose(ScenePoseWorkspace pose,
        CancellationToken cancellationToken = default)
    {
        return CreateForPose(pose, DefaultMaximumBytes, cancellationToken);
    }

    /// <summary>Prepares presentation that draws a shared layer state over the pose's evaluator interpretation.</summary>
    /// <param name="pose">The validated pose layout; a published sample is not required.</param>
    /// <param name="layers">
    ///     The layer state of the pose's exact document, shared by reference with every other consumer of the same
    ///     prepared input; null draws the source defaults.
    /// </param>
    /// <param name="cancellationToken">Cancels validation, traversal and allocation.</param>
    /// <returns>A presentation retaining the exact pose document, selected scene and layer state.</returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="ArgumentException">The layer state belongs to another document.</exception>
    public static ScenePresentationWorkspace CreateForPose(ScenePoseWorkspace pose, SceneLayerVisibility? layers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        return new ScenePresentationWorkspace(pose.Document, pose.SceneIndex, DefaultMaximumBytes,
            pose.Owner.UsesSourceCoordinates, pose.Owner.RetainsSourceMaterials, pose.Owner.RetainsSourceGeometry,
            layers, cancellationToken);
    }

    /// <summary>Prepares bounded presentation using the validated pose's explicit coordinate interpretation.</summary>
    /// <param name="pose">The exact validated source layout, retained without copying or transforming its document.</param>
    /// <param name="maximumBytes">The unchanged conservative presentation storage budget.</param>
    /// <param name="cancellationToken">Cancels validation, traversal and allocation.</param>
    /// <returns>A presentation with the same source, scene and explicit coordinate/material/geometry policies as the pose.</returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="InvalidDataException">The source fails ordinary non-coordinate presentation admission.</exception>
    /// <exception cref="NotSupportedException">A selected effect is unsupported.</exception>
    public static ScenePresentationWorkspace CreateForPose(ScenePoseWorkspace pose, long maximumBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        return new ScenePresentationWorkspace(pose.Document, pose.SceneIndex, maximumBytes,
            pose.Owner.UsesSourceCoordinates, pose.Owner.RetainsSourceMaterials, pose.Owner.RetainsSourceGeometry,
            null, cancellationToken);
    }

    /// <summary>Detects source effects needing an explicit presentation owner, including rest and animated visibility.</summary>
    /// <param name="document">The immutable source document; this query does not establish renderer support.</param>
    /// <returns>
    ///     True for typed/legacy facing, sky, flipbook, hidden rest nodes, animated node visibility or source layer
    ///     sets.
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static bool HasEffects(ModelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.LayerSets.Count != 0 ||
               document.Nodes.Any(static node => !node.Visible || node.Billboard is not null ||
                                                 (node.Presentation is { } effect &&
                                                  (effect.IsSky || effect.Billboard != SceneBillboardMode.None ||
                                                   effect.Flipbook is not null))) ||
               document.Animations.Any(static clip =>
                   clip.PropertyTracks.Any(static track => track.Target.Kind == ScenePropertyKind.NodeVisibility));
    }

    /// <summary>Returns whether the original node inherits a selected sky subtree.</summary>
    /// <param name="nodeIndex">Exact document node index.</param>
    /// <returns>False for unselected nodes.</returns>
    public bool IsSky(int nodeIndex)
    {
        return _sky[RequireIndex(nodeIndex)];
    }

    /// <summary>Returns whether the original node inherits a selected billboard subtree.</summary>
    /// <param name="nodeIndex">Exact document node index.</param>
    /// <returns>True for a billboard and all its descendants.</returns>
    public bool IsBillboard(int nodeIndex)
    {
        return _billboard[RequireIndex(nodeIndex)];
    }

    /// <summary>Returns whether the original node belongs to a selected flipbook member's subtree.</summary>
    /// <param name="nodeIndex">Exact source node index.</param>
    /// <returns>False for unselected nodes.</returns>
    public bool IsFlipbook(int nodeIndex)
    {
        return _flipbook[RequireIndex(nodeIndex)];
    }

    /// <summary>Identifies selected mesh nodes whose skin joints inherit billboard facing.</summary>
    /// <param name="nodeIndex">Exact source node index.</param>
    /// <returns>False for rigid, unaffected or unselected nodes.</returns>
    public bool IsCameraAffectedSkin(int nodeIndex)
    {
        return _cameraSkins[RequireIndex(nodeIndex)];
    }

    /// <summary>Returns skin positions deformed with presented joints, or unchanged pose positions for other draws.</summary>
    /// <param name="instanceIndex">Exact index in the current pose's Instances collection.</param>
    /// <returns>
    ///     Borrowed positions in original vertex order, valid until the next successful update or pose change.
    ///     Ordinary rigid positions still require GetWorldCorrection; affected skin positions need no further mesh correction.
    /// </returns>
    /// <exception cref="InvalidOperationException">The publication is absent, stale or being updated.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The instance is outside the selected draw domain.</exception>
    public ReadOnlyMemory<Vector3> GetWorldPositions(int instanceIndex)
    {
        RequireCurrent();
        return _skins is null ? Pose!.GetWorldPositions(instanceIndex) : _skins.GetWorldPositions(Pose!, instanceIndex);
    }

    /// <summary>Returns the published inherited visibility for this exact pose and presentation revision.</summary>
    /// <param name="nodeIndex">Exact source node index.</param>
    /// <returns>
    ///     False for unselected nodes, hidden pose ancestry, an inactive frame ancestor or a node the layer state hid at
    ///     the last update.
    /// </returns>
    /// <exception cref="InvalidOperationException">The publication is absent, stale or being updated.</exception>
    /// <remarks>
    ///     A layer change does not make the publication stale here; <see cref="IsCurrentFor" /> tells a consumer that
    ///     it must update before reading.
    /// </remarks>
    public bool IsVisible(int nodeIndex)
    {
        RequireCurrent();
        return _visible[RequireIndex(nodeIndex)];
    }

    /// <summary>Returns the final camera-presented node transform without applying it to already-world-space vertices.</summary>
    /// <param name="nodeIndex">Exact document node index.</param>
    /// <returns>The source world matrix followed by its presentation correction.</returns>
    /// <exception cref="InvalidOperationException">No current presentation exists or its borrowed pose changed.</exception>
    public Matrix4x4 GetWorldTransform(int nodeIndex)
    {
        RequireCurrent();
        return _world[RequireIndex(nodeIndex)];
    }

    /// <summary>Returns the orthogonal transform applied once to already-posed world positions and directions.</summary>
    /// <param name="nodeIndex">Exact document node index.</param>
    /// <returns>Identity for unaffected nodes; source scale remains in the pose. Explicit reflections may reverse handedness.</returns>
    /// <exception cref="InvalidOperationException">No current presentation exists or its borrowed pose changed.</exception>
    public Matrix4x4 GetWorldCorrection(int nodeIndex)
    {
        RequireCurrent();
        return _corrections[RequireIndex(nodeIndex)];
    }

    /// <summary>
    ///     Publishes visibility, absolute transforms and affected-skin positions together without changing pose arrays or
    ///     accumulating facing.
    /// </summary>
    /// <param name="pose">A complete borrowed pose of this exact document and selected scene.</param>
    /// <param name="camera">
    ///     The actual immutable camera basis, or null when <see cref="RequiresCamera" /> is false;
    ///     axial modes use its eye even under orthographic projection.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked per node and before publication.</param>
    /// <exception cref="ArgumentNullException">The pose is null, or a selected sky or billboard requires a missing camera.</exception>
    /// <exception cref="ArgumentException">The pose belongs to another document or scene.</exception>
    /// <exception cref="InvalidOperationException">The pose is unpublished, changes during work, or update is reentrant.</exception>
    /// <exception cref="NotSupportedException">A sampled billboard would require a nonrigid correction.</exception>
    /// <exception cref="ArithmeticException">A presented world matrix is not finite affine.</exception>
    /// <exception cref="OperationCanceledException">Update was canceled; the preceding publication remains intact.</exception>
    public void Update(ScenePoseWorkspace pose, CameraFrame? camera, CancellationToken cancellationToken = default)
    {
        if (RequiresCamera)
        {
            ArgumentNullException.ThrowIfNull(camera);
        }

        RequirePose(pose);
        cancellationToken.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _updating, 1, 0) != 0)
        {
            throw new InvalidOperationException("Scene presentation cannot update concurrently or reentrantly.");
        }

        try
        {
            var poseVersion = pose.Version;
            var sampleTime = pose.PresentationTimeSeconds;
            var nextVersion = checked(Version + 1);
            // Authored visibility inherits through its own array; the layer answer is one coherent publication
            // read once here and ANDed per node without passing to children.
            var authored = _authoredVisible ?? _workingVisible;
            var layersVersion = 0;
            var shown = _layers?.ReadShown(out layersVersion);
            foreach (var index in _order)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sourceWorld = pose.WorldMatrices.Span[index];
                var parent = _parents[index];
                var frame = Document.Nodes[index].Presentation?.Flipbook;
                authored[index] = _selected[index] && pose.IsNodeVisible(index) &&
                                  (parent < 0 || authored[parent]) &&
                                  (frame is null || frame.FrameIndex == frame.Sample(sampleTime));
                if (shown is not null)
                {
                    _workingVisible[index] = authored[index] && shown[index];
                }

                var correction = parent >= 0 ? _workingCorrections[parent] : Matrix4x4.Identity;
                if (_sky[index] && (parent < 0 || !_sky[parent]))
                {
                    correction *= Matrix4x4.CreateTranslation(camera!.Pose.Position);
                }

                var world = sourceWorld * correction;
                var node = Document.Nodes[index];
                var mode = _selected[index]
                    ? node.Presentation?.Billboard ?? SceneBillboardMode.None
                    : SceneBillboardMode.None;
                if (mode != SceneBillboardMode.None)
                {
                    var orientation = SceneBillboardFacing.Orientation(world, index);
                    var rotation = Matrix4x4.Transpose(orientation) *
                                   SceneBillboardFacing.Target(mode, world.Translation, camera!);
                    rotation.Translation = world.Translation - Vector3.TransformNormal(world.Translation, rotation);
                    correction *= rotation;
                    SceneBillboardFacing.RequireRigid(correction);
                    world = sourceWorld * correction;
                }
                else if (_selected[index] && node.Billboard is { } typed)
                {
                    var faced = SceneBillboardEvaluator.Evaluate(typed, world, camera!.Pose);
                    if (faced != world)
                    {
                        correction *= SceneBillboardEvaluator.WorldCorrection(world, faced);
                        SceneBillboardFacing.RequireOrthogonal(correction);
                        world = sourceWorld * correction;
                    }
                }

                if (!SceneAffineTransform.IsFiniteAffine(world) || !SceneAffineTransform.IsFiniteAffine(correction))
                {
                    throw new ArithmeticException("Scene presentation produced a nonfinite world transform.");
                }

                _workingWorld[index] = world;
                _workingCorrections[index] = correction;
            }

            _skins?.Update(pose, _workingWorld, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (pose.Version != poseVersion)
            {
                throw new InvalidOperationException("The pose changed during presentation update.");
            }

            (_world, _workingWorld) = (_workingWorld, _world);
            (_corrections, _workingCorrections) = (_workingCorrections, _corrections);
            (_visible, _workingVisible) = (_workingVisible, _visible);
            _skins?.Publish();
            Pose = pose;
            PoseVersion = poseVersion;
            Camera = camera;
            LayersVersion = layersVersion;
            Version = nextVersion;
        }
        finally
        {
            Volatile.Write(ref _updating, 0);
        }
    }

    /// <summary>Measures ordinary framing geometry, excluding camera-affected skins and sky, billboard and flipbook subtrees.</summary>
    /// <param name="pose">A complete borrowed pose of this exact selected scene; no camera update is required.</param>
    /// <param name="cancellationToken">Cancellation checked during indexed bounds traversal.</param>
    /// <returns>Finite bounds or null when all selected geometry is presentation-only or hidden by the layer state.</returns>
    /// <remarks>
    ///     Ordinary export bounds remain available through the unchanged default of ScenePoseBounds.Measure. Nodes the
    ///     current layer state hides are left out.
    /// </remarks>
    public Bounds3? MeasureBounds(ScenePoseWorkspace pose, CancellationToken cancellationToken = default)
    {
        return MeasureBounds(pose, _layers?.ReadShown(out _), cancellationToken);
    }

    /// <summary>Measures ordinary framing geometry, optionally leaving out nodes a layer answer hides.</summary>
    /// <param name="pose">A complete borrowed pose of this exact selected scene.</param>
    /// <param name="shown">One layer answer per node, read once by the caller, or null to keep every node.</param>
    /// <param name="cancellationToken">Cancellation checked during indexed bounds traversal.</param>
    /// <returns>Finite bounds or null when no included geometry remains.</returns>
    private Bounds3? MeasureBounds(ScenePoseWorkspace pose, bool[]? shown, CancellationToken cancellationToken)
    {
        RequirePose(pose);
        var version = pose.Version;
        var bounds = ScenePoseBounds.Measure(pose,
            node => IncludeBoundsNode(node) && (shown is null || shown[node]), cancellationToken);
        if (pose.Version != version)
        {
            throw new InvalidOperationException("The pose changed during presentation bounds measurement.");
        }

        return bounds;
    }

    /// <summary>Samples the selected scene at rest and measures its preview bounds within an explicit pose budget.</summary>
    /// <param name="maximumPoseBytes">
    ///     Nonnegative numeric pose-payload limit, separate from this presentation's storage. Evaluator storage,
    ///     managed headers, validation scratch and the borrowed source document are not included.
    /// </param>
    /// <param name="cancellationToken">
    ///     Cancellation checked during evaluator preparation, pose allocation, sampling and
    ///     measurement.
    /// </param>
    /// <returns>Owned finite bounds, or null when the selected scene has no indexed non-sky geometry.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The pose budget is negative.</exception>
    /// <exception cref="InvalidDataException">The retained document fails pose validation.</exception>
    /// <exception cref="InvalidOperationException">The pose-payload budget is exceeded.</exception>
    /// <exception cref="OverflowException">The selected instance count or numeric payload size is not representable.</exception>
    /// <exception cref="ArithmeticException">Sampling or the conservative effect envelope is not finite.</exception>
    /// <exception cref="OperationCanceledException">Preparation or measurement was canceled; no partial result escapes.</exception>
    /// <remarks>
    ///     Uses an independent pose workspace without changing this presentation's published pose, camera or version.
    ///     The new evaluator retains this presentation's explicit coordinate, material and auxiliary-geometry policies.
    ///     Ordinary geometry, camera-affected skins, billboards and flipbooks follow <see cref="MeasurePreviewBounds" />.
    ///     The result frames the authored rest state, not the full animation envelope, and does not establish renderer
    ///     support.
    /// </remarks>
    public Bounds3? MeasureRestPreviewBounds(long maximumPoseBytes, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumPoseBytes);
        cancellationToken.ThrowIfCancellationRequested();
        ScenePoseEvaluator evaluator;
        if (_retainSourceGeometry)
        {
            evaluator = ScenePoseEvaluator.CreateRetainingSourceGeometry(Document, _useSourceCoordinates,
                cancellationToken);
        }
        else if (_useSourceCoordinates)
        {
            evaluator = ScenePoseEvaluator.CreateInSourceCoordinates(Document, _retainSourceMaterials,
                cancellationToken);
        }
        else if (_retainSourceMaterials)
        {
            evaluator = ScenePoseEvaluator.CreateRetainingSourceMaterials(Document, cancellationToken);
        }
        else
        {
            evaluator = new ScenePoseEvaluator(Document, cancellationToken);
        }

        var pose = evaluator.CreateWorkspace(SceneIndex, maximumPoseBytes, cancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken);
        return MeasurePreviewBounds(pose, cancellationToken);
    }

    /// <summary>Frames ordinary geometry when available, otherwise the complete selected non-sky effects.</summary>
    /// <param name="pose">A complete borrowed pose of this exact document and scene; serialize measurement with evaluation.</param>
    /// <param name="cancellationToken">Cancellation checked per instance, ancestor and within indexed geometry.</param>
    /// <returns>Owned finite bounds, or null when no selected indexed non-sky geometry exists.</returns>
    /// <exception cref="ArgumentException">The pose belongs to another document or selected scene.</exception>
    /// <exception cref="InvalidOperationException">The pose is incomplete or changes during measurement.</exception>
    /// <exception cref="ArithmeticException">A conservative effect envelope cannot fit finite Float32 coordinates.</exception>
    /// <exception cref="OperationCanceledException">Measurement was canceled; no partial result escapes.</exception>
    /// <remarks>
    ///     Ordinary geometry retains framing priority over rigid effects. Joint-facing skins add their
    ///     camera-independent weighted reach even when ordinary geometry exists. Every flipbook frame contributes
    ///     in effect-only scenes, regardless of the current presentation time. Billboard
    ///     vertices contribute camera-independent spheres about their outermost facing anchor; nested pivots,
    ///     document-space offsets and optional unfaced states expand the radius conservatively. Source scale is already
    ///     present in the sampled
    ///     positions. This does not publish presentation, change pose buffers, or include unreferenced vertices.
    ///     Joint-facing reach visits every referenced vertex, morph target, influence and joint ancestry without
    ///     allocating per-call arrays. Other effects take O(indices + instances * hierarchy depth), auxiliary space O(1).
    ///     Bounds follow the supplied
    ///     deformation sample; they are not an envelope over every authored animation time. Nodes the current layer
    ///     state hides are left out; when that leaves nothing to frame, every selected node is measured instead, so a
    ///     view whose initial states hide all geometry still opens with a camera on the scene.
    /// </remarks>
    public Bounds3? MeasurePreviewBounds(ScenePoseWorkspace pose, CancellationToken cancellationToken = default)
    {
        var shown = _layers?.ReadShown(out _);
        return MeasurePreviewBounds(pose, shown, cancellationToken) ??
               (shown is null ? null : MeasurePreviewBounds(pose, null, cancellationToken));
    }

    /// <summary>Frames ordinary geometry when available, otherwise the complete selected non-sky effects.</summary>
    /// <param name="pose">A complete borrowed pose of this exact document and scene.</param>
    /// <param name="shown">One layer answer per node, read once by the caller, or null to keep every node.</param>
    /// <param name="cancellationToken">Cancellation checked per instance, ancestor and within indexed geometry.</param>
    /// <returns>Owned finite bounds, or null when no included indexed non-sky geometry exists.</returns>
    private Bounds3? MeasurePreviewBounds(ScenePoseWorkspace pose, bool[]? shown,
        CancellationToken cancellationToken)
    {
        RequirePose(pose);
        cancellationToken.ThrowIfCancellationRequested();
        if (HasFrameableGeometry && !HasCameraAffectedSkins)
        {
            return MeasureBounds(pose, shown, cancellationToken);
        }

        var version = pose.Version;
        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        var found = false;
        if (HasFrameableGeometry && MeasureBounds(pose, shown, cancellationToken) is { } ordinary)
        {
            minimum = ordinary.Minimum;
            maximum = ordinary.Maximum;
            found = true;
        }

        for (var instanceIndex = 0; instanceIndex < pose.Instances.Count; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[instanceIndex];
            if (!_selected[instance.NodeIndex] || _sky[instance.NodeIndex] ||
                (shown is not null && !shown[instance.NodeIndex]))
            {
                continue;
            }

            var indices = Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices;
            if (indices.Count == 0)
            {
                continue;
            }

            if (_cameraSkins[instance.NodeIndex])
            {
                MeasureSkinReach(pose, instance, ref minimum, ref maximum, cancellationToken);
                found = true;
                continue;
            }

            if (HasFrameableGeometry)
            {
                continue;
            }

            var positions = pose.GetWorldPositions(instanceIndex).Span;
            var billboard = _billboard[instance.NodeIndex];
            var pivots = billboard ? MeasureBillboardPivots(pose, instance.NodeIndex, cancellationToken) : default;
            var radius = 0d;
            for (var index = 0; index < indices.Count; index++)
            {
                if ((index & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var position = positions[indices[index]];
                if (billboard)
                {
                    radius = Math.Max(radius, PivotDistance(position, pivots.Nearest) + pivots.Distance);
                }
                else
                {
                    minimum = Vector3.Min(minimum, position);
                    maximum = Vector3.Max(maximum, position);
                }
            }

            if (billboard)
            {
                var center = pivots.Outermost;
                minimum = Vector3.Min(minimum, new Vector3(PreviewEndpoint(center.X - radius, false),
                    PreviewEndpoint(center.Y - radius, false), PreviewEndpoint(center.Z - radius, false)));
                maximum = Vector3.Max(maximum, new Vector3(PreviewEndpoint(center.X + radius, true),
                    PreviewEndpoint(center.Y + radius, true), PreviewEndpoint(center.Z + radius, true)));
            }

            found = true;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (pose.Version != version)
        {
            throw new InvalidOperationException("The pose changed during preview bounds measurement.");
        }

        return found ? new Bounds3(minimum, maximum) : null;
    }

    /// <summary>Bounds complete weighted skin positions by the sum of independent joint-facing pivot spheres.</summary>
    /// <param name="pose">The original complete pose, whose morph weights and pre-facing joints stay unchanged.</param>
    /// <param name="instance">A selected draw whose joints inherit billboard facing.</param>
    /// <param name="minimum">Receives outward-rounded lower bounds.</param>
    /// <param name="maximum">Receives upper bounds.</param>
    /// <param name="token">Cancels each referenced vertex, morph, influence and ancestor traversal.</param>
    /// <exception cref="ArithmeticException">The conservative camera-independent envelope exceeds finite Float32 coordinates.</exception>
    private void MeasureSkinReach(ScenePoseWorkspace pose, ScenePoseInstance instance,
        ref Vector3 minimum, ref Vector3 maximum, CancellationToken token)
    {
        var primitive = Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
        var skin = Document.Skins[instance.SkinIndex!.Value];
        var influences = primitive.SkinInfluences!;
        var weights = pose.GetMorphWeights(instance.NodeIndex).Span;
        var worlds = pose.WorldMatrices.Span;
        foreach (var vertex in primitive.Indices)
        {
            token.ThrowIfCancellationRequested();
            var position = ScenePositionDeformation.Morph(primitive, vertex, weights, token);
            double centerX = 0, centerY = 0, centerZ = 0, radius = 0;
            var offset = vertex * influences.InfluencesPerVertex;
            for (var slot = 0; slot < influences.InfluencesPerVertex; slot++)
            {
                token.ThrowIfCancellationRequested();
                var weight = influences.Weights[offset + slot];
                if (weight == 0)
                {
                    continue;
                }

                var paletteIndex = influences.JointIndices[offset + slot];
                var joint = skin.JointNodeIndices[paletteIndex];
                var matrix = skin.InverseBindMatrices[paletteIndex] * worlds[joint];
                var x = (double)position.X * matrix.M11 + (double)position.Y * matrix.M21 +
                        (double)position.Z * matrix.M31 + matrix.M41;
                var y = (double)position.X * matrix.M12 + (double)position.Y * matrix.M22 +
                        (double)position.Z * matrix.M32 + matrix.M42;
                var z = (double)position.X * matrix.M13 + (double)position.Y * matrix.M23 +
                        (double)position.Z * matrix.M33 + matrix.M43;
                if (_billboard[joint])
                {
                    var pivots = MeasureBillboardPivots(pose, joint, token);
                    var dx = x - pivots.Nearest.X;
                    var dy = y - pivots.Nearest.Y;
                    var dz = z - pivots.Nearest.Z;
                    radius += Math.Abs((double)weight) * (Math.Sqrt(dx * dx + dy * dy + dz * dz) + pivots.Distance);
                    centerX += (double)weight * pivots.Outermost.X;
                    centerY += (double)weight * pivots.Outermost.Y;
                    centerZ += (double)weight * pivots.Outermost.Z;
                }
                else
                {
                    centerX += weight * x;
                    centerY += weight * y;
                    centerZ += weight * z;
                }
            }

            minimum = Vector3.Min(minimum, new Vector3(PreviewEndpoint(centerX - radius, false),
                PreviewEndpoint(centerY - radius, false), PreviewEndpoint(centerZ - radius, false)));
            maximum = Vector3.Max(maximum, new Vector3(PreviewEndpoint(centerX + radius, true),
                PreviewEndpoint(centerY + radius, true), PreviewEndpoint(centerZ + radius, true)));
        }
    }

    /// <summary>Measures the camera-invariant billboard pivot chain once for one selected draw.</summary>
    /// <param name="pose">The complete borrowed pose supplying the unmodified world pivots.</param>
    /// <param name="nodeIndex">The draw node inheriting at least one selected billboard.</param>
    /// <param name="cancellationToken">Cancellation checked at each ancestor.</param>
    /// <returns>The nearest and outermost pivots, and the sum of distances between successive billboard pivots.</returns>
    private (Vector3 Nearest, Vector3 Outermost, double Distance) MeasureBillboardPivots(
        ScenePoseWorkspace pose, int nodeIndex, CancellationToken cancellationToken)
    {
        var nearest = Vector3.Zero;
        var outermost = Vector3.Zero;
        var distance = 0d;
        var found = false;
        var previousOrigin = Vector3.Zero;
        var previousOffset = Vector3.Zero;
        var worlds = pose.WorldMatrices.Span;
        for (var index = nodeIndex; index >= 0; index = _parents[index])
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = Document.Nodes[index];
            if (!_selected[index] || (node.Billboard is null && node.Presentation?.Billboard is not
                    (SceneBillboardMode.AxialY or SceneBillboardMode.CameraPlane)))
            {
                continue;
            }

            var typed = node.Billboard;
            var origin = worlds[index].Translation;
            var offset = typed?.Anchor ?? Vector3.Zero;
            var pivot = typed is null ? origin : Vector3.Transform(typed.Pivot, worlds[index]);
            if (!float.IsFinite(pivot.X) || !float.IsFinite(pivot.Y) || !float.IsFinite(pivot.Z))
            {
                throw new ArithmeticException("A billboard preview pivot exceeds finite Float32 coordinates.");
            }

            // An inner offset stays in document coordinates while its parent turns. Its magnitude bounds
            // every relative direction without pretending that the offset rotates with the parent.
            if (found)
            {
                distance += PivotDistance(previousOrigin, pivot) + PivotDistance(previousOffset, Vector3.Zero);
            }
            else
            {
                nearest = pivot;
            }

            outermost = origin + offset;
            if (!float.IsFinite(outermost.X) || !float.IsFinite(outermost.Y) || !float.IsFinite(outermost.Z))
            {
                throw new ArithmeticException("A billboard preview anchor exceeds finite Float32 coordinates.");
            }

            // The near-camera branch retains the unfaced origin/pivot relation. Include both outcomes.
            if (typed?.UnfacedDistanceSquared is > 0)
            {
                distance += PivotDistance(pivot, origin) + PivotDistance(offset, Vector3.Zero);
            }

            previousOrigin = origin;
            previousOffset = offset;
            found = true;
        }

        return (nearest, outermost, distance);
    }

    /// <summary>Measures a source-space distance without overflowing Float32 subtraction or squared lengths.</summary>
    /// <param name="left">One finite posed position or pivot.</param>
    /// <param name="right">The other finite posed position or pivot.</param>
    /// <returns>The Euclidean distance calculated in double precision.</returns>
    private static double PivotDistance(Vector3 left, Vector3 right)
    {
        var x = (double)left.X - right.X;
        var y = (double)left.Y - right.Y;
        var z = (double)left.Z - right.Z;
        return Math.Sqrt(x * x + y * y + z * z);
    }

    /// <summary>Rounds a conservative bound outward and rejects an unrepresentable preview envelope.</summary>
    /// <param name="value">A double-precision sphere endpoint.</param>
    /// <param name="upper">Whether this endpoint is an upper bound.</param>
    /// <returns>The nearest finite Float32 coordinate that does not shrink the envelope.</returns>
    /// <exception cref="ArithmeticException">The endpoint is nonfinite or lies outside finite Float32 coordinates.</exception>
    private static float PreviewEndpoint(double value, bool upper)
    {
        if (!double.IsFinite(value) || value < -float.MaxValue || value > float.MaxValue)
        {
            throw new ArithmeticException("The preview effect envelope exceeds finite Float32 coordinates.");
        }

        var result = (float)value;
        if (upper && result < value)
        {
            result = MathF.BitIncrement(result);
        }
        else if (!upper && result > value)
        {
            result = MathF.BitDecrement(result);
        }

        return result;
    }

    /// <summary>Says whether the last successful update reflects this pose's current sample and the current layer state.</summary>
    /// <param name="pose">The pose the caller is about to read with.</param>
    /// <returns>
    ///     False when nothing is published, an update is running, the pose or its version differs from the last update,
    ///     or a layer change happened since.
    /// </returns>
    public bool IsCurrentFor(ScenePoseWorkspace pose)
    {
        ArgumentNullException.ThrowIfNull(pose);
        return Volatile.Read(ref _updating) == 0 && ReferenceEquals(Pose, pose) && pose.HasPose &&
               pose.Version == PoseVersion && (_layers is null || _layers.Version == LayersVersion);
    }

    /// <summary>Requires a current complete publication before borrowing its visibility or presentation transforms.</summary>
    /// <exception cref="InvalidOperationException">The workspace is unpublished, updating or stale.</exception>
    internal void RequireCurrent()
    {
        if (Volatile.Read(ref _updating) != 0 || Pose is null || !Pose.HasPose || Pose.Version != PoseVersion)
        {
            throw new InvalidOperationException("Scene presentation requires its exact current pose publication.");
        }
    }

    /// <summary>Creates parent-first traversal and inherited masks without recursive call-stack growth.</summary>
    /// <param name="token">Cancellation checked per original node.</param>
    private void PrepareHierarchy(CancellationToken token)
    {
        for (var index = 0; index < Document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in Document.Nodes[index].Children)
            {
                _parents[child] = index;
            }
        }

        foreach (var root in Document.Scenes[SceneIndex].RootNodeIndices)
        {
            _selected[root] = true;
        }

        var pending = new Queue<int>();
        for (var index = 0; index < _parents.Length; index++)
        {
            if (_parents[index] < 0)
            {
                pending.Enqueue(index);
            }
        }

        var cursor = 0;
        while (pending.TryDequeue(out var index))
        {
            token.ThrowIfCancellationRequested();
            _order[cursor++] = index;
            var parent = _parents[index];
            if (parent >= 0)
            {
                _selected[index] = _selected[parent];
            }

            var presentation = Document.Nodes[index].Presentation;
            _sky[index] = _selected[index] && (presentation?.IsSky == true || (parent >= 0 && _sky[parent]));
            _billboard[index] = _selected[index] && (Document.Nodes[index].Billboard is not null ||
                                                     presentation?.Billboard is SceneBillboardMode.AxialY
                                                         or SceneBillboardMode.CameraPlane ||
                                                     (parent >= 0 && _billboard[parent]));
            RequiresCamera |= _sky[index] || _billboard[index];
            _flipbook[index] = _selected[index] &&
                               (presentation?.Flipbook is not null || (parent >= 0 && _flipbook[parent]));
            foreach (var child in Document.Nodes[index].Children)
            {
                pending.Enqueue(child);
            }
        }
    }

    /// <summary>Rejects unsupported selected effect combinations before any preview replaces a working backend.</summary>
    /// <param name="token">Cancellation checked per clip, track and node.</param>
    private void ValidateEffects(CancellationToken token)
    {
        var sourceScaleAnimation = Document.Nodes.Any(static node => node.Billboard?.SourceScale is not null)
            ? SceneBillboardSourceScaleAnalysis.FindAnimatedScalePaths(Document, token)
            : null;
        var changesBasis = new bool[Document.Nodes.Count];
        var signedScale = new bool[Document.Nodes.Count];
        foreach (var clip in Document.Animations)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in clip.TransformTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.State == SceneAnimationChannelState.NotDriven)
                {
                    continue;
                }

                changesBasis[track.NodeIndex] |= track.Property != SceneTransformProperty.Translation;
            }

            foreach (var track in clip.EulerRotationTracks)
            {
                token.ThrowIfCancellationRequested();
                changesBasis[track.NodeIndex] = true;
            }

            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                changesBasis[track.NodeIndex] |= !SceneBillboardAnimationAdmission.PreservesBasis(
                    track, Document.Nodes[track.NodeIndex].LocalTransform, token);
            }

            foreach (var basis in clip.TransformBases)
            {
                token.ThrowIfCancellationRequested();
                changesBasis[basis.NodeIndex] |= !SceneBillboardAnimationAdmission.IsTranslation(basis.PostTransform);
            }
        }

        foreach (var index in _order)
        {
            token.ThrowIfCancellationRequested();
            var node = Document.Nodes[index];
            var parent = _parents[index];
            if (parent >= 0)
            {
                changesBasis[index] |= changesBasis[parent];
            }

            // A stored component scale (authored TRS or linear-slot) declares its sign explicitly; a reflection carried
            // by a matrix or a stored slot is left to the facing orientation check below.
            signedScale[index] = (parent >= 0 && signedScale[parent]) ||
                                 (node.LocalTrs is { } trs &&
                                  (trs.Scale.X < 0 || trs.Scale.Y < 0 || trs.Scale.Z < 0)) ||
                                 (node.LocalLinearTrs is { } linear &&
                                  (linear.Scale.X < 0 || linear.Scale.Y < 0 || linear.Scale.Z < 0));
            if (node.RigidSkinBinding is { } rigid)
            {
                var rigidSkin = Document.Skins[rigid.SkinIndex];
                var joint = rigidSkin.JointNodeIndices[rigid.JointIndex];
                _workingWorld[index] = SceneSkinComposition.Compose(rigidSkin, rigid.JointIndex, _workingWorld[joint],
                    Document.Nodes[joint].Granny2Transform, token);
            }
            else if (node.Granny2Transform is { } granny2)
            {
                _workingWorld[index] =
                    granny2.ComposeWorld(parent < 0 ? Matrix4x4.Identity : _workingWorld[parent], token);
            }
            else
            {
                _workingWorld[index] = parent < 0 ? node.LocalTransform : node.LocalTransform * _workingWorld[parent];
            }

            if (!_selected[index])
            {
                continue;
            }

            if (!_sky[index] && node.MeshIndex is { } mesh)
            {
                foreach (var primitive in Document.Meshes[mesh].Primitives)
                {
                    token.ThrowIfCancellationRequested();
                    HasPreviewGeometry |= primitive.Indices.Count > 0;
                }
            }

            if (node.Presentation?.Billboard is SceneBillboardMode.AxialY or SceneBillboardMode.CameraPlane)
            {
                if (changesBasis[index])
                {
                    throw new NotSupportedException(
                        $"Billboard node {index} has basis-changing or unsupported transform-animated ancestry.");
                }

                if (signedScale[index])
                {
                    throw new NotSupportedException($"Billboard node {index} has explicitly signed scale ancestry.");
                }

                SceneBillboardFacing.Orientation(_workingWorld[index], index);
            }
            else if (node.Billboard is { } typed)
            {
                SceneBillboardEvaluator.RequireSupported(typed);
                if (typed.SourceScale is not null && sourceScaleAnimation![index])
                {
                    throw new NotSupportedException(
                        $"Billboard node {index} declares only a rest source scalar; its animated scale ancestry requires separated sampled source-scale data.");
                }

                SceneBillboardEvaluator.RequireTransform(_workingWorld[index]);
            }

            if (node.SkinIndex is not { } skin)
            {
                continue;
            }

            if (_sky[index] || _billboard[index])
            {
                throw new NotSupportedException($"Skinned node {index} inherits camera presentation.");
            }

            foreach (var joint in Document.Skins[skin].JointNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                RequireSelectedJointCameraAncestry(index, joint, token);
                if (_sky[joint])
                {
                    throw new NotSupportedException(
                        $"Skin at node {index} references sky-presented joint {joint}; camera-independent framing is unbounded.");
                }

                _cameraSkins[index] |= _billboard[joint];
            }

            HasCameraAffectedSkins |= _cameraSkins[index];
        }

        for (var index = 0; index < Document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!_selected[index] || !IncludeBoundsNode(index) ||
                Document.Nodes[index].MeshIndex is not { } mesh)
            {
                continue;
            }

            foreach (var primitive in Document.Meshes[mesh].Primitives)
            {
                token.ThrowIfCancellationRequested();
                HasFrameableGeometry |= primitive.Indices.Count > 0;
            }
        }
    }

    /// <summary>Rejects joint camera policies that the selected presentation intentionally does not evaluate.</summary>
    /// <param name="meshNode">The affected mesh identity used in diagnostics.</param>
    /// <param name="joint">The referenced joint.</param>
    /// <param name="token">Cancels the original ancestry traversal.</param>
    /// <exception cref="NotSupportedException">Camera-dependent joint ancestry lies outside the selected scene.</exception>
    private void RequireSelectedJointCameraAncestry(int meshNode, int joint, CancellationToken token)
    {
        for (var index = joint; index >= 0; index = _parents[index])
        {
            token.ThrowIfCancellationRequested();
            var node = Document.Nodes[index];
            if (!_selected[index] && (node.Billboard is not null || (node.Presentation is { } effect &&
                                                                     (effect.IsSky || effect.Billboard !=
                                                                         SceneBillboardMode.None))))
            {
                throw new NotSupportedException(
                    $"Skin at node {meshNode} references joint {joint} with camera-presented ancestry outside the selected scene.");
            }
        }
    }

    /// <summary>Checks the borrowed pose domain without acquiring another source or evaluator.</summary>
    /// <param name="pose">The caller-owned complete pose.</param>
    private void RequirePose(ScenePoseWorkspace pose)
    {
        ArgumentNullException.ThrowIfNull(pose);
        if (!ReferenceEquals(pose.Document, Document) || pose.SceneIndex != SceneIndex)
        {
            throw new ArgumentException("Presentation pose belongs to another document or scene.", nameof(pose));
        }

        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Presentation requires a complete scene pose.");
        }
    }

    /// <summary>Checks exact node indices before indexing retained masks or matrices.</summary>
    /// <param name="nodeIndex">Original node index.</param>
    /// <returns>The unchanged admitted index.</returns>
    private int RequireIndex(int nodeIndex)
    {
        if ((uint)nodeIndex >= (uint)Document.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        return nodeIndex;
    }

    /// <summary>Excludes camera-dependent subtrees while retaining ordinary authored geometry bounds.</summary>
    /// <param name="nodeIndex">An admitted pose instance's source node.</param>
    /// <returns>Whether it contributes to framing.</returns>
    private bool IncludeBoundsNode(int nodeIndex)
    {
        return !_sky[nodeIndex] && !_billboard[nodeIndex] && !_flipbook[nodeIndex] && !_cameraSkins[nodeIndex];
    }

    /// <summary>Validates selected groups with O(nodes) bookkeeping before allocating any count-indexed frame mask.</summary>
    /// <param name="token">Cancellation checked per source member, frame and hierarchy transition.</param>
    /// <exception cref="NotSupportedException">
    ///     A group is inconsistent, incomplete, duplicated, nested within itself or
    ///     unrepresentable on the native clock.
    /// </exception>
    private void ValidateFlipbooks(CancellationToken token)
    {
        var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var index = 0; index < Document.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!_selected[index] || Document.Nodes[index].Presentation?.Flipbook is not { } frame)
            {
                continue;
            }

            var nativePeriod = (float)frame.PeriodSeconds;
            if (!float.IsFinite(nativePeriod) || nativePeriod <= 0)
            {
                throw new NotSupportedException(
                    $"Flipbook group '{frame.GroupIdentity}' has no positive finite Float32 clock period.");
            }

            if (!groups.TryGetValue(frame.GroupIdentity, out var members))
            {
                members = [];
                groups.Add(frame.GroupIdentity, members);
            }
            else
            {
                var first = Document.Nodes[members[0]].Presentation!.Flipbook!;
                if (frame.FrameCount != first.FrameCount || !frame.PeriodSeconds.Equals(first.PeriodSeconds))
                {
                    throw new NotSupportedException(
                        $"Flipbook group '{frame.GroupIdentity}' has inconsistent counts or authored periods.");
                }
            }

            members.Add(index);
        }

        foreach (var (identity, members) in groups)
        {
            token.ThrowIfCancellationRequested();
            var count = Document.Nodes[members[0]].Presentation!.Flipbook!.FrameCount;
            if (members.Count != count)
            {
                throw new NotSupportedException(
                    $"Flipbook group '{identity}' requires {count} unique frames but has {members.Count} members.");
            }

            var seen = new bool[count];
            foreach (var index in members)
            {
                token.ThrowIfCancellationRequested();
                var frame = Document.Nodes[index].Presentation!.Flipbook!;
                if (seen[frame.FrameIndex])
                {
                    throw new NotSupportedException($"Flipbook group '{identity}' repeats frame {frame.FrameIndex}.");
                }

                seen[frame.FrameIndex] = true;
            }
        }

        if (groups.Count == 0)
        {
            return;
        }

        var active = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<(int Node, bool Exit)>();
        foreach (var root in Document.Scenes[SceneIndex].RootNodeIndices)
        {
            pending.Push((root, false));
        }

        while (pending.TryPop(out var item))
        {
            token.ThrowIfCancellationRequested();
            var node = Document.Nodes[item.Node];
            if (node.Presentation?.Flipbook is { } frame)
            {
                if (item.Exit)
                {
                    active.Remove(frame.GroupIdentity);
                    continue;
                }

                if (!active.Add(frame.GroupIdentity))
                {
                    throw new NotSupportedException(
                        $"Flipbook group '{frame.GroupIdentity}' contains nested members that cannot be visible together.");
                }

                pending.Push((item.Node, true));
            }

            foreach (var child in node.Children)
            {
                pending.Push((child, false));
            }
        }
    }
}
