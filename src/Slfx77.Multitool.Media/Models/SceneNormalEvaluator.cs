using System.Collections.Frozen;
using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Prepares authored normals from a coherent absolute pose using the source's explicit skin arithmetic or the
///     inverse transpose of each complete ordinary linear map.
/// </summary>
/// <remarks>
///     This CPU policy blends every authored skin slot before inversion, borrowing the pose's completed palette
///     so source-specific composition and rounding remain intact. Authored normal/tangent deltas sample absolutely before
///     transformation;
///     position-only morphs do not reconstruct surface derivatives for authored vertex normals. Flat primitives
///     publish SurfaceDerived and zero direction buffers for the renderer to derive from posed triangles. Authored
///     tangents and bitangents use
///     the complete forward map, without normalization or Gram-Schmidt. Nonfinite tangent arithmetic
///     zeros that vertex's basis while retaining its otherwise valid geometric normal.
///     Singular and ill-conditioned referenced maps are per-draw diagnostics, not invalid scene or host failures.
///     Explicit Granny 2 four-byte skins instead use their qualified forward direction arithmetic and preserve normal
///     length. Their authored tangent bases and camera-affected palettes remain unsupported draw diagnostics.
///     A renderer may separately normalize these directions for lighting; that is not part of source evaluation.
///     The owner must serialize pose sampling, normal evaluation and reads. Ordinary evaluation allocates no arrays.
/// </remarks>
public sealed class SceneNormalEvaluator
{
    /// <summary>
    ///     The explicit default reciprocal infinity-condition threshold, 2^-40; this is a viewer policy, not Core
    ///     validity.
    /// </summary>
    public const double DefaultMinimumReciprocalCondition = 1.0 / 1099511627776.0;

    /// <summary>The default normal-workspace array payload limit, 512 MiB; it is not a total renderer memory budget.</summary>
    public const long DefaultMaxBufferBytes = 512L * 1024 * 1024;

    private readonly FrozenSet<(int MeshIndex, int PrimitiveIndex)>? _sourcePrimitives;

    /// <summary>
    ///     Retains an immutable document and an explicit normal-admission policy; a validated pose supplies the source
    ///     domain.
    /// </summary>
    /// <param name="document">The exact document of every pose workspace used with this evaluator.</param>
    /// <param name="minimumReciprocalCondition">Finite threshold from zero inclusive to one exclusive; equality is rejected.</param>
    /// <param name="cancellationToken">Cancellation checked before accepting the retained source.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The threshold is not finite or is outside [0, 1).</exception>
    /// <exception cref="OperationCanceledException">Construction was canceled.</exception>
    public SceneNormalEvaluator(ModelDocument document,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 ||
            minimumReciprocalCondition >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        }

