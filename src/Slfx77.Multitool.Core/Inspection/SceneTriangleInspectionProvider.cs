using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Queries complete posed world triangles with one selectable target per original node placement.</summary>
/// <remarks>
///     This geometric provider ignores material/vertex/texture alpha, application visibility,
///     renderer DoubleSided/reflection policy and object occlusion. Optional presentation applies the
///     exact camera correction, joint-presented skin positions, and excludes sky and inactive flipbook subtrees.
///     Omitting presentation deliberately queries the raw source pose; rendered camera-dependent picking must
///     supply the current presentation and its captured revision. It adds no collision/bounds fallback.
///     Optional external-hit preference follows Bethesda's origin-inside ordering, using current placed
///     bounds solely to rank existing triangle hits. Invertible placements use oriented bounds.
///     Callers serialize pose reads with sampling and retirement; local versions are not lifetime locks.
///     Preparation costs O(instances); querying costs O(instances + triangles + hits log hits), with
///     O(hits) temporary/result storage. All counts are bounded by explicit limits; no vertex copy is made.
/// </remarks>
public sealed class SceneTriangleInspectionProvider : IInspectionProvider<SceneTriangleInspectionRequest>
{
    private static readonly object NodePlacementGranularity = new();
    private readonly ScenePoseInstance[] _instances;
    private readonly SceneTriangleInspectionLimits _limits;

