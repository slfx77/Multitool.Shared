using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Keeps one view's bounded source-domain selection without owning pose or native resources.</summary>
/// <remarks>The controller serializes every call and clears the source reference before retirement callbacks.
/// Provider requests borrow positions only inside Query; no workspace, ray request or callback is retained.</remarks>
internal sealed class NativeSceneInspectionState
{
    private readonly object _sourceIdentity = new();
    private readonly SceneTriangleInspectionLimits _limits;
    private readonly InspectionSelection _selection;
    private NativeSceneRequest? _request;
    private SceneTriangleInspectionProvider? _provider;
    private ScenePresentationWorkspace? _presentation;

    /// <summary>Allocates only bounded history and retains the explicit geometric provider limits.</summary>
    /// <param name="limits">Exact preparation, scan and result bounds.</param>
    /// <param name="historyCapacity">Maximum retained previous targets.</param>
    internal NativeSceneInspectionState(SceneTriangleInspectionLimits limits, int historyCapacity)
    {
        ArgumentNullException.ThrowIfNull(limits);
        _limits = limits;
        // A zero-result provider still admits an empty list; its own zero bound is never widened.
        _selection = new InspectionSelection(historyCapacity, Math.Max(1, limits.MaximumResults));
    }

    /// <summary>Gets the last applied geometric context, containing no source/native owner or pose reference.</summary>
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
        if (ReferenceEquals(_request, request)) return false;
        var changed = _selection.Domain is not null;
        _selection.Bind(null);
        EvidenceClick = null;
        _provider = null;
        _presentation = null;
        _request = request;
        return changed;
    }

    /// <summary>Expires query evidence while retaining stable target/history for the same source.</summary>
    /// <returns>Whether public geometric evidence changed.</returns>
    internal bool InvalidateEvidence()
    {
        var changed = _selection.CurrentResult is not null;
        _selection.InvalidateQueries();
        EvidenceClick = null;
        return changed;
    }

    /// <summary>Prepares the stable mapping lazily and completes a callback-free synchronous geometric read.</summary>
    /// <param name="request">Exact source already validated by the native controller.</param>
    /// <param name="pose">Borrowed active position workspace.</param>
    /// <param name="poseVersion">Local version captured with the acknowledged complete pair.</param>
    /// <param name="camera">Actual acknowledged camera.</param>
    /// <param name="position">Accepted normalized release coordinates.</param>
    /// <param name="faces">Explicit world-winding geometric policy.</param>
    /// <param name="cancellationToken">Combined source and caller cancellation.</param>
    /// <returns>Privately owned scalar results, with no borrowed vertex memory.</returns>
    internal IReadOnlyList<InspectionResult> Query(NativeSceneRequest request, ScenePoseWorkspace pose,
        long poseVersion, CameraFrame camera, Vector2 position, InspectionTriangleFaces faces,
        CancellationToken cancellationToken)
    {
        if (!ReferenceEquals(_request, request)) throw new OperationCanceledException("The inspection source changed.");
        cancellationToken.ThrowIfCancellationRequested();
        if (_provider is null)
        {
            var provider = new SceneTriangleInspectionProvider(_sourceIdentity, request.Identity, pose, _limits,
                cancellationToken);
            ScenePresentationWorkspace? presentation = null;
            if (pose.Document.Nodes.Any(static node => node.Presentation is { } effect &&
                    (effect.IsSky || effect.Billboard != SceneBillboardMode.None || effect.Flipbook is not null)))
                presentation = new ScenePresentationWorkspace(pose.Document, pose.SceneIndex, cancellationToken);
            _selection.Bind(provider.Domain);
            _provider = provider;
            _presentation = presentation;
        }
        _presentation?.Update(pose, camera, cancellationToken);
        var query = new SceneTriangleInspectionRequest(_provider.Domain, pose, poseVersion,
            camera.CreateRay(position), faces, _presentation, preferExternalHits: true);
        return _provider.Query(query, cancellationToken);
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
        if (applied) EvidenceClick = click;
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
    internal bool DiffersFrom(NativeSceneInspectionSnapshot previous) =>
        !ReferenceEquals(previous.Domain, _selection.Domain) ||
        !ReferenceEquals(previous.SelectedTarget, _selection.SelectedTarget) ||
        !ReferenceEquals(previous.CurrentResult, _selection.CurrentResult) || previous.HistoryCount != _selection.HistoryCount;
}