        cancellationToken.ThrowIfCancellationRequested();
        Document = document;
        MinimumReciprocalCondition = minimumReciprocalCondition;
    }

    /// <summary>Validates a bounded exact selector domain before retaining its private immutable identity set.</summary>
    /// <param name="document">The immutable source validated by the unchanged ordinary constructor.</param>
    /// <param name="sourcePrimitives">Caller-owned ordinals borrowed only while this snapshot is constructed.</param>
    /// <param name="minimumReciprocalCondition">The ordinary normal-map condition threshold.</param>
    /// <param name="cancellationToken">Cancellation checked throughout bounded snapshot preparation.</param>
    private SceneNormalEvaluator(ModelDocument document,
        IReadOnlyList<(int MeshIndex, int PrimitiveIndex)> sourcePrimitives,
        double minimumReciprocalCondition, CancellationToken cancellationToken)
        : this(document, minimumReciprocalCondition, cancellationToken)
    {
        var count = sourcePrimitives.Count;
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sourcePrimitives),
                "The source selector count cannot be negative.");
        }

        long primitiveCount = 0;
        foreach (var mesh in document.Meshes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            primitiveCount += mesh.Primitives.Count;
        }

        if (count > primitiveCount)
        {
            throw new ArgumentException("Source selectors exceed the document's primitive count.",
                nameof(sourcePrimitives));
        }

        var selected = new HashSet<(int MeshIndex, int PrimitiveIndex)>();
        for (var index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var identity = sourcePrimitives[index];
            if ((uint)identity.MeshIndex >= (uint)document.Meshes.Count ||
                (uint)identity.PrimitiveIndex >= (uint)document.Meshes[identity.MeshIndex].Primitives.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(sourcePrimitives),
                    "Source selectors require existing nonnegative mesh and primitive ordinals.");
            }

            if (!selected.Add(identity))
            {
                throw new ArgumentException("Source selectors must not repeat a mesh/primitive identity.",
                    nameof(sourcePrimitives));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        _sourcePrimitives = selected.ToFrozenSet();
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>The exact immutable document shared with pose, with original indices and authored values.</summary>
    public ModelDocument Document { get; }

    /// <summary>The explicit threshold below or at which an otherwise invertible referenced map is diagnostic.</summary>
    public double MinimumReciprocalCondition { get; }

    /// <summary>Snapshots exact source primitives whose authored normals are needed independently of material lighting.</summary>
    /// <param name="document">The exact immutable document retained by pose and normal workspaces.</param>
    /// <param name="sourcePrimitives">Distinct original mesh/primitive ordinals; no source material or geometry is changed.</param>
    /// <param name="minimumReciprocalCondition">The unchanged finite ordinary-map threshold in [0, 1).</param>
    /// <param name="cancellationToken">Cancellation checked before, during and after selector preparation.</param>
    /// <returns>An evaluator owning an immutable identity snapshot, independent of subsequent caller-list changes.</returns>
    /// <exception cref="ArgumentNullException">The document or selector list is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A selector ordinal or condition threshold is invalid.</exception>
    /// <exception cref="ArgumentException">Selectors repeat or exceed the document's total primitive count.</exception>
    /// <exception cref="OperationCanceledException">Selector preparation was canceled.</exception>
    /// <remarks>
    ///     Only selected primitives bypass material Unlit suppression. Other primitives sharing the same material keep
    ///     their ordinary policy. This does not select a lighting equation, normalize source directions differently,
    ///     relax flat/singular/source-skin/tangent diagnostics, or acquire mutable source or pose ownership. Selector
    ///     preparation costs O(document meshes + selectors) expected time and O(selectors) auxiliary storage.
    /// </remarks>
    public static SceneNormalEvaluator CreateForSourcePrimitives(ModelDocument document,
        IReadOnlyList<(int MeshIndex, int PrimitiveIndex)> sourcePrimitives,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(sourcePrimitives);
        return new SceneNormalEvaluator(document, sourcePrimitives, minimumReciprocalCondition, cancellationToken);
    }

    /// <summary>Creates unpopulated normal buffers using the default payload budget and exact pose identity.</summary>
    /// <param name="poseWorkspace">The retained pose workspace; it need not yet have a sampled pose.</param>
    /// <param name="cancellationToken">Cancellation observed during preflight and allocation.</param>
    /// <returns>A caller-owned workspace requiring a successful normal evaluation before reads.</returns>
    public SceneNormalWorkspace CreateWorkspace(ScenePoseWorkspace poseWorkspace,
        CancellationToken cancellationToken = default)
    {
        return CreateWorkspace(poseWorkspace, DefaultMaxBufferBytes, cancellationToken);
    }

    /// <summary>Preflights all normal array payload before allocating the fixed instance buffers.</summary>
    /// <param name="poseWorkspace">The exact validated pose identity and selected draw domain.</param>
    /// <param name="maxBufferBytes">
    ///     Nonnegative limit including both normal/diagnostic banks, masks and palette scratch;
    ///     excludes headers and borrowed storage.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked during preflight and allocation.</param>
    /// <returns>A workspace whose numeric and mask payload is reported by <see cref="SceneNormalWorkspace.BufferByteCount" />.</returns>
    /// <exception cref="ArgumentException">The pose belongs to a different document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is negative.</exception>
    /// <exception cref="InvalidOperationException">The checked payload exceeds the budget.</exception>
    /// <exception cref="OverflowException">The selected payload is not representable.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    public SceneNormalWorkspace CreateWorkspace(ScenePoseWorkspace poseWorkspace, long maxBufferBytes,
        CancellationToken cancellationToken = default)
    {
        RequireDocument(poseWorkspace);
        ArgumentOutOfRangeException.ThrowIfNegative(maxBufferBytes);
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = checked(2L * Unsafe.SizeOf<SceneNormalDiagnostic>() * poseWorkspace.Instances.Count +
                            (3L * poseWorkspace.Instances.Count + Document.Skins.Count) * IntPtr.Size);
        var hasTangents = false;
        foreach (var instance in poseWorkspace.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            bytes = checked(bytes + (2L * Unsafe.SizeOf<Vector3>() + sizeof(byte)) * primitive.Vertices.Count);
            if (primitive.Tangents is not null)
            {
                hasTangents = true;
                bytes = checked(bytes + 4L * Unsafe.SizeOf<Vector3>() * primitive.Vertices.Count);
            }
        }

        if (hasTangents)
        {
            bytes = checked(bytes + 4L * poseWorkspace.Instances.Count * IntPtr.Size);
        }

        foreach (var skin in Document.Skins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bytes = checked(bytes + (long)Unsafe.SizeOf<Matrix4x4>() * skin.JointNodeIndices.Count);
        }

        if (bytes > maxBufferBytes)
        {
            throw new InvalidOperationException(
                $"Normal buffers require {bytes} bytes; the budget is {maxBufferBytes} bytes.");
        }

        return new SceneNormalWorkspace(this, poseWorkspace, bytes, cancellationToken);
    }

    /// <summary>
    ///     Transactionally transforms normals for the exact current complete pose, with deterministic per-draw
    ///     diagnostics.
    /// </summary>
    /// <param name="poseWorkspace">The identical pose workspace passed at normal-workspace creation.</param>
    /// <param name="normalWorkspace">A workspace owned by this evaluator and the exact supplied pose.</param>
    /// <param name="cancellationToken">
    ///     Cancellation checked across palettes, vertices and slots, and immediately before
    ///     publication.
    /// </param>
    /// <exception cref="ArgumentException">An evaluator, document or pose-workspace identity differs.</exception>
    /// <exception cref="InvalidOperationException">
    ///     No pose is published, normal evaluation is active, or an intervening pose
    ///     sample is detected.
    /// </exception>
    /// <exception cref="OverflowException">The normal publication ordinal overflows; the prior output remains available.</exception>
    /// <exception cref="OperationCanceledException">Evaluation was canceled; the prior output remains available.</exception>
    public void Evaluate(ScenePoseWorkspace poseWorkspace, SceneNormalWorkspace normalWorkspace,
        CancellationToken cancellationToken = default)
    {
        EvaluateCore(poseWorkspace, normalWorkspace, null, cancellationToken);
    }

    /// <summary>
    ///     Evaluates camera-affected skin directions from the current presented joint palette while retaining ordinary
    ///     rigid directions before correction.
    /// </summary>
    /// <param name="poseWorkspace">The identical pose workspace passed at normal-workspace creation.</param>
    /// <param name="normalWorkspace">The caller-owned output, separate from any borrowed sample's normal workspace.</param>
    /// <param name="presentation">A current presentation of this exact pose version, document and selected scene.</param>
    /// <param name="cancellationToken">
    ///     Cancellation checked across palettes, vertices and influence slots, and before
    ///     publication.
    /// </param>
    /// <exception cref="ArgumentException">The evaluator, document, scene or pose identity differs.</exception>
    /// <exception cref="InvalidOperationException">The pose or presentation is absent, stale or changes during evaluation.</exception>
    /// <exception cref="OperationCanceledException">Evaluation was canceled; the prior normal publication remains available.</exception>
    /// <remarks>
    ///     Rigid outputs still require the presentation's world correction at draw time. Camera-affected
    ///     skin outputs already include presented joints and must not receive that correction a second time.
    ///     This method reuses fixed palette and output buffers; callers must serialize pose, presentation and normal updates.
    /// </remarks>
    public void EvaluatePresentation(ScenePoseWorkspace poseWorkspace, SceneNormalWorkspace normalWorkspace,
        ScenePresentationWorkspace presentation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        EvaluateCore(poseWorkspace, normalWorkspace, presentation, cancellationToken);
    }

    /// <summary>Runs the unchanged direction arithmetic against either sampled or explicitly presented joint palettes.</summary>
    /// <param name="poseWorkspace">The exact current pose source.</param>
    /// <param name="normalWorkspace">The owned transactional output and reusable palette storage.</param>
    /// <param name="presentation">Optional coherent camera presentation; null retains the ordinary evaluation path.</param>
    /// <param name="cancellationToken">Cancellation checked throughout evaluation and publication.</param>
    private void EvaluateCore(ScenePoseWorkspace poseWorkspace, SceneNormalWorkspace normalWorkspace,
        ScenePresentationWorkspace? presentation, CancellationToken cancellationToken)
    {
        RequireDocument(poseWorkspace);
        ArgumentNullException.ThrowIfNull(normalWorkspace);
        if (!ReferenceEquals(normalWorkspace.Owner, this) || !ReferenceEquals(normalWorkspace.Pose, poseWorkspace))
        {
            throw new ArgumentException("Normal evaluation requires its exact evaluator and pose workspace.",
                nameof(normalWorkspace));
        }

        if (!poseWorkspace.HasPose)
        {
            throw new InvalidOperationException("A complete pose is required before normal evaluation.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (presentation is not null)
        {
            RequirePresentation(poseWorkspace, presentation);
        }

        var state = normalWorkspace.BeginEvaluation();
        try
        {
            state.PoseVersion = poseWorkspace.Version;
            state.Presentation = presentation;
            state.PresentationVersion = presentation?.Version ?? 0;
            state.ClipIndex = poseWorkspace.ClipIndex;
            state.IsLayeredPose = poseWorkspace.IsLayeredPose;
            state.SampleTimeSeconds = poseWorkspace.SampleTimeSeconds;
            state.AuthoredDurationSeconds = poseWorkspace.AuthoredDurationSeconds;
            var worlds = poseWorkspace.WorldMatrices.Span;
            if (presentation is null)
            {
                FillPalettes(normalWorkspace, poseWorkspace, cancellationToken);
            }

            var previousSkin = -1;
            var previousPresented = false;
            Span<double> map = stackalloc double[9];
            for (var index = 0; index < normalWorkspace.Instances.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var instance = normalWorkspace.Instances[index];
                var primitive = Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
                var unsupportedSourcePresentation = false;
                if (presentation is not null && instance.SkinIndex is { } skin)
                {
                    var presented = presentation.IsCameraAffectedSkin(instance.NodeIndex);
                    unsupportedSourcePresentation = presented &&
                                                    primitive.SkinInfluences?.Granny2FourWeightBytes is not null;
                    if (!unsupportedSourcePresentation && (skin != previousSkin || presented != previousPresented))
                    {
                        FillPalette(normalWorkspace, skin, poseWorkspace, presented ? presentation : null,
                            cancellationToken);
                        previousSkin = skin;
                        previousPresented = presented;
                    }
                }

                state.Diagnostics[index] = EvaluateInstance(normalWorkspace, instance, primitive,
                    normalWorkspace.References[index], worlds[instance.NodeIndex], state.Normals[index],
                    state.Tangents.Length == 0 ? [] : state.Tangents[index],
                    state.Bitangents.Length == 0 ? [] : state.Bitangents[index],
                    poseWorkspace.GetMorphWeights(instance.NodeIndex).Span, map, unsupportedSourcePresentation,
                    cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (poseWorkspace.Version != state.PoseVersion)
            {
                throw new InvalidOperationException(
                    "The pose changed during normal evaluation; serialize both workspaces.");
            }

            if (presentation is not null)
            {
                RequirePresentation(poseWorkspace, presentation);
                if (presentation.Version != state.PresentationVersion)
                {
                    throw new InvalidOperationException(
                        "The presentation changed during normal evaluation; serialize all workspaces.");
                }
            }

            normalWorkspace.Publish();
        }
        finally
        {
            normalWorkspace.EndEvaluation();
        }
    }

    /// <summary>Rejects absent, foreign or stale presentation publications before their joint transforms are borrowed.</summary>
    /// <param name="poseWorkspace">The exact pose and current version required by the caller.</param>
    /// <param name="presentation">The proposed current camera presentation.</param>
    private static void RequirePresentation(ScenePoseWorkspace poseWorkspace, ScenePresentationWorkspace presentation)
    {
        if (!ReferenceEquals(presentation.Document, poseWorkspace.Document) ||
            presentation.SceneIndex != poseWorkspace.SceneIndex)
        {
            throw new ArgumentException("Normal presentation requires the exact document and selected scene.",
                nameof(presentation));
        }

        if (!ReferenceEquals(presentation.Pose, poseWorkspace) || presentation.Version == 0 ||
            presentation.PoseVersion != poseWorkspace.Version)
        {
            throw new InvalidOperationException(
                "Normal presentation requires a current publication of the exact pose workspace.");
        }
    }

    /// <summary>Rejects a foreign document before accessing any prepared instance domains.</summary>
    /// <param name="poseWorkspace">The proposed exact validated pose source.</param>
    private void RequireDocument(ScenePoseWorkspace poseWorkspace)
    {
        ArgumentNullException.ThrowIfNull(poseWorkspace);
        if (!ReferenceEquals(poseWorkspace.Document, Document))
        {
            throw new ArgumentException("Normal preparation requires the exact pose document.", nameof(poseWorkspace));
        }
    }

    /// <summary>Copies completed source palettes into the existing scratch without repeating their composition.</summary>
    /// <param name="workspace">The private scratch owner.</param>
    /// <param name="pose">The complete current source pose with its original palette ordering and arithmetic.</param>
    /// <param name="cancellationToken">Cancellation checked for each joint.</param>
    private void FillPalettes(SceneNormalWorkspace workspace, ScenePoseWorkspace pose,
        CancellationToken cancellationToken)
    {
        for (var skinIndex = 0; skinIndex < Document.Skins.Count; skinIndex++)
        {
            FillPalette(workspace, skinIndex, pose, null, cancellationToken);
        }
    }

    /// <summary>Copies an ordinary published palette, or forms the existing camera-presentation palette in fixed scratch.</summary>
    /// <param name="workspace">The fixed palette scratch owner.</param>
    /// <param name="skinIndex">The exact source skin index.</param>
    /// <param name="pose">The current coherent source pose supplying already composed ordinary palettes.</param>
    /// <param name="presentation">The current presentation for an affected skin, or null for ordinary transforms.</param>
    /// <param name="cancellationToken">Cancellation checked for each joint.</param>
    private void FillPalette(SceneNormalWorkspace workspace, int skinIndex, ScenePoseWorkspace pose,
        ScenePresentationWorkspace? presentation, CancellationToken cancellationToken)
    {
        var skin = Document.Skins[skinIndex];
        var source = pose.GetSkinMatrices(skinIndex).Span;
        for (var joint = 0; joint < skin.JointNodeIndices.Count; joint++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            workspace.Palettes[skinIndex][joint] = presentation is null
                ? source[joint]
                : skin.InverseBindMatrices[joint] * presentation.GetWorldTransform(skin.JointNodeIndices[joint]);
        }
    }

    /// <summary>Processes each referenced vertex once and zeros every output if any referenced lit normal is undefined.</summary>
    /// <param name="workspace">The exact palette scratch owner.</param>
    /// <param name="instance">Original node/mesh/primitive/skin identity.</param>
    /// <param name="primitive">The immutable source vertices, indices, influences and material binding.</param>
    /// <param name="references">Fixed unique-reference mask in source vertex order.</param>
    /// <param name="world">The node's rigid pose transform, unused for skinned instances.</param>
    /// <param name="output">The unpublished original-order normal array.</param>
    /// <param name="tangents">Optional unpublished world tangent output.</param>
    /// <param name="bitangents">Optional unpublished world bitangent output.</param>
    /// <param name="weights">Absolute morph weights from the same coherent pose.</param>
    /// <param name="map">Nine reusable Double components, with no per-vertex allocation.</param>
    /// <param name="unsupportedSourcePresentation">Whether a raw source skin requires an unqualified camera palette.</param>
    /// <param name="cancellationToken">Cancellation checked per vertex and within large influence vectors.</param>
    /// <returns>A complete deterministic draw diagnostic.</returns>
    private SceneNormalDiagnostic EvaluateInstance(SceneNormalWorkspace workspace, ScenePoseInstance instance,
        ScenePrimitive primitive, byte[] references, in Matrix4x4 world, Vector3[] output,
        Vector3[] tangents, Vector3[] bitangents, ReadOnlySpan<float> weights, Span<double> map,
        bool unsupportedSourcePresentation,
        CancellationToken cancellationToken)
    {
        Array.Clear(output);
        Array.Clear(tangents);
        Array.Clear(bitangents);
        var unlit = primitive.MaterialIndex is { } material && Document.Materials[material].Unlit &&
                    (_sourcePrimitives is null ||
                     !_sourcePrimitives.Contains((instance.MeshIndex, instance.PrimitiveIndex)));
        var flat = primitive.NormalMode == SceneNormalMode.Flat;
        var status = flat ? SceneNormalStatus.SurfaceDerived :
            unlit ? SceneNormalStatus.Unlit : SceneNormalStatus.Defined;
        var referenced = 0;
        var singular = 0;
        var conditioned = 0;
        var undefined = 0;
        var firstAffected = -1;
        var rawSkin = instance.SkinIndex is not null && primitive.SkinInfluences?.Granny2FourWeightBytes is not null;
        for (var vertex = 0; vertex < references.Length; vertex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (references[vertex] == 0)
            {
                continue;
            }

            referenced++;
            if (flat || (unlit && primitive.Tangents is null))
            {
                continue;
            }

            if (rawSkin && (unsupportedSourcePresentation || primitive.Tangents is not null))
            {
                if (firstAffected < 0)
                {
                    firstAffected = vertex;
                    status = unsupportedSourcePresentation
                        ? SceneNormalStatus.UnsupportedSourcePresentation
                        : SceneNormalStatus.UnsupportedSourceTangents;
                }

                continue;
            }

            if (rawSkin)
            {
                var direction = MorphDirection(primitive, vertex, primitive.Vertices[vertex].Normal, weights,
                    false, cancellationToken);
                if (TransformGranny2Direction(primitive.SkinInfluences!, vertex,
                        workspace.Palettes[instance.SkinIndex!.Value], direction, out output[vertex],
                        cancellationToken))
                {
                    continue;
                }

                undefined++;
                if (firstAffected < 0)
                {
                    firstAffected = vertex;
                    status = SceneNormalStatus.UndefinedNormalVector;
                }

                continue;
            }

            if (instance.SkinIndex is { } skin)
            {
                FillSkinMap(primitive.SkinInfluences!, vertex, workspace.Palettes[skin], map, cancellationToken);
            }
            else
            {
                SceneNormalTransform.SetRigid(world, map);
            }

            var normal = MorphDirection(primitive, vertex, primitive.Vertices[vertex].Normal, weights,
                false, cancellationToken);
            if (primitive.Tangents is { } authoredTangents)
            {
                var authored = authoredTangents.Values[vertex];
                var tangent = MorphDirection(primitive, vertex, new Vector3(authored.X, authored.Y, authored.Z),
                    weights, true, cancellationToken);
                SceneNormalTransform.TransformBasis(map, normal, tangent, authored.W,
                    out tangents[vertex], out bitangents[vertex]);
            }

            if (unlit)
            {
                continue;
            }

            var vertexStatus = SceneNormalTransform.Transform(map, normal,
                MinimumReciprocalCondition, out output[vertex]);
            switch (vertexStatus)
            {
                case SceneNormalStatus.SingularMap: singular++; break;
                case SceneNormalStatus.IllConditionedMap: conditioned++; break;
                case SceneNormalStatus.UndefinedNormalVector: undefined++; break;
            }

            if (vertexStatus == SceneNormalStatus.Defined || firstAffected >= 0)
            {
                continue;
            }

            firstAffected = vertex;
            status = vertexStatus;
        }

        if (firstAffected >= 0)
        {
            Array.Clear(output);
            Array.Clear(tangents);
            Array.Clear(bitangents);
        }

        return new SceneNormalDiagnostic(status, referenced, singular, conditioned, undefined, firstAffected);
    }

    /// <summary>Uses the original four slots and bytes without inversion, pruning, reordering or normalization.</summary>
    /// <param name="influences">The structurally validated explicit source arithmetic contract.</param>
    /// <param name="vertex">The original vertex index.</param>
    /// <param name="palette">The pose's already-completed source palette.</param>
    /// <param name="direction">The authored direction after absolute morph deltas.</param>
    /// <param name="result">The unchanged finite nonzero source result, or zero on a vector/arithmetic diagnostic.</param>
    /// <param name="cancellationToken">Cancellation observed by the bounded source arithmetic.</param>
    /// <returns>Whether the source direction remains defined without a unit-length requirement.</returns>
    private static bool TransformGranny2Direction(SceneSkinInfluences influences, int vertex, Matrix4x4[] palette,
        Vector3 direction, out Vector3 result, CancellationToken cancellationToken)
    {
        result = Vector3.Zero;
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || !float.IsFinite(direction.Z))
        {
            return false;
        }

        Span<int> joints = stackalloc int[4];
        Span<byte> bytes = stackalloc byte[4];
        var start = checked(vertex * 4);
        for (var slot = 0; slot < 4; slot++)
        {
            joints[slot] = influences.JointIndices[start + slot];
            bytes[slot] = influences.Granny2FourWeightBytes![start + slot];
        }

        try
        {
            result = SceneGranny2SkinMath.TransformDirection(direction, joints, bytes, palette, cancellationToken);
        }
        catch (ArithmeticException)
        {
            return false;
        }

        return result != Vector3.Zero;
    }

    /// <summary>Adds only authored direction deltas to the original local direction in source target order.</summary>
    /// <param name="primitive">Immutable source morph targets.</param>
    /// <param name="vertex">Original vertex index.</param>
    /// <param name="original">Authored base normal or tangent direction.</param>
    /// <param name="weights">The same absolute pose's complete morph weights.</param>
    /// <param name="tangent">Whether to select tangent deltas instead of normal deltas.</param>
    /// <param name="cancellationToken">Cancellation checked during unbounded target traversal.</param>
    /// <returns>The unnormalized Float32 direction; unrepresentable values become unavailable through existing diagnostics.</returns>
    private static Vector3 MorphDirection(ScenePrimitive primitive, int vertex, Vector3 original,
        ReadOnlySpan<float> weights, bool tangent, CancellationToken cancellationToken)
    {
        double x = original.X, y = original.Y, z = original.Z;
        for (var target = 0; target < weights.Length; target++)
        {
            if ((target & 255) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var weight = weights[target];
            if (weight == 0)
            {
                continue;
            }

            var source = primitive.MorphTargets[target];
            var deltas = tangent ? source.TangentDeltas : source.NormalDeltas;
            if (deltas is null)
            {
                continue;
            }

            var delta = deltas[vertex];
            x += (double)weight * delta.X;
            y += (double)weight * delta.Y;
            z += (double)weight * delta.Z;
        }

        return new Vector3((float)x, (float)y, (float)z);
    }

    /// <summary>Forms the complete per-vertex map in authored slot order, skipping only exactly zero weights as pose does.</summary>
    /// <param name="influences">The validated complete vertex-major source buffers.</param>
    /// <param name="vertex">The original vertex index.</param>
    /// <param name="palette">Float32 inverse-bind times world matrices in source joint order.</param>
    /// <param name="map">Reusable Double row-major sum reset for this vertex.</param>
    /// <param name="cancellationToken">Cancellation checked inside the unbounded authored slot domain.</param>
    private static void FillSkinMap(SceneSkinInfluences influences, int vertex, Matrix4x4[] palette, Span<double> map,
        CancellationToken cancellationToken)
    {
        map.Clear();
        var start = checked(vertex * influences.InfluencesPerVertex);
        for (var slot = 0; slot < influences.InfluencesPerVertex; slot++)
        {
            if ((slot & 255) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var weight = influences.Weights[start + slot];
            if (weight == 0)
            {
                continue;
            }

            SceneNormalTransform.Accumulate(palette[influences.JointIndices[start + slot]], weight, map);
        }
    }
}
