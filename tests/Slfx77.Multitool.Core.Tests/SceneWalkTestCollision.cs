using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Connects the real sampled surface query to camera motion without a native window or synthetic hit response.</summary>
internal sealed class SceneWalkTestCollision : ICameraCollisionProvider
{
    private readonly SceneWalkBody _body;
    private readonly float _distance;
    private readonly ScenePoseWorkspace _pose;
    private readonly SceneSurfaceQuery _query;

    /// <summary>Borrows an already sampled scene and explicit body in the same units.</summary>
    /// <param name="pose">The unchanged real pose workspace.</param>
    /// <param name="body">Validated body geometry.</param>
    /// <param name="distance">Maximum floor/ceiling distance.</param>
    /// <param name="token">Fixture cancellation during preflight.</param>
    internal SceneWalkTestCollision(ScenePoseWorkspace pose, SceneWalkBody body, float distance,
        CancellationToken token) : this(pose, body, distance, null, token)
    {
    }

    /// <summary>Borrows an already sampled scene and explicit body, walking only the nodes a policy admits.</summary>
    /// <param name="pose">The unchanged real pose workspace.</param>
    /// <param name="body">Validated body geometry.</param>
    /// <param name="distance">Maximum floor/ceiling distance.</param>
    /// <param name="includeNode">The production query's node policy; null admits every node.</param>
    /// <param name="token">Fixture cancellation during preflight.</param>
    internal SceneWalkTestCollision(ScenePoseWorkspace pose, SceneWalkBody body, float distance,
        Func<int, bool>? includeNode, CancellationToken token)
    {
        _pose = pose;
        _body = body;
        _distance = distance;
        _query = new SceneSurfaceQuery(pose, 32, includeNode, token);
    }

    /// <summary>The fixture supplies actual floor geometry.</summary>
    public bool CanSampleGround => true;

    /// <summary>The fixture queries overhead triangles without inventing a ceiling.</summary>
    public bool CanSampleCeiling => true;

    /// <summary>The fixture uses the actual continuous sweep.</summary>
    public bool CanResolveHorizontal => true;

    /// <summary>Finds a slope-admitted floor from above the feet.</summary>
    /// <param name="eye">Current world eye.</param>
    /// <param name="worldUp">Normalized height axis.</param>
    /// <param name="cancellationToken">Per-step cancellation.</param>
    /// <returns>Signed floor height or no hit.</returns>
    public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        var origin = eye - worldUp * (_body.EyeHeight - _body.MaximumStepHeight);
        var point = _query.NearestGround(_pose, origin, worldUp, _distance, cancellationToken);
        return point is { } hit ? Vector3.Dot(hit, worldUp) : null;
    }

    /// <summary>Finds the first actual overhead surface.</summary>
    /// <param name="eye">Current world eye.</param>
    /// <param name="worldUp">Normalized height axis.</param>
    /// <param name="cancellationToken">Per-step cancellation.</param>
    /// <returns>Signed ceiling height or no hit.</returns>
    public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        var point = _query.Nearest(_pose, eye, worldUp, _distance, cancellationToken);
        return point is { } hit ? Vector3.Dot(hit, worldUp) : null;
    }

    /// <summary>Resolves current posed triangles through the production sweep.</summary>
    /// <param name="eye">Current world eye.</param>
    /// <param name="requestedDisplacement">Requested horizontal move.</param>
    /// <param name="worldUp">Normalized height axis.</param>
    /// <param name="cancellationToken">Per-step cancellation.</param>
    /// <returns>The actual allowed displacement, checked again by camera motion.</returns>
    public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken)
    {
        return _query.ResolveHorizontal(_pose, eye, requestedDisplacement, worldUp, _body, cancellationToken);
    }
}
