using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Orders original draw instances without changing their source indices or merging placements.</summary>
/// <remarks>Hidden frame subtrees are omitted using the published pose clock. Sky draws come first
/// in source order with a separate depth policy. World opaque and masked draws retain source order. Blended draws follow in decreasing
/// camera depth of their referenced world-space bounds centers. Additive effects follow ordinary
/// transparency in a separate depth-sorted pass, with source instance order as a
/// deterministic tie-breaker. Intersecting transparent triangles require a richer rendering extension.</remarks>
internal sealed class SceneDrawOrder : IComparer<int>
{
    private ScenePoseWorkspace _pose;
    private readonly double[] _depths;
    private readonly byte[] _passes;
    private readonly bool[] _sky;
    private readonly int[] _indices;
    private int _count;

    /// <summary>Allocates reusable order storage for one exact validated placement domain.</summary>
    /// <param name="pose">Borrowed workspace whose arrays and topology remain fixed.</param>
    /// <param name="presentation">Optional matching view layout supplying inherited background identity.</param>
    /// <remarks>Retained array payload is fourteen bytes per instance, excluding array/object headers.</remarks>
    internal SceneDrawOrder(ScenePoseWorkspace pose, ScenePresentationWorkspace? presentation = null)
    {
        _pose = pose;
        _indices = new int[pose.Instances.Count];
        _depths = new double[_indices.Length];
        _passes = new byte[_indices.Length];
        _sky = new bool[_indices.Length];
        for (var index = 0; index < _indices.Length; index++)
        {
            var instance = pose.Instances[index];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            _passes[index] = primitive.MaterialIndex is { } material
                ? pose.Document.Materials[material].AlphaMode switch
                {
                    SceneAlphaMode.Blend => (byte)1,
                    SceneAlphaMode.Additive => (byte)2,
                    _ => (byte)0
                } : (byte)0;
            _sky[index] = presentation?.IsSky(instance.NodeIndex) == true;
        }
    }

    /// <summary>Gets visible source draw indices for the current complete sample, valid until the next Update.</summary>
    internal ReadOnlySpan<int> Indices => _indices.AsSpan(0, _count);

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
            throw new ArgumentException("Draw ordering requires the same exact source scene and placement domain.", nameof(pose));
        for (var index = 0; index < pose.Instances.Count; index++)
            if (pose.Instances[index] != _pose.Instances[index])
                throw new ArgumentException("Draw ordering cannot replace source placement identities.", nameof(pose));
        _pose = pose;
    }

    /// <summary>Recomputes referenced bounds and sorting for an already-published pose and finite camera.</summary>
    /// <param name="parameters">One coherent camera sample for the entire native frame.</param>
    /// <param name="presentation">Optional complete corrections for this exact pose and camera.</param>
    /// <exception cref="InvalidOperationException">No complete pose is available.</exception>
    /// <remarks>Costs O(I + D log D) time for blended index references I and draw instances D,
    /// with no per-update owned arrays. The comparison-based sort uses bounded stack storage.</remarks>
    internal void Update(SceneRenderParameters parameters, ScenePresentationWorkspace? presentation = null)
    {
        if (!_pose.HasPose) throw new InvalidOperationException("Draw ordering requires a published scene pose.");
        _count = 0;
        for (var index = 0; index < _indices.Length; index++)
        {
            var instance = _pose.Instances[index];
            if (presentation is not null && !presentation.IsVisible(instance.NodeIndex)) continue;
            _indices[_count++] = index;
            if (_passes[index] == 0 || _sky[index]) continue;
            var primitive = _pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var positions = (presentation?.GetWorldPositions(index) ?? _pose.GetWorldPositions(index)).Span;
            var correction = presentation?.GetWorldCorrection(instance.NodeIndex) ?? Matrix4x4.Identity;
            var minimum = new Vector3(float.PositiveInfinity);
            var maximum = new Vector3(float.NegativeInfinity);
            foreach (var vertex in primitive.Indices)
            {
                var position = positions[checked((int)vertex)];
                if (presentation is not null)
                    position = Vector3.Transform(position, correction);
                minimum = Vector3.Min(minimum, position);
                maximum = Vector3.Max(maximum, position);
            }
            // Double intermediates retain finite centers and distances even at opposite float extrema.
            var x = ((double)minimum.X + maximum.X) * 0.5 - parameters.Eye.X;
            var y = ((double)minimum.Y + maximum.Y) * 0.5 - parameters.Eye.Y;
            var z = ((double)minimum.Z + maximum.Z) * 0.5 - parameters.Eye.Z;
            _depths[index] = x * parameters.Forward.X + y * parameters.Forward.Y + z * parameters.Forward.Z;
        }
        Array.Sort(_indices, 0, _count, this);
    }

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
}
