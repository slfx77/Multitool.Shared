// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Compares the receipts of one saved-pose check with the source, run after run, and builds the measurement once
///     every requested time has been read.
/// </summary>
/// <remarks>
///     <para>
///         A check is sampled in one or more Blender runs (<see cref="BlendSavedPoseRuns" />). Every run's
///         receipt must name the same mesh objects with the same correspondence, and the runs must deliver the clips
///         and times of the full request exactly, in order; each clip keeps one position scan and, when normals are
///         read, one normal scan across runs. A clip is refused at the end of its last time if it compared no vertex or
///         saw a non-finite position.
///     </para>
///     <para>
///         Correspondence (positions): each saved mesh object carries mt_node_index, mt_mesh_index and
///         mt_primitive_index on the object and its mesh datablock, and is paired with the default-scene source draw
///         of that node and primitive. An unwelded primitive keeps its vertex order, so Blender vertex k is source
///         vertex k; a welded one has one Blender vertex per distinct source point, named by mt_point_index. The
///         stored rest co of every Blender vertex must equal the position of every source vertex mapped to it. The
///         deforming rig must be the rig of the node's skin: mt_source_rig on the direct route, the Armature
///         modifier's object on the other routes. Correspondence (normals): <see cref="BlendSavedPoseNormals" />.
///     </para>
///     <para>
///         Source evaluator: the direct route uses
///         <see cref="ScenePoseEvaluator.CreateRetainingSourceGeometry" /> with source coordinates kept; the
///         matrix-controller route <see cref="ScenePoseEvaluator.CreateSourceSpace" />; the ordinary route the
///         source-space evaluator unless a primitive declares point identities, faces or attributes, which only the
///         geometry-retaining evaluator admits. Positions in source coordinates are moved into the saved file's world
///         by the package root matrix in binary64 and rounded once to Float32.
///     </para>
/// </remarks>
internal sealed class BlendSavedPoseSession
{
    private const int MaximumNameLength = 256;

    private readonly ModelDocument _source;
    private readonly double _optionScale;
    private readonly double[] _root;
    private readonly BlendSavedPoseRequest _request;
    private readonly ScenePoseEvaluator _evaluator;
    private readonly ScenePoseWorkspace _pose;
    private readonly BlendSavedPoseNormals? _normals;
    private readonly SceneVertexDeviationScan[] _positionScans;
    private readonly BlendSavedNormalScan?[] _normalScans;
    private Pairing[]? _pairs;
    private BlendRuntimeIdentity? _runtime;
    private Vector3[] _converted = [];
    private Vector3[] _candidate = [];
    private Vector3[] _saved = [];
    private int[] _corners = [];
    private Vector3[] _savedNormals = [];
    private int _clip;
    private int _time;
    private int _flatDraws;
    private int _weldedDraws;

    /// <summary>Prepares the source pose for a check.</summary>
    /// <param name="source">The exact document being exported.</param>
    /// <param name="optionScale">The finite positive output scale.</param>
    /// <param name="root">The package root matrix, 16 row-major row-vector components.</param>
    /// <param name="request">The full request every run answers part of.</param>
    /// <param name="token">Cancels evaluator preparation.</param>
    /// <exception cref="InvalidDataException">The source evaluator refuses the document.</exception>
    internal BlendSavedPoseSession(ModelDocument source, double optionScale, double[] root,
        BlendSavedPoseRequest request, CancellationToken token)
    {
        _source = source;
        _optionScale = optionScale;
        _root = root;
        _request = request;
        _evaluator = CreateEvaluator(source, request.Route, token);
        _pose = _evaluator.CreateWorkspace(source.DefaultSceneIndex, token);
        _normals = request.Normals ? new BlendSavedPoseNormals(source, root) : null;
        _positionScans = new SceneVertexDeviationScan[request.Clips.Count];
        _normalScans = new BlendSavedNormalScan?[request.Clips.Count];
        for (var index = 0; index < _positionScans.Length; index++)
        {
            _positionScans[index] = new SceneVertexDeviationScan(BlendSavedPoseAcceptance.LimitMetres * optionScale,
                optionScale);
            _normalScans[index] = request.Normals ? new BlendSavedNormalScan() : null;
        }
    }

    /// <summary>Creates the source evaluator a route compares with.</summary>
    /// <param name="source">The exact document.</param>
    /// <param name="route">The route that built the saved file.</param>
    /// <param name="token">Cancels preparation.</param>
    /// <returns>The evaluator, in source coordinates.</returns>
    /// <exception cref="InvalidDataException">The evaluator refuses the document.</exception>
    internal static ScenePoseEvaluator CreateEvaluator(ModelDocument source, BlendExportRoute route,
        CancellationToken token)
    {
        var retain = route == BlendExportRoute.DirectActions ||
                     (route == BlendExportRoute.Ordinary && source.Meshes.Any(static mesh =>
                         mesh.Primitives.Any(static primitive => primitive.PointIndices is not null ||
                                                                 primitive.Faces is not null ||
                                                                 primitive.Attributes.Count != 0)));
        return retain
            ? ScenePoseEvaluator.CreateRetainingSourceGeometry(source, useSourceCoordinates: true, token)
            : ScenePoseEvaluator.CreateSourceSpace(source, token);
    }

