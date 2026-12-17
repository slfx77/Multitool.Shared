// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks material animation pointers and their serialized numeric samples through the complete GLB writer.</summary>
public sealed class ModelMaterialPropertyExportTests
{
    private const string BaseColorPointer = "/materials/0/pbrMetallicRoughness/baseColorFactor";
    private static readonly Vector4 Rest = new(.125f, .25f, .375f, .625f);

    /// <summary>The public writer refuses coupled source-color animation before publishing any GLB.</summary>
    [Fact]
    public async Task StaticPhongStrengthApproximationRefusesAnimatedColorPublication()
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var material = SceneMaterial.FromSource("HDR Phong", new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.BlinnPhong, specularFactor: 3, glossiness: 30),
            new SceneRenderState(new SceneBlendState(replace, replace, false),
                new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false)));
        var source = Document([
            new SceneAnimation("coupled color", [], propertyTracks:
            [
                Track(ScenePropertyKind.MaterialSpecularColor,
                    new SceneCurve(3, [0, 1], [1, 1, 1, .25f, .5f, .75f]))
            ])
        ], material);
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(registry.Plan(source, environment, options,
            TestContext.Current.CancellationToken));
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Limitations, reason => reason.Contains(
            "static Phong strength-to-F0-color", StringComparison.Ordinal));
        var directory = Directory.CreateTempSubdirectory("multitool-phong-property-refusal-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => registry.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "refused.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            var resolved = Path.GetFullPath(directory);
            var temporaryRoot = Path.GetFullPath(Path.GetTempPath())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Assert.StartsWith(temporaryRoot, resolved, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("multitool-phong-property-refusal-", Path.GetFileName(resolved),
                StringComparison.Ordinal);
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Independent RGB and alpha key grids become one vector sampler without changing either source curve.</summary>
    /// <param name="interpolation">The common varying interpolation policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.Step)]
    public async Task IndependentColorAndAlphaKeysPreserveSerializedPlayback(SceneInterpolation interpolation)
    {
        var color = new SceneCurve(3, [0, 2, 4], [.1f, .2f, .3f, .5f, .4f, .7f, .9f, .6f, .2f], interpolation);
        var alpha = new SceneCurve(1, [0, 1, 3, 4], [.2f, .8f, .4f, .6f], interpolation);
        var source = Document([
            new SceneAnimation("same", [], propertyTracks:
            [
                Track(ScenePropertyKind.MaterialAlpha, alpha),
                Track(ScenePropertyKind.MaterialBaseColor, color)
            ])
        ]);
        var originalColor = color.Values.ToArray();
        var originalAlpha = alpha.Values.ToArray();
        var graph = await Export(source);
        var declaration = PointerSampler(graph, 0, BaseColorPointer);
        Assert.Equal(interpolation == SceneInterpolation.Step ? "STEP" : "LINEAR",
            declaration["interpolation"]?.GetValue<string>() ?? "LINEAR");
        Assert.Equal(new float[] { 0, 1, 2, 3, 4 }, Times(graph, declaration));
        foreach (var time in new[] { 0, .25f, .999f, 1, 1.5f, 1.999f, 2, 2.75f, 3, 3.75f, 4 })
        {
            AssertColor(graph, declaration, time,
                [Keyed(color, 0, time), Keyed(color, 1, time), Keyed(color, 2, time), Keyed(alpha, 0, time)]);
        }

        Assert.Equal(originalColor, color.Values);
        Assert.Equal(originalAlpha, alpha.Values);
        Assert.Same(color, source.Animations[0].PropertyTracks[1].Curve);
        Assert.Equal(Rest, source.Materials[0].BaseColor);
    }

    /// <summary>Unanimated RGB or alpha retains the authored factor instead of being replaced by an implicit unit value.</summary>
    /// <param name="alphaOnly">Whether only alpha changes.</param>
    /// <param name="unitRest">Whether the static factor would normally be omitted as a glTF default.</param>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task UndrivenComponentsAndDefaultPropertyValueSurvive(bool alphaOnly, bool unitRest)
    {
        var rest = unitRest ? Vector4.One : Rest;
        var curve = alphaOnly
            ? new SceneCurve(1, [0, 2], [.25f, .75f])
            : new SceneCurve(3, [0, 2], [.25f, .5f, .75f, .75f, .25f, .5f]);
        var graph = await Export(Document([
                new SceneAnimation("one property", [], propertyTracks:
                    [Track(alphaOnly ? ScenePropertyKind.MaterialAlpha : ScenePropertyKind.MaterialBaseColor, curve)])
            ],
            new SceneMaterial("same", rest, alphaMode: SceneAlphaMode.Blend)));
        var sampler = PointerSampler(graph, 0, BaseColorPointer);
        var properties = JsonNode.Parse(graph.GetJsonPreview())!["materials"]![0]!["pbrMetallicRoughness"];
        Assert.NotNull(properties);
        // KHR_animation_pointer permits an omitted final field with a defined default; its containing object must exist.
        var factor = properties["baseColorFactor"]?.AsArray();
        var storedRest = factor is null
            ? Vector4.One
            : new Vector4(factor[0]!.GetValue<float>(),
                factor[1]!.GetValue<float>(), factor[2]!.GetValue<float>(), factor[3]!.GetValue<float>());
        Assert.Equal(rest, storedRest);
        foreach (var time in new[] { 0, .5f, 1, 1.5f, 2 })
        {
            AssertColor(graph, sampler, time, alphaOnly
                ? [rest.X, rest.Y, rest.Z, .25 + .25 * time]
                : [.25 + .25 * time, .5 - .125 * time, .75 - .125 * time, rest.W]);
        }
    }

    /// <summary>Cubic RGB curves and linear alpha corners retain their independent polynomial segments after knot insertion.</summary>
    [Fact]
    public async Task CubicColorAndLinearAlphaPreservePolynomialSegments()
    {
        var color = new SceneCurve(3, [0, 2],
            [0, 0, 0, .2f, .3f, .4f, .1f, 0, -.1f, -.1f, 0, .1f, .6f, .3f, .2f, 0, 0, 0],
            SceneInterpolation.CubicSpline);
        var alpha = new SceneCurve(1, [.25f, .75f, 1.5f], [.25f, .75f, .5f]);
        var graph = await Export(Document([
            new SceneAnimation("polynomials", [], propertyTracks:
                [Track(ScenePropertyKind.MaterialBaseColor, color), Track(ScenePropertyKind.MaterialAlpha, alpha)])
        ]));
        var sampler = PointerSampler(graph, 0, BaseColorPointer);
        Assert.Equal("CUBICSPLINE", sampler["interpolation"]!.GetValue<string>());
        Assert.Equal(new[] { 0, .25f, .75f, 1.5f, 2 }, Times(graph, sampler));
        foreach (var time in Enumerable.Range(0, 65).Select(index => index / 32f))
        {
            AssertColor(graph, sampler, time, [
                Hermite(.2, .6, .2, -.2, time / 2d), .3,
                Hermite(.4, .2, -.2, .2, time / 2d), Keyed(alpha, 0, time)
            ]);
        }
    }

    /// <summary>Normalized Hermite and named TBC policies lower without altering source curves or the packed alpha domain.</summary>
    /// <param name="interpolation">The original source cubic policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public async Task SourceCubicPoliciesRetainActualSamples(SceneInterpolation interpolation)
    {
        var curve = new SceneCurve(1, [0, 2, 5], interpolation == SceneInterpolation.Hermite
                ? [0, .2f, .1f, .15f, .5f, -.1f, -.2f, .3f, 0]
                : [.2f, .5f, .3f], interpolation,
            tbcParameters: interpolation == SceneInterpolation.Tbc
                ?
                [
                    new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(.25f, .1f, -.2f),
                    new SceneTbcParameters(0, 0, 0)
                ]
                : null,
            tbcEndpoints: interpolation == SceneInterpolation.Tbc ? new SceneTbcEndpointTangents([.1f], [-.2f]) : null);
        var source = Document([
            new SceneAnimation("source cubic", [], propertyTracks: [Track(ScenePropertyKind.MaterialAlpha, curve)])
        ]);
        var graph = await Export(source);
        var sampler = PointerSampler(graph, 0, BaseColorPointer);
        Assert.Equal("CUBICSPLINE", sampler["interpolation"]!.GetValue<string>());
        ComparePose(source, graph, sampler, 0, 0, 5);
        Assert.Equal(interpolation, source.Animations[0].PropertyTracks[0].Curve.Interpolation);
    }

    /// <summary>Ordinary numeric B-splines preserve their complete RGB width and never acquire quaternion normalization.</summary>
    /// <param name="degree">The source spline degree.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task NumericSplineColorPreservesItsComponents(int degree)
    {
        float[] controls =
        [
            .125f, .25f, .375f, .5f, .625f, .75f, .25f, .5f, .75f, .75f, .25f, .5f,
            .375f, .625f, .125f, .625f, .375f, .5f
        ];
        var spline = new SceneBSplineCurve(degree, 3, 0, 3, controls.Take((degree + 3) * 3));
        var curve = new SceneCurve(3, [], [], SceneInterpolation.BSpline, spline: spline);
        var source = Document([
            new SceneAnimation("spline", [], propertyTracks: [Track(ScenePropertyKind.MaterialBaseColor, curve)])
        ]);
        var graph = await Export(source);
        var sampler = PointerSampler(graph, 0, BaseColorPointer);
        Assert.Equal(degree == 0 ? "STEP" : degree == 1 ? "LINEAR" : "CUBICSPLINE",
            sampler["interpolation"]?.GetValue<string>() ?? "LINEAR");
        ComparePose(source, graph, sampler, 0, 0, 3);
        Assert.Same(spline, curve.Spline);
        Assert.Empty(curve.Times);
        Assert.Empty(curve.Values);
        Assert.Equal(controls.Take((degree + 3) * 3), spline.ControlPoints);
    }

    /// <summary>Constant-only properties span an authored duration while their source curves remain genuinely constant.</summary>
    [Fact]
    public async Task ConstantPropertiesRetainAuthoredDuration()
    {
        var curve = new SceneCurve(3, [], [], state: SceneAnimationChannelState.Constant, staticValue: [.2f, .4f, .6f]);
        var source = Document([
            new SceneAnimation("hold", [], durationSeconds: 4,
                propertyTracks: [Track(ScenePropertyKind.MaterialBaseColor, curve)])
        ]);
        var graph = await Export(source);
        var sampler = PointerSampler(graph, 0, BaseColorPointer);
        Assert.Equal(new float[] { 0, 4 }, Times(graph, sampler));
        foreach (var time in new[] { 0, .5f, 2, 4 })
        {
            AssertColor(graph, sampler, time, [.2, .4, .6, Rest.W]);
        }

        Assert.Empty(curve.Times);
        Assert.Empty(curve.Values);
        Assert.Equal([.2f, .4f, .6f], curve.StaticValue);
    }

    /// <summary>
    ///     Clip reversal and a separately reversed alpha controller use the same playback time as the Core pose
    ///     evaluator.
    /// </summary>
    [Fact]
    public async Task IndependentComposedClocksRetainActualPlayback()
    {
        var clipClock = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Reverse);
        var alphaClock = new SceneAnimationClock(-1, 2, 0, 2, SceneAnimationCycle.Clamp);
        var color = new SceneCurve(3, [0, 1, 2], [.2f, .3f, .4f, .4f, .5f, .6f, .6f, .7f, .8f]);
        var alpha = new SceneCurve(1, [0, .5f, 2], [.25f, .75f, .5f]);
        var source = Document([
            new SceneAnimation("clocks", [], clock: clipClock, propertyTracks:
            [
                Track(ScenePropertyKind.MaterialBaseColor, color),
                Track(ScenePropertyKind.MaterialAlpha, alpha, clock: alphaClock)
            ])
        ]);
        var graph = await Export(source);
        var sampler = PointerSampler(graph, 0, BaseColorPointer);
        Assert.Equal(4f, graph.LogicalAnimations[0].Duration);
        ComparePose(source, graph, sampler, 0, 0, 4);
        Assert.Same(clipClock, source.Animations[0].Clock);
        Assert.Same(alphaClock, source.Animations[0].PropertyTracks[1].Clock);
    }

    /// <summary>
    ///     An alpha ramp under an inexact controller clock is drawn on the ideal affine time within the imperceptible
    ///     time tier; the pointer row widens its bound by exactly what the tier admits and playback stays within it.
    /// </summary>
    /// <remarks>
    ///     Alpha rises from 0 to 1 between 0.5 and 0.51 s (100 per second) under <c>Loop(1, 0.1, 0, 1)</c>. Near
    ///     0.5 s one Float32 spacing of source time, 2^-24 s, moves alpha by about 6e-6, twelve times the 5e-7 property
    ///     allowance, and reproducing each step needs more held keys than the 65,536-key property budget, so this refused
    ///     before the ruling (the Part B port refuses it too and draws 34 affine pieces with the tier). Now the pointer row
    ///     is Approximated, its observed error exceeds the ordinary 1e-6 aggregate and stays within its declared bound, which
    ///     is the ramp's hull times the tier's 2^-11 s, and the property track carries a time row. The serialized sampler
    ///     matches the native pose evaluator, which plays the rounded clock, within that observed error and storage.
    /// </remarks>
    [Fact]
    public async Task ImperceptibleClockTimeWidensThePointerBoundByWhatItAdmits()
    {
        var clock = new SceneAnimationClock(1, .1f, 0, 1, SceneAnimationCycle.Loop);
        var alpha = new SceneCurve(1, [0, .5f, .51f, 1], [0, 0, 1, 1]);
        var source = Document([
            new SceneAnimation("ramp", [],
                propertyTracks: [Track(ScenePropertyKind.MaterialAlpha, alpha, clock: clock)])
        ]);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var pointer = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.material-pointer");
        Assert.Equal(ModelFidelityOutcome.Approximated, pointer.Outcome);
        var bounds = Assert.IsType<ModelFidelityBounds>(pointer.Bounds);
        Assert.True(bounds.IsWithinLimit);
        var observed = Assert.IsType<double>(bounds.ObservedError);
        // At most the ramp's hull times one spacing, plus the packing reserve the tier spans share with the others.
        Assert.InRange(observed, 2 * ModelGltfPropertyCurves.StageAllowance,
            100 * Math.ScaleB(1, -24) * (1 + 1e-5) + ModelGltfPropertyCurves.StageAllowance);
        Assert.InRange(bounds.MaximumError, 100 * SceneClockPrecision.ImperceptibleTimeSeconds,
            100 * SceneClockPrecision.ImperceptibleTimeSeconds * (1 + 1e-3));
        var time = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "animation/property-tracks/0/clock/time");
        Assert.Equal(ModelFidelityOutcome.Approximated, time.Outcome);
        Assert.Equal("animation.clock-time-approximated", time.ReasonCode);

        var graph = await Export(source);
        var sampler = PointerSampler(graph, 0, BaseColorPointer);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var instants = Enumerable.Range(0, 129).Select(index => index / 128f)
            .Concat(Enumerable.Range(0, 41).Select(index => .4f + index * .00025f));
        // Key placement moves a key by at most two output Float32 steps (2^-25 s near 0.4 s) along the ramp.
        var tolerance = observed + 2 * 100 * Math.ScaleB(1, -25) + .000005;
        foreach (var instant in instants)
        {
            evaluator.EvaluateClip(pose, 0, instant, TestContext.Current.CancellationToken);
            var expected = pose.GetMaterial(0).BaseColor.W;
            var actual = Sample(graph, sampler, instant)[3];
            Assert.True(Math.Abs(actual - expected) <= tolerance,
                $"At {instant}: expected alpha {expected}, serialized playback {actual}, reported error {observed}.");
        }
    }

    /// <summary>
    ///     Duplicate material labels do not alias, and removing an unused material rebases only the output pointer
    ///     identity.
    /// </summary>
    [Fact]
    public async Task MaterialIdentitySurvivesCompactionAndDuplicateNames()
    {
        var curve = new SceneCurve(1, [0, 2], [.25f, .75f]);
        var source = Document(
            [new SceneAnimation("same", [], propertyTracks: [Track(ScenePropertyKind.MaterialAlpha, curve, 2)])],
            unusedPrefix: true,
            secondMaterial: new SceneMaterial("same", new Vector4(.6f, .5f, .4f, .3f),
                alphaMode: SceneAlphaMode.Blend));
        var graph = await Export(source);
        Assert.Equal(2, graph.LogicalMaterials.Count);
        Assert.All(graph.LogicalMaterials, material => Assert.Equal("same", material.Name));
        var sampler = PointerSampler(graph, 0, "/materials/1/pbrMetallicRoughness/baseColorFactor");
        AssertColor(graph, sampler, 1, [.6, .5, .4, .5]);
        Assert.Equal(2, source.Animations[0].PropertyTracks[0].Target.Index);
        Assert.Equal(new Vector4(.6f, .5f, .4f, .3f), source.Materials[2].BaseColor);
    }

    /// <summary>
    ///     Mixed ordinary and pointer channels remain one clip after a metadata-only clip, without renumbering source
    ///     identities.
    /// </summary>
    [Fact]
    public async Task MetadataOnlyPrefixAndMixedChannelsRetainClipIdentity()
    {
        var policy =
            new SceneAnimationTrackSourcePolicy(-7, SceneValueProvenance.Authored, "original alpha controller");
        var curve = new SceneCurve(1, [0, 2], [.25f, .75f], staticValue: [.875f]);
        var track = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0), curve,
            new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp), policy);
        var source = Document([
            new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "metadata only")]),
            new SceneAnimation("same", [],
                transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 2, 0, 0])],
                propertyTracks: [track]),
            new SceneAnimation("same", [], propertyTracks:
                [Track(ScenePropertyKind.MaterialBaseColor, new SceneCurve(3, [0, 2], [.2f, .3f, .4f, .4f, .5f, .6f]))])
        ]);
        var graph = await Export(source);
        Assert.Equal(2, graph.LogicalAnimations.Count);
        Assert.Equal(2, graph.LogicalAnimations[0].Channels.Count);
        AssertColor(graph, PointerSampler(graph, 0, BaseColorPointer), 1, [Rest.X, Rest.Y, Rest.Z, .5]);
        Assert.Equal(Vector3.UnitX, graph.LogicalAnimations[0].FindTranslationChannel(graph.LogicalNodes[0])
            .GetTranslationSampler().CreateCurveSampler().GetPoint(1));
        AssertColor(graph, PointerSampler(graph, 1, BaseColorPointer), 1, [.3, .4, .5, Rest.W]);
        var clips =
            JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!.AsArray();
        Assert.Equal(3, clips.Count);
        Assert.Null(clips[0]!["outputAnimation"]);
        Assert.Equal(1, clips[1]!["sourceAnimation"]!.GetValue<int>());
        Assert.Equal(0, clips[1]!["outputAnimation"]!.GetValue<int>());
        Assert.Equal(2, clips[2]!["sourceAnimation"]!.GetValue<int>());
        Assert.Equal(1, clips[2]!["outputAnimation"]!.GetValue<int>());
        var descriptor = Assert.Single(clips[1]!["propertyTracks"]!.AsArray())!;
        Assert.Equal(0, descriptor["sourceTrack"]!.GetValue<int>());
        Assert.Equal("MaterialAlpha", descriptor["kind"]!.GetValue<string>());
        Assert.Equal(0, descriptor["sourceIndex"]!.GetValue<int>());
        Assert.Equal(-1, descriptor["sourceLayer"]!.GetValue<int>());
        Assert.Equal(1, descriptor["componentCount"]!.GetValue<int>());
        Assert.Equal("Keyed", descriptor["state"]!.GetValue<string>());
        Assert.Equal("Linear", descriptor["interpolation"]!.GetValue<string>());
        Assert.Equal(.875f, descriptor["staticValue"]![0]!.GetValue<float>());
        Assert.Equal("Clamp", descriptor["clock"]!["cycle"]!.GetValue<string>());
        Assert.Equal(-7, descriptor["sourcePolicy"]!["priority"]!.GetValue<int>());
        Assert.Equal(policy.Evidence, descriptor["sourcePolicy"]!["evidence"]!.GetValue<string>());
        Assert.Same(policy, source.Animations[1].PropertyTracks[0].SourcePolicy);
    }

    /// <summary>A constant color can share a varying STEP alpha without imposing continuous interpolation.</summary>
    [Fact]
    public async Task ConstantColorCanShareStepAlpha()
    {
        var color = new SceneCurve(3, [], [], state: SceneAnimationChannelState.Constant, staticValue: [.2f, .4f, .6f]);
        var alpha = new SceneCurve(1, [0, 1, 2], [.25f, .75f, .5f], SceneInterpolation.Step);
        var graph = await Export(Document([
            new SceneAnimation("held and stepped", [], propertyTracks:
                [Track(ScenePropertyKind.MaterialBaseColor, color), Track(ScenePropertyKind.MaterialAlpha, alpha)])
        ]));
        var sampler = PointerSampler(graph, 0, BaseColorPointer);
        Assert.Equal("STEP", sampler["interpolation"]!.GetValue<string>());
        foreach (var time in new[] { 0, .5f, .999f, 1, 1.5f, 2 })
        {
            AssertColor(graph, sampler, time, [.2, .4, .6, Keyed(alpha, 0, time)]);
        }
    }

    /// <summary>A competing authored duration refuses rather than shortening or extending an independently animated material.</summary>
    [Fact]
    public async Task CompetingDurationRefusesExplicitly()
    {
        var source = Document([
            new SceneAnimation("duration mismatch", [], durationSeconds: 3, propertyTracks:
                [Track(ScenePropertyKind.MaterialAlpha, new SceneCurve(1, [0, 2], [.25f, .75f]))])
        ]);
        var plan = await Plan(new ModelGlbWriter(), source);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows,
            row => row.FeatureId == "animation/duration" && row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Equal(3, source.Animations[0].DurationSeconds);
    }

    /// <summary>A target removed by draw compaction cannot silently lose its animated channel.</summary>
    [Fact]
    public async Task UnusedMaterialTargetRefusesInsteadOfDroppingChannel()
    {
        var source = Document([
            new SceneAnimation("unused target", [], propertyTracks:
                [Track(ScenePropertyKind.MaterialAlpha, new SceneCurve(1, [0, 2], [.25f, .75f]))])
        ], unusedPrefix: true);
        var plan = await Plan(new ModelGlbWriter(), source);
        Assert.True(plan.Draw.HasDrawableGeometry);
        Assert.False(plan.IsSupported);
        Assert.NotEmpty(plan.Limitations);
        Assert.Equal(0, source.Animations[0].PropertyTracks[0].Target.Index);
    }

    /// <summary>Unsupported material channels and nonrepresentable or out-of-range packed curves reject the entire file.</summary>
    /// <param name="failure">The unsupported behavior included alongside an otherwise valid channel.</param>
    [Theory]
    [InlineData("step and linear")]
    [InlineData("negative alpha")]
    [InlineData("HDR color")]
    [InlineData("cubic overshoot")]
    [InlineData("ambient")]
    public async Task UnsupportedPropertyBehaviorRefusesBeforePublishing(string failure)
    {
        var color = new SceneCurve(3, [0, 1, 2], [.2f, .3f, .4f, .4f, .5f, .6f, .6f, .7f, .8f]);
        var alpha = failure switch
        {
            "step and linear" => new SceneCurve(1, [0, 1, 2], [.2f, .8f, .4f], SceneInterpolation.Step),
            "negative alpha" => new SceneCurve(1, [0, 2], [.5f, -.01f]),
            "cubic overshoot" => new SceneCurve(1, [0, 2], [0, .5f, 4, -4, .5f, 0], SceneInterpolation.CubicSpline),
            _ => new SceneCurve(1, [0, 2], [.25f, .75f])
        };
        if (failure == "HDR color")
        {
            color = new SceneCurve(3, [0, 2], [.2f, .3f, .4f, 1.1f, .5f, .6f]);
        }

        var tracks = new List<ScenePropertyTrack>
            { Track(ScenePropertyKind.MaterialBaseColor, color), Track(ScenePropertyKind.MaterialAlpha, alpha) };
        if (failure == "ambient")
        {
            tracks.Add(Track(ScenePropertyKind.MaterialAmbientColor,
                new SceneCurve(3, [0, 2], [.2f, .3f, .4f, .4f, .5f, .6f])));
        }

        var source = Document([new SceneAnimation("unsupported", [], propertyTracks: tracks)]);
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.False(plan.IsSupported);
        Assert.NotEmpty(plan.Limitations);
        var directory = Directory.CreateTempSubdirectory("multitool-property-refusal-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "refused.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Same(color, source.Animations[0].PropertyTracks[0].Curve);
        Assert.Same(alpha, source.Animations[0].PropertyTracks[1].Curve);
    }

    /// <summary>Cancellation before planning or writing publishes no file and never changes original property curves.</summary>
    [Fact]
    public async Task CancellationPreservesSourceAndPublishesNothing()
    {
        var curve = new SceneCurve(1, [0, 2], [.25f, .75f]);
        var source = Document([
            new SceneAnimation("cancellation", [], propertyTracks: [Track(ScenePropertyKind.MaterialAlpha, curve)])
        ]);
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            writer.Plan(source, environment, new ModelConvertOptions(), cancellation.Token));
        var directory = Directory.CreateTempSubdirectory("multitool-property-cancel-").FullName;
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(directory, "cancel.glb")),
                    cancellation.Token));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Equal(new float[] { 0, 2 }, curve.Times);
        Assert.Equal([.25f, .75f], curve.Values);
        Assert.Equal(Rest, source.Materials[0].BaseColor);
    }

    /// <summary>Creates a material target without using display names as identities.</summary>
    private static ScenePropertyTrack Track(ScenePropertyKind kind, SceneCurve curve, int material = 0,
        SceneAnimationClock? clock = null)
    {
        return new ScenePropertyTrack(new ScenePropertyTarget(kind, material), curve, clock);
    }

    /// <summary>Creates a small drawable model with optional unused and duplicate-named material identities.</summary>
    private static ModelDocument Document(SceneAnimation[] animations, SceneMaterial? material = null,
        bool unusedPrefix = false, SceneMaterial? secondMaterial = null)
    {
        var materials = new List<SceneMaterial>();
        if (unusedPrefix)
        {
            materials.Add(new SceneMaterial("unused", Vector4.One));
        }

        var first = materials.Count;
        materials.Add(material ?? new SceneMaterial("same", Rest, alphaMode: SceneAlphaMode.Blend));
        if (secondMaterial is not null)
        {
            materials.Add(secondMaterial);
        }

        var primitives = Enumerable.Range(first, secondMaterial is null ? 1 : 2).Select(index =>
            new ScenePrimitive("same",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], index));
        return new ModelDocument("fixture", "material properties", [new SceneDefinition("scene", [0])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("same", primitives)], materials, animations: animations,
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: new SceneSourceBasis(Vector3.UnitY,
                Vector3.UnitZ,
                SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Runs the production planner with the ordinary writer environment.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Writes and reloads a real GLB, then removes its uniquely owned temporary output.</summary>
    private static async Task<ModelRoot> Export(ModelDocument source)
    {
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-material-property-").FullName;
        try
        {
            var path = Path.Combine(directory, "property.glb");
            var result =
                await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            return ModelRoot.Load(path);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Finds exactly one serialized material pointer and resolves its sampler using JSON indices.</summary>
    private static JsonNode PointerSampler(ModelRoot graph, int animation, string pointer)
    {
        var json = JsonNode.Parse(graph.GetJsonPreview())!;
        Assert.Contains(json["extensionsUsed"]!.AsArray(), node => node!.GetValue<string>() == "KHR_animation_pointer");
        var clip = json["animations"]![animation]!;
        var channel = Assert.Single(clip["channels"]!.AsArray(), channel =>
            channel!["target"]!["extensions"]?["KHR_animation_pointer"]?["pointer"]?.GetValue<string>() == pointer)!;
        Assert.Equal("pointer", channel["target"]!["path"]!.GetValue<string>());
        Assert.Null(channel["target"]!["node"]);
        return clip["samplers"]![channel["sampler"]!.GetValue<int>()]!;
    }

    /// <summary>Reads original input accessor values from the reloaded binary file.</summary>
    private static float[] Times(ModelRoot graph, JsonNode sampler)
    {
        return graph.LogicalAccessors[sampler["input"]!.GetValue<int>()].AsScalarArray().ToArray();
    }

    /// <summary>Compares independent serialized interpolation against all four expected factors.</summary>
    private static void AssertColor(ModelRoot graph, JsonNode sampler, float time, double[] expected)
    {
        var actual = Sample(graph, sampler, time);
        for (var component = 0; component < 4; component++)
        {
            Assert.True(Math.Abs(actual[component] - expected[component]) <= .000005,
                $"At {time}, component {component}: expected {expected[component]}, serialized playback {actual[component]}.");
        }
    }

    /// <summary>Samples only binary accessor values with independent glTF interpolation equations.</summary>
    private static double[] Sample(ModelRoot graph, JsonNode sampler, float time)
    {
        var times = Times(graph, sampler);
        var values = graph.LogicalAccessors[sampler["output"]!.GetValue<int>()].AsVector4Array();
        var mode = sampler["interpolation"]?.GetValue<string>() ?? "LINEAR";
        var cubic = mode == "CUBICSPLINE";
        var left = 0;
        while (left + 1 < times.Length && time >= times[left + 1])
        {
            left++;
        }

        if (time <= times[0] || left == times.Length - 1 || mode == "STEP")
        {
            return Components(values[cubic ? left * 3 + 1 : left]);
        }

        var duration = (double)times[left + 1] - times[left];
        var u = (time - times[left]) / duration;
        var a = Components(values[cubic ? left * 3 + 1 : left]);
        var b = Components(values[cubic ? (left + 1) * 3 + 1 : left + 1]);
        if (!cubic)
        {
            return Enumerable.Range(0, 4).Select(index => a[index] * (1 - u) + b[index] * u).ToArray();
        }

        var outgoing = Components(values[left * 3 + 2]);
        var incoming = Components(values[(left + 1) * 3]);
        return Enumerable.Range(0, 4).Select(index => Hermite(a[index], b[index], outgoing[index] * duration,
            incoming[index] * duration, u)).ToArray();
    }

    /// <summary>Converts a four-component accessor value to double precision for the independent interpolation oracle.</summary>
    private static double[] Components(Vector4 value)
    {
        return [value.X, value.Y, value.Z, value.W];
    }

    /// <summary>Samples an original STEP or LINEAR source component with endpoint holding.</summary>
    private static double Keyed(SceneCurve curve, int component, float time)
    {
        var left = 0;
        while (left + 1 < curve.Times.Count && time >= curve.Times[left + 1])
        {
            left++;
        }

        var a = curve.Values[left * curve.ComponentCount + component];
        if (time <= curve.Times[0] || left == curve.Times.Count - 1 ||
            curve.Interpolation == SceneInterpolation.Step)
        {
            return a;
        }

        var u = ((double)time - curve.Times[left]) / (curve.Times[left + 1] - curve.Times[left]);
        return a * (1 - u) + curve.Values[(left + 1) * curve.ComponentCount + component] * u;
    }

    /// <summary>Evaluates an interval's Hermite polynomial with normalized-segment derivatives.</summary>
    private static double Hermite(double a, double b, double outgoing, double incoming, double u)
    {
        return (2 * u * u * u - 3 * u * u + 1) * a + (u * u * u - 2 * u * u + u) * outgoing +
               (-2 * u * u * u + 3 * u * u) * b + (u * u * u - u * u) * incoming;
    }

    /// <summary>Checks emitted pointer samples against the independent native pose path over the complete playback window.</summary>
    private static void ComparePose(ModelDocument source, ModelRoot graph, JsonNode sampler, int clip, int material,
        float duration)
    {
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        for (var index = 0; index <= 128; index++)
        {
            var time = duration * index / 128;
            evaluator.EvaluateClip(pose, clip, time, TestContext.Current.CancellationToken);
            AssertColor(graph, sampler, time, Components(pose.GetMaterial(material).BaseColor));
        }
    }
}
