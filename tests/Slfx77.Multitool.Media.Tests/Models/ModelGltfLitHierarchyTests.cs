// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks saved lit GLB directions against actual source preparation and the declared Float32 destination
///     profile.
/// </summary>
public sealed class ModelGltfLitHierarchyTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-lit-hierarchy-").FullName;

    /// <summary>Removes only this test's unique directory after checking its ownership boundary.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Recursive test cleanup must reject an invalid ownership boundary before changing files.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-glb-lit-hierarchy-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The lit hierarchy test does not own this directory.");
        }

        Directory.Delete(path, true);
    }

    /// <summary>Nonuniform reflected shear and authored nonunit directions retain bounded normals and signed forward bases.</summary>
    /// <param name="skinned">Whether six distinct palette slots form the complete forward map.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedDirectionsRespectCompleteNodeAngularBounds(bool skinned)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(skinned, null, token);
        var originalNodes = source.Nodes.ToArray();
        var originalPrimitive = source.Meshes[0].Primitives[0];
        var originalNormals = originalPrimitive.Vertices.Select(static vertex => vertex.Normal).ToArray();
        var originalTangents = originalPrimitive.Tangents!.Values.ToArray();
        var originalTrack = source.Animations[0].MatrixTracks[0];
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(scale: 1.5),
            token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        var path = Path.Combine(_directory, skinned ? "skin.glb" : "rigid.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(path);
        var row = Assert.Single(result.Fidelity.Rows,
            static row => row.ReasonCode == "node.world-directions-bounded" && row.Target.Index == 0);
        var bound = Assert.IsType<ModelFidelityBounds>(row.Bounds);
        Assert.Equal(.1, bound.MaximumError);
        Assert.True(bound.IsWithinLimit);
        var maximum = Assert.IsType<double>(bound.ObservedError);
        Assert.InRange(maximum, 0, .1);
        var primitive = Assert.Single(graph.LogicalNodes[0].Mesh.Primitives);
        var normals = primitive.GetVertexAccessor("NORMAL").AsVector3Array();
        var tangents = primitive.GetVertexAccessor("TANGENT").AsVector4Array();
        for (var vertex = 0; vertex < 3; vertex++)
        {
            Assert.NotEqual(originalNormals[vertex], normals[vertex]);
            Assert.NotEqual(
                new Vector3(originalTangents[vertex].X, originalTangents[vertex].Y, originalTangents[vertex].Z),
                new Vector3(tangents[vertex].X, tangents[vertex].Y, tangents[vertex].Z));
            Assert.Equal(originalTangents[vertex].W, tangents[vertex].W);
            Assert.InRange(normals[vertex].Length(), .99999f, 1.00001f);
            Assert.InRange(new Vector3(tangents[vertex].X, tangents[vertex].Y, tangents[vertex].Z).Length(), .99999f,
                1.00001f);
        }

        Assert.Equal(skinned, primitive.VertexAccessors.ContainsKey("JOINTS_1"));
        if (skinned)
        {
            Assert.Equal(6, graph.LogicalNodes[0].Skin.JointsCount);
        }

        // The pose-only view preserves the complete original hierarchy and clocks. Geometry stays in source:
        // its deliberately nonunit directions must reach the actual source arithmetic before normalization.
        // Presentation metadata is applied independently after source evaluation, preserving coordinate order.
        var poseDocument = PoseOnly(source);
        var evaluator = new ScenePoseEvaluator(poseDocument, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(workspace, token);
        CheckDirections(source, workspace, graph.LogicalNodes[0], null, 0, maximum);
        var animation = Assert.Single(graph.LogicalAnimations);
        foreach (var seconds in new[] { 0f, .125f, .375f, .625f, 1f })
        {
            evaluator.EvaluateClip(workspace, 0, seconds, token);
            CheckDirections(source, workspace, graph.LogicalNodes[0], animation, seconds, maximum);
        }

        var extras = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!;
        Assert.Equal("sourceMetadataOnly", extras["multitoolHierarchySources"]!["execution"]!.GetValue<string>());
        var raw = extras["multitoolGrannySrtSources"]!["clips"]![0]!["tracks"]![0]!["source"]!;
        Assert.Equal(originalTrack.GrannySrt!.Rotation!.ControlPoints,
            graph.LogicalAccessors[raw["rotation"]!["output"]!.GetValue<int>()].AsScalarArray());
        Assert.Same(originalPrimitive, source.Meshes[0].Primitives[0]);
        Assert.Equal(originalNormals, originalPrimitive.Vertices.Select(static vertex => vertex.Normal));
        Assert.Equal(originalTangents, originalPrimitive.Tangents.Values);
        Assert.Same(originalTrack, source.Animations[0].MatrixTracks[0]);
        for (var node = 0; node < originalNodes.Length; node++)
        {
            Assert.Same(originalNodes[node], source.Nodes[node]);
        }
    }

    /// <summary>Singular maps and undefined or surface-derived authored direction domains never borrow a lit certificate.</summary>
    /// <param name="unsupported">The independent missing direction guarantee.</param>
    [Theory]
    [InlineData("singular")]
    [InlineData("flat")]
    [InlineData("missing-normal")]
    public async Task UnsupportedDirectionDomainsCannotPublish(string unsupported)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(false, unsupported, token);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(scale: 1.5),
            token));
        Assert.False(plan.IsSupported);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.ReasonCode == "node.world-directions-bounded");
        Assert.Contains(plan.Limitations, static reason =>
            reason.Contains("normal", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("direction", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("singular", StringComparison.OrdinalIgnoreCase));
        var path = Path.Combine(_directory, unsupported + ".glb");
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), token));
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
    }

    /// <summary>Builds a small lit rigid or six-joint fixture with exact source direction magnitudes and handedness.</summary>
    private static ModelDocument Fixture(bool skinned, string? unsupported, CancellationToken token)
    {
        var normal = unsupported == "missing-normal" ? Vector3.Zero : new Vector3(.25f, .5f, 2);
        Vector4[] tangents = [new(2, -.5f, .25f, -1), new(2, -.5f, .25f, 1), new(2, -.5f, .25f, -1)];
        int[] indices = [0, 1, 2, 3, 4, 5, 2, 3, 4, 5, 0, 1, 4, 5, 0, 1, 2, 3];
        float[] weights =
        [
            .25f, .25f, .125f, .125f, .125f, .125f,
            .25f, .25f, .125f, .125f, .125f, .125f, .25f, .25f, .125f, .125f, .125f, .125f
        ];
        var primitive = new ScenePrimitive("authored lit directions",
            [
                new SceneVertex(new Vector3(.125f, .25f, -.125f), normal, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(.375f, .25f, -.125f), normal, Vector4.One, Vector2.UnitX),
                new SceneVertex(new Vector3(.125f, .5f, -.125f), normal, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            skinInfluences: skinned ? new SceneSkinInfluences(6, indices, weights) : null,
            tangents: new SceneTangents(tangents),
            normalMode: unsupported == "flat" ? SceneNormalMode.Flat : SceneNormalMode.Vertex);
        var map = new Matrix4x4(-1.125f, .0625f, 0, 0, 0, .875f, .03125f, 0,
            0, 0, unsupported == "singular" ? 0 : 1.0625f, 0, .125f, -.0625f, .03125f, 1);
        var nodes = new List<SceneNode>
        {
            new("mesh", Matrix4x4.CreateTranslation(.125f, .0625f, -.03125f), meshIndex: 0,
                    skinIndex: skinned ? 0 : null)
                { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("reflected shear", map, skinned ? [0, 2, 3, 4, 5, 6, 7] : [0])
                { WorldComposition = SceneWorldComposition.Granny1Pc53 }
        };
        var skins = new List<SceneSkin>();
        if (skinned)
        {
            for (var joint = 0; joint < 6; joint++)
            {
                nodes.Add(new SceneNode("joint", Matrix4x4.CreateScale(1 + joint / 64f, 1 - joint / 128f, 1) *
                                                 Matrix4x4.CreateTranslation(joint / 128f, 0, -joint / 256f))
                    { WorldComposition = SceneWorldComposition.Granny1Pc53 });
            }

            var binds = Enumerable.Range(0, 6).Select(joint => Matrix4x4.CreateScale(1, .96875f, 1.03125f) *
                                                               Matrix4x4.CreateTranslation(-joint / 256f, 0,
                                                                   joint / 512f));
            skins.Add(new SceneSkin("six retained slots", [2, 3, 4, 5, 6, 7], binds, 1));
        }

        var curve = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [.125f, .0625f, -.03125f, .25f, .125f, .03125f]),
            new SceneGrannyCurve(0, 4, [0], [0, 0, 0, -2]), cancellationToken: token);
        var clip = new SceneAnimation("authored movement", [],
            matrixTracks: [new SceneMatrixTrack(skinned ? 2 : 0, curve)], durationSeconds: 1);
        return new ModelDocument("fixture", "lit hierarchy", [new SceneDefinition("scene", [1])], nodes,
            [new SceneMesh("triangle", [primitive])], [new SceneMaterial("lit", Vector4.One, unlit: false)],
            animations: [clip], skins: skins, units: new SceneUnits(.5, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored, right: Vector3.UnitX));
    }

    /// <summary>
    ///     Removes geometry bindings only from a comparison view, retaining exact hierarchy transforms and animation
    ///     identities.
    /// </summary>
    private static ModelDocument PoseOnly(ModelDocument source)
    {
        var nodes = source.Nodes.Select(static node => node.LocalTrs is { } trs
            ? new SceneNode(node.Name, trs, node.Children, extrasJson: node.ExtrasJson)
                { WorldComposition = node.WorldComposition }
            : new SceneNode(node.Name, node.LocalTransform, node.Children, extrasJson: node.ExtrasJson)
                { WorldComposition = node.WorldComposition });
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, nodes, [], [],
            animations: source.Animations);
    }

    /// <summary>
    ///     Compares raw authored source directions with saved normalized attributes and independent Float32 destination
    ///     maps.
    /// </summary>
    private static void CheckDirections(ModelDocument source, ScenePoseWorkspace pose, Node node, Animation? animation,
        float seconds, double maximum)
    {
        var authored = source.Meshes[0].Primitives[0];
        var primitive = Assert.Single(node.Mesh.Primitives);
        var normals = primitive.GetVertexAccessor("NORMAL").AsVector3Array();
        var tangents = primitive.GetVertexAccessor("TANGENT").AsVector4Array();
        Span<double> sourceMap = stackalloc double[9];
        for (var vertex = 0; vertex < normals.Count; vertex++)
        {
            SourceMap(source, pose, vertex, sourceMap);
            var rawNormal = authored.Vertices[vertex].Normal;
            var rawTangent = authored.Tangents!.Values[vertex];
            Assert.Equal(SceneNormalStatus.Defined, SceneNormalTransform.Transform(sourceMap, rawNormal,
                SceneNormalEvaluator.DefaultMinimumReciprocalCondition, out var sourceNormal));
            SceneNormalTransform.TransformBasis(sourceMap, rawNormal,
                new Vector3(rawTangent.X, rawTangent.Y, rawTangent.Z), rawTangent.W,
                out var sourceTangent, out var sourceBitangent);
            var map = DestinationMap(node, vertex, animation, seconds);
            var normal = FloatNormal(map, normals[vertex]);
            var tangent = new Vector3(tangents[vertex].X, tangents[vertex].Y, tangents[vertex].Z);
            var worldTangent = Vector3.TransformNormal(tangent, map);
            var worldBitangent =
                Vector3.TransformNormal(Vector3.Cross(normals[vertex], tangent) * tangents[vertex].W, map);
            CheckAngle(SourceOutput(sourceNormal), normal, maximum, "normal", vertex, seconds);
            CheckAngle(SourceOutput(sourceTangent), worldTangent, maximum, "tangent", vertex, seconds);
            CheckAngle(SourceOutput(sourceBitangent), worldBitangent, maximum, "bitangent", vertex, seconds);
        }
    }

    /// <summary>
    ///     Uses the original Float32 inverse binds and all ordered source slots before the maintained double direction
    ///     arithmetic.
    /// </summary>
    private static void SourceMap(ModelDocument source, ScenePoseWorkspace pose, int vertex, Span<double> map)
    {
        if (source.Nodes[0].SkinIndex is not { } skinIndex)
        {
            SceneNormalTransform.SetRigid(pose.WorldMatrices.Span[0], map);
            return;
        }

        map.Clear();
        var skin = source.Skins[skinIndex];
        var influences = source.Meshes[0].Primitives[0].SkinInfluences!;
        var start = vertex * influences.InfluencesPerVertex;
        for (var slot = 0; slot < influences.InfluencesPerVertex; slot++)
        {
            var joint = influences.JointIndices[start + slot];
            var palette = skin.InverseBindMatrices[joint] * pose.WorldMatrices.Span[skin.JointNodeIndices[joint]];
            SceneNormalTransform.Accumulate(palette, influences.Weights[start + slot], map);
        }
    }

    /// <summary>
    ///     Reads the rigid world or blends both actual saved four-slot attribute sets without applying the mesh world
    ///     again.
    /// </summary>
    private static Matrix4x4 DestinationMap(Node node, int vertex, Animation? animation, float seconds)
    {
        if (node.Skin is null)
        {
            return animation is null ? node.WorldMatrix : node.GetWorldMatrix(animation, seconds);
        }

        var primitive = Assert.Single(node.Mesh.Primitives);
        var result = new Matrix4x4();
        for (var set = 0; set < 2; set++)
        {
            var suffix = set.ToString(CultureInfo.InvariantCulture);
            var indices = primitive.GetVertexAccessor("JOINTS_" + suffix).AsVector4Array()[vertex];
            var weights = primitive.GetVertexAccessor("WEIGHTS_" + suffix).AsVector4Array()[vertex];
            for (var slot = 0; slot < 4; slot++)
            {
                var (joint, inverseBind) = node.Skin.GetJoint((int)indices[slot]);
                var world = animation is null ? joint.WorldMatrix : joint.GetWorldMatrix(animation, seconds);
                var palette = inverseBind * world;
                for (var row = 0; row < 3; row++)
                for (var column = 0; column < 3; column++)
                {
                    result[row, column] += weights[slot] * palette[row, column];
                }
            }
        }

        result.M44 = 1;
        return result;
    }

    /// <summary>Executes the named destination's scaled Float32 cofactor/sign and normalization arithmetic independently.</summary>
    private static Vector3 FloatNormal(Matrix4x4 map, Vector3 normal)
    {
        float scale = 0;
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            scale = MathF.Max(scale, MathF.Abs(map[row, column]));
        }

        var a = map.M11 / scale;
        var b = map.M12 / scale;
        var c = map.M13 / scale;
        var d = map.M21 / scale;
        var e = map.M22 / scale;
        var f = map.M23 / scale;
        var g = map.M31 / scale;
        var h = map.M32 / scale;
        var i = map.M33 / scale;
        var c11 = e * i - f * h;
        var c12 = f * g - d * i;
        var c13 = d * h - e * g;
        var c21 = c * h - b * i;
        var c22 = a * i - c * g;
        var c23 = b * g - a * h;
        var c31 = b * f - c * e;
        var c32 = c * d - a * f;
        var c33 = a * e - b * d;
        var determinant = a * c11 + b * c12 + c * c13;
        var sign = determinant < 0 ? -1f : 1f;
        var result = sign * new Vector3(normal.X * c11 + normal.Y * c21 + normal.Z * c31,
            normal.X * c12 + normal.Y * c22 + normal.Z * c32, normal.X * c13 + normal.Y * c23 + normal.Z * c33);
        var magnitude = MathF.Max(MathF.Abs(result.X), MathF.Max(MathF.Abs(result.Y), MathF.Abs(result.Z)));
        result /= magnitude;
        return result / MathF.Sqrt(result.X * result.X + result.Y * result.Y + result.Z * result.Z);
    }

    /// <summary>
    ///     Applies the source's exact cardinal output rotation after its own direction arithmetic; positive uniform scale
    ///     does not change angle.
    /// </summary>
    private static Vector3 SourceOutput(Vector3 value)
    {
        return new Vector3(value.X, value.Z, -value.Y);
    }

    /// <summary>Measures a small direction error with a binary64 cross/dot atan2 rather than precision-losing Float32 acos.</summary>
    private static void CheckAngle(Vector3 source, Vector3 destination, double bound, string kind, int vertex,
        float seconds)
    {
        var x = (double)source.Y * destination.Z - (double)source.Z * destination.Y;
        var y = (double)source.Z * destination.X - (double)source.X * destination.Z;
        var z = (double)source.X * destination.Y - (double)source.Y * destination.X;
        var dot = (double)source.X * destination.X + (double)source.Y * destination.Y +
                  (double)source.Z * destination.Z;
        Assert.True(dot > 0);
        var angle = Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
        Assert.True(double.IsFinite(angle) && angle <= bound, string.Create(CultureInfo.InvariantCulture,
            $"{kind}, vertex {vertex}, time {seconds:R}: {angle:R} degrees exceeds {bound:R}."));
    }
}
