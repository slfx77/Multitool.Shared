using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Samples actual current scene geometry for adapters that explicitly use visual walk surfaces.</summary>
/// <remarks>
///     The controller owns the source and sampled pose. This provider borrows them synchronously
///     on the UI thread and rejects replacement or retirement; it acquires no independent lease or clock.
///     The legacy profile retains visual ground/ceiling rays. An explicitly supplied body adds
///     continuous wall sliding and slope-filtered floors using the same complete sampled geometry.
///     An optional caller node policy leaves further nodes out of every query (a world view leaves out the terrain its
///     document's ground source walks instead); without one every node the presentation admits is collision.
///     Nodes the prepared input's shared layer state hides are left out too: the surface query is rebuilt before the
///     first query after a layer change, on the same UI thread that makes the change.
/// </remarks>
internal sealed class NativeSceneGeometryCollisionProvider : ICameraCollisionProvider
{
    private readonly Func<int, bool>? _admitted;
    private readonly SceneWalkBody? _body;
    private readonly float _eyeHeight;
    private readonly SceneLayerVisibility? _layers;
    private readonly float _maximumDistance;
    private readonly int _maximumTriangles;
    private readonly NativeSceneController _owner;
    private readonly NativeSceneRequest _request;
    private readonly float _stepHeight;
    private int _layersVersion;
    private SceneSurfaceQuery _query;

    /// <summary>Retains an exact request and preflights its complete geometric surface domain.</summary>
    /// <remarks>
    ///     <paramref name="includeNode" /> sees node indices of the presented document and is evaluated once per drawn
    ///     primitive instance, after the presentation's own exclusions; null admits every node those exclusions admit.
    /// </remarks>
    internal NativeSceneGeometryCollisionProvider(NativeSceneController owner, NativeSceneRequest request,
        float eyeHeight, float maximumStepHeight, float maximumRayDistance, int maximumTriangles,
        SceneWalkBody? body, Func<int, bool>? includeNode, CancellationToken cancellationToken)
    {
        if (!float.IsFinite(eyeHeight) || eyeHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(eyeHeight));
        }

