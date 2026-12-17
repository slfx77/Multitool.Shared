// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks complete saved animation proofs whose adjacent stored times require separate endpoint poses.</summary>
public sealed class ModelGltfHierarchyEndpointTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-hierarchy-endpoints-").FullName;

    /// <summary>Deletes only this instance's uniquely named temporary output directory.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Cleanup rejects paths outside this test's owned temporary directory.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-glb-hierarchy-endpoints-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The endpoint hierarchy test does not own this directory.");
        }

        Directory.Delete(path, true);
    }

    /// <summary>Two individually invertible adjacent poses are certified without publishing their impossible singular hull.</summary>
    [Fact]
    public async Task SavedAdjacentKeysRetainBothPosesAndChargeEveryAttempt()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var token = timeout.Token;
        var source = Fixture();
        var clip = Assert.Single(source.Animations);
        var track = Assert.Single(clip.TransformTracks);
        var originalTimes = track.Times.ToArray();
        var originalValues = track.Values.ToArray();
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        var proof = Assert.IsType<ModelGltfHierarchyProof>(plan.HierarchyProof);
        Assert.Equal(2, proof.PhaseCount);
        Assert.Equal(3, proof.WindowCount); // Rest and both completed endpoints.
        Assert.Equal(5, proof.ProofAttemptCount); // Also charge the failed broad and retained-key intervals.
        Assert.Empty(plan.GrannySrt.Tracks);

        // There is no representable Float32 time between these keys. Independent matrix-lane hulls
        // nevertheless contain a singular map, which the former terminal-interval proof refused.
        var written = ModelGltfTransformChannels.Lower(clip, token).ToArray();
        var local = ModelGltfHierarchyTrsLocals.Enclose(source.Nodes[0], [track], written, 1,
            0, float.Epsilon, token);
        var output = ModelGltfHierarchyLocals.Output(plan.Coordinates, token);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose([
            local, ModelGltfHierarchyLocals.Rest(source.Nodes[1], null, null, token)
        ], output, token);
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.Enclose(hierarchy[0],
            Vector3.UnitX, output: output, cancellationToken: token));

        var path = Path.Combine(_directory, "adjacent-original-keys.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(path);
        var animation = Assert.Single(graph.LogicalAnimations);
        var channel = Assert.Single(animation.Channels);
        Assert.Same(graph.LogicalNodes[0], channel.TargetNode);
        var keys = channel.GetRotationSampler().GetLinearKeys().ToArray();
        Assert.Equal(2, keys.Length);
        Assert.Equal(originalTimes, keys.Select(static key => key.Key));
        Assert.Equal(originalValues, keys.SelectMany(static key =>
            new[] { key.Value.X, key.Value.Y, key.Value.Z, key.Value.W }));
        var position = Bounds(result.Fidelity, "node.rigid-world-positions-bounded");
        var direction = Bounds(result.Fidelity, "node.world-directions-bounded");
        Assert.Equal(.0005, position.MaximumError);
        Assert.Equal(.1, direction.MaximumError);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        CheckPose(source, pose, graph.LogicalNodes[0].WorldMatrix, graph.LogicalNodes[0], position, direction);
        foreach (var seconds in originalTimes)
        {
            evaluator.EvaluateClip(pose, 0, seconds, token);
            CheckPose(source, pose, graph.LogicalNodes[0].GetWorldMatrix(animation, seconds),
                graph.LogicalNodes[0], position, direction);
        }

        Assert.NotEqual(graph.LogicalNodes[0].GetWorldMatrix(animation, 0),
            graph.LogicalNodes[0].GetWorldMatrix(animation, float.Epsilon));
        Assert.Equal(originalTimes, track.Times);
        Assert.Equal(originalValues, track.Values);

        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => ModelGltfHierarchyProof.Analyze(source, plan.Coordinates,
            plan.Layers, plan.Draw, plan.GrannySrt, plan.Options, canceled.Token));
    }

    /// <summary>A genuinely singular final pose still refuses the whole output after the other endpoint passes.</summary>
    [Fact]
    public async Task FailingEndpointCannotPublishTheSuccessfulEndpointOnly()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var token = timeout.Token;
        var source = Fixture(true);
        var clip = source.Animations[0];
        var written = ModelGltfTransformChannels.Lower(clip, token).ToArray();
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, float.Epsilon, token);
        Assert.Equal(0f, pose.WorldMatrices.Span[0].GetDeterminant());
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        var output = ModelGltfHierarchyLocals.Output(plan.Coordinates, token);
        var first = ModelGltfHierarchyTrsLocals.Enclose(source.Nodes[0], clip.TransformTracks, written, 1, 0, 0, token);
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose([
            first, ModelGltfHierarchyLocals.Rest(source.Nodes[1], null, null, token)
        ], output, token);
        _ = SceneDirectionTransportCertificate.Enclose(hierarchy[0], Vector3.UnitX, output: output,
            cancellationToken: token);
        Assert.False(plan.IsSupported);
        Assert.Null(plan.HierarchyProof);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.ReasonCode == "node.world-directions-bounded");
        var path = Path.Combine(_directory, "singular-endpoint.glb");
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, path), token));
        Assert.Empty(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories));
    }

    /// <summary>Creates adjacent rotation keys under a nonuniform native parent, optionally collapsing only the final pose.</summary>
    /// <param name="singularLast">Whether an additional scale channel makes the last pose singular.</param>
    /// <returns>The immutable lit fixture with exactly two distinct representable playback times.</returns>
    private static ModelDocument Fixture(bool singularLast = false)
    {
        var first = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -1);
        var last = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1);
        var tracks = new List<SceneTransformTrack>
        {
            new(0, SceneTransformProperty.Rotation, [0, float.Epsilon],
                [first.X, first.Y, first.Z, first.W, last.X, last.Y, last.Z, last.W])
        };
        if (singularLast)
        {
            tracks.Add(new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, float.Epsilon],
                [1, 1, 1, 0, 1, 1], SceneInterpolation.Step));
        }

        var tangent = new Vector4(0, 1, 0, -1);
        var primitive = new ScenePrimitive("lit triangle",
            [
                new SceneVertex(new Vector3(.005f, 0, 0), Vector3.UnitX, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(.01f, .005f, 0), Vector3.UnitX, Vector4.One, Vector2.UnitX),
                new SceneVertex(new Vector3(.005f, .01f, 0), Vector3.UnitX, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            tangents: new SceneTangents([tangent, tangent, tangent]), normalMode: SceneNormalMode.Vertex);
        return new ModelDocument("fixture", "adjacent stored endpoint poses", [new SceneDefinition("scene", [1])],
            [
                new SceneNode("rotating child", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                        meshIndex: 0)
                    { WorldComposition = SceneWorldComposition.Granny1Pc53 },
                new SceneNode("native parent", Matrix4x4.CreateScale(1.03125f, .96875f, 1) *
                                               Matrix4x4.CreateTranslation(.03125f, 0, 0), [0])
                    { WorldComposition = SceneWorldComposition.Granny1Pc53 }
            ],
            [new SceneMesh("triangle", [primitive])], [new SceneMaterial("lit", Vector4.One, unlit: false)],
            animations:
            [
                new SceneAnimation("two adjacent rotation keys", [], transformTracks: tracks,
                    durationSeconds: float.Epsilon)
            ]);
    }

    /// <summary>Reads a complete finite bound belonging to the original mesh node.</summary>
    /// <param name="report">The completed writer fidelity report.</param>
    /// <param name="reason">The specific geometry or direction bound to require.</param>
    /// <returns>The matching finite bound after checking its unchanged allowance.</returns>
    private static ModelFidelityBounds Bounds(ModelFidelityReport report, string reason)
    {
        var row = Assert.Single(report.Rows, row => row.Target.Index == 0 && row.ReasonCode == reason);
        var result = Assert.IsType<ModelFidelityBounds>(row.Bounds);
        Assert.True(result.IsWithinLimit);
        Assert.True(double.IsFinite(Assert.IsType<double>(result.ObservedError)));
        return result;
    }

    /// <summary>Checks actual saved geometry and lit directions against the independently evaluated source pose.</summary>
    /// <param name="source">The immutable source geometry and authored basis.</param>
    /// <param name="pose">The independently evaluated rest or endpoint pose.</param>
    /// <param name="destination">The saved node's world matrix at the same time.</param>
    /// <param name="node">The saved node owning the actual encoded vertex attributes.</param>
    /// <param name="position">The complete reported position bound.</param>
    /// <param name="direction">The complete reported direction bound.</param>
    private static void CheckPose(ModelDocument source, ScenePoseWorkspace pose, Matrix4x4 destination, Node node,
        ModelFidelityBounds position, ModelFidelityBounds direction)
    {
        var sourceMap = pose.WorldMatrices.Span[0];
        var primitive = source.Meshes[0].Primitives[0];
        var encoded = Assert.Single(node.Mesh.Primitives);
        var positions = encoded.GetVertexAccessor("POSITION").AsVector3Array();
        for (var vertex = 0; vertex < positions.Count; vertex++)
        {
            var expected = Vector3.Transform(primitive.Vertices[vertex].Position, sourceMap);
            var actual = Vector3.Transform(positions[vertex], destination);
            var dx = (double)expected.X - actual.X;
            var dy = (double)expected.Y - actual.Y;
            var dz = (double)expected.Z - actual.Z;
            Assert.True(Math.Sqrt(dx * dx + dy * dy + dz * dz) <= position.ObservedError);
        }

        Span<double> map = stackalloc double[9];
        SceneNormalTransform.SetRigid(sourceMap, map);
        Assert.Equal(SceneNormalStatus.Defined, SceneNormalTransform.Transform(map, Vector3.UnitX,
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, out var normal));
        SceneNormalTransform.TransformBasis(map, Vector3.UnitX, Vector3.UnitY, -1, out var tangent, out var bitangent);
        var savedNormal = encoded.GetVertexAccessor("NORMAL").AsVector3Array()[0];
        var savedTangent = encoded.GetVertexAccessor("TANGENT").AsVector4Array()[0];
        var vector = new Vector3(savedTangent.X, savedTangent.Y, savedTangent.Z);
        var bound = Assert.IsType<double>(direction.ObservedError);
        CheckAngle(normal, FloatNormal(destination, savedNormal), bound);
        CheckAngle(tangent, Vector3.TransformNormal(vector, destination), bound);
        CheckAngle(bitangent, Vector3.TransformNormal(Vector3.Cross(savedNormal, vector) * savedTangent.W, destination),
            bound);
    }

    /// <summary>Executes the qualified Float32 scaled-cofactor normal kernel using the saved world matrix.</summary>
    /// <param name="map">The saved affine world matrix.</param>
    /// <param name="normal">The encoded local normal.</param>
    /// <returns>The normalized destination direction under the declared runtime arithmetic.</returns>
    private static Vector3 FloatNormal(Matrix4x4 map, Vector3 normal)
    {
        float scale = 0;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                scale = MathF.Max(scale, MathF.Abs(map[row, column]));
            }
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
        var sign = a * c11 + b * c12 + c * c13 < 0 ? -1f : 1f;
        var result = sign * new Vector3(normal.X * c11 + normal.Y * c21 + normal.Z * c31,
            normal.X * c12 + normal.Y * c22 + normal.Z * c32, normal.X * c13 + normal.Y * c23 + normal.Z * c33);
        result /= MathF.Max(MathF.Abs(result.X), MathF.Max(MathF.Abs(result.Y), MathF.Abs(result.Z)));
        return result / MathF.Sqrt(result.X * result.X + result.Y * result.Y + result.Z * result.Z);
    }

    /// <summary>Measures small angular differences in binary64 against the published complete-phase allowance.</summary>
    /// <param name="source">The qualified source direction.</param>
    /// <param name="destination">The independently computed saved-output direction.</param>
    /// <param name="bound">The complete maximum direction error in degrees.</param>
    private static void CheckAngle(Vector3 source, Vector3 destination, double bound)
    {
        var x = (double)source.Y * destination.Z - (double)source.Z * destination.Y;
        var y = (double)source.Z * destination.X - (double)source.X * destination.Z;
        var z = (double)source.X * destination.Y - (double)source.Y * destination.X;
        var dot = (double)source.X * destination.X + (double)source.Y * destination.Y +
                  (double)source.Z * destination.Z;
        Assert.True(dot > 0);
        var degrees = Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
        Assert.True(double.IsFinite(degrees) && degrees <= bound);
    }
}