    /// <summary>Compares every time block of one run's receipt.</summary>
    /// <param name="receipt">A receipt answering the next run, positioned at its first time block.</param>
    /// <param name="token">Cancels evaluation and reading.</param>
    /// <exception cref="InvalidOperationException">
    ///     A position is not finite, a clip compared no vertex, or the run does not continue the full request.
    /// </exception>
    /// <exception cref="InvalidDataException">
    ///     A rig or mesh object does not correspond to the source, or a later run reports another Blender.
    /// </exception>
    internal void Consume(BlendSavedPoseReceipt receipt, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        // Every run of one check samples the same file in the same executable, so its measured rows name one Blender.
        if (_runtime is not null && _runtime != receipt.Runtime)
        {
            throw new InvalidDataException("A later sampling run of the saved file reported another Blender.");
        }

        _runtime = receipt.Runtime;
        RequireRigs(receipt);
        var pairs = Pair(receipt, token);
        if (_pairs is null)
        {
            _pairs = pairs;
            var largest = pairs.Length == 0 ? 0 : pairs.Max(static pair => pair.Map.Length);
            _converted = new Vector3[largest];
            _candidate = new Vector3[largest];
            _saved = new Vector3[receipt.VertexCount];
            _corners = new int[receipt.CornerCount];
            _savedNormals = new Vector3[receipt.CornerCount];
            _flatDraws = pairs.Count(pair => !pair.Normals && Primitive(pair).NormalMode == SceneNormalMode.Flat);
            _weldedDraws = pairs.Count(pair => !pair.Normals && Primitive(pair) is
            {
                NormalMode: SceneNormalMode.Vertex, PointIndices: not null
            });
        }
        else if (!SameObjects(_pairs, pairs) || _saved.Length != receipt.VertexCount ||
                 _corners.Length != receipt.CornerCount)
        {
            throw new InvalidDataException("A later sampling run of the saved file saw other mesh objects.");
        }

        foreach (var slice in receipt.Request.Clips)
        {
            for (var sample = 0; sample < slice.Times.Length; sample++)
            {
                var seconds = slice.Times[sample];
                RequireNext(slice.ClipIndex, seconds);
                Compare(receipt, _clip, seconds, token);
                Advance();
            }
        }

        receipt.RequireEnd();
    }

    /// <summary>Builds the measurement once every requested time has been compared.</summary>
    /// <param name="token">Cancels nothing long; kept for symmetry with the other steps.</param>
    /// <returns>One measured clip per requested clip, in request order.</returns>
    /// <exception cref="InvalidOperationException">A time was not sampled, or no clip was requested.</exception>
    internal BlendSavedPoseMeasurement Finish(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_clip != _request.Clips.Count)
        {
            throw new InvalidOperationException("The sampling runs did not deliver every requested time.");
        }

        if (_request.Clips.Count == 0 || _pairs is null)
        {
            throw new InvalidOperationException(
                "No clip of the saved file was sampled, so no vertex was compared and the file is not accepted.");
        }

        var measured = new BlendSavedPoseMeasurement.Clip[_request.Clips.Count];
        for (var index = 0; index < measured.Length; index++)
        {
            var clip = _request.Clips[index];
            var scan = _positionScans[index];
            var worst = Array.FindIndex(_pairs, pair => pair.Instance == scan.WorstInstanceIndex);
            var normals = _normalScans[index];
            var normalObject = normals is { HasWorst: true }
                ? Shorten(_pairs[Array.FindIndex(_pairs, pair => pair.Instance == normals.WorstInstanceIndex)].Name)
                : null;
            measured[index] = new BlendSavedPoseMeasurement.Clip(clip.ClipIndex,
                Shorten(_source.Animations[clip.ClipIndex].Name), scan, _pose.Instances[scan.WorstInstanceIndex],
                Shorten(_pairs[worst].Name), normals, normalObject);
        }

