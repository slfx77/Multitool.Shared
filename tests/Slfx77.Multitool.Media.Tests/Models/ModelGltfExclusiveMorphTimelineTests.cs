// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks real GLB sampler durations and held tails after longer exclusive alternatives are omitted.</summary>
public sealed class ModelGltfExclusiveMorphTimelineTests
{
    /// <summary>A terminal key preserves the clip interval and earlier morph samples for complete and scalar inputs.</summary>
    /// <param name="interpolation">Standard source interpolation to retain.</param>
    /// <param name="scalar">Whether the selected target is independently authored.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear, false)]
    [InlineData(SceneInterpolation.Step, false)]
    [InlineData(SceneInterpolation.CubicSpline, false)]
    [InlineData(SceneInterpolation.Linear, true)]
    [InlineData(SceneInterpolation.Step, true)]
    [InlineData(SceneInterpolation.CubicSpline, true)]
    public async Task SelectedMorphHoldsUntilOriginalLastKey(SceneInterpolation interpolation, bool scalar)
    {
        float[] values = interpolation == SceneInterpolation.CubicSpline ? [0, .2f, .1f, -.1f, .6f, 17] : [.2f, .6f];
        var selected = new SceneMorphTrack(0, 1, [0, 2], values, interpolation);
        var scalarCurve = new SceneCurve(1, [0, 2], values, interpolation);
        var clip = new SceneAnimation("long alternative", scalar ? [Hidden()] : [selected, Hidden()],
            morphTargetTracks: scalar ? [new SceneMorphTargetTrack(0, 0, scalarCurve)] : null);
        var source = Document([clip]);
        var graph = await Export(source);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(5, animation.Duration);
        var sampler = Assert.Single(animation.Channels).GetMorphSampler();
        Assert.Equal(interpolation.ToString().ToUpperInvariant(), sampler.InterpolationMode.ToString());
        foreach (var time in new[] { 0, .25f, 1, 1.75f, 2, 2.5f, 4, 5 })
        {
            var expected = time >= 2 ? .6 :
                interpolation == SceneInterpolation.Step ? .2 :
                interpolation == SceneInterpolation.Linear ? .2 + .2 * time : Hermite(time / 2d);
            ModelMorphTargetExportTests.AssertWeights(sampler, time, [expected], 0.000002);
        }

        if (interpolation == SceneInterpolation.CubicSpline)
        {
            var keys = sampler.GetCubicKeys().ToArray();
            Assert.Equal(new float[] { 0, 2, 5 }, keys.Select(key => key.Key));
            Assert.Equal(-.1f, keys[1].Value.TangentIn[0]);
            Assert.Equal(0, keys[1].Value.TangentOut[0]);
            Assert.Equal(0, keys[2].Value.TangentIn[0]);
        }

        Assert.Equal(values, selected.Weights);
        Assert.Equal(values, scalarCurve.Values);
        Assert.Equal(new float[] { 0, 2 }, selected.Times);
        Assert.Same(clip, source.Animations[0]);
    }

