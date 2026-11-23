using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Resolves copied raster identities into owned inspection evidence for one exact posed source mapping.</summary>
internal static class SceneRasterInspectionResults
{
    /// <summary>Validates each node's sampled pixel, recovers its rendered depth and orders complete per-placement results.</summary>
    /// <param name="provider">The exact bounded source and original-node occurrence mapping.</param>
    /// <param name="pose">The complete borrowed pose used to draw those original primitive instances.</param>
    /// <param name="candidates">One complete contiguous original primitive range per admitted node.</param>
    /// <param name="pixels">The copied raster result corresponding to each candidate, including all-zero misses.</param>
    /// <param name="camera">The acknowledged frame used for the raster samples.</param>
    /// <param name="location">The original physical viewport and sampled pixel center.</param>
    /// <param name="maximumResults">Nonnegative maximum returned hits; excess hits fail rather than truncate.</param>
    /// <param name="cancellationToken">Cancellation checked during validation, resolution and around ordering.</param>
    /// <returns>Privately owned results ordered by external-before-enclosing, distance and original occurrence.</returns>
    /// <exception cref="ArgumentNullException">A required source, frame or list is null.</exception>
    /// <exception cref="ArgumentException">The pose, list pairing or candidate range differs from the exact source mapping.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The result limit or sampled viewport is invalid.</exception>
    /// <exception cref="InvalidDataException">A raster sample has incoherent sentinel, depth or source identities.</exception>
    /// <exception cref="InvalidOperationException">The pose is unpublished or changes, or the result limit is exceeded.</exception>
    /// <exception cref="ArithmeticException">Rendered depth cannot recover finite forward world-space evidence.</exception>
    /// <exception cref="OperationCanceledException">Resolution is canceled; no partial result collection is published.</exception>
    /// <remarks>
    ///     Callers serialize sampling and source retirement. Version checks detect changes but are not locks.
    ///     Time is O(instances + candidates + hits log hits); auxiliary storage is O(candidates + hits).
    ///     Each candidate was rasterized independently, so no nearest global depth removes opaque objects behind it.
    ///     Recovered points describe raster coverage, including wire edges, rather than a second continuous CPU intersection.
    /// </remarks>
    internal static IReadOnlyList<InspectionResult> Resolve(SceneTriangleInspectionProvider provider,
        ScenePoseWorkspace pose,
        IReadOnlyList<SceneInspectionCandidate> candidates, IReadOnlyList<SceneInspectionPixel> pixels,
        CameraFrame camera, SceneInspectionLocation location, int maximumResults, CancellationToken cancellationToken)
    {
        return Resolve(provider, pose, candidates, pixels, camera, location, maximumResults, null, cancellationToken);
    }

    /// <summary>Resolves raster evidence with the acknowledged authored draw order for exact depth ties.</summary>
    /// <param name="provider">The exact source and original-node occurrence mapping.</param>
    /// <param name="pose">The complete borrowed pose used for the raster samples.</param>
    /// <param name="candidates">Complete original primitive ranges in readback order.</param>
    /// <param name="pixels">Owned raster samples corresponding to the candidates.</param>
    /// <param name="camera">The acknowledged camera used for every sample.</param>
    /// <param name="location">The original viewport and sampled pixel center.</param>
    /// <param name="maximumResults">The unchanged bounded result limit.</param>
    /// <param name="authoredDrawOrder">
    ///     Borrowed original-instance ordering from the same staged renderer, or null for ordinary
    ///     ordering.
    /// </param>
    /// <param name="cancellationToken">Cancellation during validation, resolution and ordering.</param>
    /// <returns>Owned evidence retaining external and nearest preferences, with the last drawn exact-depth tie first.</returns>
    /// <remarks>
    ///     The caller serializes the comparer with rendering and retirement until this call completes. It is never
    ///     retained by returned results. Only identical sampled depths can use it; no depth tolerance is introduced.
    ///     Existing hit storage carries the comparison context without allocating another comparer or ordering array.
    /// </remarks>
    internal static IReadOnlyList<InspectionResult> Resolve(SceneTriangleInspectionProvider provider,
        ScenePoseWorkspace pose,
        IReadOnlyList<SceneInspectionCandidate> candidates, IReadOnlyList<SceneInspectionPixel> pixels,
        CameraFrame camera, SceneInspectionLocation location, int maximumResults,
        IComparer<int>? authoredDrawOrder, CancellationToken cancellationToken)
    {
        return Resolve(provider, pose, candidates, pixels, camera, location, maximumResults, false,
            authoredDrawOrder, cancellationToken);
    }