        return new BlendSavedPoseMeasurement(measured, _optionScale, BlendSavedPoseRows.Prefix(_request.Route),
            _request.Normals ? NormalCoverage() : null)
        {
            Runtime = _runtime
        };
    }

    /// <summary>Evaluates the source at one time and compares one time block with it.</summary>
    private void Compare(BlendSavedPoseReceipt receipt, int clipPosition, float seconds, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var clipIndex = _request.Clips[clipPosition].ClipIndex;
        _evaluator.EvaluateClip(_pose, clipIndex, seconds, token);
        receipt.ReadBlock(_saved, _corners, _savedNormals, token);
        var scan = _positionScans[clipPosition];
        _normals?.BeginTime();
        foreach (var pair in _pairs!)
        {
            var positions = _pose.GetWorldPositions(pair.Instance).Span;
            var count = pair.Map.Length;
            if (positions.Length != count)
            {
                throw new InvalidDataException("A source draw changed its vertex count while sampling.");
            }

            for (var vertex = 0; vertex < count; vertex++)
            {
                _converted[vertex] = Place(positions[vertex]);
                _candidate[vertex] = _saved[pair.Offset + pair.Map[vertex]];
            }

            _ = scan.Observe(clipIndex, seconds, pair.Instance, _converted.AsSpan(0, count),
                _candidate.AsSpan(0, count));
            if (pair.Normals && _normals is not null)
            {
                _normals.Observe(_normalScans[clipPosition]!, seconds, _pose, pair.Instance,
                    _corners.AsSpan(pair.CornerOffset, pair.CornerCount),
                    _savedNormals.AsSpan(pair.CornerOffset, pair.CornerCount), token);
            }
        }
    }

    /// <summary>Requires the next delivered time to be the next requested one.</summary>
    private void RequireNext(int clipIndex, float seconds)
    {
        if (_clip >= _request.Clips.Count || _request.Clips[_clip].ClipIndex != clipIndex ||
            BitConverter.SingleToUInt32Bits(_request.Clips[_clip].Times[_time]) !=
            BitConverter.SingleToUInt32Bits(seconds))
        {
            throw new InvalidOperationException("A sampling run does not continue the requested clips and times.");
        }
    }

    /// <summary>Moves to the next requested time and refuses a finished clip that did not measure the file.</summary>
    private void Advance()
    {
        _time++;
        if (_time < _request.Clips[_clip].Times.Length)
        {
            return;
        }

        // A non-finite position or a clip that compared nothing is a failure to measure: refuse at the end of that
        // clip. A miss is a measurement, so the next clip is sampled.
        ThrowIfUnmeasured(_positionScans[_clip]);
        _clip++;
        _time = 0;
    }

    /// <summary>States which draws' normals are compared and why the others are not.</summary>
    private string NormalCoverage()
    {
        var compared = _pairs!.Count(static pair => pair.Normals);
        return string.Format(CultureInfo.InvariantCulture,
            "Normals are compared on {0} of {1} draws; {2} flat-shaded draw(s) derive their normals from the posed " +
            "positions the position row measures, and {3} welded draw(s) keep the corners of several source vertices " +
            "on one Blender vertex, so a corner cannot name its source normal.", compared, _pairs.Length, _flatDraws,
            _weldedDraws);
    }

    /// <summary>The source primitive of a pairing.</summary>
    private ScenePrimitive Primitive(Pairing pair)
    {
        var instance = _pose.Instances[pair.Instance];
        return _source.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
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
    private Pairing[] Pair(BlendSavedPoseReceipt receipt, CancellationToken token)
    {
        var instances = new Dictionary<(int Node, int Primitive), int>();
        for (var index = 0; index < _pose.Instances.Count; index++)
        {
            var instance = _pose.Instances[index];
            instances[(instance.NodeIndex, instance.PrimitiveIndex)] = index;
        }

        var claimed = new bool[_pose.Instances.Count];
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

            var source = _source.Meshes[mesh].Primitives[primitive];
            var normals = _request.Normals && source.NormalMode == SceneNormalMode.Vertex &&
                          source.PointIndices is null;
            if (saved.NormalsRead != normals)
            {
                throw Uncorresponded(saved, saved.NormalsRead
                    ? "reports corner normals for a draw whose source has no unwelded Vertex normals"
                    : "reports no corner normals for a draw whose source has unwelded Vertex normals");
            }

            claimed[match] = true;
            pairs.Add(new Pairing(match, saved.Name, saved.Offset, Map(saved, source, token), normals,
                saved.CornerOffset, normals ? saved.CornerCount : 0));
        }

        var missing = Array.IndexOf(claimed, false);
        if (missing >= 0)
        {
            var instance = _pose.Instances[missing];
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

    /// <summary>Whether a later run paired the same objects the same way.</summary>
    private static bool SameObjects(Pairing[] first, Pairing[] later)
    {
        if (first.Length != later.Length)
        {
            return false;
        }

        for (var index = 0; index < first.Length; index++)
        {
            var (a, b) = (first[index], later[index]);
            if (a.Instance != b.Instance || a.Name != b.Name || a.Offset != b.Offset || a.Normals != b.Normals ||
                a.CornerOffset != b.CornerOffset || a.CornerCount != b.CornerCount ||
                !a.Map.AsSpan().SequenceEqual(b.Map))
            {
                return false;
            }
        }

        return true;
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
    private void ThrowIfUnmeasured(SceneVertexDeviationScan scan)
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

            var at = Array.FindIndex(_pairs!, pair => pair.Instance == scan.NonFiniteInstanceIndex);
            if (at < 0)
            {
                throw;
            }

            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                "{0} (Blender mesh object '{1}').", error.Message, Shorten(_pairs![at].Name)), error);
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
    /// <param name="Normals">Whether the object's corner normals are compared.</param>
    /// <param name="CornerOffset">The object's first corner within a time block's corner buffers.</param>
    /// <param name="CornerCount">The object's compared corner count, zero when its normals are not compared.</param>
    private readonly record struct Pairing(int Instance, string Name, int Offset, int[] Map, bool Normals,
        int CornerOffset, int CornerCount);
}
