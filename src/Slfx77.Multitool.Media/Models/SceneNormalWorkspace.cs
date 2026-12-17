using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Caller-owned transactional normal buffers bound to one exact evaluator and pose workspace.</summary>
/// <remarks>
///     Borrowed output memory expires on the next successful normal evaluation. Copy it for historical use.
///     The owner must serialize pose, optional presentation and normal evaluation, and reads of all workspaces.
///     Version checks detect completed intervening updates but do not make concurrent reads safe.
///     A failed or canceled normal evaluation preserves every published value and version number.
/// </remarks>
public sealed class SceneNormalWorkspace
{
    private int _evaluating;
    private SceneNormalState? _published;
    private SceneNormalState? _spare;
    private SceneNormalState _working;

    /// <summary>Allocates preflighted banks, exact index-reference masks and palette scratch storage.</summary>
    /// <param name="owner">The only normal evaluator admitted by this workspace.</param>
    /// <param name="pose">The exact pose instance retained for every evaluation.</param>
    /// <param name="bufferByteCount">Checked array payload excluding object headers and borrowed source/pose storage.</param>
    /// <param name="cancellationToken">Cancellation checked while copying the fixed reference domain.</param>
    internal SceneNormalWorkspace(SceneNormalEvaluator owner, ScenePoseWorkspace pose, long bufferByteCount,
        CancellationToken cancellationToken)
    {
        Owner = owner;
        Pose = pose;
        BufferByteCount = bufferByteCount;
        References = new byte[Instances.Count][];
        for (var index = 0; index < References.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = Instances[index];
            var primitive = Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var references = new byte[primitive.Vertices.Count];
            References[index] = references;
            foreach (var vertex in primitive.Indices)
            {
                cancellationToken.ThrowIfCancellationRequested();
                references[vertex] = 1;
            }
        }

        Palettes = new Matrix4x4[Document.Skins.Count][];
        for (var skin = 0; skin < Palettes.Length; skin++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Palettes[skin] = new Matrix4x4[Document.Skins[skin].JointNodeIndices.Count];
        }

        var hasTangents = Instances.Any(instance =>
            Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Tangents is not null);
        _working = new SceneNormalState(pose, hasTangents, cancellationToken);
        _spare = new SceneNormalState(pose, hasTangents, cancellationToken);
    }

    /// <summary>The exact immutable document retained by the bound pose workspace.</summary>
    public ModelDocument Document => Pose.Document;

    /// <summary>The exact selected scene index of the bound pose workspace.</summary>
    public int SceneIndex => Pose.SceneIndex;

    /// <summary>The identical instance list used by pose positions, without copying, renaming or reordering.</summary>
    public IReadOnlyList<ScenePoseInstance> Instances => Pose.Instances;

    /// <summary>
    ///     Both numeric output banks, diagnostic arrays, reference masks and palette scratch; excludes managed headers
    ///     and borrowed storage.
    /// </summary>
    public long BufferByteCount { get; }

    /// <summary>Whether one complete normal result has been published, including unlit or diagnostic draws.</summary>
    public bool HasNormals => _published is not null;

    /// <summary>The number of successful normal publications, independent of the source pose's version.</summary>
    public long Version => _published?.Version ?? 0;

    /// <summary>The exact pose version from which the current normal output was computed; zero before publication.</summary>
    public long PoseVersion => _published?.PoseVersion ?? 0;

    /// <summary>
    ///     The exact presentation used for camera-affected joint palettes; null for ordinary evaluation or before
    ///     publication.
    /// </summary>
    public ScenePresentationWorkspace? Presentation => _published?.Presentation;

    /// <summary>The exact presentation version used for joint palettes; zero for ordinary evaluation or before publication.</summary>
    public long PresentationVersion => _published?.PresentationVersion ?? 0;

    /// <summary>The exact sampled clip, or null for rest or before publication.</summary>
    public int? ClipIndex => _published?.ClipIndex;

    /// <summary>Whether the published normals belong to an explicitly layered pose.</summary>
    public bool IsLayeredPose => _published?.IsLayeredPose == true;

    /// <summary>The unmodified absolute pose sample time; zero before publication.</summary>
    public float SampleTimeSeconds => _published?.SampleTimeSeconds ?? 0;

    /// <summary>The unmodified authored clip duration, or null for rest, absent duration or before publication.</summary>
    public float? AuthoredDurationSeconds => _published?.AuthoredDurationSeconds;

    /// <summary>The explicit condition policy used for every result in this workspace.</summary>
    public double MinimumReciprocalCondition => Owner.MinimumReciprocalCondition;

    /// <summary>The exact normal evaluator that owns this workspace.</summary>
    internal SceneNormalEvaluator Owner { get; }

    /// <summary>The exact pose workspace admitted by this workspace.</summary>
    internal ScenePoseWorkspace Pose { get; }

    /// <summary>One immutable byte mask per instance for unique referenced vertices.</summary>
    internal byte[][] References { get; }

    /// <summary>Private Float32 inverse-bind times joint-world scratch, rebuilt before each evaluation.</summary>
    internal Matrix4x4[][] Palettes { get; }

