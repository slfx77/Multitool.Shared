using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>An immutable geometry plan of one complete evaluated scene, sharing its exact 3D node-placement identities.</summary>
/// <remarks>
///     Footprints do not reproduce textures, alpha, lighting, sidedness, collision or 3D occlusion.
///     Sky is excluded. Optional presentation snapshots corrected billboards and active flipbook members at
///     its exact camera/time revision. Callers serialize creation with pose/presentation updates and source
///     retirement; version checks are not lifetime locks. Creation costs O(nodes + instances + triangles),
///     with bounded O(nodes + triangles) copied storage and no retained workspace or borrowed position array.
/// </remarks>
public sealed class ScenePlanMapPresentation : IInspectionProvider<MapInspectionContext>
{
    /// <summary>Invariant identity of the untextured geometry layer.</summary>
    public const string GeometryLayerId = "scene.geometry-plan";

    /// <summary>Maximum complete result batch, matching the shared map selection controller.</summary>
    public const int MaximumResults = 64;

    private readonly MapRectangle?[] _bounds;
    private readonly int[] _degenerateCounts;

    private readonly SceneTriangleInspectionProvider _mapping;
    private readonly ScenePlanMapTriangle[] _triangles;

    /// <summary>Retains only exclusively owned projected evidence and the immutable source identity mapping.</summary>
    private ScenePlanMapPresentation(SceneTriangleInspectionProvider mapping, MapDocument document,
        ScenePlanMapTriangle[] triangles, MapRectangle?[] bounds, int[] degenerateCounts,
        long poseVersion, long? presentationVersion)
    {
        _mapping = mapping;
        Document = document;
        _triangles = triangles;
        _bounds = bounds;
        _degenerateCounts = degenerateCounts;
        PoseVersion = poseVersion;
        PresentationVersion = presentationVersion;
    }

    /// <summary>Gets copied vector footprints in the supplied explicit world/cell coordinate frame.</summary>
    public MapDocument Document { get; }

    /// <summary>Gets this immutable provider through the common map inspection interface.</summary>
    public IInspectionProvider<MapInspectionContext> Provider => this;

    /// <summary>Gets the successfully sampled pose version copied at creation.</summary>
    public long PoseVersion { get; }

    /// <summary>Gets the copied presentation version, or null when no camera-dependent presentation was needed.</summary>
    public long? PresentationVersion { get; }

    /// <summary>Gets the original 3D provider domain without assigning replacement occurrence identities.</summary>
    public InspectionDomain Domain => _mapping.Domain;

    /// <summary>Finds one highest-depth footprint per placement, ordered by depth then original occurrence.</summary>
    /// <param name="context">Copied map point, bounds-marker tolerance and visible layer identities.</param>
    /// <param name="cancellationToken">Checked per triangle and around result sorting.</param>
    /// <returns>Owned map-marker evidence, or explicitly labeled bounds evidence for collapsed projections.</returns>
    /// <exception cref="InvalidOperationException">More than 64 targets overlap; results are never truncated.</exception>
    /// <exception cref="OperationCanceledException">The complete query was canceled.</exception>
    /// <remarks>
    ///     Positive depth is cross(vertical, horizontal), e.g. +Y for an X/Z plan. Ranking does not
    ///     claim texture-aware visibility or 3D occlusion. Queries cost O(triangles + hits log hits), with
    ///     at most 64 result entries. Descriptions identify every node containing degenerate footprints.
    /// </remarks>
    public IReadOnlyList<InspectionResult> Query(MapInspectionContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        if (!context.VisibleLayers.Contains(GeometryLayerId))
        {
            return Array.Empty<InspectionResult>();
        }

        var hits = new List<(InspectionResult Result, double Depth)>(MaximumResults);
        var index = 0;
        while (index < _triangles.Length)
        {
            var occurrence = _triangles[index].OccurrenceIndex;
            ScenePlanMapTriangle? best = null;
            var bestDepth = double.NegativeInfinity;
            Vector3? bestPosition = null;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                var triangle = _triangles[index++];
                if (triangle.TryHit(context, out var depth, out var position) && depth > bestDepth)
                {
                    best = triangle;
                    bestDepth = depth;
                    bestPosition = position;
                }
            } while (index < _triangles.Length && _triangles[index].OccurrenceIndex == occurrence);

            if (best is null)
            {
                continue;
            }

            if (hits.Count == MaximumResults)
            {
                throw new InvalidOperationException(
                    "Scene plan inspection result budget exceeded; results are not truncated.");
            }

            var kind = best.IsBoundsFallback ? InspectionHitKind.Bounds : InspectionHitKind.MapMarker;
            hits.Add((new InspectionResult(new InspectionTarget(Domain, occurrence), kind, position: bestPosition,
                primitiveIndex: best.PrimitiveIndex, triangleIndex: best.TriangleIndex), bestDepth));
        }