    /// <summary>Preflights and copies one validated scene layout without sampling or retaining its workspace.</summary>
    /// <param name="sourceIdentity">Opaque source marker, not a lease or display string used as identity.</param>
    /// <param name="sourceGeneration">Nonnegative generation within that exact source marker.</param>
    /// <param name="layout">Validated pose layout, which need not have a published sample yet.</param>
    /// <param name="limits">Explicit preparation/scan/result count budgets.</param>
    /// <param name="cancellationToken">Cancellation checked before and throughout preparation.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source generation is negative.</exception>
    /// <exception cref="InvalidOperationException">The layout exceeds a preparation/scan budget.</exception>
    /// <exception cref="OverflowException">A checked target or triangle count is not representable.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled.</exception>
    public SceneTriangleInspectionProvider(object sourceIdentity, long sourceGeneration,
        ScenePoseWorkspace layout, SceneTriangleInspectionLimits limits, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceIdentity);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceGeneration);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(limits);
        cancellationToken.ThrowIfCancellationRequested();
        if (layout.Instances.Count > limits.MaximumInstances)
        {
            throw new InvalidOperationException("Inspection instance budget exceeded.");
        }

        Document = layout.Document;
        SceneIndex = layout.SceneIndex;
        _limits = limits;
        var targets = 0;
        long triangles = 0;
        var previousNode = -1;
        foreach (var instance in layout.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (instance.NodeIndex != previousNode)
            {
                targets = checked(targets + 1);
                previousNode = instance.NodeIndex;
            }

            triangles = checked(triangles +
                                Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices.Count /
                                3);
            if (targets > limits.MaximumTargets || triangles > limits.MaximumTriangles)
            {
                throw new InvalidOperationException("Inspection target or triangle budget exceeded.");
            }
        }

        _instances = new ScenePoseInstance[layout.Instances.Count];
        var nodes = new int[targets];
        var target = 0;
        previousNode = -1;
        for (var index = 0; index < _instances.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = layout.Instances[index];
            _instances[index] = instance;
            if (instance.NodeIndex != previousNode)
            {
                nodes[target++] = instance.NodeIndex;
                previousNode = instance.NodeIndex;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        NodeIndices = Array.AsReadOnly(nodes);
        Domain = new InspectionDomain(sourceIdentity, sourceGeneration, Document, new object(),
            NodePlacementGranularity, targets);
    }

    /// <summary>Gets the retained immutable source containing every original index.</summary>
    public ModelDocument Document { get; }

    /// <summary>Gets the exact selected source scene.</summary>
    public int SceneIndex { get; }

    /// <summary>Gets original node indices in occurrence order, with one entry per selected mesh placement.</summary>
    public IReadOnlyList<int> NodeIndices { get; }

    /// <summary>Gets this exact source, scene/provider and node-placement domain.</summary>
    public InspectionDomain Domain { get; }

    /// <summary>
    ///     Reads a complete pose and orders nearest-per-placement hits by optional external preference, distance and
    ///     source order.
    /// </summary>
    /// <param name="context">Exact domain, borrowed active pose/version, clipped ray and world-winding policy.</param>
    /// <param name="cancellationToken">Checked per instance, every 256 triangles and around sorting/publication.</param>
    /// <returns>A privately owned read-only result array; empty means no admitted geometric hit.</returns>
    /// <exception cref="ArgumentNullException">The context is null.</exception>
    /// <exception cref="ArgumentException">Domain, document, scene or instance layout differs from preparation.</exception>
    /// <exception cref="InvalidOperationException">The pose is unpublished/stale or the result budget is exceeded.</exception>
    /// <exception cref="ArithmeticException">Ray, positions or intersection output are non-finite/unrepresentable.</exception>
    /// <exception cref="OperationCanceledException">The query was canceled; no partial batch is returned.</exception>
    /// <remarks>
    ///     Alternate complete workspaces with the same exact document/layout are admitted. The caller
    ///     must independently bind the active paired revision and acknowledged camera for native inspection.
    ///     No selection, sampling, source ownership or observer action occurs here. Sorting is bounded but
    ///     non-cancellable between its two token checks. A version recheck does not permit concurrent evaluation.
    /// </remarks>
    public IReadOnlyList<InspectionResult> Query(SceneTriangleInspectionRequest context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!ReferenceEquals(context.Domain, Domain))
        {
            throw new ArgumentException("Inspection request belongs to another domain.", nameof(context));
        }

        cancellationToken.ThrowIfCancellationRequested();
        RequirePose(context, cancellationToken);
        RequireRay(context.Ray);
        var results = new List<InspectionResult>();
        HashSet<int>? enclosingTargets = null;
        var instanceIndex = 0;
        for (var target = 0; target < NodeIndices.Count; target++)
        {
            var bounds = context.PreferExternalHits
                ? new SceneSelectionBoundsAccumulator(context.Pose.WorldMatrices.Span[NodeIndices[target]],
                    context.Presentation?.GetWorldCorrection(NodeIndices[target]) ?? Matrix4x4.Identity)
                : default;
            var bestDistance = double.PositiveInfinity;
            var bestPosition = Vector3.Zero;
            var bestPrimitive = -1;
            var bestTriangle = -1;
            while (instanceIndex < _instances.Length && _instances[instanceIndex].NodeIndex == NodeIndices[target])
            {
                cancellationToken.ThrowIfCancellationRequested();
                var instance = _instances[instanceIndex];
                if (context.Presentation is { } presentation &&
                    (presentation.IsSky(instance.NodeIndex) || !presentation.IsVisible(instance.NodeIndex)))
                {
                    instanceIndex++;
                    continue;
                }

                var correction = context.Presentation?.GetWorldCorrection(instance.NodeIndex) ?? Matrix4x4.Identity;
                var corrected = correction != Matrix4x4.Identity;
                var primitive = Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
                var positions = (context.Presentation?.GetWorldPositions(instanceIndex) ??
                                 context.Pose.GetWorldPositions(instanceIndex)).Span;
                if (positions.Length != primitive.Vertices.Count)
                {
                    throw new ArgumentException("Inspection position domain differs from its source.", nameof(context));
                }

                for (var offset = 0; offset < primitive.Indices.Count; offset += 3)
                {
                    if (((offset / 3) & 255) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    var a = positions[primitive.Indices[offset]];
                    var b = positions[primitive.Indices[offset + 1]];
                    var c = positions[primitive.Indices[offset + 2]];
                    if (context.PreferExternalHits)
                    {
                        bounds.Add(a);
                        bounds.Add(b);
                        bounds.Add(c);
                    }

                    if (corrected)
                    {
                        a = Vector3.Transform(a, correction);
                        b = Vector3.Transform(b, correction);
                        c = Vector3.Transform(c, correction);
                    }

                    if (!SceneTriangleIntersection.TryIntersect(context.Ray, a, b, c, context.Faces,
                            out var distance, out var position) || distance >= bestDistance)
                    {
                        continue;
                    }

                    bestDistance = distance;
                    bestPosition = position;
                    bestPrimitive = instance.PrimitiveIndex;
                    bestTriangle = offset / 3;
                }

                instanceIndex++;
            }

            if (bestPrimitive < 0)
            {
                continue;
            }

            if (results.Count == _limits.MaximumResults)
            {
                throw new InvalidOperationException("Inspection result budget exceeded; results are not truncated.");
            }

            if (context.PreferExternalHits && bounds.TryBuild(out var placedBounds) &&
                placedBounds.ContainsWorldPoint(context.Ray.Origin))
            {
                (enclosingTargets ??= []).Add(target);
            }

            if (results.Count == results.Capacity)
            {
                results.Capacity = (int)Math.Min(_limits.MaximumResults, Math.Max(4L, 2L * results.Capacity));
            }

            results.Add(new InspectionResult(new InspectionTarget(Domain, target), InspectionHitKind.PosedTriangle,
                bestDistance, bestPosition, bestPrimitive, bestTriangle));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (enclosingTargets is { } enclosing)
        {
            results.Sort((left, right) => CompareResults(left, right, enclosing));
        }
        else
        {
            results.Sort(CompareResults);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var owned = Array.AsReadOnly(results.ToArray());
        if (context.Pose.Version != context.ExpectedPoseVersion)
        {
            throw new InvalidOperationException("Inspection pose changed during the query.");
        }

        RequirePresentation(context);
        cancellationToken.ThrowIfCancellationRequested();
        return owned;
    }

    /// <summary>Resolves an exact target to its original document node, whose mesh/skin fields remain authoritative.</summary>
    /// <param name="target">A target from this provider's exact domain.</param>
    /// <returns>The original source node index, independent of names and reusable mesh identity.</returns>
    /// <exception cref="ArgumentNullException">The target is null.</exception>
    /// <exception cref="ArgumentException">The target belongs to another exact domain.</exception>
    public int GetNodeIndex(InspectionTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!ReferenceEquals(target.Domain, Domain))
        {
            throw new ArgumentException("Inspection target belongs to another provider domain.", nameof(target));
        }

        return NodeIndices[target.OccurrenceIndex];
    }

    /// <summary>Validates exact complete pose/layout admission before reading any position memory.</summary>
    /// <param name="context">Borrowed request whose stable domain already matches.</param>
    /// <param name="cancellationToken">Cancellation checked during the bounded layout comparison.</param>
    /// <exception cref="ArgumentException">The exact source, scene or original instance tuple differs.</exception>
    /// <exception cref="InvalidOperationException">The workspace is unpublished or its version is stale.</exception>
    private void RequirePose(SceneTriangleInspectionRequest context, CancellationToken cancellationToken)
    {
        var pose = context.Pose;
        if (!ReferenceEquals(pose.Document, Document) || pose.SceneIndex != SceneIndex ||
            pose.Instances.Count != _instances.Length)
        {
            throw new ArgumentException("Inspection pose belongs to another document or scene layout.",
                nameof(context));
        }

        if (!pose.HasPose || pose.Version != context.ExpectedPoseVersion)
        {
            throw new InvalidOperationException("Inspection requires the expected complete pose.");
        }

        RequirePresentation(context);
        for (var index = 0; index < _instances.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (pose.Instances[index] != _instances[index])
            {
                throw new ArgumentException("Inspection instance identity differs.", nameof(context));
            }
        }
    }

    /// <summary>Rejects stale camera corrections and alternate pose banks even when their local versions happen to match.</summary>
    /// <param name="context">The exact borrowed pose and optional presentation captured together.</param>
    /// <exception cref="InvalidOperationException">The presentation changed, is unpublished or belongs to another pose.</exception>
    private static void RequirePresentation(SceneTriangleInspectionRequest context)
    {
        if (context.Presentation is not { } presentation)
        {
            return;
        }

        presentation.RequireCurrent();
        if (!ReferenceEquals(presentation.Pose, context.Pose) ||
            presentation.PoseVersion != context.ExpectedPoseVersion ||
            presentation.Version != context.ExpectedPresentationVersion)
        {
            throw new InvalidOperationException(
                "Inspection requires the exact pose and camera presentation captured by its request.");
        }
    }

    /// <summary>Defends the existing camera-ray contract without changing its direction or clipping interval.</summary>
    /// <param name="ray">Immutable portable camera ray.</param>
    /// <exception cref="ArithmeticException">The ray is not finite and directed, or its nonnegative clip interval is invalid.</exception>
    private static void RequireRay(CameraRay ray)
    {
        if (!float.IsFinite(ray.Origin.X) || !float.IsFinite(ray.Origin.Y) || !float.IsFinite(ray.Origin.Z) ||
            !float.IsFinite(ray.Direction.X) || !float.IsFinite(ray.Direction.Y) || !float.IsFinite(ray.Direction.Z) ||
            ray.Direction == Vector3.Zero || !double.IsFinite(ray.MinimumDistance) ||
            double.IsNaN(ray.MaximumDistance) ||
            ray.MinimumDistance < 0 || ray.MaximumDistance < ray.MinimumDistance)
        {
            throw new ArithmeticException(
                "Inspection requires a finite directed camera ray and nonnegative clip interval, optionally without a far limit.");
        }
    }

    /// <summary>
    ///     Places origin-enclosing bounds after external hits, retaining the original distance and occurrence ordering
    ///     within each group.
    /// </summary>
    /// <param name="left">One complete exact triangle hit.</param>
    /// <param name="right">Another complete exact triangle hit.</param>
    /// <param name="enclosing">Only admitted hit occurrences whose current placed bounds contain the ray origin.</param>
    /// <returns>The existing deterministic order with the optional enclosing-placement rank applied first.</returns>
    private static int CompareResults(InspectionResult left, InspectionResult right, HashSet<int> enclosing)
    {
        var inside = enclosing.Contains(left.Target.OccurrenceIndex)
            .CompareTo(enclosing.Contains(right.Target.OccurrenceIndex));
        return inside != 0 ? inside : CompareResults(left, right);
    }

    /// <summary>Orders finite hits by exact computed distance, then original placement occurrence.</summary>
    /// <param name="left">One complete owned hit.</param>
    /// <param name="right">Another complete owned hit.</param>
    /// <returns>Deterministic provider ordering without a caller callback or distance tolerance.</returns>
    private static int CompareResults(InspectionResult left, InspectionResult right)
    {
        var distance = left.Distance!.Value.CompareTo(right.Distance!.Value);
        return distance != 0 ? distance : left.Target.OccurrenceIndex.CompareTo(right.Target.OccurrenceIndex);
    }
}
