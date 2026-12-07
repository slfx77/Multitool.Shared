using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Orders original draw instances without changing their source indices or merging placements.</summary>
/// <remarks>
///     Hidden frame subtrees are omitted using the published pose clock. Sky draws come first
///     in source order with a separate depth policy. World opaque and masked draws retain source order unless
///     explicitly ranked; their priorities precede the uniform sort rule at each priority. Undeclared draws use
///     priority zero and authored order. Native admission rejects conflicting sort rules at the same priority.
///     Transmissive
///     surfaces follow, then blended draws in decreasing
///     camera depth of their referenced world-space bounds centers. Display-blended Additive and Subtractive effects
///     share that pass, so they interleave with blended draws by depth. Other Additive and Subtractive effects follow
///     ordinary transparency in a separate depth-sorted pass. Source instance order is the
///     deterministic tie-breaker. An explicit static schedule instead combines genuine Blend/Additive/Subtractive
///     placements by decreasing authored sphere distance, with the application's effective submission ordinal breaking
///     ties. Intersecting transparent triangles require a richer rendering extension.
/// </remarks>
internal sealed class SceneDrawOrder : IComparer<int>
{
    private readonly double[] _depths;
    private readonly int[] _indices;
    private readonly int[]? _inspectionIndices;
    private readonly Vector3[] _maximum;
    private readonly Vector3[] _minimum;
    private readonly byte[] _passes;
    private readonly int[]? _priorities;
    private readonly bool[] _sky;
    private readonly Vector4[]? _sortSpheres;
    private readonly byte[]? _sorts;
    private readonly int[]? _submissionOrdinals;
    private long _boundsVersion = -1;
    private int _count;
    private ScenePoseWorkspace _pose;

    /// <summary>Allocates reusable order storage for one exact validated placement domain.</summary>
    /// <param name="pose">Borrowed workspace whose arrays and topology remain fixed.</param>
    /// <param name="presentation">Optional matching view layout supplying inherited background identity.</param>
    /// <param name="maximumBytes">Nonnegative numeric storage allowance, excluding array/object headers.</param>
    /// <param name="drawSchedule">
    ///     Optional complete static Blend/Additive/Subtractive queue, bound to this exact placement domain.
    /// </param>
    /// <param name="displayBlends">
    ///     Optional stock display-blend materials for this exact document and scene. Their Additive and Subtractive draws
    ///     join the depth-sorted Blend pass.
    /// </param>
    /// <exception cref="ArgumentException">The schedule or display-blend declaration belongs to another source scene.</exception>
    /// <exception cref="InvalidOperationException">The exact placement domain exceeds the storage allowance.</exception>
    /// <remarks>
    ///     Retained array payload is thirty-eight bytes per instance, plus nine bytes when any world opaque/masked
    ///     draw declares ordering, including reusable inspection storage but excluding array/object headers.
    ///     An explicit static schedule adds twenty bytes per instance and accounts for a conservative forty-eight-byte payload
    ///     per retained entry.
    ///     Background submission reuses sky priority slots and accounts for four bytes per retained background index.
    ///     Native admission must establish uniform sort rules and the complete unchanged placement domain.
    /// </remarks>
    internal SceneDrawOrder(ScenePoseWorkspace pose, ScenePresentationWorkspace? presentation = null,
        long maximumBytes = 64L * 1024 * 1024, NativeSceneDrawSchedule? drawSchedule = null,
        NativeSceneDisplayBlends? displayBlends = null)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        NativeSceneDrawOrderAdmission.ValidateSchedule(pose, drawSchedule, CancellationToken.None);
        displayBlends?.ValidateBinding(pose.Document, pose.SceneIndex);
        var hasAuthoredOrder = drawSchedule is not null || HasAuthoredOrder(pose, presentation);
        var bytesPerInstance = (hasAuthoredOrder ? 47L : 38L) + (drawSchedule is null ? 0 : 20);
        var declarationBytes = drawSchedule is null
            ? 0
            : checked(48L * drawSchedule.Entries.Count +
                      4L * drawSchedule.BackgroundInstanceIndices.Count);
        if (checked(bytesPerInstance * pose.Instances.Count + declarationBytes) > maximumBytes)
        {
            throw new InvalidOperationException("Scene draw ordering storage budget exceeded.");
        }

