// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Exercises actual GLB emission, standard-channel import and retained raw Granny descriptors.</summary>
public sealed class ModelGlbGrannyNumericTests : IProgress<ModelWriteProgress>
{
    private CancellationTokenSource? _cancelAtLower;

    /// <summary>Cancels at the real writer's lowering boundary, before an output can be published.</summary>
    void IProgress<ModelWriteProgress>.Report(ModelWriteProgress value)
    {
        if (value.Phase == "lower")
        {
            _cancelAtLower?.Cancel();
        }
    }

    /// <summary>All admitted numeric degrees preserve samples through both standard GLB and shared readback.</summary>
    /// <param name="degree">The independently retained source degree.</param>
    /// <param name="property">Translation or scale, with its own value-error domain.</param>
    [Theory]
    [InlineData(0, SceneTransformProperty.Translation)]
    [InlineData(1, SceneTransformProperty.Translation)]
    [InlineData(2, SceneTransformProperty.Translation)]
    [InlineData(0, SceneTransformProperty.Scale)]
    [InlineData(1, SceneTransformProperty.Scale)]
    [InlineData(2, SceneTransformProperty.Scale)]
    public async Task NumericDegreesRoundTrip(int degree, SceneTransformProperty property)
    {
        var curve = new SceneGrannyCurve(degree, 3, [0.25f, 0.75f, 1.5f, 2.5f],
            [1, 2, 3, 2, 2.5f, 4, 3, 1.5f, 2, 4, 3, 1], degree == 2 ? 3 : 0);
        var source = Document(curve, property, 3);
        await RoundTrip(source, curve, property,
            [0, 0.125f, 0.25f, 0.5f, 0.75f, 1, 1.5f, 2, 2.5f, 2.75f, 3]);
    }

    /// <summary>Repeated knots keep first-equal inclusive ownership, including each neighboring Float32 sample.</summary>
    [Fact]
    public async Task InclusiveRepeatedKnotsRetainRawDataAndBoundaryEvidence()
    {
        var curve = new SceneGrannyCurve(0, 3, [-1, 0.5f, 0.5f, 1.5f],
            [-0f, 1, 2, 3, 4, 5, 30, 40, 50, 6, 7, 8],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var source = Document(curve, SceneTransformProperty.Translation, 2);
        var plan = await RoundTrip(source, curve, SceneTransformProperty.Translation,
            [0, MathF.BitDecrement(0.5f), 0.5f, MathF.BitIncrement(0.5f), 1, 1.5f, 2]);
        var row = Assert.Single(plan.Fidelity.Rows,
            item => item.ReasonCode == "animation.granny-inclusive-boundary");
        Assert.Equal("seconds", row.Bounds!.Unit);
        Assert.True(row.Bounds.ObservedError >= (double)MathF.BitIncrement(0.5f) - 0.5f);
        Assert.True(row.Bounds.IsWithinLimit);
    }

    /// <summary>A singleton keeps its authored degree while the emitted constant keys retain the full clip interval.</summary>
    [Fact]
    public async Task SingletonQuadraticRetainsDegreeAndClipEnd()
    {
        var curve = new SceneGrannyCurve(2, 3, [-2], [1, 2, 3]);
        await RoundTrip(Document(curve, SceneTransformProperty.Translation, 4), curve,
            SceneTransformProperty.Translation, [0, 1, 4]);
        Assert.Equal(2, curve.Degree);
        Assert.Equal(0, curve.CurveDurationSeconds);
    }

    /// <summary>Large Float32 time spacing cannot silently turn exact inclusive samples into a visibly delayed jump.</summary>
    [Fact]
    public async Task CoarseInclusiveBoundaryRefusesInsteadOfRelaxingTimeLimit()
    {
        var curve = new SceneGrannyCurve(0, 3, [16384, 16385], [1, 2, 3, 4, 5, 6],
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var plan = await Plan(new ModelGlbWriter(), Document(curve, SceneTransformProperty.Translation, 16386));
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "animation.granny-unrepresentable" &&
                                                   row.Description.Contains("time allowance",
                                                       StringComparison.Ordinal));
    }

    /// <summary>
    ///     Adjacent source knots can form an ordinary continuous ramp even when Float32 spacing exceeds the jump
    ///     allowance.
    /// </summary>
    [Fact]
    public async Task ContinuousLargeTimeAdjacentKnotsDoNotBecomeDiscontinuityBridges()
    {
        var first = 8192f;
        var last = MathF.BitIncrement(first);
        var curve = new SceneGrannyCurve(1, 3, [first, last], [0, 0, 0, 1, 2, 3]);
        var plan = await RoundTrip(Document(curve, SceneTransformProperty.Translation, last), curve,
            SceneTransformProperty.Translation, [0, MathF.BitDecrement(first), first, last]);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.ReasonCode == "animation.granny-boundary-bridge");
    }

