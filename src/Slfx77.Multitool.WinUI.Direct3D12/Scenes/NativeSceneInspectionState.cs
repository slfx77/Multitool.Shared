using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Keeps one view's bounded source-domain selection without owning pose or native resources.</summary>
/// <remarks>
///     The controller serializes every call and clears the source reference before retirement callbacks.
///     Queries borrow the current pose and staged renderer synchronously; no vertex buffers or native owners escape.
///     The presentation reads the prepared input's shared layer state and is updated before every map, framing and
///     query, so a layer toggle is seen by the next operation and hidden nodes are neither picked nor framed.
/// </remarks>
internal sealed class NativeSceneInspectionState
{
    private readonly SceneTriangleInspectionLimits _limits;
    private readonly InspectionSelection _selection;
    private readonly object _sourceIdentity = new();
    private ScenePresentationWorkspace? _presentation;
    private SceneTriangleInspectionProvider? _provider;
    private NativeSceneRequest? _request;

    /// <summary>Allocates only bounded history and retains the explicit source-mapping limits.</summary>
    /// <param name="limits">Exact preparation, scan and result bounds.</param>
    /// <param name="historyCapacity">Maximum retained previous targets.</param>
    internal NativeSceneInspectionState(SceneTriangleInspectionLimits limits, int historyCapacity)
    {
        ArgumentNullException.ThrowIfNull(limits);
        _limits = limits;
        // A zero-result provider still admits an empty list; its own zero bound is never widened.
        _selection = new InspectionSelection(historyCapacity, Math.Max(1, limits.MaximumResults));
    }

    /// <summary>Gets the last applied native click context, containing no source/native owner or pose reference.</summary>
    internal NativeSceneCameraClickEventArgs? EvidenceClick { get; private set; }

    /// <summary>Copies current target and original-node identity without exposing the mutable controller.</summary>
    /// <returns>Owned scalar state with immutable target/domain/evidence references.</returns>
    internal NativeSceneInspectionSnapshot Snapshot()
    {
        var target = _selection.SelectedTarget;
        return new NativeSceneInspectionSnapshot(_selection.Domain, target,
            target is null ? null : _provider!.GetNodeIndex(target), _selection.CurrentResult, _selection.HistoryCount);
    }

    /// <summary>Clears target/history only when the exact source owner changes.</summary>
    /// <param name="request">Current live request, or null before source retirement.</param>
    /// <returns>Whether publicly observable inspection state changed.</returns>
    internal bool SetSource(NativeSceneRequest? request)
    {
        if (ReferenceEquals(_request, request))
        {
            return false;
        }

        var changed = _selection.Domain is not null;
        _selection.Bind(null);
        EvidenceClick = null;
        _provider = null;
        _presentation = null;
        _request = request;
        return changed;
    }

    /// <summary>Expires query evidence while retaining stable target/history for the same source.</summary>
    /// <returns>Whether public hit evidence changed.</returns>
    internal bool InvalidateEvidence()
    {
        var changed = _selection.CurrentResult is not null;
        _selection.InvalidateQueries();
        EvidenceClick = null;
        return changed;
    }