    /// <summary>A quaternion-only selected clip retains its earlier cubic curve and holds its final orientation.</summary>
    [Fact]
    public async Task CubicRotationRetainsEarlierSegmentsAndConstantOrientation()
    {
        float[] values =
        [
            0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 1, 0, 3, 4, 5, 6
        ];
        var rotation = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2], values,
            SceneInterpolation.CubicSpline);
        var graph = await Export(Document([new SceneAnimation("rotation", [Hidden()], transformTracks: [rotation])]));
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(5, animation.Duration);
        var sampler = Assert.Single(animation.Channels).GetRotationSampler();
        var keys = sampler.GetCubicKeys().ToArray();
        Assert.Equal(new float[] { 0, 2, 5 }, keys.Select(key => key.Key));
        Assert.Equal(default, keys[1].Value.TangentOut);
        Assert.Equal(default, keys[2].Value.TangentIn);
        var sampled = sampler.CreateCurveSampler();
        foreach (var time in new[] { .5f, 1, 1.5f, 2, 3, 5 })
        {
            var t = Math.Min(time / 2, 1);
            var blend = t * t * (3 - 2 * t);
            var expected = Quaternion.Normalize(new Quaternion(0, 0, blend, 1 - blend));
            Assert.InRange(1 - Math.Abs(Quaternion.Dot(expected, sampled.GetPoint(time))), -0.000001f, 0.000001f);
        }

        Assert.Equal(values, rotation.Values);
    }

    /// <summary>Material-only and visibility-only survivors retain duration without introducing a dummy geometry channel.</summary>
    /// <param name="visibility">Whether the only retained channel is a boolean node pointer.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PointerOnlyClipPreservesOriginalInterval(bool visibility)
    {
        var property = visibility
            ? new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                new SceneCurve(1, [0, 2], [1, 0], SceneInterpolation.Step))
            : new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                new SceneCurve(1, [0, 2], [0, .2f, .1f, -.1f, .6f, 17], SceneInterpolation.CubicSpline));
        var source = Document([new SceneAnimation("pointer", [Hidden()], propertyTracks: [property])]);
        var graph = await Export(source);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(5, animation.Duration);
        var channel = Assert.Single(animation.Channels);
        Assert.Equal(PropertyPath.pointer, channel.TargetNodePath);
        if (visibility)
        {
            var sampler = channel.GetSamplerOrNull<bool>();
            Assert.Equal(new float[] { 0, 2, 5 }, sampler.GetLinearKeys().Select(key => key.Key));
            Assert.False(sampler.CreateCurveSampler().GetPoint(4));
        }
        else
        {
            var sampler = channel.GetSamplerOrNull<Vector4>();
            Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
            var keys = sampler.GetCubicKeys().ToArray();
            Assert.Equal(new float[] { 0, 2, 5 }, keys.Select(key => key.Key));
            foreach (var time in new[] { 0, .5f, 1, 1.5f, 2, 3, 5 })
            {
                Assert.InRange(Math.Abs(SampleAlpha(keys, time) - (time >= 2 ? .6 : Hermite(time / 2d))), 0, 0.000002);
            }
        }

        Assert.Equal(new float[] { 0, 2 }, property.Curve.Times);
    }

    /// <summary>A removed clip does not shift the selected clip whose output window is set by a nontrivial source clock.</summary>
    [Fact]
    public async Task OriginalClockAndClipOrdinalSurviveFullClipOmission()
    {
        var hiddenOnly = new SceneAnimation("same", [Hidden()]);
        var retained = new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 2], [.2f, .6f]), Hidden()],
            clock: new SceneAnimationClock(2, 0, 0, 6, SceneAnimationCycle.Clamp));
        var graph = await Export(Document([hiddenOnly, retained]));
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(3, animation.Duration);
        Assert.InRange(
            animation.FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler().CreateCurveSampler().GetPoint(2.5f)[0],
            .599999f, .600001f);
    }

    /// <summary>The unaffected preparation is returned by identity and cancellation is observed before any output copy.</summary>
    [Fact]
    public void UnaffectedPreparationAvoidsReplacementAndHonorsCancellation()
    {
        var source = Document([new SceneAnimation("selected", [new SceneMorphTrack(0, 1, [0, 2], [.2f, .6f])])]);
        var layers = new ModelGltfLayerPlan(source, new ModelLayerSelection(), [], [], null, [])
            { UnselectedExclusiveLayers = [null, "skins/1"] };
        var prepared = new ModelGltfLoweringResult(source, new ModelFidelityReport([]), [], [],
            ModelGltfAnimationMap.Create(1, [0], [], TestContext.Current.CancellationToken));
        Assert.Same(prepared,
            ModelGltfExclusiveMorphTimeline.Apply(source, layers, prepared, TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfExclusiveMorphTimeline.Apply(source, layers, prepared, canceled.Token));
    }

    /// <summary>Evaluates the independent authored Hermite polynomial with derivative values scaled by its two-second span.</summary>
    /// <param name="t">The normalized position between the first two keys.</param>
    /// <returns>The expected scalar before the held tail.</returns>
    private static double Hermite(double t)
    {
        return (2 * t * t * t - 3 * t * t + 1) * .2 +
               (t * t * t - 2 * t * t + t) * .2 + (-2 * t * t * t + 3 * t * t) * .6 + (t * t * t - t * t) * -.2;
    }

    /// <summary>Samples serialized pointer derivatives using glTF's actual interval multiplier.</summary>
    /// <param name="keys">Accessor data independently reloaded from the emitted GLB.</param>
    /// <param name="time">Output time in seconds.</param>
    /// <returns>The alpha component, with exact endpoint holding outside the channel interval.</returns>
    /// <remarks>
    ///     The vendored SharpGLTF convenience cubic sampler applies tangents without multiplying by the key
    ///     interval, so it is not a suitable glTF oracle for these non-unit spans. This equation uses only serialized
    ///     keys, while the expected fixture polynomial remains independent in <see cref="Hermite" />.
    /// </remarks>
    private static double SampleAlpha((float Key, (Vector4 TangentIn, Vector4 Value, Vector4 TangentOut) Value)[] keys,
        float time)
    {
        if (time <= keys[0].Key)
        {
            return keys[0].Value.Value.W;
        }

        for (var index = 1; index < keys.Length; index++)
        {
            if (time > keys[index].Key)
            {
                continue;
            }

            var left = keys[index - 1];
            var right = keys[index];
            var duration = (double)right.Key - left.Key;
            var t = (time - left.Key) / duration;
            return (2 * t * t * t - 3 * t * t + 1) * left.Value.Value.W +
                   (t * t * t - 2 * t * t + t) * duration * left.Value.TangentOut.W +
                   (-2 * t * t * t + 3 * t * t) * right.Value.Value.W +
                   (t * t * t - t * t) * duration * right.Value.TangentIn.W;
        }

        return keys[^1].Value.Value.W;
    }

    /// <summary>Creates the longer alternative whose duration must survive static omission.</summary>
    /// <returns>A valid complete-weight track with a five-second terminal key.</returns>
    private static SceneMorphTrack Hidden()
    {
        return new SceneMorphTrack(1, 1, [0, 5], [0, 1]);
    }

    /// <summary>Creates two visible alternative placements, a portable material and one independently animated target.</summary>
    /// <param name="clips">Original clips, including possible completely omitted entries.</param>
    /// <returns>A complete writer fixture with explicit units and coordinate basis.</returns>
    private static ModelDocument Document(SceneAnimation[] clips)
    {
        var trs = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            morphTargets: [new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]);
        return new ModelDocument("synthetic", "exclusive timeline", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("selected", trs, meshIndex: 0), new SceneNode("omitted", trs, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])],
            [new SceneMaterial("material", Vector4.One, alphaMode: SceneAlphaMode.Blend)], animations: clips,
            layerSets:
            [
                new SceneLayerSet("skins/0", "selected", [0], true, "skin", "skins"),
                new SceneLayerSet("skins/1", "omitted", [1], false, "skin", "skins")
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Writes and independently reloads the real GLB, cleaning only this test's temporary directory.</summary>
    /// <param name="source">The immutable fixture.</param>
    /// <returns>The parsed output graph.</returns>
    private static async Task<ModelRoot> Export(ModelDocument source)
    {
        var writer = new ModelGlbWriter();
        var token = TestContext.Current.CancellationToken;
        var environment = await writer.PreflightAsync(new Dictionary<string, string>(), token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-exclusive-timeline-").FullName;
        try
        {
            var path = Path.Combine(directory, "timeline.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            return ModelRoot.Load(path);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