    /// <summary>Ranks admitted view-offset coverage by tested depth while preserving original posed hit coordinates.</summary>
    /// <param name="provider">The exact source and original-node occurrence mapping.</param>
    /// <param name="pose">The complete borrowed pose used for every sampled primitive.</param>
    /// <param name="candidates">Complete original primitive ranges in readback order.</param>
    /// <param name="pixels">Owned original/tested depth pairs corresponding to those candidates.</param>
    /// <param name="camera">The acknowledged camera used to project original geometry and rasterize the samples.</param>
    /// <param name="location">The original viewport and sampled pixel center.</param>
    /// <param name="maximumResults">The unchanged bounded result limit.</param>
    /// <param name="useRasterDepth">
    ///     Whether tested depth, rather than posed distance, orders hits within the
    ///     external/enclosing groups.
    /// </param>
    /// <param name="authoredDrawOrder">The same staged renderer's original-instance ordering for exact tested-depth ties.</param>
    /// <param name="cancellationToken">Cancellation during source validation, depth recovery and result ordering.</param>
    /// <returns>Owned original-coordinate evidence in the selected raster or ordinary distance order.</returns>
    /// <remarks>
    ///     Original projected depth always supplies the returned position and distance. Tested depth affects only
    ///     ordering: external targets remain first, exact tested-depth ties prefer the last drawn instance, then
    ///     original distance and occurrence. When disabled, existing distance and exact original-depth tie rules remain.
    ///     Both depth channels are validated even for callers retaining ordinary ordering; no approximate tie is used.
    ///     The caller serializes the borrowed comparer with rendering and retirement until this call completes.
    /// </remarks>
    internal static IReadOnlyList<InspectionResult> Resolve(SceneTriangleInspectionProvider provider,
        ScenePoseWorkspace pose,
        IReadOnlyList<SceneInspectionCandidate> candidates, IReadOnlyList<SceneInspectionPixel> pixels,
        CameraFrame camera, SceneInspectionLocation location, int maximumResults, bool useRasterDepth,
        IComparer<int>? authoredDrawOrder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumResults);
        cancellationToken.ThrowIfCancellationRequested();
        if (candidates.Count != pixels.Count)
        {
            throw new ArgumentException("Raster candidates and pixel results must have identical counts.",
                nameof(pixels));
        }