    /// <summary>Prepares the one stable node mapping and optional rendering corrections for this source.</summary>
    /// <param name="request">Exact source already validated by the native controller.</param>
    /// <param name="pose">Borrowed current layout; the provider retains only its immutable mapping.</param>
    /// <param name="cancellationToken">Combined source and caller cancellation.</param>
    /// <exception cref="OperationCanceledException">The source changed or preparation was canceled.</exception>
    internal void EnsureProvider(NativeSceneRequest request, ScenePoseWorkspace pose,
        CancellationToken cancellationToken)
    {
        if (!ReferenceEquals(_request, request))
        {
            throw new OperationCanceledException("The inspection source changed.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (_provider is not null)
        {
            return;
        }

        var provider = new SceneTriangleInspectionProvider(_sourceIdentity, request.Identity, pose, _limits,
            cancellationToken);
        ScenePresentationWorkspace? presentation = null;
        if (ScenePresentationWorkspace.HasEffects(pose.Document))
        {
            presentation = ScenePresentationWorkspace.CreateForPose(pose, request.Prepared?.Layers,
                cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _selection.Bind(provider.Domain);
        _provider = provider;
        _presentation = presentation;
    }

    /// <summary>Copies a bounded map using the same node targets and current rendering corrections as native inspection.</summary>
    /// <param name="request">The current source owner, borrowed for this synchronous operation.</param>
    /// <param name="pose">The coherent active pose, never retained by the returned map.</param>
    /// <param name="coordinates">Explicit adapter-supplied world, units and axes.</param>
    /// <param name="camera">The actual current appearance at the physical surface aspect.</param>
    /// <param name="cancellationToken">Cancellation during mapping, correction and bounded projection.</param>
    /// <returns>Owned projected bounds and exact immutable inspection targets.</returns>
    internal ScenePlanMapPresentation CreatePlanMap(NativeSceneRequest request, ScenePoseWorkspace pose,
        MapCoordinateSpace coordinates, CameraFrame camera, CancellationToken cancellationToken)
    {
        EnsureProvider(request, pose, cancellationToken);
        if (_presentation is null)
        {
            return ScenePlanMapPresentation.Create(_provider!, pose, coordinates, cancellationToken);
        }

        _presentation.Update(pose, camera, cancellationToken);
        return ScenePlanMapPresentation.Create(_provider!, pose, coordinates, _presentation, cancellationToken);
    }

    /// <summary>Fits the current selected occurrence using the inspection owner's retained presentation workspace.</summary>
    /// <param name="request">The exact current native source.</param>
    /// <param name="pose">Its coherent borrowed pose.</param>
    /// <param name="selected">The exact selection captured before measuring.</param>
    /// <param name="camera">The current free navigation camera.</param>
    /// <param name="frame">The same camera at the actual surface aspect.</param>
    /// <param name="cancellationToken">Combined request and input cancellation.</param>
    /// <returns>An immutable camera candidate without changing selection, history or pose.</returns>
    internal CameraNavigationState CreateSelectionFrame(NativeSceneRequest request, ScenePoseWorkspace pose,
        NativeSceneInspectionSnapshot selected, CameraNavigationState camera, CameraFrame frame,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(_request, request) || !ReferenceEquals(_selection.Domain, selected.Domain) ||
            !ReferenceEquals(_selection.SelectedTarget, selected.SelectedTarget))
        {
            throw new OperationCanceledException("The inspection source or selection changed.", cancellationToken);
        }

        if (_provider is null || selected.SelectedTarget is null || selected.SelectedNodeIndex is not { } node ||
            _provider.GetNodeIndex(selected.SelectedTarget) != node)
        {
            throw new InvalidOperationException("Framing requires a selected placement in the current source.");
        }

        _presentation?.Update(pose, frame, cancellationToken);
        return SceneSelectionFraming.Frame(pose, node, _presentation, camera, frame.AspectRatio, cancellationToken);
    }

    /// <summary>Restores an exact current-domain target without inventing geometric hit evidence.</summary>
    /// <param name="request">The current native source owner.</param>
    /// <param name="domain">The exact mapping retained by the source's map.</param>
    /// <param name="target">The selected source occurrence, or null to select nothing while preserving history.</param>
    /// <returns>False for a replaced, canceled or foreign mapping before changing selection.</returns>
    internal bool TryRestore(NativeSceneRequest request, InspectionDomain domain, InspectionTarget? target)
    {
        if (!ReferenceEquals(_request, request) || request.Token.IsCancellationRequested ||
            !ReferenceEquals(domain, _selection.Domain) ||
            (target is not null && !ReferenceEquals(target.Domain, domain)))
        {
            return false;
        }

        _selection.Select(target);
        EvidenceClick = null;
        return true;
    }

    /// <summary>Prepares the stable mapping and queries actual raster coverage without changing the displayed frame.</summary>
    /// <param name="request">Exact source already validated by the native controller.</param>
    /// <param name="pose">Borrowed active position workspace.</param>
    /// <param name="poseVersion">Local version captured with the acknowledged complete pair.</param>
    /// <param name="camera">Actual acknowledged camera.</param>
    /// <param name="position">Accepted normalized release coordinates.</param>
    /// <param name="faces">Additional world-winding restriction after material culling.</param>
    /// <param name="width">Acknowledged physical surface width, rechecked by the controller after querying.</param>
    /// <param name="height">Acknowledged physical surface height.</param>
    /// <param name="cancellationToken">Combined source and caller cancellation.</param>
    /// <returns>Privately owned scalar results, with no borrowed vertex memory.</returns>
    internal IReadOnlyList<InspectionResult> Query(NativeSceneRequest request, ScenePoseWorkspace pose,
        long poseVersion, CameraFrame camera, Vector2 position, InspectionTriangleFaces faces,
        uint width, uint height, CancellationToken cancellationToken)
    {
        EnsureProvider(request, pose, cancellationToken);
        _presentation?.Update(pose, camera, cancellationToken);
        if (pose.Version != poseVersion)
        {
            throw new OperationCanceledException("The inspection sample changed.");
        }

        var provider = _provider!;
        var location = new SceneInspectionLocation(position, width, height,
            request.Playback!.Appearance.PreferredAspectRatio);
        var candidates =
            SceneInspectionCandidates.Create(provider, pose, _presentation, camera, location, cancellationToken);
        var playback = request.Playback!;
        var pixels = playback.Inspect(candidates, location, faces, cancellationToken);
        var results = SceneRasterInspectionResults.Resolve(provider, pose, candidates, pixels, camera,
            location, _limits.MaximumResults, playback.UsesRasterInspectionDepth, playback.GetInspectionDrawOrder(),
            cancellationToken);
        if (pose.Version != poseVersion)
        {
            throw new OperationCanceledException("The inspection sample changed.");
        }

        return results;
    }

    /// <summary>Applies an already completed batch using the existing cancellation and evidence semantics.</summary>
    /// <param name="click">Exact native context independently revalidated by the controller.</param>
    /// <param name="results">Privately owned complete provider results.</param>
    /// <param name="missBehavior">Explicit empty-result selection policy.</param>
    /// <param name="cancellationToken">Final publication cancellation.</param>
    /// <returns>Whether the current batch was accepted and consumed by the portable selection controller.</returns>
    internal bool Apply(NativeSceneCameraClickEventArgs click, IReadOnlyList<InspectionResult> results,
        InspectionMissBehavior missBehavior, CancellationToken cancellationToken)
    {
        var query = _selection.BeginQuery();
        EvidenceClick = null;
        var applied = _selection.TryApply(query, results, missBehavior, cancellationToken);
        if (applied)
        {
            EvidenceClick = click;
        }

        return applied;
    }

    /// <summary>Restores one prior target without sampling, camera changes or provider work.</summary>
    /// <returns>Whether a previous target was restored.</returns>
    internal bool Back()
    {
        EvidenceClick = null;
        return _selection.Back();
    }

    /// <summary>Clears bounded history and current target while retaining the prepared source domain.</summary>
    internal void Clear()
    {
        EvidenceClick = null;
        _selection.Clear();
    }

    /// <summary>Compares observable state by exact owned references and scalar identities.</summary>
    /// <param name="previous">State before one operation or lazy invalidation.</param>
    /// <returns>Whether current state differs and requires a queued view notification.</returns>
    internal bool DiffersFrom(NativeSceneInspectionSnapshot previous)
    {
        return !ReferenceEquals(previous.Domain, _selection.Domain) ||
               !ReferenceEquals(previous.SelectedTarget, _selection.SelectedTarget) ||
               !ReferenceEquals(previous.CurrentResult, _selection.CurrentResult) ||
               previous.HistoryCount != _selection.HistoryCount;
    }
}