        _pose = pose;
        _indices = new int[pose.Instances.Count];
        _depths = new double[_indices.Length];
        _passes = new byte[_indices.Length];
        _sky = new bool[_indices.Length];
        _minimum = new Vector3[_indices.Length];
        _maximum = new Vector3[_indices.Length];
        if (hasAuthoredOrder)
        {
            _priorities = new int[_indices.Length];
            _sorts = new byte[_indices.Length];
            _inspectionIndices = new int[_indices.Length];
        }

        if (drawSchedule is not null)
        {
            HasBackgroundPhase = drawSchedule.BackgroundInstanceIndices.Count != 0;
            _submissionOrdinals = new int[_indices.Length];
            Array.Fill(_submissionOrdinals, -1);
            _sortSpheres = new Vector4[_indices.Length];
            foreach (var entry in drawSchedule.Entries)
            {
                _submissionOrdinals[entry.InstanceIndex] = entry.SubmissionOrdinal;
                _sortSpheres[entry.InstanceIndex] = new Vector4(entry.WorldSphereCenter, entry.WorldSphereRadius);
            }

            for (var ordinal = 0; ordinal < drawSchedule.BackgroundInstanceIndices.Count; ordinal++)
            {
                var index = drawSchedule.BackgroundInstanceIndices[ordinal];
                _sky[index] = true;
                _priorities![index] = ordinal;
            }
        }