    /// <summary>Returns original-order world-space normals; unused, unlit, surface-derived and flagged-draw entries are zero.</summary>
    /// <param name="instanceIndex">An exact index into the same instance list as pose positions.</param>
    /// <returns>A borrowed buffer valid until the next successful normal evaluation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The instance index is outside the selected domain.</exception>
    /// <exception cref="InvalidOperationException">No complete normal result has been published.</exception>
    public ReadOnlyMemory<Vector3> GetWorldNormals(int instanceIndex)
    {
        RequireInstance(instanceIndex);
        return RequirePublished().Normals[instanceIndex];
    }

    /// <summary>Returns raw world tangents from the same absolute pose as the normal result.</summary>
    /// <param name="instanceIndex">Exact selected instance index shared with pose positions.</param>
    /// <returns>
    ///     Empty memory without authored tangents; otherwise original-order borrowed vectors, valid until next
    ///     publication.
    /// </returns>
    /// <remarks>
    ///     No normalization or Gram-Schmidt is applied. Unused vertices and unavailable nonfinite
    ///     tangent bases are zero; flat primitives retain zero entries because authored tangents are ignored; tangent-only
    ///     arithmetic failure leaves valid geometric normals intact.
    /// </remarks>
    public ReadOnlyMemory<Vector3> GetWorldTangents(int instanceIndex)
    {
        RequireInstance(instanceIndex);
        var state = RequirePublished();
        return state.Tangents.Length == 0 ? ReadOnlyMemory<Vector3>.Empty : state.Tangents[instanceIndex];
    }

    /// <summary>Returns raw world bitangents computed from the morphed local cross(normal,tangent) and authored sign.</summary>
    /// <param name="instanceIndex">Exact selected instance index shared with pose positions.</param>
    /// <returns>Empty memory without authored tangents; otherwise borrowed vectors paired with GetWorldTangents.</returns>
    /// <remarks>
    ///     Consumers independently normalize and guard their basis. Nonfinite tangent arithmetic
    ///     zeros both basis vectors at that vertex; flat primitives retain zero entries. Other absent morph directions
    ///     never trigger reconstruction from positions.
    /// </remarks>
    public ReadOnlyMemory<Vector3> GetWorldBitangents(int instanceIndex)
    {
        RequireInstance(instanceIndex);
        var state = RequirePublished();
        return state.Bitangents.Length == 0 ? ReadOnlyMemory<Vector3>.Empty : state.Bitangents[instanceIndex];
    }

    /// <summary>Returns the draw outcome paired with the current workspace pose metadata and exact source instance.</summary>
    /// <param name="instanceIndex">An exact index into <see cref="Instances" />.</param>
    /// <returns>A value diagnostic; retain the accompanying instance and pose metadata when retaining it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The instance index is outside the selected domain.</exception>
    /// <exception cref="InvalidOperationException">No complete normal result has been published.</exception>
    public SceneNormalDiagnostic GetDiagnostic(int instanceIndex)
    {
        RequireInstance(instanceIndex);
        return RequirePublished().Diagnostics[instanceIndex];
    }

    /// <summary>Returns the deterministic complete-draw status from the current diagnostic.</summary>
    /// <param name="instanceIndex">An exact selected draw index.</param>
    /// <returns>Defined, surface-derived, explicit unlit bypass, or the first referenced failure in vertex order.</returns>
    public SceneNormalStatus GetStatus(int instanceIndex)
    {
        return GetDiagnostic(instanceIndex).Status;
    }

    /// <summary>Admits one normal evaluation while leaving the published bank readable by the serialized owner.</summary>
    /// <returns>The private working bank.</returns>
    /// <exception cref="InvalidOperationException">A concurrent or reentrant normal evaluation is active.</exception>
    internal SceneNormalState BeginEvaluation()
    {
        if (Interlocked.CompareExchange(ref _evaluating, 1, 0) != 0)
        {
            throw new InvalidOperationException("A normal workspace cannot be evaluated concurrently or reentrantly.");
        }

        return _working;
    }

    /// <summary>Atomically with respect to the serialized owner publishes all completed normal data and metadata.</summary>
    internal void Publish()
    {
        _working.Version = checked(Version + 1);
        var previous = _published ?? _spare!;
        _published = _working;
        _working = previous;
        _spare = null;
    }

    /// <summary>Releases normal evaluation admission on success, cancellation or failure.</summary>
    internal void EndEvaluation()
    {
        Volatile.Write(ref _evaluating, 0);
    }

    /// <summary>Rejects an index before any borrowed instance buffer is exposed.</summary>
    /// <param name="instanceIndex">The proposed selected draw index.</param>
    private void RequireInstance(int instanceIndex)
    {
        if ((uint)instanceIndex >= (uint)Instances.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(instanceIndex));
        }
    }

    /// <summary>Requires one complete normal evaluation before returning any output.</summary>
    /// <returns>The currently published bank.</returns>
    private SceneNormalState RequirePublished()
    {
        return _published ?? throw new InvalidOperationException("No complete normal result has been published.");
    }
}