        if (!ReferenceEquals(provider.Document, pose.Document) || provider.SceneIndex != pose.SceneIndex)
        {
            throw new ArgumentException("Raster results require the exact provider document and selected scene.",
                nameof(pose));
        }

        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Raster results require a complete published pose.");
        }

        var version = pose.Version;
        ValidateLayout(provider, pose, cancellationToken);
        // A default value has no valid device pixel; do not silently turn it into a normalized center.
        if (location.Width == 0 || location.Height == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(location));
        }

        var ray = camera.CreateRay(location.Center);
        var results = new List<(InspectionResult Result, bool EnclosesOrigin, int InstanceIndex,
            float Depth, float RasterDepth, bool UseRasterDepth, IComparer<int>? DrawOrder)>();
        var targets = new HashSet<int>();
        for (var index = 0; index < candidates.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var candidate = candidates[index];
            ValidateCandidate(provider, pose, candidate, targets);
            var original = pixels[index];
            var pixel = SceneInspectionPixel.DecodeDepthPair(original.InstancePlusOne, original.TrianglePlusOne,
                BitConverter.SingleToUInt32Bits(original.Depth), BitConverter.SingleToUInt32Bits(original.RasterDepth));
            if (pixel.InstancePlusOne == 0)
            {
                continue;
            }

            var instanceIndex = (long)pixel.InstancePlusOne - 1;
            if (instanceIndex < candidate.FirstInstance ||
                instanceIndex >= (long)candidate.FirstInstance + candidate.InstanceCount)
            {
                throw new InvalidDataException(
                    "The raster instance identity is outside its candidate's original range.");
            }

            var instance = pose.Instances[(int)instanceIndex];
            var primitive = provider.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var triangleIndex = (long)pixel.TrianglePlusOne - 1;
            if (triangleIndex >= primitive.Indices.Count / 3)
            {
                throw new InvalidDataException("The raster triangle identity is outside its original primitive.");
            }

            var point = camera.Unproject(location.Center, pixel.Depth);
            var distance = ((double)point.X - ray.Origin.X) * ray.Direction.X +
                           ((double)point.Y - ray.Origin.Y) * ray.Direction.Y +
                           ((double)point.Z - ray.Origin.Z) * ray.Direction.Z;
            if (!double.IsFinite(distance) || distance < 0)
            {
                throw new ArithmeticException("The raster position has no finite nonnegative ray distance.");
            }

            if (results.Count == maximumResults)
            {
                throw new InvalidOperationException(
                    "Raster inspection result budget exceeded; results are not truncated.");
            }

            if (results.Count == results.Capacity)
            {
                results.Capacity = (int)Math.Min(maximumResults, Math.Max(4L, 2L * results.Capacity));
            }

            results.Add((new InspectionResult(new InspectionTarget(provider.Domain, candidate.TargetIndex),
                    InspectionHitKind.RasterizedTriangle, distance, point, instance.PrimitiveIndex, (int)triangleIndex),
                candidate.EnclosesOrigin, (int)instanceIndex, pixel.Depth, pixel.RasterDepth, useRasterDepth,
                authoredDrawOrder));
        }

        cancellationToken.ThrowIfCancellationRequested();
        results.Sort(CompareResults);
        cancellationToken.ThrowIfCancellationRequested();
        if (pose.Version != version)
        {
            throw new InvalidOperationException("The pose changed during raster result resolution.");
        }

        var owned = new InspectionResult[results.Count];
        for (var index = 0; index < owned.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            owned[index] = results[index].Result;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (pose.Version != version)
        {
            throw new InvalidOperationException("The pose changed before raster result publication.");
        }

        return Array.AsReadOnly(owned);
    }

    /// <summary>
    ///     Checks the provider's complete node order and every original primitive tuple without borrowing position
    ///     buffers.
    /// </summary>
    /// <param name="provider">The exact source occurrence mapping.</param>
    /// <param name="pose">The selected complete instance layout.</param>
    /// <param name="cancellationToken">Cancellation checked for every original instance.</param>
    private static void ValidateLayout(SceneTriangleInspectionProvider provider, ScenePoseWorkspace pose,
        CancellationToken cancellationToken)
    {
        var next = 0;
        foreach (var nodeIndex in provider.NodeIndices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = provider.Document.Nodes[nodeIndex];
            if (node.MeshIndex is not { } meshIndex)
            {
                throw new ArgumentException("The raster provider target is not an original mesh node.",
                    nameof(provider));
            }

            var count = provider.Document.Meshes[meshIndex].Primitives.Count;
            for (var primitive = 0; primitive < count; primitive++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (next >= pose.Instances.Count ||
                    pose.Instances[next] != new ScenePoseInstance(nodeIndex, meshIndex, primitive, node.SkinIndex))
                {
                    throw new ArgumentException("The raster pose's original instance layout differs from the provider.",
                        nameof(pose));
                }

                next++;
            }
        }

        if (next != pose.Instances.Count)
        {
            throw new ArgumentException("The raster pose includes instances outside the provider mapping.",
                nameof(pose));
        }
    }

    /// <summary>Checks one exact complete node range and rejects repeated target declarations before accepting even a miss.</summary>
    /// <param name="provider">The original occurrence-to-node mapping.</param>
    /// <param name="pose">The previously validated original instance order.</param>
    /// <param name="candidate">The copied target and range declaration.</param>
    /// <param name="targets">Owned occurrence set used to detect duplicate result slots.</param>
    private static void ValidateCandidate(SceneTriangleInspectionProvider provider, ScenePoseWorkspace pose,
        SceneInspectionCandidate candidate, HashSet<int> targets)
    {
        if ((uint)candidate.TargetIndex >= (uint)provider.NodeIndices.Count ||
            provider.NodeIndices[candidate.TargetIndex] != candidate.NodeIndex || !targets.Add(candidate.TargetIndex))
        {
            throw new ArgumentException("A raster candidate has a foreign or duplicate original target.",
                nameof(candidate));
        }

        if (candidate.FirstInstance < 0 || candidate.InstanceCount <= 0 ||
            (long)candidate.FirstInstance + candidate.InstanceCount > pose.Instances.Count)
        {
            throw new ArgumentException("A raster candidate has an invalid original instance range.",
                nameof(candidate));
        }

        var end = candidate.FirstInstance + candidate.InstanceCount;
        if (pose.Instances[candidate.FirstInstance].NodeIndex != candidate.NodeIndex ||
            pose.Instances[end - 1].NodeIndex != candidate.NodeIndex ||
            (candidate.FirstInstance > 0 &&
             pose.Instances[candidate.FirstInstance - 1].NodeIndex == candidate.NodeIndex) ||
            (end < pose.Instances.Count && pose.Instances[end].NodeIndex == candidate.NodeIndex))
        {
            throw new ArgumentException("A raster candidate does not cover its complete original node range.",
                nameof(candidate));
        }
    }

    /// <summary>Preserves external preference and matches the selected depth policy without changing returned coordinates.</summary>
    /// <param name="left">First owned hit, original instance and borrowed acknowledged comparison context.</param>
    /// <param name="right">Second owned hit from the same query and comparison context.</param>
    /// <returns>
    ///     External placements first, then the selected depth, last draw on exact ties, original distance and source
    ///     ordinal.
    /// </returns>
    private static int CompareResults((InspectionResult Result, bool EnclosesOrigin, int InstanceIndex,
            float Depth, float RasterDepth, bool UseRasterDepth, IComparer<int>? DrawOrder) left,
        (InspectionResult Result, bool EnclosesOrigin, int InstanceIndex,
            float Depth, float RasterDepth, bool UseRasterDepth, IComparer<int>? DrawOrder) right)
    {
        var enclosing = left.EnclosesOrigin.CompareTo(right.EnclosesOrigin);
        if (enclosing != 0)
        {
            return enclosing;
        }

        var distance = left.Result.Distance!.Value.CompareTo(right.Result.Distance!.Value);
        var depth = left.UseRasterDepth ? left.RasterDepth.CompareTo(right.RasterDepth) : distance;
        if (depth != 0)
        {
            return depth;
        }

        if (left.DrawOrder is { } order && (left.UseRasterDepth || left.Depth.CompareTo(right.Depth) == 0))
        {
            var drawnLast = order.Compare(right.InstanceIndex, left.InstanceIndex);
            if (drawnLast != 0)
            {
                return drawnLast;
            }
        }

        if (distance != 0)
        {
            return distance;
        }

        return left.Result.Target.OccurrenceIndex.CompareTo(right.Result.Target.OccurrenceIndex);
    }
}
