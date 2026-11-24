// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Measures a staged animated .blend by sampling the saved file densely in Blender and comparing every saved
///     vertex with its source vertex, before the writer commits the file.
/// </summary>
/// <remarks>
///     <para>
///         Both native routes are sampled: the direct editable-action route and the matrix-controller route. Neither
///         runs a geometry proof before the file is written; this measurement is what the write reports.
///     </para>
///     <para>
///         A clip whose worst vertex is farther than the limit does not refuse the file: the measurement
///         (<see cref="BlendSavedPoseMeasurement" />) reports that clip's position row as Degraded and the writer
///         publishes the file. The check refuses only what it cannot measure: a saved structure the route does not
///         write (refused by <see cref="BlendSavedPoseReceipt" />), a failed or malformed sampling run, a rig or mesh
///         object that does not correspond to the source, a clip that compared no vertex, and a position that is not
///         finite in the source or in the saved file. A non-finite saved position is refused rather than reported,
///         because it is not a distance that a row could state, and a file whose skin reaches NaN or infinity is
///         unusable rather than imprecise.
///     </para>
///     <para>
///         Times: every clip is sampled at the <see cref="BlendSavedPoseRequest" /> schedule (every source and Blender
///         key time exactly, 32 equal steps between adjacent key times, and the clip end).
///     </para>
///     <para>
///         Correspondence: on both routes each saved mesh object carries mt_node_index, mt_mesh_index and
///         mt_primitive_index (object and mesh datablock; mesh_geometry._build_primitive_mesh and the route's object
///         construction), and is paired with the source draw of that node and primitive in the default scene. An
///         unwelded primitive keeps its vertex order, so Blender vertex k is source vertex k. A welded primitive (one
///         with source point identities, which only the direct route admits) has one Blender vertex per distinct source
///         point, carrying that point's identity in the mt_point_index attribute; every source vertex of the point is
///         compared with that one Blender vertex. The stored rest co of every Blender vertex must equal the position of
///         every source vertex mapped to it, which confirms the pairing. The deforming rig must be the rig of the
///         node's skin: mt_source_rig on the direct route, the Armature modifier's object on the matrix-controller
///         route. A mesh object whose correspondence cannot be established is refused by name; nothing is skipped.
///     </para>
///     <para>
///         Coordinates: on the direct route source positions come from
///         <see cref="ScenePoseEvaluator.CreateRetainingSourceGeometry" /> with source coordinates kept, so primitives
///         with point identities, faces or attributes are evaluated rather than refused as needing lowering; the direct
///         route admits only inverse-bind skins. On the matrix-controller route they come from
///         <see cref="ScenePoseEvaluator.CreateSourceSpace" />, the evaluator its former proof used, which also
///         evaluates joint-local identity skins, native Granny frames and clocks; that route admits no point
///         identities. The positions, in source coordinates, are moved into the saved file's world by the package root
///         matrix (<see cref="BlenderPackageRootManifest.FromDocument" />: the document's metres per unit times the
///         option scale, with the rotation of the source up axis onto +Z), the matrix the importer gives mt_root, the
///         common root of every rig and mesh object. The product is computed in binary64 and rounded once to Float32.
///     </para>
///     <para>
///         Depth bias: the importer's mt_depth_bias DISPLACE modifier moves a depth-biased primitive exactly 0.5 mm
///         times the option scale along its normal, an offset the writer reports separately as an approved
///         approximation. Because it equals the limit, the sampling process hides those modifiers before the first
///         evaluation (it never saves the file) and reports the count as depthBiasHidden in the receipt index, so this
///         check measures the skinned surface alone.
///     </para>
///     <para>
///         Limit: 0.5 mm times the option scale, in the saved file's units (metres times the option scale). Memory:
///         one source workspace reused for every time, one time block of saved positions and two scratch arrays of
///         the largest draw; each clip keeps one scan holding only its running worst case. A miss does not stop the
///         sampling, so every clip is measured; a non-finite position stops it at the end of its clip.
///     </para>
/// </remarks>
internal sealed class BlendSavedPoseAcceptance
{
    /// <summary>The largest accepted distance from a saved vertex to its source, in metres before scale.</summary>
    internal const double LimitMetres = BlendFidelityBounds.PositionMaximumMeters;

    private const int MaximumNameLength = 256;

    private readonly ModelDocument _source;
    private readonly double _optionScale;
    private readonly double[] _root;

