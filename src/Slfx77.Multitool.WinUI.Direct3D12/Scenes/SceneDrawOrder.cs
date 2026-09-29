using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Orders original draw instances without changing their source indices or merging placements.</summary>
/// <remarks>
///     Hidden frame subtrees are omitted using the published pose clock. Sky draws come first
///     in source order with a separate depth policy. World opaque and masked draws retain source order. Transmissive
///     surfaces follow, then blended draws in decreasing
///     camera depth of their referenced world-space bounds centers. Additive effects follow ordinary
///     transparency in a separate depth-sorted pass, with source instance order as a
///     deterministic tie-breaker. Intersecting transparent triangles require a richer rendering extension.
/// </remarks>
internal sealed class SceneDrawOrder : IComparer<int>
{
    private readonly double[] _depths;
    private readonly int[] _indices;
    private readonly Vector3[] _maximum;
    private readonly Vector3[] _minimum;
    private readonly byte[] _passes;
    private readonly bool[] _sky;
    private long _boundsVersion = -1;
    private int _count;
    private ScenePoseWorkspace _pose;

    /// <summary>Allocates reusable order storage for one exact validated placement domain.</summary>
    /// <param name="pose">Borrowed workspace whose arrays and topology remain fixed.</param>
    /// <param name="presentation">Optional matching view layout supplying inherited background identity.</param>
    /// <param name="maximumBytes">Nonnegative numeric storage allowance, excluding array/object headers.</param>
    /// <exception cref="InvalidOperationException">The exact placement domain exceeds the storage allowance.</exception>
    /// <remarks>Retained array payload is thirty-eight bytes per instance, excluding array/object headers.</remarks>
    internal SceneDrawOrder(ScenePoseWorkspace pose, ScenePresentationWorkspace? presentation = null,
        long maximumBytes = 64L * 1024 * 1024)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        if (checked(38L * pose.Instances.Count) > maximumBytes)
            throw new InvalidOperationException("Scene draw ordering storage budget exceeded.");
        _pose = pose;
        _indices = new int[pose.Instances.Count];
        _depths = new double[_indices.Length];
        _passes = new byte[_indices.Length];
        _sky = new bool[_indices.Length];
        _minimum = new Vector3[_indices.Length];
        _maximum = new Vector3[_indices.Length];
        for (var index = 0; index < _indices.Length; index++)
        {
            var instance = pose.Instances[index];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            _passes[index] = primitive.MaterialIndex is { } material
                ? pose.Document.Materials[material].AlphaMode switch
                {
                    SceneAlphaMode.Blend => (byte)2,
                    SceneAlphaMode.Additive => (byte)3,
                    _ => pose.Document.Materials[material].TransmissionFactor > 0 ? (byte)1 : (byte)0
                }
                : (byte)0;
            _sky[index] = presentation?.IsSky(instance.NodeIndex) == true;
        }
    }

    /// <summary>Gets visible source draw indices for the current complete sample, valid until the next Update.</summary>
    internal ReadOnlySpan<int> Indices => _indices.AsSpan(0, _count);

    /// <summary>Compares one opaque-first ordering with descending transparent depth and stable identity ties.</summary>
    /// <param name="left">Exact source instance index on the left.</param>
    /// <param name="right">Exact source instance index on the right.</param>
    /// <returns>Negative, zero or positive according to the documented draw order.</returns>
    public int Compare(int left, int right)
    {
        var sky = _sky[right].CompareTo(_sky[left]);
        if (sky != 0) return sky;
        if (_sky[left]) return left.CompareTo(right);
        var kind = _passes[left].CompareTo(_passes[right]);
        if (kind != 0) return kind;
        if (_passes[left] != 0)
        {
            var depth = _depths[right].CompareTo(_depths[left]);
            if (depth != 0) return depth;
        }

        return left.CompareTo(right);
    }

    /// <summary>Gets whether a visible world draw belongs after the immutable opaque snapshot.</summary>
    /// <param name="instanceIndex">Original instance index in this exact scene.</param>
    /// <returns>True for world transmission, blended and additive draws; sky remains part of the background.</returns>
    internal bool UsesOpaqueSnapshot(int instanceIndex)
    {
        return !_sky[instanceIndex] && _passes[instanceIndex] != 0;
    }

    /// <summary>Reuses ordering storage for another complete pose in the exact same immutable placement domain.</summary>
    /// <param name="pose">Published pose from another private sample pair of the same scene.</param>
    /// <exception cref="ArgumentException">The document, selected scene or source placement indices differ.</exception>
    /// <remarks>Validation is O(D) in draw instances with no additional array allocation.</remarks>
    internal void SetPose(ScenePoseWorkspace pose)
    {
        ArgumentNullException.ThrowIfNull(pose);
        if (ReferenceEquals(pose, _pose)) return;
        if (!ReferenceEquals(pose.Document, _pose.Document) || pose.SceneIndex != _pose.SceneIndex ||
            pose.Instances.Count != _pose.Instances.Count)
            throw new ArgumentException("Draw ordering requires the same exact source scene and placement domain.",
                nameof(pose));
        for (var index = 0; index < pose.Instances.Count; index++)
            if (pose.Instances[index] != _pose.Instances[index])
                throw new ArgumentException("Draw ordering cannot replace source placement identities.", nameof(pose));
        _pose = pose;
        _boundsVersion = -1;
    }

    /// <summary>Culls ordinary posed bounds and sorts retained draws for one complete camera sample.</summary>
    /// <param name="parameters">One coherent camera sample for the entire native frame.</param>
    /// <param name="presentation">Optional complete corrections for this exact pose and camera.</param>
    /// <param name="cancellationToken">Cancellation checked during bounds scans and before sorting.</param>
    /// <exception cref="InvalidOperationException">No complete pose is available.</exception>
    /// <exception cref="OperationCanceledException">The containing frame was canceled.</exception>
    /// <remarks>
    ///     A changed pose costs O(I) for all index references. Camera-only changes reuse these bounds.
    ///     Sorting costs O(D log D) for draw instances D, plus referenced vertices of blended camera-dependent
    ///     draws. Sky, billboards and facing skins remain conservatively admitted. No per-update owned arrays.
    /// </remarks>
    internal void Update(SceneRenderParameters parameters, ScenePresentationWorkspace? presentation = null,
        CancellationToken cancellationToken = default)
    {
        if (!_pose.HasPose) throw new InvalidOperationException("Draw ordering requires a published scene pose.");
        cancellationToken.ThrowIfCancellationRequested();
        RefreshBounds(cancellationToken);
        var clip = new SceneClipVolume(parameters.ViewProjection);
        _count = 0;
        for (var index = 0; index < _indices.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = _pose.Instances[index];
            if (presentation is not null && !presentation.IsVisible(instance.NodeIndex)) continue;
            var cameraDependent = _sky[index] || presentation?.IsBillboard(instance.NodeIndex) == true ||
                                  presentation?.IsCameraAffectedSkin(instance.NodeIndex) == true;
            var minimum = _minimum[index];
            var maximum = _maximum[index];
            if (!cameraDependent && !clip.MayIntersect(minimum, maximum)) continue;
            _indices[_count++] = index;
            if (_passes[index] == 0 || _sky[index]) continue;
            if (cameraDependent)
            {
                var primitive = _pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
                var positions = (presentation?.GetWorldPositions(index) ?? _pose.GetWorldPositions(index)).Span;
                var correction = presentation?.GetWorldCorrection(instance.NodeIndex) ?? Matrix4x4.Identity;
                minimum = new Vector3(float.PositiveInfinity);
                maximum = new Vector3(float.NegativeInfinity);
                var visited = 0;
                foreach (var vertex in primitive.Indices)
                {
                    if ((visited++ & 4095) == 0) cancellationToken.ThrowIfCancellationRequested();
                    var position = Vector3.Transform(positions[checked(vertex)], correction);
                    minimum = Vector3.Min(minimum, position);
                    maximum = Vector3.Max(maximum, position);
                }
            }

            // Double intermediates retain finite centers and distances even at opposite float extrema.
            var x = ((double)minimum.X + maximum.X) * 0.5 - parameters.Eye.X;
            var y = ((double)minimum.Y + maximum.Y) * 0.5 - parameters.Eye.Y;
            var z = ((double)minimum.Z + maximum.Z) * 0.5 - parameters.Eye.Z;
            _depths[index] = x * parameters.Forward.X + y * parameters.Forward.Y + z * parameters.Forward.Z;
        }

        cancellationToken.ThrowIfCancellationRequested();
        Array.Sort(_indices, 0, _count, this);
    }

    /// <summary>Caches indexed bounds from one published pose, independently of camera and visibility.</summary>
    /// <param name="cancellationToken">Cancellation checked per placement and per 4096 references.</param>
    /// <remarks>
    ///     Pose identity changes invalidate in SetPose even when two sample banks have equal versions.
    ///     Morphs, skinning and matrix animation are already present in these world-space positions.
    /// </remarks>
    private void RefreshBounds(CancellationToken cancellationToken)
    {
        if (_boundsVersion == _pose.Version) return;
        var version = _pose.Version;
        for (var index = 0; index < _indices.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = _pose.Instances[index];
            var primitive = _pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var positions = _pose.GetWorldPositions(index).Span;
            var minimum = new Vector3(float.PositiveInfinity);
            var maximum = new Vector3(float.NegativeInfinity);
            var visited = 0;
            foreach (var vertex in primitive.Indices)
            {
                if ((visited++ & 4095) == 0) cancellationToken.ThrowIfCancellationRequested();
                var position = positions[checked(vertex)];
                minimum = Vector3.Min(minimum, position);
                maximum = Vector3.Max(maximum, position);
            }

            _minimum[index] = minimum;
            _maximum[index] = maximum;
        }

        if (_pose.Version != version)
            throw new InvalidOperationException("The scene pose changed while preparing draw bounds.");
        _boundsVersion = version;
    }
}
