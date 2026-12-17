// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks mandatory static-bound package ownership and protocol selection without writing or importing a package.</summary>
public sealed class BlendArmatureStaticPackageTests
{
    private const double Scale = .5;
    private static readonly int[] RootNode = [0];
    private static readonly int[] ChildNode = [1];
    private static readonly int[] ClipIndices = [0, 1];
    private static readonly float[] Times = [0, 1];
    private static readonly float[] Translation = [3, 0, 0, 4, 0, 0];
    private static readonly Matrix4x4[] ChildInverseBind = [Matrix4x4.CreateTranslation(-3, 0, 0)];
    private static readonly Matrix4x4[] RootInverseBind = [Matrix4x4.Identity];

    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly SceneAffineMatrixEnvelope[] Identities = [Identity];
    private static readonly float[] ProjectedRest = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 3, 0, 0, 1];
    private static readonly double[] ProjectedWorld = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 3, 0, 0, 1];

    private static readonly SceneAnimationEvent[] Events =
        [new(BitConverter.Int32BitsToSingle(int.MinValue), "kept\r\n")];

    /// <summary>Measured channels require version seventeen, exact serialized lanes and complete same-layout skin coverage.</summary>
    [Fact]
    public void MeasuredChannelsSelectVersionSeventeenAndCannotBePartiallyCarried()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var layout = Layout(source);
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale((float)Scale));
        var historical = Recipes(source);
        var measured = historical.Select(receipt => BlendArmatureStaticBounds.Create(source, receipt.SkinIndex, Scale,
            receipt.RestMatrices, receipt.HelperParentInverses, root,
            BlendArmatureRestChannels.Create(layout, receipt.SkinIndex, Scale,
                [BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity)], token), token)).ToArray();
        var manifest = BlenderPackageWriter.BuildManifest(Request(source, layout, measured), token);
        Assert.Equal(BlenderPackageManifest.MeasuredRestChannelsPackageVersion, manifest.PackageVersion);
        Assert.Equal(17, manifest.PackageVersion);
        var json = JsonSerializer.SerializeToElement(manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        var stored = json.GetProperty("skins")[0].GetProperty("staticBounds").GetProperty("restChannels");
        Assert.Equal(16, stored[0].GetArrayLength());
        Assert.Equal(1, stored[0][15].GetDouble());
        Assert.Throws<ArgumentException>(() => Request(source, Layout(source), measured));
        var rootOnly = BlendArmatureStaticBounds.Create(source, 1, Scale,
            historical[1].RestMatrices, historical[1].HelperParentInverses, root, token);
        Assert.Throws<ArgumentException>(() => Request(source, layout, [measured[0], rootOnly]));
    }

    /// <summary>Measured root conditions require a new protocol and complete identical original-skin coverage.</summary>
    [Fact]
    public void MeasuredRootSelectsVersionSixteenAndCannotBePartiallyCarried()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var layout = Layout(source);
        var historical = Recipes(source);
        var root = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale((float)Scale));
        var measured = historical.Select(receipt => BlendArmatureStaticBounds.Create(source, receipt.SkinIndex, Scale,
            receipt.RestMatrices, receipt.HelperParentInverses, root, token)).ToArray();
        var manifest = BlenderPackageWriter.BuildManifest(Request(source, layout, measured), token);
        Assert.Equal(BlenderPackageManifest.MeasuredRootPackageVersion, manifest.PackageVersion);
        Assert.Equal(16, manifest.PackageVersion);
        var json = JsonSerializer.SerializeToElement(manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        var stored = json.GetProperty("skins")[0].GetProperty("staticBounds").GetProperty("evaluatedRoot");
        Assert.Equal(16, stored.GetArrayLength());
        Assert.Equal(Scale, stored[0].GetDouble());
        Assert.Equal(1, stored[15].GetDouble());
        Assert.Throws<ArgumentException>(() => Request(source, layout, [measured[0], historical[1]]));
        var changed = Matrix4x4.CreateScale((float)Scale);
        changed.M11 = MathF.BitIncrement(changed.M11);
        var foreign = BlendArmatureStaticBounds.Create(source, 1, Scale,
            historical[1].RestMatrices, historical[1].HelperParentInverses,
            SceneAffineMatrixEnvelope.FromMatrix(changed), token);
        Assert.Throws<ArgumentException>(() => Request(source, layout, [measured[0], foreign]));
        Assert.Equal(14, BlenderPackageWriter.BuildManifest(Request(source, layout, historical), token).PackageVersion);
    }

    /// <summary>
    ///     Only complete recipes select version fourteen, preserving exact endpoints, source identities and legacy
    ///     version thirteen.
    /// </summary>
    /// <param name="animated">Whether duplicate-named source clips include an executable and a clock-only original.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GuardedManifestPreservesEndpointsSourcesAndLegacyProtocol(bool animated)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(animated);
        var layout = Layout(source);
        var recipes = Recipes(source);
        var first = recipes[0];
        var second = recipes[1];
        var request = Request(source, layout, recipes);
        recipes[0] = second;
        Assert.Same(source, request.Document);
        Assert.Same(layout, request.NativeHierarchyLayout);
        Assert.NotNull(request.StaticArmatureBounds);
        Assert.Same(first, request.StaticArmatureBounds[0]);
        Assert.Same(second, request.StaticArmatureBounds[1]);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<BlendArmatureStaticBounds>>(
            request.StaticArmatureBounds).Clear());

        var manifest = BlenderPackageWriter.BuildManifest(request, token);
        var legacyRequest = Request(source, layout, null);
        var legacy = BlenderPackageWriter.BuildManifest(legacyRequest, token);
        Assert.Equal(BlenderPackageManifest.StaticArmatureBoundsPackageVersion, manifest.PackageVersion);
        Assert.Equal(14, manifest.PackageVersion);
        Assert.Equal(BlenderPackageManifest.NativeHierarchyLayoutPackageVersion, legacy.PackageVersion);
        Assert.Equal(4, manifest.EvaluationVersion);
        Assert.Equal(4, legacy.EvaluationVersion);
        Assert.Null(legacyRequest.StaticArmatureBounds);
        Assert.All(legacy.Skins, static skin => Assert.Null(skin.StaticBounds));
        Assert.True(manifest.Nodes[0].DirectMatrix);
        Assert.Null(manifest.Nodes[1].DirectMatrix);
        Assert.Same(first, manifest.Skins[0].StaticBounds);
        Assert.Same(second, manifest.Skins[1].StaticBounds);
        Assert.Equal(ChildNode, manifest.Skins[0].Joints);
        Assert.Equal(RootNode, manifest.Skins[1].Joints);

        var json = JsonSerializer.SerializeToElement(manifest,
            BlenderPackageJsonContext.Default.BlenderPackageManifest);
        var legacyJson =
            JsonSerializer.SerializeToElement(legacy, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        var carried = json.GetProperty("skins")[0].GetProperty("staticBounds");
        Assert.Equal(14, json.GetProperty("packageVersion").GetInt32());
        Assert.Equal(4, json.GetProperty("evaluationVersion").GetInt32());
        Assert.Equal(0, carried.GetProperty("skinIndex").GetInt32());
        Assert.Equal(Scale, carried.GetProperty("optionScale").GetDouble());
        Assert.Equal(1, carried.GetProperty("jointNodeIndices")[0].GetInt32());
        Assert.Equal(Math.BitDecrement(3d), carried.GetProperty("restMinimum")[0][12].GetDouble());
        Assert.Equal(Math.BitIncrement(3d), carried.GetProperty("restMaximum")[0][12].GetDouble());
        Assert.Equal(Math.BitDecrement(.25), json.GetProperty("skins")[1].GetProperty("staticBounds")
            .GetProperty("helperMinimum")[0][1].GetDouble());
        Assert.False(carried.TryGetProperty("source", out _));
        Assert.False(carried.TryGetProperty("restMatrices", out _));
        Assert.False(carried.TryGetProperty("helperParentInverses", out _));
        Assert.False(legacyJson.GetProperty("skins")[0].TryGetProperty("staticBounds", out _));

        Assert.Equal(Matrix4x4.CreateTranslation(3, 0, 0), source.Nodes[1].LocalTransform);
        Assert.Equal(ChildInverseBind, source.Skins[0].InverseBindMatrices);
        Assert.Equal(RootInverseBind, source.Skins[1].InverseBindMatrices);
        if (animated)
        {
            Assert.NotNull(manifest.AnimationSources);
            Assert.Equal(ClipIndices, manifest.AnimationSources.Select(static clip => clip.SourceIndex));
            Assert.All(manifest.AnimationSources, static clip => Assert.Equal("same", clip.Name));
            Assert.Equal(0, manifest.AnimationSources[0].OutputAnimationIndex);
            Assert.Null(manifest.AnimationSources[1].OutputAnimationIndex);
            Assert.Equal(0, Assert.Single(manifest.Animations!).SourceIndex);
            Assert.Equal(source.Animations[0].ExtrasJson, manifest.AnimationSources[0].Extras);
            Assert.Equal(source.Animations[1].ExtrasJson, manifest.AnimationSources[1].Extras);
            var sources = json.GetProperty("animationSources");
            var sourceEvent = sources[0].GetProperty("metadata").GetProperty("events")[0];
            Assert.Equal(int.MinValue, sourceEvent.GetProperty("timeBits").GetInt32());
            Assert.Equal("kept\r\n", sourceEvent.GetProperty("text").GetString());
            Assert.Equal("Clamp",
                sources[1].GetProperty("metadata").GetProperty("clock").GetProperty("cycle").GetString());
            Assert.Equal(Translation, source.Animations[0].TransformTracks[0].Values);
            Assert.Same(Events[0], source.Animations[0].Events[0]);
        }
        else
        {
            Assert.Null(manifest.Animations);
            Assert.Null(manifest.AnimationSources);
            Assert.Equal(0, json.GetProperty("animationCount").GetInt32());
            Assert.False(json.TryGetProperty("animationSources", out _));
        }
    }

    /// <summary>
    ///     Request ownership rejects absent layouts, incomplete palettes and any change to original source, index or
    ///     exact scale.
    /// </summary>
    [Fact]
    public void IncompleteOrForeignRecipesCannotSelectTheGuardedProtocol()
    {
        var source = Document();
        var layout = Layout(source);
        var recipes = Recipes(source);
        Assert.Throws<ArgumentException>(() => Request(source, null, recipes));
        Assert.Throws<ArgumentException>(() => Request(source, Layout(Document()), recipes));
        Assert.Throws<ArgumentException>(() => Request(source, layout, []));
        Assert.Throws<ArgumentException>(() => Request(source, layout, [recipes[0]]));
        Assert.Throws<ArgumentException>(() => Request(source, layout, [recipes[0], null!]));
        Assert.Throws<ArgumentException>(() => Request(source, layout, [recipes[1], recipes[0]]));
        Assert.Throws<ArgumentException>(() => Request(source, layout, Recipes(Document())));
        Assert.Throws<ArgumentException>(() => Request(source, layout, recipes, Math.BitIncrement(Scale)));
        var unskinned = Document(skins: false);
        Assert.Throws<ArgumentException>(() => Request(unskinned, Layout(unskinned), []));
        Assert.Same(source, recipes[0].Source);
        Assert.Equal(0, recipes[0].SkinIndex);
        Assert.Equal(1, recipes[1].SkinIndex);
    }

    /// <summary>A valid historical projection recipe cannot be combined with independently supplied native static factors.</summary>
    [Fact]
    public void StaticArmatureRecipesRejectOtherwiseValidBindProjections()
    {
        var source = Document();
        var layout = Layout(source);
        var projection = new BlendBindProjection([ProjectedRest], [ProjectedWorld], 0,
            BlendFidelityBounds.PositionMaximumMeters * Scale);
        var report = Report(source.Nodes.Count, projection);
        BlendBindProjection?[] projections = [projection, null];
        var control = new BlenderPackageRequest(source, BlendTestWriter.Options(Scale), report, [], projections, null,
            nativeHierarchyLayout: layout);
        Assert.Same(projection, control.BindProjections[0]);
        Assert.Throws<ArgumentException>(() => new BlenderPackageRequest(source, BlendTestWriter.Options(Scale), report,
            [], projections, null, nativeHierarchyLayout: layout, staticArmatureBounds: Recipes(source)));
    }

    /// <summary>Cancellation and incomplete hierarchy evidence prevent manifest publication even with complete static recipes.</summary>
    [Fact]
    public void BuilderFailurePublishesNothingAndPreservesTheRequest()
    {
        var source = Document();
        var layout = Layout(source);
        var recipes = Recipes(source);
        var request = Request(source, layout, recipes);
        var canceled = new CancellationToken(true);
        BlenderPackageManifest? published = null;
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            published = BlenderPackageWriter.BuildManifest(request, canceled)).CancellationToken);
        Assert.Null(published);
        var incomplete = new BlenderPackageRequest(source, BlendTestWriter.Options(Scale), Report(1), [], null, null,
            nativeHierarchyLayout: layout, staticArmatureBounds: recipes);
        Assert.Throws<ArgumentException>(() =>
            published = BlenderPackageWriter.BuildManifest(incomplete, TestContext.Current.CancellationToken));
        Assert.Null(published);
        Assert.Same(source, request.Document);
        Assert.Same(recipes[0], request.StaticArmatureBounds![0]);
        Assert.Same(recipes[1], request.StaticArmatureBounds[1]);
        Assert.Same(recipes[0],
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken).Skins[0].StaticBounds);
    }

    /// <summary>Constructs a request using complete test hierarchy evidence and the exact optional static owners.</summary>
    private static BlenderPackageRequest Request(ModelDocument source, BlendNativeHierarchyLayout? layout,
        IReadOnlyList<BlendArmatureStaticBounds>? bounds, double scale = Scale)
    {
        return new BlenderPackageRequest(source, BlendTestWriter.Options(scale), Report(source.Nodes.Count), [], null,
            null,
            nativeHierarchyLayout: layout, staticArmatureBounds: bounds);
    }

    /// <summary>Provides a static direct root and ordinary authored child, with two distinct original skin identities.</summary>
    private static ModelDocument Document(bool animated = false, bool skins = true)
    {
        return new ModelDocument("fixture", "guarded package", [new SceneDefinition("same", RootNode)],
            [
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), ChildNode),
                new SceneNode("same", new SceneTrs(new Vector3(3, 0, 0), Quaternion.Identity, Vector3.One))
            ], [],
            skins: skins
                ? [new SceneSkin("same", ChildNode, ChildInverseBind), new SceneSkin("same", RootNode, RootInverseBind)]
                : [],
            animations: animated
                ?
                [
                    new SceneAnimation("same", [], "{\"original\":0}",
                        [new SceneTransformTrack(1, SceneTransformProperty.Translation, Times, Translation)],
                        durationSeconds: 1, events: Events),
                    new SceneAnimation("same", [], "{\"original\":1}", durationSeconds: 1,
                        clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
                ]
                : []);
    }

    /// <summary>Selects only the unchanged root for complete native matrix storage.</summary>
    private static BlendNativeHierarchyLayout Layout(ModelDocument source)
    {
        return BlendNativeHierarchyLayout.Create(source, RootNode, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates complete conditional static domains whose endpoint doubles must survive JSON without Float32 rounding.</summary>
    private static BlendArmatureStaticBounds[] Recipes(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var rest = Identity.Components.ToArray();
        rest[12] = SceneClockInterval.FromBounds(Math.BitDecrement(3d), Math.BitIncrement(3d));
        var helper = Identity.Components.ToArray();
        helper[1] = SceneClockInterval.FromBounds(Math.BitDecrement(.25), Math.BitIncrement(.25));
        return
        [
            BlendArmatureStaticBounds.Create(source, 0, Scale, [new SceneAffineMatrixEnvelope(rest)], Identities,
                token),
            BlendArmatureStaticBounds.Create(source, 1, Scale, Identities, [new SceneAffineMatrixEnvelope(helper)],
                token)
        ];
    }

    /// <summary>Supplies complete test hierarchy evidence, optionally accompanied by a coherent historical projection row.</summary>
    private static ModelFidelityReport Report(int nodeCount, BlendBindProjection? projection = null)
    {
        var rows = Enumerable.Range(0, nodeCount).Select(static index => new ModelFidelityRow(
            new SceneElementRef(SceneElementKind.Node, index), "transform/world-composition",
            ModelFidelityOutcome.Approximated,
            BlendReasonCodes.NodeWorldCompositionBounded, "Conditional package fixture evidence.",
            new ModelFidelityBounds("output world", "matrix-component", .001, .001)));
        if (projection is not null)
        {
            rows = rows.Append(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Skin, 0), "bind",
                ModelFidelityOutcome.Approximated, BlendReasonCodes.BindProjected, "Historical projection fixture.",
                new ModelFidelityBounds("output position", "meters", projection.MaximumAllowedErrorMeters,
                    projection.MaximumErrorMeters)));
        }

        return new ModelFidelityReport(rows);
    }
}