    /// <summary>Repeated-knot jumps retain their source-time evidence and still refuse a bridge beyond the supported limit.</summary>
    [Theory]
    [InlineData(1, false, false)]
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    [InlineData(2, true, false)]
    [InlineData(1, false, true)]
    [InlineData(1, true, true)]
    [InlineData(2, false, true)]
    [InlineData(2, true, true)]
    public async Task GenuineRepeatedKnotJumpsRetainBoundaryAdmission(int degree, bool coarse, bool terminal)
    {
        var boundary = coarse ? 16384f : 1f;
        var times = degree == 1
            ? new[] { boundary - 1, boundary, boundary, boundary + 1 }
            : new[] { boundary - 1, boundary, boundary, boundary, boundary + 1 };
        if (terminal)
        {
            times[^1] = boundary;
        }

        var controls = new float[times.Length * 3];
        controls[2 * 3] = 8;
        var curve = new SceneGrannyCurve(degree, 3, times, controls, degree == 2 ? boundary + 2 : 0);
        var plan = await Plan(new ModelGlbWriter(), Document(curve, SceneTransformProperty.Translation, boundary + 1));
        if (coarse)
        {
            Assert.False(plan.IsSupported);
            Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "animation.granny-unrepresentable" &&
                                                       row.Description.Contains("time allowance",
                                                           StringComparison.Ordinal));
        }
        else
        {
            Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
            var evidence = Assert.Single(plan.Fidelity.Rows,
                row => row.ReasonCode == "animation.granny-boundary-bridge");
            Assert.True(evidence.Bounds!.ObservedError >= (double)boundary - MathF.BitDecrement(boundary));
            Assert.True(evidence.Bounds.IsWithinLimit);
        }
    }

    /// <summary>A composed clock reaches signed source time and extrapolated final pairs without applying either clock twice.</summary>
    [Fact]
    public async Task ComposedClocksUseSignedReachedHull()
    {
        var curve = new SceneGrannyCurve(1, 3, [-2, -1, 0], [1, 2, 3, 2, 4, 6, 3, 6, 9]);
        var outer = new SceneAnimationClock(1, -1, -1, 1, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(2, 0, -2, 2, SceneAnimationCycle.Clamp);
        var source = Document(curve, SceneTransformProperty.Translation, clipClock: outer, trackClock: inner);
        var plan = await RoundTrip(source, curve, SceneTransformProperty.Translation, [0, 0.25f, 0.5f, 1, 1.5f, 2]);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "animation.granny-clock-retimed");
        Assert.Same(curve, source.Animations[0].TransformTracks[0].GrannyCurve);
        Assert.Same(inner, source.Animations[0].TransformTracks[0].Clock);
    }

    /// <summary>Clock-free copies and composition preserve the numeric source instead of inventing ordinary empty keys.</summary>
    [Fact]
    public void CopiesRetainExactPayload()
    {
        var curve = new SceneGrannyCurve(1, 3, [-1, 1], [1, 2, 3, 4, 5, 6]);
        var clock = new SceneAnimationClock(1, -1, -1, 1, SceneAnimationCycle.Clamp);
        var source = Document(curve, SceneTransformProperty.Translation, trackClock: clock);
        var original = source.Animations[0].TransformTracks[0];
        var clockFree = ModelGltfClockLowering.WithoutClock(original);
        Assert.Same(curve, clockFree.GrannyCurve);
        Assert.Null(clockFree.Clock);
        Assert.Empty(clockFree.Times);
        var composition = ModelSceneComposer.Compose("placed",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.Identity)
            ],
            source.Units!, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, composition.Document.Animations.Count);
        var copied = Assert.Single(composition.Document.Animations[1].TransformTracks);
        Assert.Same(curve, copied.GrannyCurve);
        Assert.Same(clock, copied.Clock);
        Assert.NotEqual(original.NodeIndex, copied.NodeIndex);
    }

    /// <summary>The existing authored-duration and declared-clock boundary remains an explicit refusal.</summary>
    [Fact]
    public async Task AuthoredDurationWithClockIsNotSilentlyClipped()
    {
        var curve = new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 4, 5, 6]);
        var source = Document(curve, SceneTransformProperty.Translation, 2,
            new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));
        var plan = await Plan(new ModelGlbWriter(), source);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "animation.clock-duration-unsupported");
        Assert.Same(curve, source.Animations[0].TransformTracks[0].GrannyCurve);
    }

    /// <summary>Unreachable source controls cannot bypass the original count or exact-payload metadata budgets.</summary>
    [Fact]
    public async Task SourceBudgetsRefuseWithoutTruncatingPayload()
    {
        var count = SceneGrannyComponentConversion.MaximumKeys + 1;
        var curve = new SceneGrannyCurve(0, 3, Enumerable.Repeat(1f, count), new float[count * 3]);
        var source = Document(curve, SceneTransformProperty.Translation, 0);
        var plan = await Plan(new ModelGlbWriter(), source);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Limitations, reason => reason.Contains("65,536", StringComparison.Ordinal) ||
                                                    reason.Contains("metadata", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(count, curve.ControlPointCount);
        Assert.Equal(count * 3, curve.ControlPoints.Count);
    }

    /// <summary>Cancellation at actual lowering preserves an existing destination and the retained source payload.</summary>
    [Fact]
    public async Task CancellationBeforeEmissionPreservesDestination()
    {
        var curve = new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 4, 5, 6]);
        var source = Document(curve, SceneTransformProperty.Translation, 2);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source, true);
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-granny-cancel-");
        try
        {
            var path = Path.Combine(directory.FullName, "existing.glb");
            var original = new byte[] { 3, 1, 4, 1, 5 };
            await File.WriteAllBytesAsync(path, original, TestContext.Current.CancellationToken);
            using var cancellation =
                CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            _cancelAtLower = cancellation;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                writer.WriteAsync(new ModelWriteRequest(plan, path, this), cancellation.Token));
            Assert.Equal(original, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            Assert.Same(curve, source.Animations[0].TransformTracks[0].GrannyCurve);
        }
        finally
        {
            _cancelAtLower = null;
            directory.Delete(true);
        }
    }

    /// <summary>Writes and reads the real GLB, then compares independent standard playback to the unchanged source sampler.</summary>
    private static async Task<ModelGlbPlan> RoundTrip(ModelDocument source, SceneGrannyCurve curve,
        SceneTransformProperty property, IEnumerable<float> samples)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, item => item.ReasonCode == "animation.granny-converted");
        Assert.True(row.Bounds!.IsWithinLimit);
        var directory = Directory.CreateTempSubdirectory("multitool-granny-roundtrip-");
        try
        {
            var path = Path.Combine(directory.FullName, "curve.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            var graph = ModelRoot.Load(path);
            var graphAnimation = Assert.Single(graph.LogicalAnimations);
            var sampler = property == SceneTransformProperty.Translation
                ? graphAnimation.FindTranslationChannel(graph.LogicalNodes[0]).GetTranslationSampler()
                : graphAnimation.FindScaleChannel(graph.LogicalNodes[0]).GetScaleSampler();
            var readback = SceneGlbImporter.Read(await File.ReadAllBytesAsync(path, token), "readback",
                cancellationToken: token);
            var importedClip = Assert.Single(readback.Animations);
            Assert.Null(importedClip.Clock);
            var importedTrack = Assert.Single(importedClip.TransformTracks);
            if (source.Animations[0].DurationSeconds is { } duration)
            {
                Assert.Equal(duration, importedTrack.Times[^1]);
            }

            Assert.Null(importedTrack.Clock);
            Assert.Null(importedTrack.GrannyCurve);
            Assert.NotEqual(SceneInterpolation.Granny, importedTrack.Interpolation);
            var metadata =
                JsonNode.Parse(readback.ExtrasJson!)!["glTF"]!["extras"]!["multitoolAnimationMetadata"]!["clips"]![0]![
                    "transformTracks"]![0]!["grannyCurve"]!;
            Assert.Equal(curve.Degree, metadata["degree"]!.GetValue<int>());
            Assert.Equal(curve.ComponentCount, metadata["componentCount"]!.GetValue<int>());
            Assert.Equal(curve.ControlPointCount, metadata["controlPointCount"]!.GetValue<int>());
            Assert.Equal(curve.CurveDurationSeconds, metadata["curveDurationSeconds"]!.GetValue<float>());
            Assert.Equal(curve.KnotSelection.ToString(), metadata["knotSelection"]!.GetValue<string>());
            Assert.Equal(curve.Times.Select(BitConverter.SingleToInt32Bits),
                metadata["times"]!.AsArray().Select(value => BitConverter.SingleToInt32Bits(value!.GetValue<float>())));
            Assert.Equal(curve.ControlPoints.Select(BitConverter.SingleToInt32Bits),
                metadata["controlPoints"]!.AsArray()
                    .Select(value => BitConverter.SingleToInt32Bits(value!.GetValue<float>())));
            var evaluator = new ScenePoseEvaluator(readback, token);
            var pose = evaluator.CreateWorkspace(0, token);
            var expectedValues = new float[3];
            var sourceClip = source.Animations[0];
            var sourceTrack = sourceClip.TransformTracks[0];
            foreach (var time in samples)
            {
                var sourceTime = sourceClip.Clock?.Map(time) ?? time;
                sourceTime = sourceTrack.Clock?.Map(sourceTime) ?? sourceTime;
                curve.Sample(sourceTime, expectedValues, token);
                var expected = new Vector3(expectedValues[0], expectedValues[1], expectedValues[2]);
                var actual = SampleSerializedVector(sampler, time);
                var allowance = property == SceneTransformProperty.Translation ? 0.0005f : 0.00002f;
                Assert.True(Vector3.Distance(expected, actual) <= allowance,
                    string.Create(CultureInfo.InvariantCulture,
                        $"{property}, degree {curve.Degree}, time {time:R}, source time {sourceTime:R}: expected {expected}, serialized {actual}, allowance {allowance:R}."));
                evaluator.EvaluateClip(pose, 0, time, token);
                var matrix = pose.LocalMatrices.Span[importedTrack.NodeIndex];
                var imported = property == SceneTransformProperty.Translation
                    ? matrix.Translation
                    : new Vector3(matrix.M11, matrix.M22, matrix.M33);
                Assert.True(Vector3.Distance(actual, imported) <= allowance,
                    string.Create(CultureInfo.InvariantCulture,
                        $"{property}, degree {curve.Degree}, time {time:R}: serialized {actual}, imported pose {imported}, allowance {allowance:R}."));
            }

            return plan;
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>
    ///     Evaluates serialized glTF cubic derivatives with their segment duration, independently of the production
    ///     lowerer.
    /// </summary>
    /// <param name="sampler">The actual emitted accessor-backed standard channel.</param>
    /// <param name="time">The finite destination time to inspect.</param>
    /// <returns>The standard endpoint hold, STEP/LINEAR value, or duration-scaled Hermite value.</returns>
    /// <remarks>
    ///     The vendored SharpGLTF generic CubicSampler treats raw derivatives as normalized-segment tangents.
    ///     Read accessor keys directly here, as the existing B-spline export tests do, so a non-unit interval tests
    ///     the encoded glTF contract rather than that runtime sampler's missing duration multiplication.
    /// </remarks>
    private static Vector3 SampleSerializedVector(IAnimationSampler<Vector3> sampler, float time)
    {
        if (sampler.InterpolationMode != AnimationInterpolationMode.CUBICSPLINE)
        {
            return sampler.CreateCurveSampler().GetPoint(time);
        }

        return SerializedGlbVectorSampler.SampleCubic(sampler.GetCubicKeys().ToArray(), time);
    }

    /// <summary>Plans through the public writer and its actual preflight result.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source, bool overwrite = false)
    {
        var token = TestContext.Current.CancellationToken;
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment,
            new ModelConvertOptions(overwrite: overwrite), token));
    }

    /// <summary>Creates one visible authored-TRS node with known units and optional explicit timeline ownership.</summary>
    private static ModelDocument Document(SceneGrannyCurve curve, SceneTransformProperty property,
        float? duration = null, SceneAnimationClock? clipClock = null, SceneAnimationClock? trackClock = null)
    {
        return new ModelDocument("synthetic", "Granny numeric", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ],
            animations:
            [
                new SceneAnimation("clip", [], transformTracks:
                    [
                        new SceneTransformTrack(0, property, [], [], SceneInterpolation.Granny, trackClock,
                            grannyCurve: curve)
                    ],
                    durationSeconds: duration, clock: clipClock)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
