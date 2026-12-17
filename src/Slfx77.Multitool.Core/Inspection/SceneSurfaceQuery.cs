using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Queries geometric surfaces and continuous horizontal walk motion in an exact, already sampled scene.</summary>
/// <remarks>
///     Queries borrow the caller's pose synchronously; serialize them with sampling and retirement.
///     Per-placement bounds are cached for one exact workspace/version. A changed pose rebuilds them from
///     indexed positions, without retaining another vertex copy. Queries ignore materials and are suitable
///     only for adapters that explicitly use visual geometry as collision. Walk dimensions and world up remain
///     caller-defined.
/// </remarks>
public sealed class SceneSurfaceQuery
{
    private readonly ModelDocument _document;
    private readonly bool[] _included;
    private readonly ScenePoseInstance[] _instances;
    private readonly Vector3[] _maximum;
    private readonly Vector3[] _minimum;
    private readonly int _scene;
    private ScenePoseWorkspace? _cachedPose;
    private long _cachedVersion;

    /// <summary>Preflights the complete selected triangle domain before allocating bounds.</summary>
    /// <param name="layout">Validated selected scene layout; a published pose is not yet required.</param>
    /// <param name="maximumTriangles">Positive scan limit; excess geometry is rejected rather than truncated.</param>
    /// <param name="cancellationToken">Cancellation observed during preflight and copying.</param>
    /// <exception cref="InvalidOperationException">The selected scene exceeds its triangle budget.</exception>
    public SceneSurfaceQuery(ScenePoseWorkspace layout, int maximumTriangles,
        CancellationToken cancellationToken = default) : this(layout, maximumTriangles, null, cancellationToken)
    {
    }

    /// <summary>Preflights collision geometry and snapshots one admission decision per original source instance.</summary>
    /// <param name="layout">Validated selected scene layout; a published pose is not yet required.</param>
    /// <param name="maximumTriangles">Positive scan limit applied to the unchanged original triangle domain.</param>
    /// <param name="includeNode">
    ///     Optional source-node policy evaluated once per instance; null includes every instance.
    ///     Decisions remain fixed independently of subsequent callback state. Callback failures propagate.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked throughout preflight, copying and policy evaluation.</param>
    /// <exception cref="InvalidOperationException">The original selected domain exceeds its triangle budget.</exception>
    public SceneSurfaceQuery(ScenePoseWorkspace layout, int maximumTriangles, Func<int, bool>? includeNode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumTriangles);
        cancellationToken.ThrowIfCancellationRequested();
        _document = layout.Document;
        _scene = layout.SceneIndex;
        long triangles = 0;
        foreach (var instance in layout.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            triangles += _document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices.Count / 3;
            if (triangles > maximumTriangles)
            {
                throw new InvalidOperationException("The selected collision geometry exceeds its triangle budget.");
            }
        }

        _instances = layout.Instances.ToArray();
        _included = new bool[_instances.Length];
        for (var index = 0; index < _instances.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _included[index] = includeNode?.Invoke(_instances[index].NodeIndex) ?? true;
        }

