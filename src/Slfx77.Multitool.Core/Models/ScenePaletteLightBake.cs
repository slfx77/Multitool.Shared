// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Lowers a document's palette light programs to unlit variant materials over derived indexed PNGs.</summary>
/// <remarks>
///     <para>
///         At a stated state and moment every programmed triangle takes one (row, level) pair; triangles sharing a pair
///         share a variant material whose image is the base PNG with every index kept and its palette replaced by that
///         pair's colors. Constant and Instance rows are exact. A Vertex row whose three vertex rows agree is exact (its
///         interpolated value lies between the clamped vertex values and every floor is monotone); a Perspective Vertex
///         row that varies is split along its integer-row iso-lines within the split budget, each piece exact; otherwise
///         the triangle takes its centroid row with a proved bound over the vertex row range. Pixel rows have no proved
///         bound: they take the centroid row and report observed errors at the vertices and 16 interior samples, called
///         observed, never a bound. Posts at a stated eye follow the same rules over the reachable levels (view depth is
///         affine over a triangle, so its range is the vertex range); a triangle whose level range spans more than 65,536
///         steps is not walked and has no proved bound, reported in its own row. Every count is of source triangles: a
///         split triangle counts once, by its least exact piece.
///     </para>
///     <para>
///         Static drops what needs a camera: eye-attached lights, eye ranges, view-depth terms, grid bonuses and posts,
///         each reported. A programmed mesh drawn by more than one node is left as its fallback and counted unsupported,
///         because its triangles would need a row per node. Node worlds compose local transforms from the scenes' roots.
///         Output primitives carry no attribute streams, face lists, tangents or additional texture coordinate sets
///         (the variant reads UV0 only).
///     </para>
/// </remarks>
public static class ScenePaletteLightBake
{
    /// <summary>The interior barycentric samples (a 16-point grid strictly inside the triangle).</summary>
    private static readonly Vector3[] InteriorSamples = BuildSamples();

    /// <summary>Bakes a document.</summary>
    /// <param name="document">The document.</param>
    /// <param name="resolve">Resolves environment ids.</param>
    /// <param name="stateId">The state every environment is baked in.</param>
    /// <param name="moment">Static, or a stated uncorrected camera.</param>
    /// <param name="splitBudget">The largest output-to-input triangle ratio splitting may reach per primitive.</param>
    /// <param name="cancellationToken">Cancels between primitives.</param>
    /// <returns>The baked document and its fidelity counts.</returns>
    /// <exception cref="ArgumentException">A state does not exist in a program's environment.</exception>
    /// <exception cref="InvalidDataException">The document fails palette light validation.</exception>
    public static ScenePaletteLightBakeResult Bake(ModelDocument document,
        Func<string, ScenePaletteLightEnvironment?> resolve, string stateId, ScenePaletteLightBakeMoment moment,
        double splitBudget = 9, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(resolve);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateId);
        ArgumentNullException.ThrowIfNull(moment);
        ScenePaletteLightValidation.Validate(document, resolve);
        var worlds = NodeWorlds(document, out var parents);
        var users = new Dictionary<int, List<int>>();
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            if (document.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            if (!users.TryGetValue(mesh, out var list))
            {
                users[mesh] = list = [];
            }

            list.Add(node);
        }

        var context = new Context(document, moment);
        var meshes = document.Meshes.ToArray();
        for (var meshIndex = 0; meshIndex < meshes.Length; meshIndex++)
        {
            var mesh = meshes[meshIndex];
            var primitives = new List<ScenePrimitive>();
            var changed = false;
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var primitive = mesh.Primitives[primitiveIndex];
                if (primitive.MaterialIndex is not { } materialIndex ||
                    document.Materials[materialIndex].Source?.PaletteLight is not { } program)
                {
                    primitives.Add(primitive);
                    continue;
                }

                changed = true;
                var triangles = primitive.Indices.Count / 3;
                var environment = resolve(program.Environment)!;
                var state = environment.StateIndex(stateId);
                if (state < 0)
                {
                    throw new ArgumentException($"The state {stateId} is not in the environment {environment.Id}.",
                        nameof(stateId));
                }

                if (!users.TryGetValue(meshIndex, out var nodes) || nodes.Count != 1)
                {
                    context.SharedTriangles += triangles;
                    context.SharedMeshes++;
                    primitives.Add(primitive);
                    continue;
                }

                var placement = FindPlacement(document, parents, nodes[0], environment);
                primitives.AddRange(BakePrimitive(context, primitive, materialIndex, program, environment, state,
                    worlds[nodes[0]], placement, mesh.Name, primitiveIndex, splitBudget));
            }