        cancellationToken.ThrowIfCancellationRequested();
        hits.Sort(CompareHits);
        cancellationToken.ThrowIfCancellationRequested();
        return Array.AsReadOnly(hits.Select(hit => hit.Result).ToArray());
    }

    /// <summary>
    ///     Copies a complete pose into an untextured plan, excluding sky and rejecting other presentation-dependent
    ///     geometry.
    /// </summary>
    /// <param name="mapping">Original exact node-placement mapping used by the 3D viewer.</param>
    /// <param name="pose">Borrowed complete pose from the mapping's immutable source and scene.</param>
    /// <param name="coordinates">Explicit plane; positive depth follows cross(vertical axis, horizontal axis).</param>
    /// <param name="cancellationToken">Checked during admission, geometry copying and before publication.</param>
    /// <returns>A complete immutable plan; no partial or truncated document is returned.</returns>
    /// <exception cref="ArgumentException">The pose or coordinate frame does not match the required domain.</exception>
    /// <exception cref="InvalidOperationException">The pose is unpublished/stale or a map storage budget is exceeded.</exception>
    /// <exception cref="NotSupportedException">Camera-dependent geometry needs presentation, or no eligible geometry exists.</exception>
    /// <exception cref="ArithmeticException">A projected coordinate is not representable.</exception>
    /// <exception cref="OperationCanceledException">Creation was canceled.</exception>
    public static ScenePlanMapPresentation Create(SceneTriangleInspectionProvider mapping, ScenePoseWorkspace pose,
        MapCoordinateSpace coordinates, CancellationToken cancellationToken = default)
    {
        return CreateCore(mapping, pose, coordinates, null, cancellationToken);
    }

    /// <summary>Copies the current camera-corrected pose, excluding sky and inactive flipbook subtrees.</summary>
    /// <param name="mapping">Original exact 3D node-placement mapping.</param>
    /// <param name="pose">Borrowed complete source pose, serialized against updates and retirement.</param>
    /// <param name="coordinates">Explicit world/cell plane, axes and units.</param>
    /// <param name="presentation">Current publication for this exact pose, including its actual camera correction.</param>
    /// <param name="cancellationToken">Cancellation checked throughout admission and copying.</param>
    /// <returns>An immutable snapshot independent of subsequent pose or camera changes.</returns>
    /// <exception cref="ArgumentException">The pose, presentation or coordinate frame does not match.</exception>
    /// <exception cref="InvalidOperationException">A publication is absent/stale or a map budget is exceeded.</exception>
    /// <exception cref="NotSupportedException">No visible non-sky indexed geometry exists.</exception>
    /// <exception cref="ArithmeticException">Projection cannot represent evaluated geometry.</exception>
    /// <exception cref="OperationCanceledException">Creation was canceled.</exception>
    public static ScenePlanMapPresentation Create(SceneTriangleInspectionProvider mapping, ScenePoseWorkspace pose,
        MapCoordinateSpace coordinates, ScenePresentationWorkspace presentation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        return CreateCore(mapping, pose, coordinates, presentation, cancellationToken);
    }

    /// <summary>
    ///     Describes the original node and copied footprint without retaining application records or per-node property
    ///     copies.
    /// </summary>
    /// <param name="target">An exact target from the shared 2D/3D occurrence domain.</param>
    /// <returns>Bounded properties and the copied node extent; excluded sky/inactive nodes have no extent.</returns>
    /// <exception cref="ArgumentException">The target belongs to a different exact source/provider domain.</exception>
    public MapInspectionDetails Describe(InspectionTarget target)
    {
        return Describe(target, SharedStrings.Create());
    }

    /// <summary>Resolves current display captions without recreating geometry or changing the shared inspection domain.</summary>
    /// <param name="target">Exact selectable occurrence from the 2D/3D mapping.</param>
    /// <param name="strings">Current shared catalog, including pseudo-localization when requested.</param>
    /// <returns>Current localized display properties with invariant source indices and copied bounds.</returns>
    /// <exception cref="ArgumentException">The target belongs to another exact source domain.</exception>
    public MapInspectionDetails Describe(InspectionTarget target, IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        var nodeIndex = _mapping.GetNodeIndex(target);
        var node = _mapping.Document.Nodes[nodeIndex];
        var title = string.IsNullOrWhiteSpace(node.Name)
            ? strings.Format("SceneMap.NodeName", nodeIndex.ToString(CultureInfo.InvariantCulture))
            : node.Name;
        var degenerate = _degenerateCounts[target.OccurrenceIndex];
        var geometry = strings.GetString("SceneMap.ProjectedGeometry");
        if (_bounds[target.OccurrenceIndex] is null)
        {
            geometry = strings.GetString("SceneMap.ExcludedGeometry");
        }
        else if (degenerate > 0)
        {
            geometry = strings.Format("SceneMap.BoundsGeometry", degenerate);
        }

        return new MapInspectionDetails(title,
        [
            new KeyValuePair<string, string>(strings.GetString("SceneMap.Node"),
                nodeIndex.ToString(CultureInfo.InvariantCulture)),
            new KeyValuePair<string, string>(strings.GetString("SceneMap.Mesh"),
                node.MeshIndex?.ToString(CultureInfo.InvariantCulture) ?? strings.GetString("SceneMap.None")),
            new KeyValuePair<string, string>(strings.GetString("SceneMap.PoseVersion"),
                PoseVersion.ToString(CultureInfo.InvariantCulture)),
            new KeyValuePair<string, string>(strings.GetString("SceneMap.Geometry"), geometry)
        ], _bounds[target.OccurrenceIndex]);
    }

    /// <summary>Preflights all geometry counts before making bounded, complete copies of projected triangles.</summary>
    private static ScenePlanMapPresentation CreateCore(SceneTriangleInspectionProvider mapping, ScenePoseWorkspace pose,
        MapCoordinateSpace coordinates, ScenePresentationWorkspace? presentation, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(coordinates);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(mapping.Document, pose.Document) || mapping.SceneIndex != pose.SceneIndex)
        {
            throw new ArgumentException("Scene plan pose does not belong to the inspection mapping.", nameof(pose));
        }

        if (!coordinates.HasWorldMapping)
        {
            throw new ArgumentException("A scene plan requires an explicit world plane.", nameof(coordinates));
        }

        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Scene plan requires a complete published pose.");
        }

        if (pose.Document.Nodes.Count > MapLimits.MaximumShapes || pose.Instances.Count > MapLimits.MaximumShapes ||
            mapping.NodeIndices.Count > MapLimits.MaximumShapes)
        {
            throw new InvalidOperationException("Scene plan node or instance storage budget exceeded.");
        }

        var poseVersion = pose.Version;
        var presentationVersion = presentation?.Version;
        RequirePublication(pose, poseVersion, presentation, presentationVersion);
        var included = IncludedNodes(pose, presentation, token);
        var triangleCount = CountTriangles(pose, included, token);
        if (triangleCount == 0)
        {
            throw new NotSupportedException("Scene has no visible non-sky indexed geometry for a plan map.");
        }

        var triangles = new ScenePlanMapTriangle[triangleCount];
        var shapes = new MapShape[triangleCount];
        var bounds = new MapRectangle?[mapping.NodeIndices.Count];
        var degenerateCounts = new int[mapping.NodeIndices.Count];
        var allBounds = new ScenePlanMapBounds();
        var normal = PlaneNormal(coordinates);
        var instanceIndex = 0;
        var triangleCursor = 0;
        for (var occurrence = 0; occurrence < mapping.NodeIndices.Count; occurrence++)
        {
            token.ThrowIfCancellationRequested();
            var node = mapping.NodeIndices[occurrence];
            var nodeBounds = new ScenePlanMapBounds();
            while (instanceIndex < pose.Instances.Count && pose.Instances[instanceIndex].NodeIndex == node)
            {
                token.ThrowIfCancellationRequested();
                var instance = pose.Instances[instanceIndex];
                var positions =
                    (presentation?.GetWorldPositions(instanceIndex) ?? pose.GetWorldPositions(instanceIndex)).Span;
                instanceIndex++;
                if (!included[node])
                {
                    continue;
                }

                var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
                if (positions.Length != primitive.Vertices.Count)
                {
                    throw new InvalidOperationException(
                        "Scene plan position layout differs from the immutable source.");
                }

                var correction = presentation?.GetWorldCorrection(node) ?? Matrix4x4.Identity;
                for (var offset = 0; offset < primitive.Indices.Count; offset += 3)
                {
                    token.ThrowIfCancellationRequested();
                    var triangle = new ScenePlanMapTriangle(occurrence, instance.PrimitiveIndex, offset / 3,
                        Correct(positions[primitive.Indices[offset]], correction),
                        Correct(positions[primitive.Indices[offset + 1]], correction),
                        Correct(positions[primitive.Indices[offset + 2]], correction), coordinates, normal);
                    triangles[triangleCursor] = triangle;
                    shapes[triangleCursor++] = triangle.Shape;
                    if (triangle.IsBoundsFallback)
                    {
                        degenerateCounts[occurrence]++;
                    }

                    nodeBounds.Add(new MapPoint(triangle.Bounds.X, triangle.Bounds.Y));
                    nodeBounds.Add(new MapPoint(triangle.Bounds.Right, triangle.Bounds.Bottom));
                }
            }

            bounds[occurrence] = nodeBounds.GetBounds();
            if (bounds[occurrence] is { } extent)
            {
                allBounds.Add(new MapPoint(extent.X, extent.Y));
                allBounds.Add(new MapPoint(extent.Right, extent.Bottom));
            }
        }

        if (instanceIndex != pose.Instances.Count || triangleCursor != triangles.Length)
        {
            throw new InvalidOperationException("Scene plan instance layout differs from the inspection mapping.");
        }

        var document = new MapDocument(mapping.Domain, coordinates, allBounds.GetBounds()!.Value,
        [
            new MapLayer(GeometryLayerId, "Geometry plan (untextured)", [], shapes,
                labelResourceKey: "SceneMap.GeometryLayer")
        ]);
        token.ThrowIfCancellationRequested();
        RequirePublication(pose, poseVersion, presentation, presentationVersion);
        return new ScenePlanMapPresentation(mapping, document, triangles, bounds, degenerateCounts, poseVersion,
            presentationVersion);
    }

    /// <summary>Marks eligible selected nodes with a bounded hierarchy walk, honoring supplied presentation visibility.</summary>
    private static bool[] IncludedNodes(ScenePoseWorkspace pose, ScenePresentationWorkspace? presentation,
        CancellationToken token)
    {
        var included = new bool[pose.Document.Nodes.Count];
        if (presentation is not null)
        {
            foreach (var instance in pose.Instances)
            {
                token.ThrowIfCancellationRequested();
                included[instance.NodeIndex] = !presentation.IsSky(instance.NodeIndex) &&
                                               presentation.IsVisible(instance.NodeIndex);
            }

            return included;
        }

        var pending = new Stack<(int Index, bool Sky, bool Dependent)>();
        foreach (var root in pose.Document.Scenes[pose.SceneIndex].RootNodeIndices)
        {
            pending.Push((root, false, false));
        }

        while (pending.TryPop(out var current))
        {
            token.ThrowIfCancellationRequested();
            var node = pose.Document.Nodes[current.Index];
            var sky = current.Sky || node.Presentation?.IsSky == true;
            var dependent = current.Dependent || node.Presentation?.Flipbook is not null ||
                            node.Presentation?.Billboard is SceneBillboardMode.AxialY or SceneBillboardMode.CameraPlane;
            if (!sky && dependent && node.MeshIndex.HasValue)
            {
                throw new NotSupportedException(
                    "Scene plan billboards and flipbooks require the current scene presentation.");
            }

            included[current.Index] = !sky;
            foreach (var child in node.Children)
            {
                pending.Push((child, sky, dependent));
            }
        }

        return included;
    }

    /// <summary>Rejects shape and point budgets before any evaluated vertex or map geometry is copied.</summary>
    private static int CountTriangles(ScenePoseWorkspace pose, bool[] included, CancellationToken token)
    {
        long triangles = 0;
        foreach (var instance in pose.Instances)
        {
            token.ThrowIfCancellationRequested();
            if (!included[instance.NodeIndex])
            {
                continue;
            }

            triangles += pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices.Count / 3;
            if (triangles > MapLimits.MaximumShapes || triangles * 3 > MapLimits.MaximumPoints)
            {
                throw new InvalidOperationException(
                    "Scene plan geometry budget exceeded; triangles are not truncated.");
            }
        }

        return (int)triangles;
    }

    /// <summary>Rejects unpublished, mismatched or changed inputs around complete snapshot creation.</summary>
    private static void RequirePublication(ScenePoseWorkspace pose, long poseVersion,
        ScenePresentationWorkspace? presentation, long? presentationVersion)
    {
        if (!pose.HasPose || pose.Version != poseVersion)
        {
            throw new InvalidOperationException("Scene plan pose changed while creating its snapshot.");
        }

        if (presentation is null)
        {
            return;
        }

        presentation.RequireCurrent();
        if (!ReferenceEquals(presentation.Pose, pose) || presentation.PoseVersion != poseVersion)
        {
            throw new ArgumentException("Scene plan presentation does not belong to the current pose.",
                nameof(presentation));
        }

        if (presentation.Version != presentationVersion)
        {
            throw new InvalidOperationException("Scene presentation changed while creating its map snapshot.");
        }
    }

    /// <summary>Applies a supplied rigid presentation correction exactly once to copied posed world coordinates.</summary>
    private static Vector3 Correct(Vector3 position, Matrix4x4 correction)
    {
        return correction == Matrix4x4.Identity ? position : Vector3.Transform(position, correction);
    }

    /// <summary>Normalizes cross(vertical, horizontal) in double precision, preserving small or large valid axis scales.</summary>
    private static (double X, double Y, double Z) PlaneNormal(MapCoordinateSpace coordinates)
    {
        var vertical = coordinates.VerticalAxis!.Value;
        var horizontal = coordinates.HorizontalAxis!.Value;
        var x = (double)vertical.Y * horizontal.Z - (double)vertical.Z * horizontal.Y;
        var y = (double)vertical.Z * horizontal.X - (double)vertical.X * horizontal.Z;
        var z = (double)vertical.X * horizontal.Y - (double)vertical.Y * horizontal.X;
        var length = Math.Sqrt(x * x + y * y + z * z);
        return (x / length, y / length, z / length);
    }

    /// <summary>Orders highest signed plane-normal depth first and retains original occurrence order for ties.</summary>
    private static int CompareHits((InspectionResult Result, double Depth) left,
        (InspectionResult Result, double Depth) right)
    {
        var depth = right.Depth.CompareTo(left.Depth);
        return depth != 0 ? depth : left.Result.Target.OccurrenceIndex.CompareTo(right.Result.Target.OccurrenceIndex);
    }
}