        _minimum = new Vector3[_instances.Length];
        _maximum = new Vector3[_instances.Length];
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Returns the nearest double-sided triangle hit, or null when the closed ray segment misses.</summary>
    /// <param name="pose">Current complete pose for the exact original scene and instance domain.</param>
    /// <param name="origin">Finite world-space ray origin.</param>
    /// <param name="direction">Finite nonzero direction, normalized before measuring distances.</param>
    /// <param name="maximumDistance">Positive finite length in document units.</param>
    /// <param name="cancellationToken">Cancellation observed during bounds updates and triangle traversal.</param>
    /// <returns>An owned hit point; no borrowed geometry escapes.</returns>
    /// <exception cref="ArgumentException">The pose domain or ray is invalid.</exception>
    /// <exception cref="InvalidOperationException">The pose is unpublished or changes during the query.</exception>
    /// <remarks>
    ///     Bounds construction costs O(indexed vertices); a query costs O(instances + candidate
    ///     triangles), with O(instances) retained bounds and constant per-query scratch space.
    /// </remarks>
    public Vector3? Nearest(ScenePoseWorkspace pose, Vector3 origin, Vector3 direction,
        float maximumDistance, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        RequireFinite(origin);
        RequireFinite(direction);
        if (!float.IsFinite(maximumDistance) || maximumDistance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDistance));
        }

        var length = Math.Sqrt((double)direction.X * direction.X +
                               (double)direction.Y * direction.Y + (double)direction.Z * direction.Z);
        if (length == 0)
        {
            throw new ArgumentException("The surface ray requires a direction.", nameof(direction));
        }

        direction = new Vector3((float)(direction.X / length), (float)(direction.Y / length),
            (float)(direction.Z / length));
        return NearestCore(pose, origin, direction, maximumDistance, null, cancellationToken);
    }

    /// <summary>Finds the nearest downward face that can support walking, excluding walls steeper than sixty degrees.</summary>
    /// <param name="pose">Current complete pose in the exact original scene domain.</param>
    /// <param name="origin">Finite world-space start of the downward ground probe.</param>
    /// <param name="worldUp">Finite nonzero vertical direction, normalized before the query.</param>
    /// <param name="maximumDistance">Positive finite downward length in document units.</param>
    /// <param name="cancellationToken">Cancellation observed during bounds preparation and triangle scans.</param>
    /// <returns>
    ///     The nearest eligible double-sided face, or null; the forty-five to sixty degree wall/ground overlap is
    ///     intentional.
    /// </returns>
    /// <exception cref="ArgumentException">A coordinate, direction or pose domain is invalid.</exception>
    /// <exception cref="InvalidOperationException">The pose is unpublished or changes during the query.</exception>
    public Vector3? NearestGround(ScenePoseWorkspace pose, Vector3 origin, Vector3 worldUp,
        float maximumDistance, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        RequireFinite(origin);
        RequireFinite(worldUp);
        if (!float.IsFinite(maximumDistance) || maximumDistance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDistance));
        }

        var up = SceneWalkVector.From(worldUp).Normalized();
        var direction = new Vector3((float)-up.X, (float)-up.Y, (float)-up.Z);
        return NearestCore(pose, origin, direction, maximumDistance, up, cancellationToken);
    }

    /// <summary>Traverses the existing exact bounds/triangle domain with an optional ground-slope filter.</summary>
    private Vector3? NearestCore(ScenePoseWorkspace pose, Vector3 origin, Vector3 direction, float maximumDistance,
        SceneWalkVector? groundUp, CancellationToken cancellationToken)
    {
        RequirePose(pose, cancellationToken);
        var version = pose.Version;
        UpdateBounds(pose, version, cancellationToken);
        var ray = new CameraRay(origin, direction, 0, maximumDistance);
        var nearest = (double)maximumDistance;
        Vector3? result = null;
        for (var instanceIndex = 0; instanceIndex < _instances.Length; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_included[instanceIndex])
            {
                continue;
            }

            if (!IntersectsBounds(origin, direction, nearest, _minimum[instanceIndex], _maximum[instanceIndex]))
            {
                continue;
            }

            var instance = _instances[instanceIndex];
            var indices = _document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices;
            var positions = pose.GetWorldPositions(instanceIndex).Span;
            for (var offset = 0; offset < indices.Count; offset += 3)
            {
                if (((offset / 3) & 255) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (groundUp is { } up && !SceneWalkGeometry.IsGround(SceneWalkVector.From(positions[indices[offset]]),
                        SceneWalkVector.From(positions[indices[offset + 1]]),
                        SceneWalkVector.From(positions[indices[offset + 2]]), up))
                {
                    continue;
                }

                if (!SceneTriangleIntersection.TryIntersect(ray, positions[indices[offset]],
                        positions[indices[offset + 1]], positions[indices[offset + 2]],
                        InspectionTriangleFaces.Both, out var distance, out var point) ||
                    distance > nearest || (result.HasValue && distance == nearest))
                {
                    continue;
                }

                nearest = distance;
                result = point;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (pose.Version != version)
        {
            throw new InvalidOperationException("The collision pose changed during its query.");
        }

        return result;
    }

    /// <summary>
    ///     Sweeps an explicit walk body through horizontal movement, stopping at the first wall and sliding up to four
    ///     times.
    /// </summary>
    /// <param name="pose">Current complete pose for the exact original scene and instance domain.</param>
    /// <param name="eye">Finite world-space eye position before the move.</param>
    /// <param name="displacement">Finite requested movement; its world-up component is excluded.</param>
    /// <param name="worldUp">Finite nonzero vertical direction, normalized independently of document scale.</param>
    /// <param name="body">Explicit document-unit body dimensions and contact retreat.</param>
    /// <param name="cancellationToken">Cancellation checked throughout bounds preparation and every bounded scan.</param>
    /// <returns>
    ///     A finite horizontal displacement no longer than the requested move. An initial overlap permits only outward or
    ///     tangent motion.
    /// </returns>
    /// <exception cref="ArgumentNullException">The pose or body is null.</exception>
    /// <exception cref="ArgumentException">A coordinate, direction or exact pose domain is invalid.</exception>
    /// <exception cref="InvalidOperationException">The pose is unpublished or changes during the query.</exception>
    /// <remarks>
    ///     Shallow faces remain ground-owned. Steep triangles are clipped to the body's height before projection;
    ///     swept edge and endpoint tests prevent tunneling without distance-dependent substeps. A query costs at most four
    ///     instance/triangle scans with constant scratch storage, plus the existing per-pose bounds refresh.
    /// </remarks>
    public Vector3 ResolveHorizontal(ScenePoseWorkspace pose, Vector3 eye, Vector3 displacement, Vector3 worldUp,
        SceneWalkBody body, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(body);
        RequireFinite(eye);
        RequireFinite(displacement);
        RequireFinite(worldUp);
        var frame = new SceneWalkFrame(eye, worldUp);
        RequirePose(pose, cancellationToken);
        var version = pose.Version;
        UpdateBounds(pose, version, cancellationToken);
        var projected = frame.ProjectDirection(SceneWalkVector.From(displacement));
        var requested = new SceneWalkVector(projected.X, projected.Y, 0);
        var remaining = requested;
        var position = default(SceneWalkVector);
        for (var iteration = 0; iteration < 4 && remaining.LengthSquared > 0; iteration++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!FindWalkContact(pose, frame, position, remaining, body, out var time, out var normal,
                    cancellationToken))
            {
                position += remaining;
                break;
            }

            var length = Math.Sqrt(remaining.LengthSquared);
            position += remaining * Math.Max(0, time - body.ContactOffset / length);
            remaining *= Math.Max(0, 1 - time);
            var entering = SceneWalkVector.Dot(remaining, normal);
            if (entering < 0)
            {
                remaining -= normal * entering;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (pose.Version != version)
        {
            throw new InvalidOperationException("The collision pose changed during its query.");
        }

        return WalkResult(frame, position, SceneWalkVector.From(displacement).LengthSquared);
    }

    /// <summary>Finds the first clipped wall contact using the existing bounds cache and fixed per-instance inclusion policy.</summary>
    private bool FindWalkContact(ScenePoseWorkspace pose, SceneWalkFrame frame, SceneWalkVector start,
        SceneWalkVector move,
        SceneWalkBody body, out double time, out SceneWalkVector normal, CancellationToken token)
    {
        time = double.PositiveInfinity;
        normal = default;
        var minimumHeight = (double)body.MaximumStepHeight - body.EyeHeight;
        var maximumHeight = (double)body.HeadClearance;
        var worldStart = frame.Eye + frame.ToWorld(start);
        var worldEnd = worldStart + frame.ToWorld(move);
        var lower = frame.Up * minimumHeight;
        var upper = frame.Up * maximumHeight;
        var minimum = new SceneWalkVector(Math.Min(worldStart.X, worldEnd.X) + Math.Min(lower.X, upper.X) - body.Radius,
            Math.Min(worldStart.Y, worldEnd.Y) + Math.Min(lower.Y, upper.Y) - body.Radius,
            Math.Min(worldStart.Z, worldEnd.Z) + Math.Min(lower.Z, upper.Z) - body.Radius);
        var maximum = new SceneWalkVector(Math.Max(worldStart.X, worldEnd.X) + Math.Max(lower.X, upper.X) + body.Radius,
            Math.Max(worldStart.Y, worldEnd.Y) + Math.Max(lower.Y, upper.Y) + body.Radius,
            Math.Max(worldStart.Z, worldEnd.Z) + Math.Max(lower.Z, upper.Z) + body.Radius);
        for (var index = 0; index < _instances.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!_included[index] || !OverlapsWalkBounds(minimum, maximum, _minimum[index], _maximum[index]))
            {
                continue;
            }

            var instance = _instances[index];
            var indices = _document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices;
            var positions = pose.GetWorldPositions(index).Span;
            for (var offset = 0; offset < indices.Count; offset += 3)
            {
                if (((offset / 3) & 255) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                if (!SceneWalkGeometry.TryTriangle(frame.Project(positions[indices[offset]]),
                        frame.Project(positions[indices[offset + 1]]),
                        frame.Project(positions[indices[offset + 2]]), minimumHeight, maximumHeight, start, move,
                        body.Radius,
                        out var candidate, out var candidateNormal) || candidate >= time)
                {
                    continue;
                }

                time = candidate;
                normal = candidateNormal;
            }
        }

        return double.IsFinite(time);
    }

    /// <summary>Tests a conservative swept body box against one cached indexed-placement box without reducing precision.</summary>
    private static bool OverlapsWalkBounds(SceneWalkVector min, SceneWalkVector max, Vector3 sourceMin,
        Vector3 sourceMax)
    {
        return sourceMin.X <= sourceMax.X && sourceMin.Y <= sourceMax.Y && sourceMin.Z <= sourceMax.Z &&
               sourceMax.X >= min.X && sourceMin.X <= max.X && sourceMax.Y >= min.Y && sourceMin.Y <= max.Y &&
               sourceMax.Z >= min.Z && sourceMin.Z <= max.Z;
    }

    /// <summary>
    ///     Converts the bounded horizontal result to Float32 while preventing rounding from increasing the movement
    ///     budget.
    /// </summary>
    private static Vector3 WalkResult(SceneWalkFrame frame, SceneWalkVector position, double requestedSquared)
    {
        var world = frame.ToWorld(position);
        var largest = Math.Max(Math.Abs(world.X), Math.Max(Math.Abs(world.Y), Math.Abs(world.Z)));
        if (largest > float.MaxValue)
        {
            world *= float.MaxValue / largest;
        }

        var result = new Vector3((float)world.X, (float)world.Y, (float)world.Z);
        var squared = SceneWalkVector.From(result).LengthSquared;
        if (squared > requestedSquared)
        {
            var scale = Math.Sqrt(requestedSquared / squared) * (1 - 4 * 1.1920928955078125e-7);
            result = new Vector3((float)(result.X * scale), (float)(result.Y * scale), (float)(result.Z * scale));
        }

        return result;
    }

    /// <summary>Rejects foreign, unpublished or structurally different pose workspaces.</summary>
    private void RequirePose(ScenePoseWorkspace pose, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(pose.Document, _document) || pose.SceneIndex != _scene ||
            pose.Instances.Count != _instances.Length)
        {
            throw new ArgumentException("The collision pose belongs to another scene.", nameof(pose));
        }

        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Collision requires a complete scene pose.");
        }

        for (var index = 0; index < _instances.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (pose.Instances[index] != _instances[index])
            {
                throw new ArgumentException("The collision pose has different placements.", nameof(pose));
            }
        }
    }

    /// <summary>Rebuilds broad-phase bounds only after the exact published pose changes.</summary>
    private void UpdateBounds(ScenePoseWorkspace pose, long version, CancellationToken token)
    {
        if (ReferenceEquals(pose, _cachedPose) && version == _cachedVersion)
        {
            return;
        }

        _cachedPose = null;
        for (var index = 0; index < _instances.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var instance = _instances[index];
            if (!_included[index])
            {
                continue;
            }

            var positions = pose.GetWorldPositions(index).Span;
            var indices = _document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices;
            var min = new Vector3(float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity);
            for (var offset = 0; offset < indices.Count; offset++)
            {
                if ((offset & 255) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var point = positions[indices[offset]];
                RequireFinite(point);
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }

            _minimum[index] = min;
            _maximum[index] = max;
        }

        token.ThrowIfCancellationRequested();
        if (pose.Version != version)
        {
            throw new InvalidOperationException("The collision pose changed during bounds preparation.");
        }

        _cachedVersion = version;
        _cachedPose = pose;
    }

    /// <summary>Tests the finite ray segment against a closed world-space box using binary64 slabs.</summary>
    private static bool IntersectsBounds(Vector3 origin, Vector3 direction, double far, Vector3 min, Vector3 max)
    {
        if (min.X > max.X || min.Y > max.Y || min.Z > max.Z)
        {
            return false;
        }

        double near = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var o = (double)origin[axis];
            var d = (double)direction[axis];
            if (d == 0)
            {
                if (o < min[axis] || o > max[axis])
                {
                    return false;
                }

                continue;
            }

            var a = (min[axis] - o) / d;
            var b = (max[axis] - o) / d;
            near = Math.Max(near, Math.Min(a, b));
            far = Math.Min(far, Math.Max(a, b));
            if (near > far)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Rejects undefined inputs instead of inventing collision coordinates.</summary>
    private static void RequireFinite(Vector3 value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentException("Surface coordinates must be finite.", nameof(value));
        }
    }
}