    private BlendSavedPoseAcceptance(ModelDocument source, double optionScale, double[] root,
        BlendSavedPoseRequest request)
    {
        _source = source;
        _optionScale = optionScale;
        _root = root;
        Request = request;
    }

    /// <summary>The route, clips and times Blender samples.</summary>
    internal BlendSavedPoseRequest Request { get; }

    /// <summary>The route that built the saved file.</summary>
    internal BlendExportRoute Route => Request.Route;

    /// <summary>The output scale the distances and the limit are stated in.</summary>
    internal double OptionScale => _optionScale;

    /// <summary>Prepares the check for the direct rigs the writer is about to save.</summary>
    /// <param name="set">The prepared direct rigs, holding the exact source and option scale.</param>
    /// <param name="token">Cancels scheduling.</param>
    /// <returns>The check to run on the staged file.</returns>
    /// <exception cref="NotSupportedException">
    ///     A clip cannot be scheduled or the receipt would exceed its bound.
    /// </exception>
    internal static BlendSavedPoseAcceptance Create(BlendDirectRigSet set, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(set);
        return Create(set.Source, set.OptionScale, set.Rigs, token);
    }

    /// <summary>Prepares the direct-route check for a source, an option scale and optional written channels.</summary>
    /// <param name="source">The exact document being exported.</param>
    /// <param name="optionScale">The finite positive output scale.</param>
    /// <param name="rigs">The written editable actions whose key times join the schedule, or null.</param>
    /// <param name="token">Cancels scheduling.</param>
    /// <returns>The check to run on the staged file.</returns>
    /// <exception cref="NotSupportedException">
    ///     A clip cannot be scheduled or the receipt would exceed its bound.
    /// </exception>
    internal static BlendSavedPoseAcceptance Create(ModelDocument source, double optionScale,
        IReadOnlyList<BlendDirectRigActions>? rigs, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        return ForRequest(source, optionScale, BlendSavedPoseRequest.FromSource(source, rigs, token), token);
    }

    /// <summary>Prepares the check for a matrix-controller write.</summary>
    /// <param name="source">The exact document being exported.</param>
    /// <param name="optionScale">The finite positive output scale.</param>
    /// <param name="preparation">The plan's candidate owner, whose native keys the package writes.</param>
    /// <param name="token">Cancels scheduling.</param>
    /// <returns>The check to run on the staged file.</returns>
    /// <exception cref="NotSupportedException">
    ///     A clip cannot be scheduled or the receipt would exceed its bound.
    /// </exception>
    internal static BlendSavedPoseAcceptance CreateForMatrixControllers(ModelDocument source, double optionScale,
        BlendGrannySrtPreparation preparation, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        return ForRequest(source, optionScale,
            BlendSavedPoseRequest.FromMatrixControllers(source, preparation, token), token);
    }

    /// <summary>Samples the staged file in Blender and measures it.</summary>
    /// <param name="environment">The located Blender and the writer's execution limits.</param>
    /// <param name="executable">The writer's pinned executable, or null.</param>
    /// <param name="stagedPath">The complete staged .blend.</param>
    /// <param name="workingDirectory">The writer's temporary directory for the request and receipt.</param>
    /// <param name="token">The writer's deadline and caller cancellation.</param>
    /// <returns>The measurement of every clip, within the limit or not, with each clip's worst place.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The saved structure is refused, nothing was compared, or a position is not finite.
    /// </exception>
    /// <exception cref="InvalidDataException">
    ///     Sampling failed, its receipt is malformed, or a rig or mesh object does not correspond to the source.
    /// </exception>
    internal Task<BlendSavedPoseMeasurement> MeasureAsync(BlendWriterEnvironment environment,
        BlendExecutableLease? executable, string stagedPath, string workingDirectory, CancellationToken token)
    {
        return BlendSavedPoseSampler.SampleAsync<BlendSavedPoseMeasurement>(environment, executable, stagedPath,
            workingDirectory, Request, Measure, token);
    }

