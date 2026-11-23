// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks typed property identity, source retention and atomic admission independently of Blender execution.</summary>
public sealed class BlendPropertyAnimationTests
{
    private static readonly float[] SampleTimes = [0, .125f, .5f, .875f, 1, 1.25f, 1.75f, 2];

    /// <summary>
    ///     Every supported binding retains its exact target domain and original source ordinal in the unchanged
    ///     evaluation layout.
    /// </summary>
    /// <param name="kind">The declared material, layer or visibility binding.</param>
    [Theory]
    [InlineData(ScenePropertyKind.MaterialBaseColor)]
    [InlineData(ScenePropertyKind.MaterialAlpha)]
    [InlineData(ScenePropertyKind.MaterialSpecularColor)]
    [InlineData(ScenePropertyKind.MaterialEmissiveColor)]
    [InlineData(ScenePropertyKind.MaterialEmissiveStrength)]
    [InlineData(ScenePropertyKind.LayerOffsetU)]
    [InlineData(ScenePropertyKind.LayerOffsetV)]
    [InlineData(ScenePropertyKind.LayerScaleU)]
    [InlineData(ScenePropertyKind.LayerScaleV)]
    [InlineData(ScenePropertyKind.LayerRotation)]
    [InlineData(ScenePropertyKind.NodeVisibility)]
    public async Task SupportedBindingsRetainTypedTargetsAndExactNumericStreams(ScenePropertyKind kind)
    {
        var width = Width(kind);
        var visibility = kind == ScenePropertyKind.NodeVisibility;
        float[] values = width == 3 ? [.125f, .25f, .5f, .75f, .5f, .25f] : visibility ? [1, 0] : [.25f, .75f];
        var curve = new SceneCurve(width, [0, 2], values,
            visibility ? SceneInterpolation.Step : SceneInterpolation.Linear,
            staticValue: values.Take(width));
        var target = new ScenePropertyTarget(kind, 1, IsLayer(kind) ? 1 : -1);
        var track = new ScenePropertyTrack(target, curve,
            sourcePolicy: new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored, "property source"));
        var clip = new SceneAnimation("same", [], propertyTracks: [track], durationSeconds: 2);
        var document = Document([clip]);
        var original = curve.Values.ToArray();
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var exported = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        var channel = Assert.Single(exported.GetProperty("channels").EnumerateArray());
        AssertIdentity(channel, target, 0, width);
        Assert.Equal(curve.Interpolation.ToString(), channel.GetProperty("interpolation").GetString());
        Assert.Equal(curve.Times, Read(package, channel, "times"));
        Assert.Equal(original, Read(package, channel, "values"));
        var declaration = Assert.Single(exported.GetProperty("metadata").GetProperty("channels").EnumerateArray());
        AssertIdentity(declaration, target, 0, width);
        Assert.Equal("Keyed", declaration.GetProperty("state").GetString());
        Assert.Equal(curve.StaticValue,
            declaration.GetProperty("staticValue").EnumerateArray().Select(value => value.GetSingle()));
        Assert.Equal("property source", declaration.GetProperty("sourcePolicy").GetProperty("evidence").GetString());
        Assert.Equal(original, curve.Values);
        Assert.Same(track, document.Animations[0].PropertyTracks[0]);
        Assert.Equal(1, document.Nodes[0].Children[0]);
        Assert.Equal(2, document.Nodes[1].Children[0]);
    }

    /// <summary>Duplicate bindings, material names and clip names remain separate occurrence and source-track identities.</summary>
    [Fact]
    public async Task RepeatedLayerBindingsAndMaterialOwnersRemainIndependent()
    {
        var tracks = new ScenePropertyTrack[]
        {
            new(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 0), new SceneCurve(1, [0, 1], [0, .25f])),
            new(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 0, 1),
                new SceneCurve(1, [.25f, 2], [.5f, .75f])),
            new(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetU, 1, 0),
                new SceneCurve(1, [.5f, 1.5f], [-.25f, .125f]))
        };
        var document = Document([
            new SceneAnimation("same", [], propertyTracks: tracks),
            new SceneAnimation("same", [], propertyTracks: [tracks[2]])
        ]);
        Assert.Equal(document.Materials[0].Name, document.Materials[1].Name);
        Assert.Same(document.Materials[0].Layers[0], document.Materials[0].Layers[1]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal(2, clips.Length);
        for (var clip = 0; clip < clips.Length; clip++)
        {
            Assert.Equal(clip, clips[clip].GetProperty("sourceIndex").GetInt32());
            var channels = clips[clip].GetProperty("channels").EnumerateArray().ToArray();
            Assert.Equal(document.Animations[clip].PropertyTracks.Count, channels.Length);
            for (var index = 0; index < channels.Length; index++)
            {
                var track = document.Animations[clip].PropertyTracks[index];
                AssertIdentity(channels[index], track.Target, index, 1);
                Assert.Equal(track.Curve.Times, Read(package, channels[index], "times"));
                Assert.Equal(track.Curve.Values, Read(package, channels[index], "values"));
            }

            Assert.Equal(channels.Length,
                channels.Select(channel => channel.GetProperty("values").GetProperty("path").GetString()).Distinct()
                    .Count());
        }
    }

    /// <summary>Constants become one STEP key while their declaration and exact static components remain original.</summary>
    [Fact]
    public async Task ConstantPropertyRetainsItsDeclarationAndSingleHeldKey()
    {
        var curve = new SceneCurve(3, [], [], state: SceneAnimationChannelState.Constant,
            staticValue: [.25f, .5f, .75f]);
        var track = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialBaseColor, 0), curve);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("same", [], propertyTracks: [track])]));
        var clip = package.Root.GetProperty("animations")[0];
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("Step", channel.GetProperty("interpolation").GetString());
        Assert.Equal(0, Assert.Single(Read(package, channel, "times")));
        Assert.Equal(curve.StaticValue, Read(package, channel, "values"));
        var declaration = Assert.Single(clip.GetProperty("metadata").GetProperty("channels").EnumerateArray());
        Assert.Equal("Constant", declaration.GetProperty("state").GetString());
        Assert.Equal("Linear", declaration.GetProperty("interpolation").GetString());
        Assert.Empty(curve.Times);
        Assert.Empty(curve.Values);
    }

    /// <summary>
    ///     Numeric source tangents and spline controls use existing conversion while all original payloads remain
    ///     immutable.
    /// </summary>
    /// <param name="policy">The source numeric interpolation policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    [InlineData(SceneInterpolation.BSpline)]
    public async Task SourceInterpolationConvertsWithoutReplacingItsDeclarations(SceneInterpolation policy)
    {
        var curve = SourceCurve(policy);
        var track = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialEmissiveStrength, 1),
            curve);
        var originalValues = curve.Values.ToArray();
        var originalControls = curve.Spline?.ControlPoints.ToArray();
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("same", [], propertyTracks: [track])]));
        var clip = package.Root.GetProperty("animations")[0];
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("CubicSpline", channel.GetProperty("interpolation").GetString());
        var output = ReadCurve(package, channel);
        foreach (var time in SampleTimes)
        {
            AssertSample(curve, output, time, time);
        }

        var metadata = Assert.Single(clip.GetProperty("metadata").GetProperty("channels").EnumerateArray());
        Assert.Equal(policy.ToString(), metadata.GetProperty("interpolation").GetString());
        if (policy == SceneInterpolation.Tbc)
        {
            Assert.Equal(3, metadata.GetProperty("tbcParameters").GetArrayLength());
            Assert.Equal(curve.TbcEndpoints!.StartOutgoing,
                metadata.GetProperty("tbcEndpoints").GetProperty("startOutgoing").EnumerateArray()
                    .Select(value => value.GetSingle()));
            Assert.Equal(curve.TbcEndpoints.EndIncoming,
                metadata.GetProperty("tbcEndpoints").GetProperty("endIncoming").EnumerateArray()
                    .Select(value => value.GetSingle()));
        }

        if (policy == SceneInterpolation.BSpline)
        {
            Assert.Equal(3, metadata.GetProperty("spline").GetProperty("degree").GetInt32());
            Assert.Equal(originalControls, curve.Spline!.ControlPoints);
        }

        Assert.Equal(originalValues, curve.Values);
    }

    /// <summary>Nested source clocks retain signed keys and policy metadata while serialized curves play in the output window.</summary>
    [Fact]
    public async Task ComposedPropertyClocksRetainMetadataAndSourceSamples()
    {
        var curve = new SceneCurve(1, [-1, 1], [-.25f, .75f]);
        var outer = new SceneAnimationClock(-1, 1, -1, 1, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(.5f, 0, -1, 1, SceneAnimationCycle.Clamp);
        var track = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.LayerOffsetV, 1, 1), curve, inner,
            new SceneAnimationTrackSourcePolicy(11, SceneValueProvenance.Authored, "nested property clocks"));
        var source = new SceneAnimation("same", [], propertyTracks: [track], durationSeconds: 2, clock: outer,
            events: [new SceneAnimationEvent(.75f, "original event")]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document([source]));
        var clip = package.Root.GetProperty("animations")[0];
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        AssertIdentity(channel, track.Target, 0, 1);
        var output = ReadCurve(package, channel);
        Assert.Equal(0, output.Times[0]);
        Assert.Equal(2, output.Times[^1]);
        foreach (var time in SampleTimes)
        {
            AssertSample(curve, output, inner.Map(outer.Map(time)), time);
        }

        var metadata = clip.GetProperty("metadata");
        BlendClockAnimationTests.AssertClock(outer, metadata.GetProperty("clock"));
        var declaration = Assert.Single(metadata.GetProperty("channels").EnumerateArray());
        BlendClockAnimationTests.AssertClock(inner, declaration.GetProperty("clock"));
        Assert.Equal("nested property clocks",
            declaration.GetProperty("sourcePolicy").GetProperty("evidence").GetString());
        Assert.Equal("original event",
            Assert.Single(metadata.GetProperty("events").EnumerateArray()).GetProperty("text").GetString());
        Assert.Equal(-1, curve.Times[0]);
        Assert.Equal(-.25f, curve.Values[0]);
        Assert.Same(inner, track.Clock);
        Assert.Same(outer, source.Clock);
    }

    /// <summary>A clocked visibility track without an authored duration plays one Loop period, the clocks' own window.</summary>
    [Fact]
    public async Task ClockedVisibilityWithoutDurationPlaysOneLoopPeriod()
    {
        var curve = new SceneCurve(1, [0, .5f], [1, 0], SceneInterpolation.Step);
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        var track = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0), curve, clock);
        var ordinary = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 1),
            new SceneCurve(1, [0, 1], [.25f, .75f]));
        var document = Document([
            new SceneAnimation("same", [], propertyTracks: [ordinary]),
            new SceneAnimation("same", [], propertyTracks: [track])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var clip = package.Root.GetProperty("animations")[1];
        Assert.Equal(1, clip.GetProperty("durationSeconds").GetSingle());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("Step", channel.GetProperty("interpolation").GetString());
        var output = ReadCurve(package, channel);
        Assert.All(output.Values, value => Assert.True(value is 0 or 1));
        foreach (var time in new[] { 0f, .25f, .5f, .75f, .9375f, 1f })
        {
            AssertSample(curve, output, clock.Map(time), time);
        }

        Assert.Same(clock, track.Clock);
    }

    /// <summary>
    ///     Unsupported active bindings reject the whole request, including ordinary preceding clips, before file
    ///     creation.
    /// </summary>
    /// <param name="failure">The unsupported native binding or a clock window beyond Float32 time.</param>
    [Theory]
    [InlineData("ambient")]
    [InlineData("parallax")]
    [InlineData("environment")]
    [InlineData("environment mask")]
    [InlineData("unlit specular")]
    [InlineData("Lambert specular")]
    [InlineData("clock window")]
    public async Task UnsupportedPropertiesRefuseAtomicallyBeforeOutput(string failure)
    {
        var kind = failure == "ambient" ? ScenePropertyKind.MaterialAmbientColor :
            failure.EndsWith("specular", StringComparison.Ordinal) ? ScenePropertyKind.MaterialSpecularColor :
            failure == "clock window" ? ScenePropertyKind.NodeVisibility : ScenePropertyKind.LayerRotation;
        var role = failure switch
        {
            "parallax" => SceneTextureLayerRole.Parallax,
            "environment" => SceneTextureLayerRole.Environment,
            "environment mask" => SceneTextureLayerRole.EnvironmentMask,
            _ => SceneTextureLayerRole.BaseColor
        };
        var curve = Width(kind) == 3
            ? new SceneCurve(3, [0, 1], [.25f, .5f, .75f, .5f, .25f, .125f])
            : new SceneCurve(1, [0, 1], [1, 0],
                kind == ScenePropertyKind.NodeVisibility ? SceneInterpolation.Step : SceneInterpolation.Linear);
        var track = new ScenePropertyTrack(new ScenePropertyTarget(kind, 0, IsLayer(kind) ? 0 : -1), curve,
            failure == "clock window" ? BlendClockAnimationTests.UnrepresentableClock() : null);
        var ordinary = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 1),
            new SceneCurve(1, [0, 1], [.25f, .75f]));
        var material = Material(role, failure == "unlit specular",
            failure == "Lambert specular" ? SceneLightingModel.Lambert : SceneLightingModel.MetallicRoughness);
        var document =
            Document(
            [
                new SceneAnimation("same", [], propertyTracks: [ordinary]),
                new SceneAnimation("same", [], propertyTracks: [track])
            ], material);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(document, token);
        using var tree = new BlendTestTree();
        Assert.Throws<NotSupportedException>(() => BlendAdmission.Plan(document,
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(), token));
        var request = new BlenderPackageRequest(document, BlendTestDocuments.Options(),
            new ModelFidelityReport([], token),
            document.Images.Select(static _ => BlenderPackageImagePacking.Original));
        var path = Path.Combine(tree.OutputDirectory, "unsupported-property.zip");
        var manifestError =
            Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(request, token));
        var writeError = await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlenderPackageWriter.WriteAsync(request, path, cancellationToken: token));
        Assert.Equal(manifestError.Message, writeError.Message);
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Same(track, document.Animations[1].PropertyTracks[0]);
    }

    /// <summary>
    ///     An animated specular color on a lit material whose blend the importer draws with the unlit color (SRC_COLOR/ONE:
    ///     the emission is not the lit color scaled by one factor) refuses at plan time, because no specular response reaches
    ///     the output. Controls: SRC_ALPHA/INV_SRC_ALPHA keeps the lit closure through its tabulated curve and plans, and
    ///     ONE/INV_SRC_ALPHA (premultiplied over) keeps it through the generic linear lit route and plans again (display-blend
    ///     review finding 1: specular-color animation is admitted wherever the lit closure is drawn).
    /// </summary>
    [Fact]
    public void SpecularOnABlendThatDropsLightingRefuses()
    {
        var token = TestContext.Current.CancellationToken;
        var sourceColor = BlendTestDocuments.Term(0, 1, SceneBlendInput.SourceColor);
        var one = BlendTestDocuments.Term(1, 0, SceneBlendInput.Zero);
        var sourceAlpha = BlendTestDocuments.Term(0, 1, SceneBlendInput.SourceAlpha);
        var inverseSourceAlpha = BlendTestDocuments.Term(1, -1, SceneBlendInput.SourceAlpha);

        var error = Assert.Throws<NotSupportedException>(() => BlendAdmission.Plan(
            SpecularDocument(BlendTestDocuments.Pair(sourceColor, one), token),
            BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestDocuments.Options(), token));
        Assert.Contains("lit closure", error.Message, StringComparison.Ordinal);
        BlendAdmission.Plan(SpecularDocument(BlendTestDocuments.Pair(sourceAlpha, inverseSourceAlpha), token),
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(), token);
        BlendAdmission.Plan(SpecularDocument(BlendTestDocuments.Pair(one, inverseSourceAlpha), token),
            BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(), token);
    }

    /// <summary>
    ///     Review fixes 2, finding 1: the specular-color gate is <c>DrawsLitClosure</c> (the recipe has a lit curve), and
    ///     the importer's <c>_specular_reaches_output</c> refuses exactly the same cases; the Python test
    ///     <c>test_display_blend.SpecularAnimationGateTests</c> runs these four equations, with the display records this
    ///     writer emits for them, through the importer's gate. A constant source factor of 2 over ZERO takes the generic lit
    ///     curve with m 2 (the retired importer rule, a uniform source scale within [0, 1], refused it) and plans; over plans;
    ///     SRC_ALPHA/SRC_COLOR (the transmission reads the source color) and ZERO/INV_SRC_ALPHA (the source term vanishes)
    ///     have no lit curve and refuse (the retired importer rule admitted both). Each row is a case where the two rules
    ///     disagree, or the tabulated control.
    /// </summary>
    /// <param name="sourceConstant">The source factor's constant.</param>
    /// <param name="sourceScale">The source factor's scale.</param>
    /// <param name="sourceInput">The source factor's input.</param>
    /// <param name="destinationConstant">The destination factor's constant.</param>
    /// <param name="destinationScale">The destination factor's scale.</param>
    /// <param name="destinationInput">The destination factor's input.</param>
    /// <param name="admitted">Whether the lit closure is drawn, so the track plans.</param>
    [Theory]
    [InlineData(2f, 0f, SceneBlendInput.Zero, 0f, 0f, SceneBlendInput.Zero, true)]
    [InlineData(0f, 1f, SceneBlendInput.SourceAlpha, 1f, -1f, SceneBlendInput.SourceAlpha, true)]
    [InlineData(0f, 1f, SceneBlendInput.SourceAlpha, 0f, 1f, SceneBlendInput.SourceColor, false)]
    [InlineData(0f, 0f, SceneBlendInput.Zero, 1f, -1f, SceneBlendInput.SourceAlpha, false)]
    internal void SpecularGateFollowsTheLitCurve(float sourceConstant, float sourceScale, SceneBlendInput sourceInput,
        float destinationConstant, float destinationScale, SceneBlendInput destinationInput, bool admitted)
    {
        var token = TestContext.Current.CancellationToken;
        var blend = BlendTestDocuments.Pair(BlendTestDocuments.Term(sourceConstant, sourceScale, sourceInput),
            BlendTestDocuments.Term(destinationConstant, destinationScale, destinationInput), clamp: true);
        Assert.Equal(admitted, BlendAdmission.DrawsLitClosure(BlendGraphCompiler.Compile(blend)));
        Action plan = () => BlendAdmission.Plan(SpecularDocument(blend, token),
            BlendTestDocuments.UnlocatedEnvironment(),
            BlendTestDocuments.Options(), token);
        if (admitted)
        {
            plan();
        }
        else
        {
            Assert.Contains("lit closure", Assert.Throws<NotSupportedException>(plan).Message,
                StringComparison.Ordinal);
        }
    }

    /// <summary>A validated one-clip document animating material 0's specular color under the given blend.</summary>
    private static ModelDocument SpecularDocument(SceneBlendState blend, CancellationToken token)
    {
        var track = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialSpecularColor, 0),
            new SceneCurve(3, [0, 1], [.25f, .5f, .75f, .5f, .25f, .125f]));
        var document = Document([new SceneAnimation("specular", [], propertyTracks: [track])], Material(blend: blend));
        SceneValidation.ValidateStructure(document, token);
        return document;
    }

    /// <summary>Cancellation precedes property traversal and output creation without changing source declarations.</summary>
    [Fact]
    public async Task CancelledPropertyPackageCreatesNoOutput()
    {
        var curve = new SceneCurve(1, [0, 1], [.25f, .75f]);
        var track = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0), curve);
        var document = Document([new SceneAnimation("same", [], propertyTracks: [track])]);
        var request = new BlenderPackageRequest(document, BlendTestDocuments.Options(),
            new ModelFidelityReport([], TestContext.Current.CancellationToken),
            document.Images.Select(static _ => BlenderPackageImagePacking.Original));
        using var tree = new BlendTestTree();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            BlenderPackageWriter.BuildManifest(request, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "cancelled-property.zip"), cancellationToken: cancellation.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Same(curve, track.Curve);
        Assert.Equal(.25f, curve.Values[0]);
    }

    /// <summary>Retains the existing numeric source invariant rather than inventing a property-level undriven state.</summary>
    [Fact]
    public void NumericPropertyCurvesDoNotInventNotDrivenState()
    {
        Assert.Throws<InvalidDataException>(() =>
            new SceneCurve(1, [], [], state: SceneAnimationChannelState.NotDriven));
    }

    /// <summary>Creates duplicate material labels and layer objects with a separate three-node parent chain.</summary>
    private static ModelDocument Document(SceneAnimation[] clips, SceneMaterial? first = null)
    {
        return BlendTestDocuments.Single(
            new ScenePrimitive("same", BlendTestDocuments.Triangle(), [0, 1, 2], 0),
            [first ?? Material(), Material()], [BlendTestScenes.PngImage("same")],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], clips,
            nodes:
            [
                new SceneNode("same", Matrix4x4.Identity, [1]), new SceneNode("same", Matrix4x4.Identity, [2]),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ], units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Uses one immutable layer twice so occurrence identity cannot be replaced by binding equality.</summary>
    private static SceneMaterial Material(SceneTextureLayerRole role = SceneTextureLayerRole.BaseColor,
        bool unlit = false, SceneLightingModel lighting = SceneLightingModel.MetallicRoughness,
        SceneBlendState? blend = null)
    {
        var layer = BlendTestScenes.Layer(role);
        return SceneMaterial.FromSource("same", new SceneMaterialSource(Vector4.One, unlit, lighting, [layer, layer]),
            blend is null ? null : new SceneRenderState(blend));
    }

    /// <summary>Creates well-conditioned scalar polynomials with independently meaningful source declarations.</summary>
    private static SceneCurve SourceCurve(SceneInterpolation interpolation)
    {
        return interpolation switch
        {
            SceneInterpolation.Hermite =>
                new SceneCurve(1, [0, 1, 2], [0, 1, 1, .5f, 3, -.5f, -1, 2, 0], interpolation),
            SceneInterpolation.Tbc => new SceneCurve(1, [0, 1, 2], [1, 3, 2], interpolation,
                tbcParameters:
                [
                    new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(.25f, -.25f, .5f),
                    new SceneTbcParameters(0, 0, 0)
                ],
                tbcEndpoints: new SceneTbcEndpointTangents([2], [-1])),
            _ => new SceneCurve(1, [], [], SceneInterpolation.BSpline,
                spline: new SceneBSplineCurve(3, 1, 0, 2, [1, 2, 4, 3]))
        };
    }

    /// <summary>Checks node and material namespaces independently of their coincident integer labels.</summary>
    private static void AssertIdentity(JsonElement channel, ScenePropertyTarget target, int ordinal, int width)
    {
        Assert.Equal("property-tracks", channel.GetProperty("sourceDomain").GetString());
        Assert.Equal(ordinal, channel.GetProperty("sourceTrack").GetInt32());
        Assert.Equal(target.Kind.ToString(), channel.GetProperty("property").GetString());
        Assert.Equal(target.Kind == ScenePropertyKind.NodeVisibility ? target.Index : -1,
            channel.GetProperty("node").GetInt32());
        Assert.Equal(0, channel.GetProperty("componentOffset").GetInt32());
        Assert.Equal(width, channel.GetProperty("width").GetInt32());
        var serialized = channel.GetProperty("target");
        Assert.Equal(target.Kind.ToString(), serialized.GetProperty("kind").GetString());
        Assert.Equal(target.Index, serialized.GetProperty("index").GetInt32());
        Assert.Equal(target.LayerIndex, serialized.GetProperty("layerIndex").GetInt32());
    }

    /// <summary>Distinguishes exact layer occurrence targets from material and node targets.</summary>
    private static bool IsLayer(ScenePropertyKind kind)
    {
        return kind is ScenePropertyKind.LayerOffsetU or ScenePropertyKind.LayerOffsetV or
            ScenePropertyKind.LayerScaleU or ScenePropertyKind.LayerScaleV or ScenePropertyKind.LayerRotation;
    }

    /// <summary>Uses the published component domains rather than inferring width from payload length.</summary>
    private static int Width(ScenePropertyKind kind)
    {
        return kind is ScenePropertyKind.MaterialBaseColor or ScenePropertyKind.MaterialSpecularColor or
            ScenePropertyKind.MaterialEmissiveColor or ScenePropertyKind.MaterialAmbientColor
            ? 3
            : 1;
    }

    /// <summary>Reads the actual archive entry referenced by one channel.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string name)
    {
        return package.Floats(channel.GetProperty(name).GetProperty("path").GetString()!);
    }

    /// <summary>Reconstructs the numeric output through the independent public curve evaluator.</summary>
    private static SceneCurve ReadCurve(BlendTestPackage package, JsonElement channel)
    {
        return new SceneCurve(channel.GetProperty("width").GetInt32(),
            Read(package, channel, "times"), Read(package, channel, "values"),
            Enum.Parse<SceneInterpolation>(channel.GetProperty("interpolation").GetString()!));
    }

    /// <summary>Uses source sampling only for regression, independently of writer conversion and admission.</summary>
    private static void AssertSample(SceneCurve source, SceneCurve output, float sourceTime, float outputTime)
    {
        Span<float> expected = stackalloc float[4];
        Span<float> actual = stackalloc float[4];
        source.Sample(sourceTime, expected, TestContext.Current.CancellationToken);
        output.Sample(outputTime, actual, TestContext.Current.CancellationToken);
        for (var component = 0; component < source.ComponentCount; component++)
        {
            Assert.InRange(actual[component], expected[component] - .00001f, expected[component] + .00001f);
        }
    }
}
