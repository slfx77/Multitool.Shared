using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares authored normals from a coherent absolute pose using the inverse transpose of each complete linear map.</summary>
/// <remarks>
/// This CPU policy blends every authored skin slot before inversion, using the same Float32 palette
/// multiplication as pose. It treats weights as locally constant and leaves normals unchanged by
/// position-only morphs; it does not reconstruct surface derivatives or browser-specific shading.
/// Singular and ill-conditioned referenced maps are per-draw diagnostics, not invalid scene or host failures.
/// The owner must serialize pose sampling, normal evaluation and reads. Ordinary evaluation allocates no arrays.
/// </remarks>
public sealed class SceneNormalEvaluator
{
    /// <summary>The explicit default reciprocal infinity-condition threshold, 2^-40; this is a viewer policy, not Core validity.</summary>
    public const double DefaultMinimumReciprocalCondition = 1.0 / 1099511627776.0;
    /// <summary>The default normal-workspace array payload limit, 512 MiB; it is not a total renderer memory budget.</summary>
    public const long DefaultMaxBufferBytes = 512L * 1024 * 1024;

    /// <summary>Retains an immutable document and an explicit normal-admission policy; a validated pose supplies the source domain.</summary>
    /// <param name="document">The exact document of every pose workspace used with this evaluator.</param>
    /// <param name="minimumReciprocalCondition">Finite threshold from zero inclusive to one exclusive; equality is rejected.</param>
    /// <param name="cancellationToken">Cancellation checked before accepting the retained source.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The threshold is not finite or is outside [0, 1).</exception>
    /// <exception cref="OperationCanceledException">Construction was canceled.</exception>
    public SceneNormalEvaluator(SceneDocument document,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 || minimumReciprocalCondition >= 1)
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        cancellationToken.ThrowIfCancellationRequested();
        Document = document;
        MinimumReciprocalCondition = minimumReciprocalCondition;
    }

    /// <summary>The exact immutable document shared with pose, with original indices and authored values.</summary>
    public SceneDocument Document { get; }
    /// <summary>The explicit threshold below or at which an otherwise invertible referenced map is diagnostic.</summary>
    public double MinimumReciprocalCondition { get; }

    /// <summary>Creates unpopulated normal buffers using the default payload budget and exact pose identity.</summary>
    /// <param name="poseWorkspace">The retained pose workspace; it need not yet have a sampled pose.</param>
    /// <param name="cancellationToken">Cancellation observed during preflight and allocation.</param>
    /// <returns>A caller-owned workspace requiring a successful normal evaluation before reads.</returns>
    public SceneNormalWorkspace CreateWorkspace(ScenePoseWorkspace poseWorkspace, CancellationToken cancellationToken = default) =>
        CreateWorkspace(poseWorkspace, DefaultMaxBufferBytes, cancellationToken);

    /// <summary>Preflights all normal array payload before allocating the fixed instance buffers.</summary>
    /// <param name="poseWorkspace">The exact validated pose identity and selected draw domain.</param>
    /// <param name="maxBufferBytes">Nonnegative limit including both normal/diagnostic banks, masks and palette scratch; excludes headers and borrowed storage.</param>
    /// <param name="cancellationToken">Cancellation checked during preflight and allocation.</param>
    /// <returns>A workspace whose numeric and mask payload is reported by <see cref="SceneNormalWorkspace.BufferByteCount"/>.</returns>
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
        foreach (var instance in poseWorkspace.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            bytes = checked(bytes + (2L * Unsafe.SizeOf<Vector3>() + sizeof(byte)) * primitive.Vertices.Count);
        }
        foreach (var skin in Document.Skins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bytes = checked(bytes + (long)Unsafe.SizeOf<Matrix4x4>() * skin.JointNodeIndices.Count);
        }
        if (bytes > maxBufferBytes)
            throw new InvalidOperationException($"Normal buffers require {bytes} bytes; the budget is {maxBufferBytes} bytes.");
        return new SceneNormalWorkspace(this, poseWorkspace, bytes, cancellationToken);
    }

    /// <summary>Transactionally transforms normals for the exact current complete pose, with deterministic per-draw diagnostics.</summary>
    /// <param name="poseWorkspace">The identical pose workspace passed at normal-workspace creation.</param>
    /// <param name="normalWorkspace">A workspace owned by this evaluator and the exact supplied pose.</param>
    /// <param name="cancellationToken">Cancellation checked across palettes, vertices and slots, and immediately before publication.</param>
    /// <exception cref="ArgumentException">An evaluator, document or pose-workspace identity differs.</exception>
    /// <exception cref="InvalidOperationException">No pose is published, normal evaluation is active, or an intervening pose sample is detected.</exception>
    /// <exception cref="OverflowException">The normal publication ordinal overflows; the prior output remains available.</exception>
    /// <exception cref="OperationCanceledException">Evaluation was canceled; the prior output remains available.</exception>
    public void Evaluate(ScenePoseWorkspace poseWorkspace, SceneNormalWorkspace normalWorkspace,
        CancellationToken cancellationToken = default)
    {
        RequireDocument(poseWorkspace);
        ArgumentNullException.ThrowIfNull(normalWorkspace);
        if (!ReferenceEquals(normalWorkspace.Owner, this) || !ReferenceEquals(normalWorkspace.Pose, poseWorkspace))
            throw new ArgumentException("Normal evaluation requires its exact evaluator and pose workspace.", nameof(normalWorkspace));
        if (!poseWorkspace.HasPose) throw new InvalidOperationException("A complete pose is required before normal evaluation.");
        cancellationToken.ThrowIfCancellationRequested();
        var state = normalWorkspace.BeginEvaluation();
        try
        {
            state.PoseVersion = poseWorkspace.Version;
            state.ClipIndex = poseWorkspace.ClipIndex;
            state.SampleTimeSeconds = poseWorkspace.SampleTimeSeconds;
            state.AuthoredDurationSeconds = poseWorkspace.AuthoredDurationSeconds;
            var worlds = poseWorkspace.WorldMatrices.Span;
            FillPalettes(normalWorkspace, worlds, cancellationToken);
            Span<double> map = stackalloc double[9];
            for (var index = 0; index < normalWorkspace.Instances.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var instance = normalWorkspace.Instances[index];
                var primitive = Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
                state.Diagnostics[index] = EvaluateInstance(normalWorkspace, instance, primitive,
                    normalWorkspace.References[index], worlds[instance.NodeIndex], state.Normals[index], map, cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (poseWorkspace.Version != state.PoseVersion)
                throw new InvalidOperationException("The pose changed during normal evaluation; serialize both workspaces.");
            normalWorkspace.Publish();
        }
        finally
        {
            normalWorkspace.EndEvaluation();
        }
    }

    /// <summary>Rejects a foreign document before accessing any prepared instance domains.</summary>
    /// <param name="poseWorkspace">The proposed exact validated pose source.</param>
    private void RequireDocument(ScenePoseWorkspace poseWorkspace)
    {
        ArgumentNullException.ThrowIfNull(poseWorkspace);
        if (!ReferenceEquals(poseWorkspace.Document, Document))
            throw new ArgumentException("Normal preparation requires the exact pose document.", nameof(poseWorkspace));
    }

    /// <summary>Recomputes palette products with the same Float32 Matrix4x4 multiplication and source joint ordering as pose.</summary>
    /// <param name="workspace">The private scratch owner.</param>
    /// <param name="worlds">Coherent borrowed world matrices from one successful pose.</param>
    /// <param name="cancellationToken">Cancellation checked for each joint.</param>
    private void FillPalettes(SceneNormalWorkspace workspace, ReadOnlySpan<Matrix4x4> worlds, CancellationToken cancellationToken)
    {
        for (var skinIndex = 0; skinIndex < Document.Skins.Count; skinIndex++)
        {
            var skin = Document.Skins[skinIndex];
            for (var joint = 0; joint < skin.JointNodeIndices.Count; joint++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                workspace.Palettes[skinIndex][joint] = skin.InverseBindMatrices[joint] * worlds[skin.JointNodeIndices[joint]];
            }
        }
    }

    /// <summary>Processes each referenced vertex once and zeros every output if any referenced lit normal is undefined.</summary>
    /// <param name="workspace">The exact palette scratch owner.</param>
    /// <param name="instance">Original node/mesh/primitive/skin identity.</param>
    /// <param name="primitive">The immutable source vertices, indices, influences and material binding.</param>
    /// <param name="references">Fixed unique-reference mask in source vertex order.</param>
    /// <param name="world">The node's rigid pose transform, unused for skinned instances.</param>
    /// <param name="output">The unpublished original-order normal array.</param>
    /// <param name="map">Nine reusable Double components, with no per-vertex allocation.</param>
    /// <param name="cancellationToken">Cancellation checked per vertex and within large influence vectors.</param>
    /// <returns>A complete deterministic draw diagnostic.</returns>
    private SceneNormalDiagnostic EvaluateInstance(SceneNormalWorkspace workspace, ScenePoseInstance instance,
        ScenePrimitive primitive, byte[] references, in Matrix4x4 world, Vector3[] output, Span<double> map,
        CancellationToken cancellationToken)
    {
        Array.Clear(output);
        var unlit = primitive.MaterialIndex is { } material && Document.Materials[material].Unlit;
        var status = unlit ? SceneNormalStatus.Unlit : SceneNormalStatus.Defined;
        var referenced = 0; var singular = 0; var conditioned = 0; var undefined = 0; var firstAffected = -1;
        for (var vertex = 0; vertex < references.Length; vertex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (references[vertex] == 0) continue;
            referenced++;
            if (unlit) continue;
            if (instance.SkinIndex is { } skin)
                FillSkinMap(primitive.SkinInfluences!, vertex, workspace.Palettes[skin], map, cancellationToken);
            else
                SceneNormalTransform.SetRigid(world, map);
            var vertexStatus = SceneNormalTransform.Transform(map, primitive.Vertices[vertex].Normal,
                MinimumReciprocalCondition, out output[vertex]);
            switch (vertexStatus)
            {
                case SceneNormalStatus.SingularMap: singular++; break;
                case SceneNormalStatus.IllConditionedMap: conditioned++; break;
                case SceneNormalStatus.UndefinedNormalVector: undefined++; break;
            }
            if (vertexStatus == SceneNormalStatus.Defined || firstAffected >= 0) continue;
            firstAffected = vertex;
            status = vertexStatus;
        }
        if (firstAffected >= 0) Array.Clear(output);
        return new SceneNormalDiagnostic(status, referenced, singular, conditioned, undefined, firstAffected);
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
            if ((slot & 255) == 0) cancellationToken.ThrowIfCancellationRequested();
            var weight = influences.Weights[start + slot];
            if (weight == 0) continue;
            SceneNormalTransform.Accumulate(palette[influences.JointIndices[start + slot]], weight, map);
        }
    }
}
