using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Samples actual current scene geometry for adapters that explicitly use visual walk surfaces.</summary>
/// <remarks>The controller owns the source and sampled pose. This provider borrows them synchronously
/// on the UI thread and rejects replacement or retirement; it acquires no independent lease or clock.
/// Ground and ceiling rays reproduce AWE's visual geometry policy. Horizontal wall collision is absent.</remarks>
internal sealed class NativeSceneGeometryCollisionProvider : ICameraCollisionProvider
{
    private readonly NativeSceneController _owner;
    private readonly NativeSceneRequest _request;
    private readonly SceneSurfaceQuery _query;
    private readonly float _eyeHeight;
    private readonly float _stepHeight;
    private readonly float _maximumDistance;

    /// <summary>Retains an exact request and preflights its complete geometric surface domain.</summary>
    internal NativeSceneGeometryCollisionProvider(NativeSceneController owner, NativeSceneRequest request,
        float eyeHeight, float maximumStepHeight, float maximumRayDistance, int maximumTriangles,
        CancellationToken cancellationToken)
    {
        if (!float.IsFinite(eyeHeight) || eyeHeight <= 0) throw new ArgumentOutOfRangeException(nameof(eyeHeight));
        if (!float.IsFinite(maximumStepHeight) || maximumStepHeight < 0 || maximumStepHeight > eyeHeight)
            throw new ArgumentOutOfRangeException(nameof(maximumStepHeight));
        if (!float.IsFinite(maximumRayDistance) || maximumRayDistance <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumRayDistance));
        _owner = owner;
        _request = request;
        _eyeHeight = eyeHeight;
        _stepHeight = maximumStepHeight;
        _maximumDistance = maximumRayDistance;
        var pose = owner.GetCollisionPose(request, cancellationToken);
        if (pose.Document.Nodes.Any(static node => node.Presentation is { } effect &&
                (effect.IsSky || effect.Billboard != SceneBillboardMode.None || effect.Flipbook is not null)))
        {
            var presentation = new ScenePresentationWorkspace(pose.Document, pose.SceneIndex, cancellationToken);
            _query = new SceneSurfaceQuery(pose, maximumTriangles,
                includeNode: node => !presentation.IsSky(node) && !presentation.IsBillboard(node) &&
                    !presentation.IsFlipbook(node),
                cancellationToken: cancellationToken);
        }
        else _query = new SceneSurfaceQuery(pose, maximumTriangles, cancellationToken);
    }

    /// <summary>Actual posed triangles can supply ground heights; an individual query may have no floor.</summary>
    public bool CanSampleGround => true;
    /// <summary>Actual posed triangles can supply ceilings; an individual query may have no ceiling.</summary>
    public bool CanSampleCeiling => true;
    /// <summary>This visual ray adapter does not implement a swept player body or wall sliding.</summary>
    public bool CanResolveHorizontal => false;

    /// <summary>Samples downward from a step above the feet, then uses AWE's bounded inside-surface recovery ray.</summary>
    public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        var up = NormalizeUp(worldUp);
        var origin = eye - up * (_eyeHeight - _stepHeight);
        var hit = Cast(origin, -up, _maximumDistance, cancellationToken) ??
            Cast(eye + up * (_eyeHeight * 2), -up, _maximumDistance, cancellationToken);
        return hit is { } point ? Vector3.Dot(point, up) : null;
    }

    /// <summary>Returns the nearest surface above the eye within the explicit source query distance.</summary>
    public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        var up = NormalizeUp(worldUp);
        var hit = Cast(eye, up, _maximumDistance, cancellationToken);
        return hit is { } point ? Vector3.Dot(point, up) : null;
    }

    /// <summary>Rejects accidental wall-collision requests instead of reporting a fictitious collision result.</summary>
    public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken) => throw new NotSupportedException("This scene provider supplies ground and ceiling rays only.");

    /// <summary>Reads one complete current pose and rechecks its request after the synchronous bounded query.</summary>
    private Vector3? Cast(Vector3 origin, Vector3 direction, float distance, CancellationToken token)
    {
        var pose = _owner.GetCollisionPose(_request, token);
        var result = _query.Nearest(pose, origin, direction, distance, token);
        if (!ReferenceEquals(pose, _owner.GetCollisionPose(_request, token)))
            throw new OperationCanceledException("The walk surface pose was replaced.", token);
        return result;
    }

    /// <summary>Validates and normalizes the caller's explicit up axis without inferring game coordinates.</summary>
    private static Vector3 NormalizeUp(Vector3 up)
    {
        var length = up.Length();
        if (!float.IsFinite(length) || length <= 0) throw new ArgumentOutOfRangeException(nameof(up));
        return up / length;
    }
}
