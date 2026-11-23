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

/// <summary>Checks synchronized hierarchy subdivision against saved animation and complete geometric bounds.</summary>
public sealed class ModelGltfHierarchyWindowTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-hierarchy-window-").FullName;

    /// <summary>Deletes only this instance's uniquely named temporary output directory.</summary>
    [SuppressMessage("Sonar", "S3877",
        Justification = "Cleanup must reject a directory outside this test's ownership boundary.")]
    public void Dispose()
    {
        var path = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(path).StartsWith("mt-glb-hierarchy-window-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The hierarchy-window test does not own this directory.");
        }

        Directory.Delete(path, true);
    }

    /// <summary>A moving invertible map whose broad interval hull is singular publishes through complete synchronized leaves.</summary>
    [Fact]
    public async Task SavedRotatingLitHierarchyRetainsEveryKeyAndClipWithinCompleteBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(true, token);
        var clips = source.Animations.ToArray();
        var rotation = source.Animations[0].MatrixTracks[0].GrannySrt!.Rotation!;
        var originalTimes = rotation.Times.ToArray();
        var originalControls = rotation.ControlPoints.ToArray();
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        var proof = Assert.IsType<ModelGltfHierarchyProof>(plan.HierarchyProof);
        Assert.Equal(3, proof.PhaseCount);
        Assert.True(proof.WindowCount > proof.PhaseCount);
        Assert.True(proof.ProofAttemptCount > proof.WindowCount);
        var prepared = Assert.Single(plan.GrannySrt.Tracks);
        RejectBroadDirectionEnvelope(source, plan, prepared, token);

        var path = Path.Combine(_directory, "rotating-lit.glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        var graph = ModelRoot.Load(path);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(clips[0].Name, animation.Name);
        Assert.Equal(prepared.Factors.Times,
            animation.FindRotationChannel(graph.LogicalNodes[0]).GetRotationSampler()
                .GetLinearKeys().Select(static key => key.Key));
        var helper = graph.LogicalNodes[plan.GrannySrt.Recipes[0].HelperNodeIndex];
        Assert.Equal(prepared.Factors.Times,
            animation.FindRotationChannel(helper).GetRotationSampler().GetLinearKeys().Select(static key => key.Key));
        Assert.Equal(prepared.Factors.Children.Select(static value => value.Rotation),
            animation.FindRotationChannel(graph.LogicalNodes[0]).GetRotationSampler()
                .GetLinearKeys().Select(static key => key.Value));
        CheckSourceMetadata(graph, originalTimes, originalControls);

        var position = Bounds(result.Fidelity, "node.rigid-world-positions-bounded");
        var direction = Bounds(result.Fidelity, "node.world-directions-bounded");
        Assert.Equal(.0005, position.MaximumError);
        Assert.Equal(.1, direction.MaximumError);
        var evaluator = new ScenePoseEvaluator(PoseOnly(source), token);
        var workspace = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(workspace, token);
        CheckPose(source, workspace, graph.LogicalNodes[0], null, 0, (position, direction));
        foreach (var seconds in BoundaryAndInteriorTimes(prepared.Factors.Times))
        {
            evaluator.EvaluateClip(workspace, 0, seconds, token);
            CheckPose(source, workspace, graph.LogicalNodes[0], animation, seconds, (position, direction));
        }

        // A timing-only clip reverts to true rest, then the first clip still produces its original motion.
        evaluator.EvaluateClip(workspace, 1, .5f, token);
        CheckPose(source, workspace, graph.LogicalNodes[0], null, .5f, (position, direction));
        evaluator.EvaluateClip(workspace, 0, .5f, token);
        CheckPose(source, workspace, graph.LogicalNodes[0], animation, .5f, (position, direction));
        Assert.NotEqual(graph.LogicalNodes[0].GetWorldMatrix(animation, 0),
            graph.LogicalNodes[0].GetWorldMatrix(animation, 1));
        Assert.Equal(originalTimes, rotation.Times);
        Assert.Equal(originalControls, rotation.ControlPoints);
        for (var clip = 0; clip < clips.Length; clip++)
        {
            Assert.Same(clips[clip], source.Animations[clip]);
        }
    }

    /// <summary>Constant animation and absent-track clips retain the broad fast path, including rest as one successful window.</summary>
    [Fact]
    public async Task ConstantAndTimingOnlyClipsDoNotPayForSubdivision()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Fixture(false, token);
        var writer = new ModelGlbWriter();
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join("\n", plan.Limitations));
        var proof = Assert.IsType<ModelGltfHierarchyProof>(plan.HierarchyProof);
        Assert.Equal(3, proof.PhaseCount);
        Assert.Equal(proof.PhaseCount, proof.WindowCount);
        Assert.Equal(proof.WindowCount, proof.ProofAttemptCount);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => ModelGltfHierarchyProof.Analyze(source,
            plan.Coordinates, plan.Layers, plan.Draw, plan.GrannySrt, new ModelConvertOptions(), canceled.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_directory));
    }

    /// <summary>Real retained factor domains merge without dropped boundaries, order dependence or mutation.</summary>
    [Fact]
    public void PartitionUsesExactRetainedUnionAndRejectsMismatchedDomains()
    {
        var token = TestContext.Current.CancellationToken;
        var first = TranslationTrack([0, .25f, 1], [0, 0, 0, .01f, 0, 0, .02f, 0, 0], token);
        var second = TranslationTrack([0, .75f, 1], [0, 0, 0, 0, .02f, 0, 0, .03f, 0], token);
        var keys = first.Factors.Times.Concat(second.Factors.Times).Distinct().Order().ToArray();
        var expected = keys.Zip(keys.Skip(1), static (a, b) => (First: a, Last: b)).ToArray();
        var actual = ModelGltfHierarchyWindows.Partition([first, second], token).ToArray();
        Assert.Equal(expected, actual);
        Assert.Equal(actual, ModelGltfHierarchyWindows.Partition([second, first], token));
        Assert.Equal(keys, actual.Select(static window => window.First).Append(actual[^1].Last));
        Assert.Same(first.Destination.Factors, first.Factors);
        var shorter = TranslationTrack([0, .5f], [0, 0, 0, .01f, 0, 0], token);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfHierarchyWindows.Partition([first, shorter], token).ToArray());
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfHierarchyWindows.Partition([first, second], canceled.Token).ToArray());

        var point = TranslationTrack([0], [0, 0, 0], token);
        Assert.Equal([(0f, 0f)], ModelGltfHierarchyWindows.Partition([point], token));
    }

    /// <summary>Failed broad attempts consume the same work allowance as admitted windows; a rejected charge is atomic.</summary>
    /// <param name="dimension">The independent fixed work ceiling being exercised.</param>
    [Theory]
    [InlineData("nodes")]
    [InlineData("joints")]
    [InlineData("influences")]
    [InlineData("directions")]
    public void WorkCeilingsIncludeEveryAttemptWithoutOverflow(string dimension)
    {
        var small = ModelGltfHierarchyProof.MaximumNodePhaseVisits / 2;
        var large = ModelGltfHierarchyGeometry.MaximumInfluencePhaseVisits / 2;
        var budget = new ModelGltfHierarchyWorkBudget(dimension == "nodes" ? small : 0,
            dimension == "joints" ? small : 0, dimension == "influences" ? large : 0,
            dimension == "directions" ? large : 0);
        budget.Charge();
        budget.Charge();
        Assert.Equal(2, budget.Attempts);
        Assert.Throws<NotSupportedException>(budget.Charge);
        Assert.Equal(2, budget.Attempts);
        var overflow = new ModelGltfHierarchyWorkBudget(0, long.MaxValue, 0, 0);
        Assert.Throws<NotSupportedException>(overflow.Charge);
        Assert.Equal(0, overflow.Attempts);
    }

    /// <summary>
    ///     Builds a small authored lit triangle, a native parent, one raw rotation clip and one explicit timing-only
    ///     clip.
    /// </summary>
    private static ModelDocument Fixture(bool rotating, CancellationToken token)
    {
        var times = rotating ? Enumerable.Range(0, 17).Select(static index => index / 16f).ToArray() : [0f];
        var controls = new float[4 * times.Length];
        for (var key = 0; key < times.Length; key++)
        {
            var halfAngle = rotating ? -.5 + times[key] : 0;
            controls[key * 4 + 2] = (float)Math.Sin(halfAngle);
            controls[key * 4 + 3] = (float)Math.Cos(halfAngle);
        }

        var rotation = new SceneGrannyCurve(rotating ? 1 : 0, 4, times, controls);
        var curve = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, rotation, cancellationToken: token);
        var normal = new Vector3(2, .5f, .25f);
        var tangent = new Vector4(0, 2, .125f, -1);
        var primitive = new ScenePrimitive("lit triangle",
            [
                new SceneVertex(new Vector3(.005f, 0, 0), normal, Vector4.One, Vector2.Zero),
                new SceneVertex(new Vector3(.01f, .005f, 0), normal, Vector4.One, Vector2.UnitX),
                new SceneVertex(new Vector3(.005f, .01f, 0), normal, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            tangents: new SceneTangents([tangent, tangent, tangent]), normalMode: SceneNormalMode.Vertex);
        return new ModelDocument("fixture", "synchronized proof windows", [new SceneDefinition("scene", [1])],
            [
                new SceneNode("child", Matrix4x4.Identity, meshIndex: 0)
                    { WorldComposition = SceneWorldComposition.Granny1Pc53 },
                new SceneNode("native parent", Matrix4x4.CreateScale(1.03125f, .96875f, 1) *
                                               Matrix4x4.CreateTranslation(.03125f, 0, 0), [0])
                    { WorldComposition = SceneWorldComposition.Granny1Pc53 }
            ],
            [new SceneMesh("triangle", [primitive])], [new SceneMaterial("lit", Vector4.One, unlit: false)],
            animations:
            [
                new SceneAnimation("retained rotation", [], matrixTracks: [new SceneMatrixTrack(0, curve)],
                    durationSeconds: 1),
                new SceneAnimation("rest with clock", [], durationSeconds: 1,
                    clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
            ]);
    }

    /// <summary>Prepares real numeric input and certified output factors for a bounded partition test.</summary>
    private static ModelGltfGrannySrtTrack TranslationTrack(float[] times, float[] values, CancellationToken token)
    {
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(times.Length == 1 ? 0 : 1, 3, times, values), null, cancellationToken: token);
        var lowered = SceneGranny1SrtComponentConversion.LowerWindow(source, times[0], times[^1], token);
        var factors = ModelGltfAnimatedAffineConversion.Lower(lowered, token);
        return new ModelGltfGrannySrtTrack(0, 0, new SceneMatrixTrack(0, source),
            ModelGltfTrsDestinationCertificate.Analyze(factors, token));
    }

    /// <summary>Proves the fixture needs tighter domains by rejecting its original whole-clip direction envelope.</summary>
    private static void RejectBroadDirectionEnvelope(ModelDocument source, ModelGlbPlan plan,
        ModelGltfGrannySrtTrack track, CancellationToken token)
    {
        var local = track.Destination;
        var output = ModelGltfHierarchyLocals.Output(plan.Coordinates, token);
        var nodes = new[]
        {
            new(1, local.SourceRuntimeLocalEnvelope, local.CompleteAbsoluteLocalError,
                [local.ChildRuntimeEnvelope, local.ParentRuntimeEnvelope], SceneWorldComposition.Granny1Pc53),
            ModelGltfHierarchyLocals.Rest(source.Nodes[1], null, null, token)
        };
        var hierarchy = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        var authored = source.Meshes[0].Primitives[0].Vertices[0].Normal;
        Assert.Throws<NotSupportedException>(() => SceneDirectionTransportCertificate.Enclose(hierarchy[0], authored,
            output: output, cancellationToken: token));
    }

    /// <summary>Retains transform semantics in a geometry-free pose view without changing the source passed to the writer.</summary>
    private static ModelDocument PoseOnly(ModelDocument source)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes,
            source.Nodes.Select(static node => new SceneNode(node.Name, node.LocalTransform, node.Children)
                { WorldComposition = node.WorldComposition }), [], [], animations: source.Animations);
    }

    /// <summary>Visits every emitted boundary and every representable interval midpoint without reducing the test sample set.</summary>
    private static IEnumerable<float> BoundaryAndInteriorTimes(IReadOnlyList<float> keys)
    {
        for (var key = 0; key < keys.Count; key++)
        {
            yield return keys[key];
            if (key + 1 == keys.Count)
            {
                continue;
            }

            var midpoint = (float)(keys[key] + ((double)keys[key + 1] - keys[key]) / 2);
            if (midpoint > keys[key] && midpoint < keys[key + 1])
            {
                yield return midpoint;
            }
        }
    }

    /// <summary>Reads one complete successful bound for the original mesh node.</summary>
    private static ModelFidelityBounds Bounds(ModelFidelityReport report, string reason)
    {
        var row = Assert.Single(report.Rows, row => row.Target.Index == 0 && row.ReasonCode == reason);
        var result = Assert.IsType<ModelFidelityBounds>(row.Bounds);
        Assert.True(result.IsWithinLimit);
        Assert.True(double.IsFinite(Assert.IsType<double>(result.ObservedError)));
        return result;
    }

    /// <summary>Compares saved matrix playback and prepared directions with the independently evaluated original pose.</summary>
    private static void CheckPose(ModelDocument source, ScenePoseWorkspace workspace, Node node, Animation? animation,
        float seconds, (ModelFidelityBounds Position, ModelFidelityBounds Direction) bounds)
    {
        var sourceMap = workspace.WorldMatrices.Span[0];
        var destinationMap = animation is null ? node.WorldMatrix : node.GetWorldMatrix(animation, seconds);
        var authored = source.Meshes[0].Primitives[0];
        var encoded = Assert.Single(node.Mesh.Primitives);
        var positions = encoded.GetVertexAccessor("POSITION").AsVector3Array();
        for (var vertex = 0; vertex < positions.Count; vertex++)
        {
            var expected = Vector3.Transform(authored.Vertices[vertex].Position, sourceMap);
            var actual = Vector3.Transform(positions[vertex], destinationMap);
            var dx = (double)actual.X - expected.X;
            var dy = (double)actual.Y - expected.Y;
            var dz = (double)actual.Z - expected.Z;
            var error = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            Assert.True(error <= bounds.Position.ObservedError,
                string.Create(CultureInfo.InvariantCulture,
                    $"Position at {seconds:R}: {error:R} > {bounds.Position.ObservedError:R}."));
        }

        Span<double> linear = stackalloc double[9];
        SceneNormalTransform.SetRigid(sourceMap, linear);
        var rawNormal = authored.Vertices[0].Normal;
        var rawTangent = authored.Tangents!.Values[0];
        Assert.Equal(SceneNormalStatus.Defined, SceneNormalTransform.Transform(linear, rawNormal,
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, out var sourceNormal));
        SceneNormalTransform.TransformBasis(linear, rawNormal, new Vector3(rawTangent.X, rawTangent.Y, rawTangent.Z),
            rawTangent.W, out var sourceTangent, out var sourceBitangent);
        var normal = encoded.GetVertexAccessor("NORMAL").AsVector3Array()[0];
        var tangent = encoded.GetVertexAccessor("TANGENT").AsVector4Array()[0];
        var tangentVector = new Vector3(tangent.X, tangent.Y, tangent.Z);
        var angular = Assert.IsType<double>(bounds.Direction.ObservedError);
        CheckAngle(sourceNormal, FloatNormal(destinationMap, normal), angular, seconds);
        CheckAngle(sourceTangent, Vector3.TransformNormal(tangentVector, destinationMap), angular, seconds);
        CheckAngle(sourceBitangent,
            Vector3.TransformNormal(Vector3.Cross(normal, tangentVector) * tangent.W, destinationMap), angular,
            seconds);
    }

    /// <summary>Executes the explicitly qualified Float32 scaled-cofactor normal path on the actual saved matrix.</summary>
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

    /// <summary>Measures small signed-direction differences in binary64 without losing them to Float32 acos rounding.</summary>
    private static void CheckAngle(Vector3 source, Vector3 destination, double bound, float seconds)
    {
        var x = (double)source.Y * destination.Z - (double)source.Z * destination.Y;
        var y = (double)source.Z * destination.X - (double)source.X * destination.Z;
        var z = (double)source.X * destination.Y - (double)source.Y * destination.X;
        var dot = (double)source.X * destination.X + (double)source.Y * destination.Y +
                  (double)source.Z * destination.Z;
        Assert.True(dot > 0);
        var angle = Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * 180 / Math.PI;
        Assert.True(double.IsFinite(angle) && angle <= bound,
            string.Create(CultureInfo.InvariantCulture, $"Direction at {seconds:R}: {angle:R} > {bound:R}."));
    }

    /// <summary>Checks exact raw controls plus the timing-only clip that has no standard transform channel.</summary>
    private static void CheckSourceMetadata(ModelRoot graph, float[] times, float[] controls)
    {
        var extras = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!;
        var carrier = extras[ModelGltfGrannySrtMetadata.ExtrasName]!;
        Assert.Equal("sourceMetadataOnly", carrier["execution"]!.GetValue<string>());
        var clips = carrier["clips"]!.AsArray();
        Assert.Equal(2, clips.Count);
        Assert.Equal(0, clips[0]!["outputAnimation"]!.GetValue<int>());
        Assert.Equal(1, clips[1]!["sourceAnimation"]!.GetValue<int>());
        Assert.Null(clips[1]!["outputAnimation"]);
        Assert.Equal(1f, clips[1]!["durationSeconds"]!.GetValue<float>());
        var rotation = clips[0]!["tracks"]![0]!["source"]!["rotation"]!;
        Assert.Equal(times, graph.LogicalAccessors[rotation["input"]!.GetValue<int>()].AsScalarArray());
        Assert.Equal(controls, graph.LogicalAccessors[rotation["output"]!.GetValue<int>()].AsScalarArray());
    }
}