            if (changed)
            {
                meshes[meshIndex] = new SceneMesh(mesh.Name, primitives, mesh.ExtrasJson, mesh.MorphWeights);
            }
        }

        var diagnostics = document.Diagnostics.ToList();
        diagnostics.AddRange(context.Rows(stateId));
        var result = new ModelDocument(document.SourceFormat, document.Name, document.Scenes, document.Nodes, meshes,
                context.Materials, context.Images, document.Samplers, document.Animations, document.DefaultSceneIndex,
                document.SourceIdentity, document.ExtrasJson, document.Skins, diagnostics, document.Units,
                document.SourceBasis, document.NativeStates, document.LayerSets, document.Palettes, document.Cameras)
            { SourceProvenance = document.SourceProvenance, ReflectedFaces = document.ReflectedFaces };
        return new ScenePaletteLightBakeResult(result, context.Exact, context.Approximated, context.Unsupported,
            context.ProvedDifference, context.ObservedDifference);
    }

    /// <summary>Bakes one programmed primitive into one primitive per (row, level) group.</summary>
    private static IEnumerable<ScenePrimitive> BakePrimitive(Context context, ScenePrimitive primitive,
        int materialIndex, ScenePaletteLightProgram program, ScenePaletteLightEnvironment environment, int state,
        Matrix4x4 world, ScenePaletteLightPlacement? placement, string meshName, int primitiveIndex,
        double splitBudget)
    {
        if (context.Moment.IsStatic)
        {
            (program, environment, var dropped) = StaticForm(program, environment);
            context.Dropped.UnionWith(dropped);
        }

        var evaluator = new ScenePaletteLightEvaluator(environment);
        var image = environment.Images[program.BaseImageDigest];
        var used = UsedIndices(image);
        var cursor = new Cursor(primitive, placement, meshName, primitiveIndex);
        var eyeWorld = context.Moment.Eye ?? Vector3.Zero;
        var eye = environment.ToEngine(eyeWorld);
        var scale = (float)environment.EngineScale;
        var worldPositions = primitive.Vertices.Select(vertex => Vector3.Transform(vertex.Position, world)).ToArray();
        var vertices = primitive.Vertices.ToList();
        var groups = new Dictionary<(long Row, long? Level), List<int>>();
        var row = program.Row;
        var budget = (int)Math.Min(int.MaxValue, Math.Max(1, primitive.Indices.Count / 3) * splitBudget);
        var emitted = 0;

        // <summary>Projects a world-space position onto the captured view direction in engine distance units.</summary>
        // <param name="position">The transformed vertex or interpolated point in world space.</param>
        // <returns>Zero for a static bake; otherwise the eye-relative forward projection multiplied by engine scale.</returns>
        float Depth(Vector3 position)
        {
            return context.Moment.IsStatic ? 0 : Vector3.Dot(position - eyeWorld, context.Moment.Forward) * scale;
        }

        long? instanceRow = null;
        long? instanceLevel = null;
        if (row.Evaluation == ScenePaletteLightEvaluation.Instance ||
            program.Post?.Evaluation == ScenePaletteLightEvaluation.Instance)
        {
            var point = ScenePaletteLightPoint.ForInstance(environment, world, row.InstanceOffset, eyeWorld,
                context.Moment.Forward, placement);
            if (row.Evaluation == ScenePaletteLightEvaluation.Instance)
            {
                instanceRow = evaluator.RowOf(row, evaluator.Light(row, point, state), point, state);
            }

            if (program.Post?.Evaluation == ScenePaletteLightEvaluation.Instance)
            {
                instanceLevel = evaluator.PostLevel(program, point.ViewDepth, state);
            }
        }

        for (var triangle = 0; triangle < primitive.Indices.Count / 3; triangle++)
        {
            int[] corners =
            [
                primitive.Indices[triangle * 3], primitive.Indices[triangle * 3 + 1],
                primitive.Indices[triangle * 3 + 2]
            ];
            cursor.Triangle = triangle;
            var depths = corners.Select(corner => Depth(worldPositions[corner])).ToArray();
            var levels = LevelRange(evaluator, program, state, depths, instanceLevel, context.Moment.IsStatic);
            var centroidDepth = (depths[0] + depths[1] + depths[2]) / 3;
            long? level = null;
            if (program.Post is not null && !context.Moment.IsStatic)
            {
                level = program.Post.Evaluation == ScenePaletteLightEvaluation.Instance
                    ? instanceLevel
                    : evaluator.PostLevel(program, centroidDepth, state);
            }

            switch (row.Evaluation)
            {
                case ScenePaletteLightEvaluation.Constant:
                case ScenePaletteLightEvaluation.Instance:
                {
                    var value = instanceRow ?? ConstantRow(evaluator, row, cursor, corners[0], eye, state);
                    context.Count(
                        Classify(context, program, evaluator, state, used, value, value, value, level, levels));
                    Add(groups, (value, level), corners);
                    break;
                }
                case ScenePaletteLightEvaluation.Vertex:
                {
                    var lights = corners.Select(corner => (double)VertexLight(evaluator, row, cursor, corner,
                            environment.ToEngine(worldPositions[corner]), Depth(worldPositions[corner]), eye, state))
                        .ToArray();
                    var rows = lights.Select(light => evaluator.RowOfInterpolated(row, light,
                        Point(cursor, corners[0], Vector3.Zero, 0, eye), state)).ToArray();
                    var low = rows.Min();
                    var high = rows.Max();
                    if (low != high && row.Interpolation == ScenePaletteLightInterpolation.Perspective &&
                        emitted < budget)
                    {
                        var pieces = Split(vertices, corners, lights, row.Shift);
                        emitted += pieces.Count;
                        // The source triangle counts once, by its least exact piece.
                        var worst = Fidelity.Exact;
                        foreach (var piece in pieces)
                        {
                            var middle = (piece.Light[0] + piece.Light[1] + piece.Light[2]) / 3;
                            var value = evaluator.RowOfInterpolated(row, middle,
                                Point(cursor, corners[0], Vector3.Zero, 0, eye), state);
                            var fidelity = Classify(context, program, evaluator, state, used, value, value, value,
                                level,
                                levels);
                            if (fidelity > worst)
                            {
                                worst = fidelity;
                            }

                            Add(groups, (value, level), piece.Corners);
                        }

                        context.Count(worst);
                        break;
                    }

                    var centroid = evaluator.RowOfInterpolated(row, (lights[0] + lights[1] + lights[2]) / 3,
                        Point(cursor, corners[0], Vector3.Zero, 0, eye), state);
                    context.Count(Classify(context, program, evaluator, state, used, centroid, low, high, level,
                        levels));
                    Add(groups, (centroid, level), corners);
                    break;
                }
                default:
                {
                    var samples = new List<long>();
                    for (var sample = -3; sample < InteriorSamples.Length; sample++)
                    {
                        var weights = sample < 0
                            ? new Vector3(sample == -3 ? 1 : 0, sample == -2 ? 1 : 0, sample == -1 ? 1 : 0)
                            : InteriorSamples[sample];
                        cursor.Weights = weights;
                        var position = worldPositions[corners[0]] * weights.X + worldPositions[corners[1]] * weights.Y +
                                       worldPositions[corners[2]] * weights.Z;
                        var point = Point(cursor, -1, environment.ToEngine(position), Depth(position), eye);
                        samples.Add(evaluator.RowOf(row, evaluator.Light(row, point, state), point, state));
                    }

                    cursor.Weights = new Vector3(1f / 3);
                    var middle =
                        (worldPositions[corners[0]] + worldPositions[corners[1]] + worldPositions[corners[2]]) / 3;
                    var center = Point(cursor, -1, environment.ToEngine(middle), Depth(middle), eye);
                    var centroidRow = evaluator.RowOf(row, evaluator.Light(row, center, state), center, state);
                    cursor.Weights = null;
                    context.PixelTriangles++;
                    var observed = 0;
                    foreach (var sampled in samples)
                    {
                        observed = Math.Max(observed, Difference(context, program, evaluator, state, used, centroidRow,
                            level, sampled, sampled, levels));
                    }

                    context.ObservedDifference = Math.Max(context.ObservedDifference, observed);
                    Add(groups, (centroidRow, level), corners);
                    break;
                }
            }
        }

        foreach (var ((value, level), indices) in groups)
        {
            var material = context.Variant(materialIndex, program, evaluator, state, value, level, image);
            yield return new ScenePrimitive(primitive.Name, vertices, indices, material, primitive.ColorEncoding,
                null, primitive.ExtrasJson, normalMode: primitive.NormalMode);
        }
    }

    /// <summary>
    ///     Classifies a triangle or piece: exact, approximated with a proved bound (raising the proved difference), or
    ///     without a proved bound because its post level range is not proved.
    /// </summary>
    private static Fidelity Classify(Context context, ScenePaletteLightProgram program,
        ScenePaletteLightEvaluator evaluator, int state, bool[] used, long chosen, long low, long high, long? level,
        IReadOnlyList<long?>? levels)
    {
        if (levels is null)
        {
            return Fidelity.LevelUnproved;
        }

        if (low == high && levels.Count <= 1)
        {
            return Fidelity.Exact;
        }

        context.ProvedDifference = Math.Max(context.ProvedDifference,
            Difference(context, program, evaluator, state, used, chosen, level, low, high, levels));
        return Fidelity.Approximated;
    }

    /// <summary>The largest per-channel difference between the chosen pair and any reachable pair, over used indices.</summary>
    private static int Difference(Context context, ScenePaletteLightProgram program,
        ScenePaletteLightEvaluator evaluator, int state, bool[] used, long chosen, long? level, long low, long high,
        IReadOnlyList<long?>? levels)
    {
        var reachable = levels ?? [level];
        var key = (program.Digest, state, chosen, level, low, high, string.Join(",", reachable));
        if (context.Bounds.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var largest = 0;
        for (var texel = 0; texel < used.Length; texel++)
        {
            if (!used[texel] || texel == program.TransparentIndex)
            {
                continue;
            }

            var reference = Color(evaluator, program, texel, chosen, level, state);
            for (var row = low; row <= high; row++)
            {
                foreach (var other in reachable)
                {
                    var color = Color(evaluator, program, texel, row, other, state);
                    largest = Math.Max(largest, Math.Max(Math.Abs(color.R - reference.R),
                        Math.Max(Math.Abs(color.G - reference.G), Math.Abs(color.B - reference.B))));
                }
            }
        }

        context.Bounds[key] = largest;
        return largest;
    }

    /// <summary>One texel's color at a row and level.</summary>
    private static ScenePaletteEntry Color(ScenePaletteLightEvaluator evaluator, ScenePaletteLightProgram program,
        int texel, long row, long? level, int state)
    {
        return evaluator.Decode(program, evaluator.ApplyPost(program, evaluator.Code(program, texel, row, state), level,
            state), state);
    }

    /// <summary>The reachable post levels over a triangle's depth range, or null when no bound is proved.</summary>
    private static IReadOnlyList<long?>? LevelRange(ScenePaletteLightEvaluator evaluator,
        ScenePaletteLightProgram program, int state, float[] depths, long? instanceLevel, bool isStatic)
    {
        if (program.Post is not { } post || isStatic)
        {
            return [null];
        }

        if (post.Evaluation == ScenePaletteLightEvaluation.Instance)
        {
            return [instanceLevel];
        }

        var low = depths.Min();
        var high = depths.Max();
        var levels = new SortedSet<long>();
        var none = false;

        // <summary>Collects a reachable post level without losing the possibility of no post-processing level.</summary>
        // <param name="value">A level to insert into the captured sorted set, or null to record the no-level case.</param>
        void Note(long? value)
        {
            if (value is { } found)
            {
                levels.Add(found);
            }
            else
            {
                none = true;
            }
        }

        if (post.Kind == ScenePaletteLightPostKind.ChannelTables)
        {
            var level = post.Level;
            var start = evaluator.Resolve(level.Start!, default, state);
            var far = evaluator.Resolve(level.Far!, default, state);
            Note(evaluator.PostLevel(program, low, state));
            Note(evaluator.PostLevel(program, high, state));
            if (start != -1 && start < far && high > start && low < far)
            {
                var k = 3840f / (far - start);
                var near = Math.Max(low, start);
                var distant = Math.Min(high, far);
                var first = (long)(k * (start - distant));
                var last = (long)(k * (start - near));
                if (last - first > 65536)
                {
                    return null;
                }

                var bias = evaluator.Resolve(level.Bias!, default, state);
                var mask = evaluator.Resolve(level.Mask!, default, state);
                var shift = (int)evaluator.Resolve(level.LevelShift!, default, state);
                for (var fog = first; fog <= last; fog++)
                {
                    levels.Add(((fog + bias) & mask) >> shift);
                }
            }
        }
        else
        {
            var from = ScenePaletteLightPoint.FloorBounded(low);
            var to = ScenePaletteLightPoint.FloorBounded(high);
            if (to - from > 65536)
            {
                return null;
            }

            for (var z = from; z <= to; z++)
            {
                Note(evaluator.PostLevel(program, z, state));
            }
        }

        var result = levels.Select(static value => (long?)value).ToList();
        if (none)
        {
            result.Insert(0, null);
        }

        return result;
    }

    /// <summary>The program and environment with every camera-dependent stage dropped.</summary>
    private static (ScenePaletteLightProgram Program, ScenePaletteLightEnvironment Environment, HashSet<string> Dropped)
        StaticForm(ScenePaletteLightProgram program, ScenePaletteLightEnvironment environment)
    {
        var dropped = new HashSet<string>(StringComparer.Ordinal);
        var row = program.Row;
        var terms = new List<ScenePaletteLightTerm>();
        foreach (var term in row.Terms)
        {
            if (term.Kind is ScenePaletteLightTermKind.ViewDepthLinear or ScenePaletteLightTermKind.ChebyshevGridBonus)
            {
                dropped.Add(term.Kind.ToString());
            }
            else
            {
                terms.Add(term);
            }
        }

        if (program.Post is not null)
        {
            dropped.Add("post " + program.Post.Kind);
        }

        var staticRow = new ScenePaletteLightRow(row.Evaluation, row.Base, terms, row.Shift, row.Offset,
            row.Interpolation, row.BaseMaximum, row.Minimum, row.Maximum, row.RawFrom, row.InstanceOffset);
        var staticProgram = new ScenePaletteLightProgram(program.Rule, program.Environment, program.BaseImageDigest,
            staticRow, program.Output, program.RowTable, null, program.TransparentIndex);
        var sets = environment.LightSets.Select(set =>
        {
            if (set.EyeRange is not null)
            {
                dropped.Add("eye range");
            }

            if (set.Lights.Any(static light => light.Attachment == ScenePaletteLightAttachment.Eye))
            {
                dropped.Add("eye-attached lights");
            }

            return new ScenePaletteLightSet(set.Id,
                set.Lights.Where(static light => light.Attachment == ScenePaletteLightAttachment.Fixed));
        }).ToArray();

        // A depth scale moves vertices by the camera's depth: a camera-dependent stage, so it is dropped and said.
        if (environment.DepthScale is not null)
        {
            dropped.Add("depth scale");
        }

        var staticEnvironment = new ScenePaletteLightEnvironment(environment.Id, environment.EngineFromWorld,
            environment.States, environment.Tables, environment.Palettes, sets, environment.Scalars, null,
            environment.Placements, environment.Images.Values, environment.Revision);
        return (staticProgram, staticEnvironment, dropped);
    }

    /// <summary>A Constant row at a triangle.</summary>
    private static long ConstantRow(ScenePaletteLightEvaluator evaluator, ScenePaletteLightRow row, Cursor cursor,
        int vertex, Vector3 eye, int state)
    {
        var point = Point(cursor, vertex, Vector3.Zero, 0, eye);
        return evaluator.RowOf(row, evaluator.Light(row, point, state), point, state);
    }

    /// <summary>A Vertex row's clamped light value at a vertex.</summary>
    private static long VertexLight(ScenePaletteLightEvaluator evaluator, ScenePaletteLightRow row, Cursor cursor,
        int vertex, Vector3 position, float depth, Vector3 eye, int state)
    {
        return evaluator.Light(row, Point(cursor, vertex, position, depth, eye), state);
    }

    /// <summary>A point reading the cursor's inputs at a vertex (or interpolated when the vertex is -1).</summary>
    private static ScenePaletteLightPoint Point(Cursor cursor, int vertex, Vector3 position, float depth, Vector3 eye)
    {
        cursor.Vertex = vertex;
        var copy = cursor.Snapshot();
        return new ScenePaletteLightPoint(position, depth, eye, copy.Read, cursor.Placement);
    }

    /// <summary>Adds a triangle to a group.</summary>
    private static void Add(Dictionary<(long Row, long? Level), List<int>> groups, (long Row, long? Level) key,
        IReadOnlyList<int> corners)
    {
        if (!groups.TryGetValue(key, out var list))
        {
            groups[key] = list = [];
        }

        list.AddRange(corners);
    }

    /// <summary>Splits a triangle along the light values where floor(L) &gt;&gt; shift changes.</summary>
    private static List<(int[] Corners, double[] Light)> Split(List<SceneVertex> vertices, int[] corners,
        double[] lights, int shift)
    {
        var step = Math.Pow(2, shift);
        var polygon = new List<(int Vertex, double Light)>
        {
            (corners[0], lights[0]), (corners[1], lights[1]), (corners[2], lights[2])
        };
        var low = lights.Min();
        var high = lights.Max();
        var pieces = new List<List<(int Vertex, double Light)>>();
        var remaining = polygon;
        for (var threshold = (Math.Floor(low / step) + 1) * step;
             threshold <= high && remaining.Count >= 3;
             threshold += step)
        {
            var below = new List<(int Vertex, double Light)>();
            var above = new List<(int Vertex, double Light)>();
            for (var index = 0; index < remaining.Count; index++)
            {
                var a = remaining[index];
                var b = remaining[(index + 1) % remaining.Count];
                (a.Light < threshold ? below : above).Add(a);
                if (a.Light < threshold == b.Light < threshold)
                {
                    continue;
                }

                var t = (threshold - a.Light) / (b.Light - a.Light);
                var cut = (Interpolate(vertices, a.Vertex, b.Vertex, (float)t), threshold);
                below.Add(cut);
                above.Add(cut);
            }

            if (below.Count >= 3)
            {
                pieces.Add(below);
            }

            remaining = above;
        }

        if (remaining.Count >= 3)
        {
            pieces.Add(remaining);
        }

        var result = new List<(int[] Corners, double[] Light)>();
        foreach (var piece in pieces)
        {
            for (var fan = 1; fan + 1 < piece.Count; fan++)
            {
                result.Add(([piece[0].Vertex, piece[fan].Vertex, piece[fan + 1].Vertex],
                    [piece[0].Light, piece[fan].Light, piece[fan + 1].Light]));
            }
        }

        return result;
    }

    /// <summary>Appends a vertex interpolated between two vertices.</summary>
    private static int Interpolate(List<SceneVertex> vertices, int a, int b, float t)
    {
        var first = vertices[a];
        var second = vertices[b];
        var normal = Vector3.Lerp(first.Normal, second.Normal, t);
        var length = normal.Length();
        vertices.Add(new SceneVertex(Vector3.Lerp(first.Position, second.Position, t),
            length > 0 ? normal / length : first.Normal, Vector4.Lerp(first.Color, second.Color, t),
            Vector2.Lerp(first.TexCoord, second.TexCoord, t)));
        return vertices.Count - 1;
    }

    /// <summary>Which indices an image uses.</summary>
    private static bool[] UsedIndices(ScenePaletteIndexImage image)
    {
        var used = new bool[256];
        foreach (var index in image.Indices)
        {
            used[index] = true;
        }

        return used;
    }

    /// <summary>Composes node worlds from the scenes' roots and records each node's parent.</summary>
    private static Matrix4x4[] NodeWorlds(ModelDocument document, out int[] parents)
    {
        var worlds = new Matrix4x4[document.Nodes.Count];
        parents = Enumerable.Repeat(-1, document.Nodes.Count).ToArray();
        for (var node = 0; node < worlds.Length; node++)
        {
            worlds[node] = document.Nodes[node].LocalTransform;
        }

        var visited = new bool[worlds.Length];
        var stack = new Stack<(int Node, Matrix4x4 Parent)>();
        foreach (var root in document.Scenes.SelectMany(static scene => scene.RootNodeIndices))
        {
            stack.Push((root, Matrix4x4.Identity));
        }

        while (stack.Count > 0)
        {
            var (node, parent) = stack.Pop();
            if (visited[node])
            {
                continue;
            }

            visited[node] = true;
            worlds[node] = document.Nodes[node].LocalTransform * parent;
            foreach (var child in document.Nodes[node].Children)
            {
                parents[child] = node;
                stack.Push((child, worlds[node]));
            }
        }

        return worlds;
    }

    /// <summary>Finds a node's placement record through its nearest ancestor named as a placement.</summary>
    private static ScenePaletteLightPlacement? FindPlacement(ModelDocument document, int[] parents, int node,
        ScenePaletteLightEnvironment environment)
    {
        for (var current = node; current >= 0; current = parents[current])
        {
            if (WorldScenePlacementName.TryParse(document.Nodes[current].Name, out var id, out var ordinal))
            {
                return environment.FindPlacement(id, ordinal);
            }
        }

        return null;
    }

    /// <summary>16 barycentric points strictly inside a triangle: the 15 interior points of a seventh grid and the centroid.</summary>
    private static Vector3[] BuildSamples()
    {
        var samples = new List<Vector3> { new(1f / 3, 1f / 3, 1f / 3) };
        const int n = 7;
        for (var i = 1; i < n; i++)
        {
            for (var j = 1; i + j < n; j++)
            {
                var a = i / (float)n;
                var b = j / (float)n;
                samples.Add(new Vector3(a, b, 1 - a - b));
            }
        }

        return [.. samples];
    }

    /// <summary>Reads a primitive's inputs at a vertex, a triangle or interpolated barycentric weights.</summary>
    private sealed class Cursor
    {
        private readonly string _meshName;
        private readonly ScenePrimitive _primitive;
        private readonly int _primitiveIndex;

        /// <summary>Binds the cursor.</summary>
        internal Cursor(ScenePrimitive primitive, ScenePaletteLightPlacement? placement, string meshName,
            int primitiveIndex)
        {
            _primitive = primitive;
            Placement = placement;
            _meshName = meshName;
            _primitiveIndex = primitiveIndex;
        }

        /// <summary>The placement record.</summary>
        internal ScenePaletteLightPlacement? Placement { get; }

        /// <summary>The current vertex, or -1 to interpolate.</summary>
        internal int Vertex { get; set; }

        /// <summary>The current triangle.</summary>
        internal int Triangle { get; set; }

        /// <summary>The interpolation weights over the triangle's corners, or null.</summary>
        internal Vector3? Weights { get; set; }

        /// <summary>Copies the current position so a point keeps it.</summary>
        internal Cursor Snapshot()
        {
            return new Cursor(_primitive, Placement, _meshName, _primitiveIndex)
            {
                Vertex = Vertex, Triangle = Triangle, Weights = Weights
            };
        }

        /// <summary>Reads one absolute stream component.</summary>
        internal double Read(ScenePaletteLightInput input, int component)
        {
            if (input.Domain == ScenePaletteLightInputDomain.PlacementFace)
            {
                var stream = Placement?.FindStream(_meshName, _primitiveIndex, input.Name) ??
                             throw new InvalidOperationException($"The placement stream {input.Name} is missing.");
                return stream.Values[Triangle * stream.Components + component];
            }

            var domain = input.Domain == ScenePaletteLightInputDomain.Face
                ? SceneAttributeDomain.Face
                : SceneAttributeDomain.Vertex;
            var source = _primitive.Attributes.First(stream => stream.Name == input.Name && stream.Domain == domain);
            if (domain == SceneAttributeDomain.Face)
            {
                return Component(source, Triangle, component);
            }

            if (Vertex >= 0 || Weights is not { } weights)
            {
                return Component(source, Math.Max(0, Vertex), component);
            }

            var corner = Triangle * 3;
            return Component(source, _primitive.Indices[corner], component) * weights.X +
                   Component(source, _primitive.Indices[corner + 1], component) * weights.Y +
                   Component(source, _primitive.Indices[corner + 2], component) * weights.Z;
        }

        /// <summary>Reads one component of one tuple.</summary>
        private static double Component(SceneAttributeStream stream, int tuple, int component)
        {
            var bytes = stream.GetTupleBytes(tuple)[(component * 4)..];
            return stream.ComponentType == SceneAttributeComponentType.Int32
                ? (double)BinaryPrimitives.ReadInt32LittleEndian(bytes)
                : BinaryPrimitives.ReadSingleLittleEndian(bytes);
        }
    }

    /// <summary>A source triangle's fidelity, ordered from most to least exact.</summary>
    private enum Fidelity
    {
        /// <summary>Exact to the per-point model by proof.</summary>
        Exact,

        /// <summary>One row and level within a proved range.</summary>
        Approximated,

        /// <summary>No proved bound: the post level range spans more than 65,536 steps and is not walked.</summary>
        LevelUnproved
    }

    /// <summary>The bake's running state: copied materials and images, counts and bound cache.</summary>
    /// <remarks>Every count is of SOURCE triangles: a triangle split along its iso-lines counts once.</remarks>
    private sealed class Context
    {
        private readonly Dictionary<(int, long, long?), int> _variants = new();

        /// <summary>Starts from the document's materials and images.</summary>
        internal Context(ModelDocument document, ScenePaletteLightBakeMoment moment)
        {
            Document = document;
            Moment = moment;
            Materials = document.Materials.ToList();
            Images = document.Images.ToList();
        }

        internal ModelDocument Document { get; }
        internal ScenePaletteLightBakeMoment Moment { get; }
        internal List<SceneMaterial> Materials { get; }
        internal List<SceneImage> Images { get; }
        internal HashSet<string> Dropped { get; } = new(StringComparer.Ordinal);
        internal Dictionary<(string, int, long, long?, long, long, string), int> Bounds { get; } = new();
        internal int Exact { get; set; }
        internal int Approximated { get; set; }
        internal int LevelUnproved { get; set; }
        internal int PixelTriangles { get; set; }
        internal int SharedTriangles { get; set; }
        internal int SharedMeshes { get; set; }

        /// <summary>
        ///     Counts source triangles with unproved level ranges, pixel-evaluated rows or meshes without one unique
        ///     placement.
        /// </summary>
        internal int Unsupported => LevelUnproved + PixelTriangles + SharedTriangles;

        internal int ProvedDifference { get; set; }
        internal int ObservedDifference { get; set; }

        /// <summary>Returns the variant material of a (material, row, level), creating its image once.</summary>
        internal int Variant(int materialIndex, ScenePaletteLightProgram program, ScenePaletteLightEvaluator evaluator,
            int state, long row, long? level, ScenePaletteIndexImage image)
        {
            if (_variants.TryGetValue((materialIndex, row, level), out var existing))
            {
                return existing;
            }

            var source = Document.Materials[materialIndex];
            var palette = new ScenePaletteEntry[image.Palette.Count];
            for (var index = 0; index < palette.Length; index++)
            {
                palette[index] = index == program.TransparentIndex
                    ? new ScenePaletteEntry(0, 0, 0, 0)
                    : Color(evaluator, program, index, row, level, state);
            }

            var png = ScenePaletteIndexImage.EncodePng(image.Width, image.Height, image.Indices, palette);
            var label = level is { } at ? $"{source.Name} row {row} level {at}" : $"{source.Name} row {row}";
            Images.Add(new SceneImage(label, png));
            var binding = source.Texture!.Value with { ImageIndex = Images.Count - 1 };
            var material = new SceneMaterial(label, Vector4.One, binding,
                program.TransparentIndex is null ? SceneAlphaMode.Opaque : SceneAlphaMode.Mask, 0.5f,
                source.DoubleSided);
            Materials.Add(material);
            _variants[(materialIndex, row, level)] = Materials.Count - 1;
            return Materials.Count - 1;
        }

        /// <summary>Counts one source triangle.</summary>
        internal void Count(Fidelity fidelity)
        {
            switch (fidelity)
            {
                case Fidelity.Exact:
                    Exact++;
                    break;
                case Fidelity.Approximated:
                    Approximated++;
                    break;
                default:
                    LevelUnproved++;
                    break;
            }
        }

        /// <summary>The bake's diagnostic rows, each counting source triangles.</summary>
        internal IEnumerable<SceneDiagnostic> Rows(string stateId)
        {
            yield return new SceneDiagnostic("scene.palette-light.bake.exact",
                DocumentText.Raw(
                    $"{Exact} source triangles are exact to the per-point model in state {stateId} (a split triangle counts once, by its least exact piece)."),
                SceneDiagnosticSeverity.Information);
            if (Approximated != 0)
            {
                yield return new SceneDiagnostic("scene.palette-light.bake.approximated",
                    DocumentText.Raw(
                        $"{Approximated} source triangles take one row and level within a proved range; the largest proved color difference is {ProvedDifference} of 255."));
            }

            if (LevelUnproved != 0)
            {
                yield return new SceneDiagnostic("scene.palette-light.bake.level-unproved",
                    DocumentText.Raw(
                        $"{LevelUnproved} source triangles have no proved bound: their post level range spans more than 65,536 steps and is not walked, so no difference is computed for them."));
            }

            if (PixelTriangles + SharedTriangles != 0)
            {
                yield return new SceneDiagnostic("scene.palette-light.bake.unsupported",
                    DocumentText.Raw(
                        $"{PixelTriangles + SharedTriangles} source triangles have no proved bound: {SharedTriangles} in {SharedMeshes} meshes drawn by several nodes kept their fallback, {PixelTriangles} are Pixel rows. The largest observed difference of the Pixel rows at the vertices and 16 interior samples is {ObservedDifference} of 255: observed, not a bound."));
            }

            if (Dropped.Count != 0)
            {
                yield return new SceneDiagnostic("scene.palette-light.bake.static-dropped",
                    DocumentText.Raw("Static drops " + string.Join(", ", Dropped.Order(StringComparer.Ordinal)) + "."));
            }
        }
    }
}