    /// <summary>Compares every sampled saved vertex with its source vertex at the same time, clip by clip.</summary>
    /// <param name="receipt">The receipt answering <see cref="Request" />, positioned at its first time block.</param>
    /// <param name="token">Cancels evaluation and reading.</param>
    /// <returns>One measured scan per requested clip, in request order, with its worst place and object.</returns>
    /// <exception cref="InvalidOperationException">
    ///     A position is not finite in the source or the saved file, naming side, instance, vertex, clip, time and
    ///     object; or a clip compared no vertex, or no clip was requested.
    /// </exception>
    /// <exception cref="InvalidDataException">A rig or mesh object does not correspond to the source.</exception>
    internal BlendSavedPoseMeasurement Measure(BlendSavedPoseReceipt receipt, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (!ReferenceEquals(receipt.Request, Request))
        {
            throw new ArgumentException("The receipt answers another saved-pose request.", nameof(receipt));
        }

        RequireRigs(receipt);
        var evaluator = Route == BlendExportRoute.DirectActions
            ? ScenePoseEvaluator.CreateRetainingSourceGeometry(_source, useSourceCoordinates: true, token)
            : ScenePoseEvaluator.CreateSourceSpace(_source, token);
        var pose = evaluator.CreateWorkspace(_source.DefaultSceneIndex, token);
        var pairs = Pair(receipt, pose, token);
        var largest = pairs.Length == 0 ? 0 : pairs.Max(static pair => pair.Map.Length);
        var converted = new Vector3[largest];
        var candidate = new Vector3[largest];
        var saved = new Vector3[receipt.VertexCount];
        var measured = new BlendSavedPoseMeasurement.Clip[Request.Clips.Count];
        for (var index = 0; index < measured.Length; index++)
        {
            var clip = Request.Clips[index];
            var scan = new SceneVertexDeviationScan(LimitMetres * _optionScale, _optionScale);
            foreach (var seconds in clip.Times)
            {
                token.ThrowIfCancellationRequested();
                evaluator.EvaluateClip(pose, clip.ClipIndex, seconds, token);
                receipt.ReadBlock(saved, token);
                foreach (var pair in pairs)
                {
                    var positions = pose.GetWorldPositions(pair.Instance).Span;
                    var count = pair.Map.Length;
                    if (positions.Length != count)
                    {
                        throw new InvalidDataException("A source draw changed its vertex count while sampling.");
                    }

                    for (var vertex = 0; vertex < count; vertex++)
                    {
                        converted[vertex] = Place(positions[vertex]);
                        candidate[vertex] = saved[pair.Offset + pair.Map[vertex]];
                    }

                    _ = scan.Observe(clip.ClipIndex, seconds, pair.Instance, converted.AsSpan(0, count),
                        candidate.AsSpan(0, count));
                }
            }

            // A non-finite position or a clip that compared nothing is a failure to measure: refuse at the end of
            // that clip. A miss is a measurement, so the next clip is sampled.
            ThrowIfUnmeasured(scan, pairs);
            // A measured scan compared a finite pair, so its worst instance belongs to one of the pairs.
            var worst = Array.FindIndex(pairs, pair => pair.Instance == scan.WorstInstanceIndex);
            measured[index] = new BlendSavedPoseMeasurement.Clip(clip.ClipIndex,
                Shorten(_source.Animations[clip.ClipIndex].Name), scan, pose.Instances[scan.WorstInstanceIndex],
                Shorten(pairs[worst].Name));
        }

        receipt.RequireEnd();
        if (measured.Length == 0)
        {
            throw new InvalidOperationException(
                "No clip of the saved file was sampled, so no vertex was compared and the file is not accepted.");
        }

        return new BlendSavedPoseMeasurement(measured, _optionScale, BlendSavedPoseRows.Prefix(Route));
    }

    /// <summary>Builds the check for a request and refuses an oversized one before Blender runs.</summary>
    private static BlendSavedPoseAcceptance ForRequest(ModelDocument source, double optionScale,
        BlendSavedPoseRequest request, CancellationToken token)
    {
        var matrix = BlenderPackageRootManifest.FromDocument(source, optionScale).Matrix;
        var root = new double[16];
        for (var index = 0; index < root.Length; index++)
        {
            root[index] = matrix[index];
        }

        // Refuse an oversized check before Blender runs, from the vertex count the importer will create.
        var vertices = SavedVertexCount(source, token);
        var bytes = BlendSavedPoseReceipt.ReceiptBytes(request.TimeCount, vertices, vertices * 16);
        if (vertices > BlendSavedPoseReceipt.MaximumVertices || bytes > BlendSavedPoseReceipt.MaximumReceiptBytes)
        {
            throw new NotSupportedException(string.Format(CultureInfo.InvariantCulture,
                "Sampling the saved file needs {0} times x {1} vertices x 12 bytes, beyond the saved-pose bound of " +
                "{2} bytes and {3} vertices.", request.TimeCount, vertices, BlendSavedPoseReceipt.MaximumReceiptBytes,
                BlendSavedPoseReceipt.MaximumVertices));
        }

        return new BlendSavedPoseAcceptance(source, optionScale, root, request);
    }

