// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks actual GLB source-curve samples against independent normalized Hermite polynomials.</summary>
public sealed class ModelGlbSourceCurveTests : IProgress<ModelWriteProgress>
{
    private static readonly float[] Times = [0, 2, 5];
    private static readonly float[] ProbeTimes = [0, 0.5f, 1, 2, 2.75f, 3.5f, 5];
    private static readonly float[] KeyValues = [0, 4, 10];
    private static readonly float[] HermiteValues = [99, 0, 2, 3, 4, 6, 9, 10, 77];
    private static readonly float[] Fallback = [90, 80, 70];

    private static readonly SceneTbcParameters[] Parameters =
        [new(0.1f, 0.2f, 0.3f), new(0.2f, -0.25f, 0.5f), new(-0.1f, 0.4f, -0.2f)];

    private CancellationTokenSource? _cancelAtLower;

    /// <summary>Cancels synchronously at the writer's lowering boundary so the cancellation test is deterministic.</summary>
    void IProgress<ModelWriteProgress>.Report(ModelWriteProgress value)
    {
        if (value.Phase == "lower")
        {
            _cancelAtLower?.Cancel();
        }
    }

    /// <summary>
    ///     Unequal key spacing preserves transform and morph curves, endpoint semantics, fallback and named source
    ///     metadata.
    /// </summary>
    /// <param name="interpolation">Normalized Hermite triples or component TBC with supplied boundaries.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public async Task UnequalIntervalsPreserveEmittedCurves(SceneInterpolation interpolation)
    {
        var source = Fixture(interpolation);
        var originalTransform = source.Animations[0].TransformTracks[0];
        var originalMorph = source.Animations[0].MorphTracks[0];
        var transformCopy = originalTransform.Values.ToArray();
        var morphCopy = originalMorph.Weights.ToArray();
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Equal(2, plan.Fidelity.Rows.Count(row => row.ReasonCode == "animation.source-curve-converted"));
        Assert.All(plan.Fidelity.Rows.Where(row => row.ReasonCode == "animation.source-curve-converted"),
            row => Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome));
        var directory = Directory.CreateTempSubdirectory("multitool-source-curves-").FullName;
        try
        {
            var output = Path.Combine(directory, "curves.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(output);
            var animation = Assert.Single(graph.LogicalAnimations);
            var transform = animation.FindTranslationChannel(graph.LogicalNodes[0]).GetTranslationSampler();
            var morph = animation.FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
            Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, transform.InterpolationMode);
            Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, morph.InterpolationMode);
            var cubic = transform.GetCubicKeys().ToArray();
            var morphCubic = morph.GetCubicKeys().ToArray();
            Assert.Equal(Times, cubic.Select(key => key.Key));
            Assert.Equal(Times, morphCubic.Select(key => key.Key));
            // The pinned SharpGLTF runtime sampler omits the interval multiplier. Inspect serialized tuples
            // with the glTF formula directly so that serializer correctness is independent of that sampler.
            foreach (var time in ProbeTimes)
            {
                var expected = Expected(interpolation, time);
                Assert.InRange(Math.Abs(SampleGlbCubic(cubic, time, static value => value.X) - expected), 0, 0.00001);
                Assert.InRange(Math.Abs(SampleGlbCubic(morphCubic, time, static value => value[0]) - expected), 0,
                    0.00001);
            }

            Assert.Equal(Vector3.Zero, cubic[0].Value.TangentIn);
            Assert.Equal(Vector3.Zero, cubic[^1].Value.TangentOut);
            Assert.Equal(0f, Assert.Single(morphCubic[0].Value.TangentIn));
            Assert.Equal(0f, Assert.Single(morphCubic[^1].Value.TangentOut));
            for (var key = 0; key < cubic.Length; key++)
            {
                var incoming = key switch
                {
                    0 => 0d, 1 => interpolation == SceneInterpolation.Hermite ? 1.5 : 1.56, _ => 3d
                };
                var outgoing = key switch
                {
                    0 => 1d, 1 => interpolation == SceneInterpolation.Hermite ? 2 : 1.32, _ => 0d
                };
                Assert.Equal(KeyValues[key], cubic[key].Value.Value.X);
                Assert.Equal(KeyValues[key], Assert.Single(morphCubic[key].Value.Value));
                Assert.InRange(Math.Abs(cubic[key].Value.TangentIn.X - incoming), 0, 0.00001);
                Assert.InRange(Math.Abs(cubic[key].Value.TangentOut.X - outgoing), 0, 0.00001);
                Assert.InRange(Math.Abs(Assert.Single(morphCubic[key].Value.TangentIn) - incoming), 0, 0.00001);
                Assert.InRange(Math.Abs(Assert.Single(morphCubic[key].Value.TangentOut) - outgoing), 0, 0.00001);
            }