        for (var index = 0; index < _indices.Length; index++)
        {
            var instance = pose.Instances[index];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var material = primitive.MaterialIndex is { } materialIndex
                ? pose.Document.Materials[materialIndex]
                : null;
            _passes[index] = SceneDrawPasses.Select(material,
                displayBlends?.Contains(primitive.MaterialIndex) == true);
            if (IsApplicationScheduled(index))
            {
                _passes[index] = SceneDrawPasses.Blend;
            }

            _sky[index] |= presentation?.IsSky(instance.NodeIndex) == true;
            if (_priorities is not null && !_sky[index] && _passes[index] == 0 &&
                material?.RenderState?.DrawOrder is { } order)
            {
                _priorities[index] = order.Priority;
                _sorts![index] = (byte)order.Sort;
            }
        }
    }

    /// <summary>Gets visible source draw indices for the current complete sample, valid until the next Update.</summary>
    internal ReadOnlySpan<int> Indices => _indices.AsSpan(0, _count);

    /// <summary>Whether this exact placement domain needs explicit world ordering and candidate inspection storage.</summary>
    internal bool HasAuthoredOrdering => _inspectionIndices is not null;

    /// <summary>Gets whether one source-normal-projection background phase precedes world draws.</summary>
    internal bool HasBackgroundPhase { get; }

    /// <summary>Compares opaque priorities and their admitted sort rules before the existing transparent passes.</summary>
    /// <param name="left">Exact source instance index on the left.</param>
    /// <param name="right">Exact source instance index on the right.</param>
    /// <returns>Negative, zero or positive according to the documented draw order.</returns>
    public int Compare(int left, int right)
    {
        var sky = _sky[right].CompareTo(_sky[left]);
        if (sky != 0)
        {
            return sky;
        }

        if (_sky[left])
        {
            if (!HasBackgroundPhase)
            {
                return left.CompareTo(right);
            }

            var backgroundPass = _passes[left].CompareTo(_passes[right]);
            return backgroundPass != 0 ? backgroundPass : _priorities![left].CompareTo(_priorities[right]);
        }

        var kind = _passes[left].CompareTo(_passes[right]);
        if (kind != 0)
        {
            return kind;
        }

        if (_passes[left] == 0 && _priorities is not null)
        {
            var priority = _priorities[left].CompareTo(_priorities[right]);
            if (priority != 0)
            {
                return priority;
            }

            var sort = (SceneDrawSort)_sorts![left];
            var depth = sort switch
            {
                SceneDrawSort.FrontToBack => _depths[left].CompareTo(_depths[right]),
                SceneDrawSort.BackToFront => _depths[right].CompareTo(_depths[left]),
                _ => 0
            };
            if (depth != 0)
            {
                return depth;
            }
        }
        else if (_passes[left] != 0)
        {
            var depth = _depths[right].CompareTo(_depths[left]);
            if (depth != 0)
            {
                return depth;
            }
        }

        if (IsApplicationScheduled(left) && IsApplicationScheduled(right))
        {
            return _submissionOrdinals![left].CompareTo(_submissionOrdinals[right]);
        }

        return left.CompareTo(right);
    }

    /// <summary>Identifies only the explicitly admitted background; stock sky retains its separate projection.</summary>
    /// <param name="instanceIndex">Original selected draw-instance ordinal.</param>
    /// <returns>Whether this instance belongs to the explicit source background phase.</returns>
    internal bool IsSourceBackground(int instanceIndex)
    {
        return HasBackgroundPhase && _sky[instanceIndex];
    }

    /// <summary>Selects the unchanged camera projection for an explicit background and preserves the stock sky projection.</summary>
    /// <param name="instanceIndex">Original selected draw-instance ordinal.</param>
    /// <param name="cameraProjection">The current complete camera view-projection matrix.</param>
    /// <param name="skyProjection">The existing stock sky view-projection matrix.</param>
    /// <returns>The projection before the existing presentation translation is applied once.</returns>
    internal Matrix4x4 GetProjection(int instanceIndex, Matrix4x4 cameraProjection, Matrix4x4 skyProjection)
    {
        return _sky[instanceIndex] && !IsSourceBackground(instanceIndex) ? skyProjection : cameraProjection;
    }

    /// <summary>
    ///     Consumes the single depth-reset boundary before the first retained world draw, even if the background is
    ///     hidden.
    /// </summary>
    /// <param name="instanceIndex">The next original instance in the current sorted draw list.</param>
    /// <param name="pending">Frame-local state initialized from <see cref="HasBackgroundPhase" />.</param>
    /// <returns>Whether depth and available stencil must clear now, leaving scene color intact.</returns>
    internal bool TakeBackgroundDepthClear(int instanceIndex, ref bool pending)
    {
        if (!pending || IsSourceBackground(instanceIndex))
        {
            return false;
        }

        pending = false;
        return true;
    }

    /// <summary>Orders one original contiguous candidate range using the most recently completed camera update.</summary>
    /// <param name="first">The candidate's first original draw-instance index.</param>
    /// <param name="count">Its nonnegative number of contiguous original draw instances.</param>
    /// <returns>A borrowed sorted span valid until the next call, retaining every candidate instance exactly once.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The range lies outside the exact original instance domain.</exception>
    /// <exception cref="InvalidOperationException">The scene has no authored ordering or inspection storage.</exception>
    /// <remarks>
    ///     Call only after a successful Update for the inspected camera and pose. The range is not intersected with
    ///     the visible draw list; inspection keeps its existing per-node presentation and raster visibility checks.
    ///     Explicitly depth-sorted world draws retain current camera depths even when omitted from that visible list.
    ///     Sorting costs O(C log C) for C candidate draws, reuses bounded owner storage and does not alter Indices.
    /// </remarks>
    internal ReadOnlySpan<int> GetInspectionIndices(int first, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(first);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(first, _indices.Length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _indices.Length - first);
        if (_inspectionIndices is null)
        {
            throw new InvalidOperationException("Candidate ordering requires authored draw-order storage.");
        }

        for (var index = 0; index < count; index++)
        {
            _inspectionIndices[index] = first + index;
        }

        Array.Sort(_inspectionIndices, 0, count, this);
        return _inspectionIndices.AsSpan(0, count);
    }

    /// <summary>Gets whether this original instance belongs to the complete application transparent queue.</summary>
    /// <param name="instanceIndex">Original instance ordinal from this admitted domain.</param>
    /// <returns>True only for an explicitly scheduled genuine Blend/Additive/Subtractive placement.</returns>
    internal bool IsApplicationScheduled(int instanceIndex)
    {
        return _submissionOrdinals is not null &&
               _submissionOrdinals[instanceIndex] >= 0;
    }

    /// <summary>Gets whether a visible world draw belongs after the immutable opaque snapshot.</summary>
    /// <param name="instanceIndex">Original instance index in this exact scene.</param>
    /// <returns>
    ///     True for world transmission, blended, additive and subtractive draws; sky remains part of the background.
    /// </returns>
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
        if (ReferenceEquals(pose, _pose))
        {
            return;
        }

        if (!ReferenceEquals(pose.Document, _pose.Document) || pose.SceneIndex != _pose.SceneIndex ||
            pose.Instances.Count != _pose.Instances.Count)
        {
            throw new ArgumentException("Draw ordering requires the same exact source scene and placement domain.",
                nameof(pose));
        }

        for (var index = 0; index < pose.Instances.Count; index++)
        {
            if (pose.Instances[index] != _pose.Instances[index])
            {
                throw new ArgumentException("Draw ordering cannot replace source placement identities.", nameof(pose));
            }
        }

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
    ///     Explicitly depth-sorted world draws refresh camera depths even when hidden or culled so raw inspection
    ///     ranges use the same current ordering. Undeclared draws retain the ordinary visibility-first fast path.
    ///     Sorting costs O(D log D) for draw instances D, plus referenced vertices of depth-sorted camera-dependent
    ///     draws. Sky, billboards and facing skins remain conservatively admitted. No per-update owned arrays.
    /// </remarks>
    internal void Update(SceneRenderParameters parameters, ScenePresentationWorkspace? presentation = null,
        CancellationToken cancellationToken = default)
    {
        if (!_pose.HasPose)
        {
            throw new InvalidOperationException("Draw ordering requires a published scene pose.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        RefreshBounds(cancellationToken);
        var clip = new SceneClipVolume(parameters.ViewProjection);
        _count = 0;
        for (var index = 0; index < _indices.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = _pose.Instances[index];
            var needsInspectionDepth = IsApplicationScheduled(index) || (_sorts is not null &&
                                                                         (SceneDrawSort)_sorts[index] !=
                                                                         SceneDrawSort.Authored);
            var visible = presentation is null || presentation.IsVisible(instance.NodeIndex);
            if (!visible && !needsInspectionDepth)
            {
                continue;
            }

            var cameraDependent = _sky[index] || presentation?.IsBillboard(instance.NodeIndex) == true ||
                                  presentation?.IsCameraAffectedSkin(instance.NodeIndex) == true;
            var minimum = _minimum[index];
            var maximum = _maximum[index];
            if (visible && (cameraDependent || clip.MayIntersect(minimum, maximum)))
            {
                _indices[_count++] = index;
            }
            else if (!needsInspectionDepth)
            {
                continue;
            }

            if (IsSourceBackground(index))
            {
                continue;
            }

            if (IsApplicationScheduled(index))
            {
                var sphere = _sortSpheres![index];
                var sphereX = (double)sphere.X - parameters.Eye.X;
                var sphereY = (double)sphere.Y - parameters.Eye.Y;
                var sphereZ = (double)sphere.Z - parameters.Eye.Z;
                _depths[index] = Math.Sqrt(sphereX * sphereX + sphereY * sphereY + sphereZ * sphereZ) - sphere.W;
                continue;
            }

            if (_sky[index] || (_passes[index] == 0 &&
                                (_sorts is null || (SceneDrawSort)_sorts[index] == SceneDrawSort.Authored)))
            {
                continue;
            }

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
                    if ((visited++ & 4095) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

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

    /// <summary>Determines whether admitted world draws need optional priority and sorting storage.</summary>
    /// <param name="pose">The exact immutable placement and material domain.</param>
    /// <param name="presentation">Optional inherited sky membership, excluded from world ordering.</param>
    /// <returns>True when a nontransmissive opaque or masked world draw explicitly declares ordering.</returns>
    private static bool HasAuthoredOrder(ScenePoseWorkspace pose, ScenePresentationWorkspace? presentation)
    {
        foreach (var instance in pose.Instances)
        {
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (primitive.MaterialIndex is not { } materialIndex)
            {
                continue;
            }

            var material = pose.Document.Materials[materialIndex];
            if (material.AlphaMode is SceneAlphaMode.Opaque or SceneAlphaMode.Mask &&
                material.TransmissionFactor <= 0 && material.RenderState?.DrawOrder is not null &&
                presentation?.IsSky(instance.NodeIndex) != true)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Caches indexed bounds from one published pose, independently of camera and visibility.</summary>
    /// <param name="cancellationToken">Cancellation checked per placement and per 4096 references.</param>
    /// <remarks>
    ///     Pose identity changes invalidate in SetPose even when two sample banks have equal versions.
    ///     Morphs, skinning and matrix animation are already present in these world-space positions.
    /// </remarks>
    private void RefreshBounds(CancellationToken cancellationToken)
    {
        if (_boundsVersion == _pose.Version)
        {
            return;
        }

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
                if ((visited++ & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var position = positions[checked(vertex)];
                minimum = Vector3.Min(minimum, position);
                maximum = Vector3.Max(maximum, position);
            }

            _minimum[index] = minimum;
            _maximum[index] = maximum;
        }

        if (_pose.Version != version)
        {
            throw new InvalidOperationException("The scene pose changed while preparing draw bounds.");
        }

        _boundsVersion = version;
    }
}