        if (!float.IsFinite(maximumStepHeight) || maximumStepHeight < 0 || maximumStepHeight > eyeHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumStepHeight));
        }

        if (!float.IsFinite(maximumRayDistance) || maximumRayDistance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumRayDistance));
        }

        _owner = owner;
        _request = request;
        _eyeHeight = eyeHeight;
        _stepHeight = maximumStepHeight;
        _maximumDistance = maximumRayDistance;
        _body = body;
        _maximumTriangles = maximumTriangles;
        var pose = owner.GetCollisionPose(request, cancellationToken);
        _layers = pose.Document.LayerSets.Count == 0 ? null : request.Prepared?.Layers;
        if (ScenePresentationWorkspace.HasEffects(pose.Document))
        {
            var presentation = ScenePresentationWorkspace.CreateForPose(pose, _layers, cancellationToken);
            _admitted = node => !presentation.IsSky(node) && !presentation.IsBillboard(node) &&
                                !presentation.IsFlipbook(node) && !presentation.IsCameraAffectedSkin(node) &&
                                (includeNode is null || includeNode(node));
        }
        else
        {
            _admitted = includeNode;
        }

        _query = CreateQuery(pose, cancellationToken);
    }

    /// <summary>Actual posed triangles can supply ground heights; an individual query may have no floor.</summary>
    public bool CanSampleGround => true;

    /// <summary>Actual posed triangles can supply ceilings; an individual query may have no ceiling.</summary>
    public bool CanSampleCeiling => true;

    /// <summary>Whether the adapter explicitly supplied a body for continuous visual-geometry wall sliding.</summary>
    public bool CanResolveHorizontal => _body is not null;

    /// <summary>Samples downward from a step above the feet, then uses AWE's bounded inside-surface recovery ray.</summary>
    public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        var up = NormalizeUp(worldUp);
        var origin = eye - up * (_eyeHeight - _stepHeight);
        Vector3? floorUp = _body is null ? null : up;
        var hit = Cast(origin, -up, _maximumDistance, floorUp, cancellationToken) ??
                  Cast(eye + up * (_eyeHeight * 2), -up, _maximumDistance, floorUp, cancellationToken);
        return hit is { } point ? Vector3.Dot(point, up) : null;
    }

    /// <summary>Returns the nearest surface above the eye within the explicit source query distance.</summary>
    public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        var up = NormalizeUp(worldUp);
        var hit = Cast(eye, up, _maximumDistance, null, cancellationToken);
        return hit is { } point ? Vector3.Dot(point, up) : null;
    }

    /// <summary>Resolves the explicit body against current posed walls, rejecting obsolete sources before and after the query.</summary>
    /// <param name="eye">Current world-space camera eye.</param>
    /// <param name="requestedDisplacement">Requested ground-plane motion in document units.</param>
    /// <param name="worldUp">Explicit world height axis.</param>
    /// <param name="cancellationToken">Cancellation during the bounded geometric sweep.</param>
    /// <returns>Allowed horizontal motion, including a supported wall slide.</returns>
    /// <exception cref="NotSupportedException">No body was supplied for this provider.</exception>
    /// <exception cref="OperationCanceledException">The source was replaced or the query was canceled.</exception>
    public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken)
    {
        if (_body is null)
        {
            throw new NotSupportedException("This scene provider supplies ground and ceiling rays only.");
        }

        var pose = _owner.GetCollisionPose(_request, cancellationToken);
        var result = CurrentQuery(pose, cancellationToken)
            .ResolveHorizontal(pose, eye, requestedDisplacement, worldUp, _body, cancellationToken);
        if (!ReferenceEquals(pose, _owner.GetCollisionPose(_request, cancellationToken)))
        {
            throw new OperationCanceledException("The walk surface pose was replaced.", cancellationToken);
        }

        return result;
    }

    /// <summary>Reads one complete current pose and rechecks its request after the synchronous bounded query.</summary>
    private Vector3? Cast(Vector3 origin, Vector3 direction, float distance, Vector3? groundUp, CancellationToken token)
    {
        var pose = _owner.GetCollisionPose(_request, token);
        var query = CurrentQuery(pose, token);
        var result = groundUp is { } up
            ? query.NearestGround(pose, origin, up, distance, token)
            : query.Nearest(pose, origin, direction, distance, token);
        if (!ReferenceEquals(pose, _owner.GetCollisionPose(_request, token)))
        {
            throw new OperationCanceledException("The walk surface pose was replaced.", token);
        }

        return result;
    }

    /// <summary>Returns the surface query, rebuilt first when the shared layer state changed since it was built.</summary>
    /// <param name="pose">The current complete collision pose.</param>
    /// <param name="token">Cancellation during a rebuild's bounded preflight.</param>
    /// <returns>A query whose node decisions match the current layer state.</returns>
    private SceneSurfaceQuery CurrentQuery(ScenePoseWorkspace pose, CancellationToken token)
    {
        if (_layers is not null && _layers.Version != _layersVersion)
        {
            _query = CreateQuery(pose, token);
        }

        return _query;
    }

    /// <summary>Builds the surface query from the fixed node policy and the current layer state.</summary>
    /// <param name="pose">A complete pose of the provider's source.</param>
    /// <param name="token">Cancellation during the bounded preflight.</param>
    /// <returns>A query whose node decisions are fixed at construction, as SceneSurfaceQuery requires.</returns>
    private SceneSurfaceQuery CreateQuery(ScenePoseWorkspace pose, CancellationToken token)
    {
        if (_layers is not { } layers)
        {
            return new SceneSurfaceQuery(pose, _maximumTriangles, _admitted, token);
        }

        var admitted = _admitted;
        var version = layers.Version;
        var query = new SceneSurfaceQuery(pose, _maximumTriangles,
            node => layers.IsNodeShown(node) && (admitted is null || admitted(node)), token);
        _layersVersion = version;
        return query;
    }

    /// <summary>Validates and normalizes the caller's explicit up axis without inferring game coordinates.</summary>
    private static Vector3 NormalizeUp(Vector3 up)
    {
        var length = up.Length();
        if (!float.IsFinite(length) || length <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(up));
        }

        return up / length;
    }
}