            var clip = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]![0]!;
            Assert.Equal(0, clip["sourceAnimation"]!.GetValue<int>());
            var transformMetadata = clip["transformTracks"]![0]!;
            var morphMetadata = clip["morphTracks"]![0]!;
            AssertMetadata(transformMetadata, interpolation, 3);
            AssertMetadata(morphMetadata, interpolation, 1);
            Assert.Equal(Fallback,
                transformMetadata["staticValue"]!.AsArray().Select(value => value!.GetValue<float>()));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Equal(transformCopy, originalTransform.Values);
        Assert.Equal(morphCopy, originalMorph.Weights);
        Assert.Equal(Fallback, originalTransform.StaticValue);
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(Legacy(source), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Single source keys hold through ordinary STEP channels without boundary guesses or fake source keys.</summary>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public async Task SingleSourceKeyBecomesStep(SceneInterpolation interpolation)
    {
        var source = Fixture(interpolation, true);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-source-hold-").FullName;
        try
        {
            var output = Path.Combine(directory, "hold.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(output);
            var animation = Assert.Single(graph.LogicalAnimations);
            var transform = animation.FindTranslationChannel(graph.LogicalNodes[0]).GetTranslationSampler();
            var morph = animation.FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
            Assert.Equal(AnimationInterpolationMode.STEP, transform.InterpolationMode);
            Assert.Equal(AnimationInterpolationMode.STEP, morph.InterpolationMode);
            Assert.Equal(4f, Assert.Single(transform.GetLinearKeys()).Value.X);
            Assert.Equal(4f, Assert.Single(morph.GetLinearKeys()).Value[0]);
            Assert.Equal(4f, transform.CreateCurveSampler().GetPoint(100).X);
            Assert.Equal(4f, morph.CreateCurveSampler().GetPoint(100)[0]);
            var clip = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]![0]!;
            Assert.Equal(interpolation.ToString(), clip["morphTracks"]![0]!["interpolation"]!.GetValue<string>());
            Assert.Null(clip["morphTracks"]![0]!["tbcEndpoints"]);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Finite source tangents that overflow or vanish as output derivatives cannot publish a flattened curve.</summary>
    /// <param name="underflow">Whether division loses a nonzero value instead of overflowing.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnrepresentableDerivativesBlockPublication(bool underflow)
    {
        float[] times = [0, underflow ? float.MaxValue : float.Epsilon];
        float[] values = [0, 0, underflow ? float.Epsilon : float.MaxValue, 0, 1, 0];
        var source = Document([new SceneMorphTrack(0, 1, times, values, SceneInterpolation.Hermite)], []);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.curve-unrepresentable");
        Assert.Equal("animation/morph-tracks/0/interpolation", row.FeatureId);
        var directory = Directory.CreateTempSubdirectory("multitool-curve-range-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "invalid.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Cancellation between admitted source curves and lowering leaves no output and does not alter source payloads.</summary>
    [Fact]
    public async Task CancellationBeforeLoweringKeepsSourceAndDestinationIntact()
    {
        var source = Fixture(SceneInterpolation.Tbc);
        var before = source.Animations[0].MorphTracks[0].Weights.ToArray();
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        var directory = Directory.CreateTempSubdirectory("multitool-curve-cancel-").FullName;
        using var cancellation = new CancellationTokenSource();
        _cancelAtLower = cancellation;
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "cancelled.glb"), this), cancellation.Token));
            Assert.Empty(Directory.GetFiles(directory));
            Assert.Equal(before, source.Animations[0].MorphTracks[0].Weights);
        }
        finally
        {
            _cancelAtLower = null;
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Checks original indices, interpolation and exact named source TBC values without using the tangent helper.</summary>
    private static void AssertMetadata(JsonNode row, SceneInterpolation interpolation, int width)
    {
        Assert.Equal(0, row["sourceTrack"]!.GetValue<int>());
        Assert.Equal(0, row["sourceNode"]!.GetValue<int>());
        Assert.Equal(interpolation.ToString(), row["interpolation"]!.GetValue<string>());
        if (interpolation == SceneInterpolation.Hermite)
        {
            Assert.Null(row["tbcParameters"]);
            Assert.Null(row["tbcEndpoints"]);
            return;
        }

        var parameters = row["tbcParameters"]!.AsArray();
        Assert.Equal(Parameters.Length, parameters.Count);
        for (var index = 0; index < Parameters.Length; index++)
        {
            Assert.Equal(index, parameters[index]!["sourceKey"]!.GetValue<int>());
            Assert.Equal(Parameters[index].Tension, parameters[index]!["tension"]!.GetValue<float>());
            Assert.Equal(Parameters[index].Continuity, parameters[index]!["continuity"]!.GetValue<float>());
            Assert.Equal(Parameters[index].Bias, parameters[index]!["bias"]!.GetValue<float>());
        }

        Assert.Equal(width, row["tbcEndpoints"]!["startOutgoing"]!.AsArray().Count);
        Assert.Equal(2f, row["tbcEndpoints"]!["startOutgoing"]![0]!.GetValue<float>());
        Assert.Equal(9f, row["tbcEndpoints"]!["endIncoming"]![0]!.GetValue<float>());
    }

    /// <summary>Samples actual reloaded glTF derivatives using each serialized segment's duration.</summary>
    /// <typeparam name="T">The serialized vector or complete morph-weight tuple.</typeparam>
    /// <param name="keys">Actual GLB accessor tuples in ascending time order.</param>
    /// <param name="time">The sample time, clamped to the endpoint values.</param>
    /// <param name="component">Reads the tested component from an accessor value or derivative.</param>
    /// <returns>The scalar cubic result with both tangent terms multiplied by the actual interval.</returns>
    /// <remarks>
    ///     Implements the equation in
    ///     <see href="https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html#interpolation-cubic">
    ///         glTF 2.0 cubic
    ///         interpolation
    ///     </see>
    ///     .
    ///     This test oracle deliberately does not call the writer, Core curve sampler or pinned vendor runtime sampler.
    /// </remarks>
    private static double SampleGlbCubic<T>(IReadOnlyList<(float Key, (T TangentIn, T Value, T TangentOut) Value)> keys,
        float time, Func<T, double> component)
    {
        if (time <= keys[0].Key)
        {
            return component(keys[0].Value.Value);
        }

        for (var index = 1; index < keys.Count; index++)
        {
            if (time > keys[index].Key)
            {
                continue;
            }

            var previous = keys[index - 1];
            var next = keys[index];
            var duration = (double)next.Key - previous.Key;
            var u = ((double)time - previous.Key) / duration;
            var u2 = u * u;
            var u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * component(previous.Value.Value) +
                   (u3 - 2 * u2 + u) * duration * component(previous.Value.TangentOut) +
                   (-2 * u3 + 3 * u2) * component(next.Value.Value) +
                   (u3 - u2) * duration * component(next.Value.TangentIn);
        }

        return component(keys[^1].Value.Value);
    }

    /// <summary>
    ///     Evaluates the independent normalized polynomial using analytically derived interior TBC tangents 3.12 and
    ///     3.96.
    /// </summary>
    private static double Expected(SceneInterpolation interpolation, float time)
    {
        var first = time <= 2;
        var u = first ? time / 2d : (time - 2d) / 3d;
        var p0 = first ? 0 : 4;
        var p1 = first ? 4 : 10;
        var outgoing = first ? 2 : interpolation == SceneInterpolation.Hermite ? 6 : 3.96;
        var incoming = first ? interpolation == SceneInterpolation.Hermite ? 3 : 3.12 : 9;
        return (2 * u * u * u - 3 * u * u + 1) * p0 + (u * u * u - 2 * u * u + u) * outgoing +
               (-2 * u * u * u + 3 * u * u) * p1 + (u * u * u - u * u) * incoming;
    }

    /// <summary>Builds scalar morph and X-only translation forms of the same source curve with explicit boundaries.</summary>
    private static ModelDocument Fixture(SceneInterpolation interpolation, bool single = false)
    {
        var times = single ? [0] : Times;
        var scalars = single ? interpolation == SceneInterpolation.Hermite ? [99, 4, 77] : [4]
            : interpolation == SceneInterpolation.Hermite ? HermiteValues : KeyValues;
        var vectors = new float[scalars.Length * 3];
        for (var index = 0; index < scalars.Length; index++)
        {
            vectors[index * 3] = scalars[index];
        }

        var parameters = interpolation == SceneInterpolation.Tbc ? single ? [Parameters[0]] : Parameters : null;
        var scalarEnds = interpolation == SceneInterpolation.Tbc && !single
            ? new SceneTbcEndpointTangents([2], [9])
            : null;
        var vectorEnds = interpolation == SceneInterpolation.Tbc && !single
            ? new SceneTbcEndpointTangents([2, 0, 0], [9, 0, 0])
            : null;
        return Document(
            [
                new SceneMorphTrack(0, 1, times, scalars, interpolation, tbcParameters: parameters,
                    tbcEndpoints: scalarEnds)
            ],
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, times, vectors, interpolation,
                    staticValue: Fallback, tbcParameters: parameters, tbcEndpoints: vectorEnds)
            ]);
    }

    /// <summary>Plans the source through the existing writer preflight and admission.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Derives the direct builder's legacy coordinate wrapper without changing curve declarations.</summary>
    private static ModelDocument Legacy(ModelDocument source)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes,
            source.Nodes, source.Meshes, animations: source.Animations);
    }

    /// <summary>Creates a complete one-target morph domain and authored base TRS for the source curves.</summary>
    private static ModelDocument Document(IEnumerable<SceneMorphTrack> morphs,
        IEnumerable<SceneTransformTrack> transforms)
    {
        return new ModelDocument("synthetic", "source curves", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                        [
                            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                        ], [0, 1, 2],
                        morphTargets: [new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])])
                ], morphWeights: [0])
            ],
            animations: [new SceneAnimation("clip", morphs, transformTracks: transforms)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