    /// <summary>Counts the vertices the importer creates: one per distinct point when welded, else one each.</summary>
    private static long SavedVertexCount(ModelDocument source, CancellationToken token)
    {
        long total = 0;
        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }

            foreach (var primitive in source.Meshes[mesh].Primitives)
            {
                total += primitive.PointIndices is { } points
                    ? points.Values.Distinct().Count()
                    : primitive.Vertices.Count;
            }
        }

        return total;
    }

    /// <summary>Requires exactly one rig of the route per source skin.</summary>
    /// <exception cref="InvalidDataException">A skin has no rig or the file has a rig of no skin.</exception>
    private void RequireRigs(BlendSavedPoseReceipt receipt)
    {
        var found = receipt.RigSkinIndices;
        if (found.Count != _source.Skins.Count || found.Where((skin, index) => skin != index).Any())
        {
            throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                "The saved file has rigs for skins [{0}], not one for each of the source's {1} skins.",
                string.Join(", ", found), _source.Skins.Count));
        }
    }

    /// <summary>Pairs every saved mesh object with a default-scene source draw and builds its vertex map.</summary>
    /// <exception cref="InvalidDataException">An object or a source draw has no counterpart.</exception>
    private Pairing[] Pair(BlendSavedPoseReceipt receipt, ScenePoseWorkspace pose, CancellationToken token)
    {
        var instances = new Dictionary<(int Node, int Primitive), int>();
        for (var index = 0; index < pose.Instances.Count; index++)
        {
            var instance = pose.Instances[index];
            instances[(instance.NodeIndex, instance.PrimitiveIndex)] = index;
        }

        var claimed = new bool[pose.Instances.Count];
        var pairs = new List<Pairing>(receipt.Objects.Count);
        foreach (var saved in receipt.Objects)
        {
            token.ThrowIfCancellationRequested();
            if (saved.NodeIndex is not { } node || saved.MeshIndex is not { } mesh ||
                saved.PrimitiveIndex is not { } primitive)
            {
                throw Uncorresponded(saved, "carries no complete mt_node_index, mt_mesh_index and mt_primitive_index");
            }

            if ((uint)node >= (uint)_source.Nodes.Count || _source.Nodes[node].MeshIndex != mesh ||
                (uint)primitive >= (uint)_source.Meshes[mesh].Primitives.Count || saved.DataMeshIndex != mesh ||
                saved.DataPrimitiveIndex != primitive)
            {
                throw Uncorresponded(saved, string.Format(CultureInfo.InvariantCulture,
                    "names node {0}, mesh {1}, primitive {2}, which the source does not draw that way", node, mesh,
                    primitive));
            }

            if (saved.RigSkinIndex != _source.Nodes[node].SkinIndex)
            {
                throw Uncorresponded(saved, "is not deformed by the rig of its node's skin");
            }

            if (!instances.TryGetValue((node, primitive), out var match))
            {
                throw Uncorresponded(saved, string.Format(CultureInfo.InvariantCulture,
                    "draws node {0}, which the default scene does not reach, so its source pose is not evaluated",
                    node));
            }

            if (claimed[match])
            {
                throw Uncorresponded(saved, "repeats a draw that another mesh object already carries");
            }

            claimed[match] = true;
            pairs.Add(new Pairing(match, saved.Name, saved.Offset,
                Map(saved, _source.Meshes[mesh].Primitives[primitive], token)));
        }

        var missing = Array.IndexOf(claimed, false);
        if (missing >= 0)
        {
            var instance = pose.Instances[missing];
            throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                "The saved file has no mesh object for node {0}, primitive {1}, so its vertices cannot be compared.",
                instance.NodeIndex, instance.PrimitiveIndex));
        }

        return pairs.ToArray();
    }

    /// <summary>Maps each source vertex to its Blender vertex and checks the stored rest positions.</summary>
    /// <returns>For each source vertex, the Blender vertex index within the object.</returns>
    /// <exception cref="InvalidDataException">The object's vertices do not correspond to the primitive's.</exception>
    private static int[] Map(BlendSavedPoseReceipt.SavedObject saved, ScenePrimitive primitive,
        CancellationToken token)
    {
        var vertices = primitive.Vertices;
        var map = new int[vertices.Count];
        if (primitive.PointIndices is { } points)
        {
            if (saved.Points is not { } identities)
            {
                throw Uncorresponded(saved, saved.Welded
                    ? "lost its mt_point_index attribute in evaluation"
                    : "has no mt_point_index attribute although its source primitive welds points");
            }

            var blender = new Dictionary<int, int>(identities.Length);
            for (var vertex = 0; vertex < identities.Length; vertex++)
            {
                if (!blender.TryAdd(identities[vertex], vertex))
                {
                    throw Uncorresponded(saved, "repeats a point identity");
                }
            }

            var used = new HashSet<int>();
            for (var vertex = 0; vertex < map.Length; vertex++)
            {
                token.ThrowIfCancellationRequested();
                var point = points.Values[vertex];
                if (!blender.TryGetValue(point, out map[vertex]))
                {
                    throw Uncorresponded(saved, string.Format(CultureInfo.InvariantCulture,
                        "has no vertex for source point {0}", point));
                }

                used.Add(point);
            }

            if (used.Count != identities.Length)
            {
                throw Uncorresponded(saved, "has vertices for points its source primitive does not use");
            }
        }
        else
        {
            if (saved.Welded || saved.Points is not null || saved.VertexCount != map.Length)
            {
                throw Uncorresponded(saved, "is welded or has another vertex count than its unwelded source primitive");
            }

            for (var vertex = 0; vertex < map.Length; vertex++)
            {
                map[vertex] = vertex;
            }
        }

        for (var vertex = 0; vertex < map.Length; vertex++)
        {
            // The importer stores the exact Float32 source position of the point's first vertex, and welds only
            // vertices whose positions are equal, so every mapped source vertex must equal the stored co.
            if (saved.Rest[map[vertex]] != vertices[vertex].Position)
            {
                throw Uncorresponded(saved, string.Format(CultureInfo.InvariantCulture,
                    "stores another rest position at Blender vertex {0} than source vertex {1}", map[vertex], vertex));
            }
        }

        return map;
    }

    /// <summary>Moves a source-space position into the saved file's world by the package root matrix.</summary>
    /// <remarks>Row-vector convention, v' = v x M, translation in elements 12 to 14; binary64, rounded once.</remarks>
    private Vector3 Place(Vector3 value)
    {
        double x = value.X, y = value.Y, z = value.Z;
        var m = _root;
        return new Vector3((float)(x * m[0] + y * m[4] + z * m[8] + m[12]),
            (float)(x * m[1] + y * m[5] + z * m[9] + m[13]), (float)(x * m[2] + y * m[6] + z * m[10] + m[14]));
    }

    /// <summary>
    ///     Refuses a clip scan that did not measure the file, adding the Blender object that holds a non-finite
    ///     position.
    /// </summary>
    private void ThrowIfUnmeasured(SceneVertexDeviationScan scan, Pairing[] pairs)
    {
        try
        {
            scan.ThrowIfUnmeasured(clip => Shorten(_source.Animations[clip].Name));
        }
        catch (InvalidOperationException error)
        {
            if (!scan.HasNonFinite)
            {
                throw;
            }

            var at = Array.FindIndex(pairs, pair => pair.Instance == scan.NonFiniteInstanceIndex);
            if (at < 0)
            {
                throw;
            }

            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                "{0} (Blender mesh object '{1}').", error.Message, Shorten(pairs[at].Name)), error);
        }
    }

    /// <summary>Builds the refusal for a mesh object whose vertices cannot be paired with the source.</summary>
    private static InvalidDataException Uncorresponded(BlendSavedPoseReceipt.SavedObject saved, string reason)
    {
        return new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
            "Blender mesh object '{0}' {1}, so its vertices cannot be paired with the source and the saved file is " +
            "not accepted.", Shorten(saved.Name), reason));
    }

    /// <summary>Bounds a name quoted in a message.</summary>
    private static string Shorten(string name)
    {
        return name.Length <= MaximumNameLength ? name : name[..MaximumNameLength] + "...";
    }

    /// <summary>One saved mesh object paired with its source draw.</summary>
    /// <param name="Instance">The source workspace instance.</param>
    /// <param name="Name">The Blender object name.</param>
    /// <param name="Offset">The object's first vertex within a time block.</param>
    /// <param name="Map">For each source vertex, its Blender vertex within the object.</param>
    private readonly record struct Pairing(int Instance, string Name, int Offset, int[] Map);
}
