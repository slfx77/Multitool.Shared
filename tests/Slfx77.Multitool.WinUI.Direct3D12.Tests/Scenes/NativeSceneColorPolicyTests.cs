// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Vortice.DXGI;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Exercises complete-scene color admission, exact source binding and output identity without a native device.</summary>
public sealed class NativeSceneColorPolicyTests
{
    /// <summary>Existing linear scenes keep their format, UI values, transparent output and partial application routes.</summary>
    [Fact]
    public void DefaultProfileRetainsTransparentAndMixedRouteBehavior()
    {
        var request = Request(NativeSceneColorDomain.LinearLightSrgb, false, 0);
        NativeSceneColorPolicy.ValidateCapture(request);
        NativeSceneColorPolicy.ValidateProgram(request.ColorDomain, false);
        NativeSceneColorPolicy.ValidateCoverage(request.ColorDomain, Pose(Fixture(SceneAlphaMode.Blend)), []);
        NativeSceneColorPolicy.ValidateMaterials(request.ColorDomain, Pose(Fixture(SceneAlphaMode.Blend)),
            TestContext.Current.CancellationToken);
        Assert.Equal(Format.B8G8R8A8_UNorm_SRgb, NativeSceneColorPolicy.TargetFormat(request.ColorDomain));
        var linear = new Vector3(.003f, .25f, 1);
        Assert.Equal(linear, NativeSceneColorPolicy.TargetColor(linear, request.ColorDomain));
    }

    /// <summary>Unknown enum values cannot silently choose the default target or enter a cache key.</summary>
    /// <param name="value">An undefined serialized or cast contract value.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void UndefinedDomainsRefuseBeforeTargetOrIdentity(int value)
    {
        var domain = (NativeSceneColorDomain)value;
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneColorPolicy.TargetFormat(domain));
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneThumbnailIdentity.Create(
            new ThumbnailCacheKey([1]), Request(domain), TestContext.Current.CancellationToken));
    }

    /// <summary>A source and requested recipe must agree in both directions; neither silently reinterprets the other.</summary>
    /// <param name="source">The acquired scene contract.</param>
    /// <param name="request">The requested target contract.</param>
    [Theory]
    [InlineData(NativeSceneColorDomain.LinearLightSrgb, NativeSceneColorDomain.DisplaySrgbOpaque)]
    [InlineData(NativeSceneColorDomain.DisplaySrgbOpaque, NativeSceneColorDomain.LinearLightSrgb)]
    public void SourceAndRequestMismatchRefuses(NativeSceneColorDomain source, NativeSceneColorDomain request)
    {
        NativeSceneColorPolicy.ValidateMatch(source, source);
        Assert.Throws<ArgumentException>(() => NativeSceneColorPolicy.ValidateMatch(source, request));
    }

    /// <summary>Opaque presentation is mandatory; the policy does not replace unsupported background choices.</summary>
    /// <param name="alpha">Requested clear alpha.</param>
    /// <param name="screenBackground">Whether the request includes a separate stock background draw.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(.5f, false)]
    [InlineData(1, true)]
    public void DisplayBackgroundRestrictionsAreExplicit(float alpha, bool screenBackground)
    {
        Assert.Throws<NotSupportedException>(() => NativeSceneColorPolicy.ValidateBackground(
            NativeSceneColorDomain.DisplaySrgbOpaque, alpha, screenBackground));
    }

    /// <summary>Opaque display bytes bypass linear unpremultiplication even when native alpha is not meaningful.</summary>
    [Fact]
    public void DisplayCapturePreservesEncodedRgbAndForcesOpaqueOutput()
    {
        var request = Request(NativeSceneColorDomain.DisplaySrgbOpaque);
        NativeSceneColorPolicy.ValidateCapture(request);
        Assert.Equal(Format.B8G8R8A8_UNorm, NativeSceneColorPolicy.TargetFormat(request.ColorDomain));
        Assert.Throws<NotSupportedException>(() => NativeSceneColorPolicy.ValidateCapture(
            Request(request.ColorDomain, false)));
        Assert.Throws<NotSupportedException>(() => NativeSceneThumbnailIdentity.Create(
            new ThumbnailCacheKey([1]), Request(request.ColorDomain, true, 0), TestContext.Current.CancellationToken));
        byte[] target = [64, 96, 128, 0, 128, 64, 96, 127];
        var output = NativeSceneCapturePixels.ToOpaqueRgbaInPlace(target, 2, 1, TestContext.Current.CancellationToken);
        Assert.Same(target, output);
        Assert.Equal([128, 96, 64, 255, 96, 64, 128, 255], output);
    }

    /// <summary>UI colors are encoded once for UNORM, independently of application shader output and its blend arithmetic.</summary>
    [Fact]
    public void DisplayUiColorsUseKnownSrgbTransferValues()
    {
        var encoded = NativeSceneColorPolicy.TargetColor(new Vector3(.003f, .25f, 1),
            NativeSceneColorDomain.DisplaySrgbOpaque);
        Assert.InRange(encoded.X, .038759f, .038761f);
        Assert.InRange(encoded.Y, .537097f, .537099f);
        Assert.InRange(encoded.Z, .999999f, 1.000001f);
        Assert.Equal(Vector3.Zero, NativeSceneColorPolicy.TargetColor(Vector3.Zero,
            NativeSceneColorDomain.DisplaySrgbOpaque));
    }

    /// <summary>Coverage includes duplicate instances and currently invisible selected geometry, but not another scene.</summary>
    [Fact]
    public void CompleteSelectedCoverageCannotFallThroughToStockDraws()
    {
        var document = Fixture();
        var pose = Pose(document);
        Assert.Equal(3, pose.Instances.Count);
        Assert.False(document.Nodes[1].Visible);
        NativeScenePrimitiveDrawRoute[] complete = [new(0, 0, []), new(1, 0, [])];
        NativeSceneColorPolicy.ValidateCoverage(NativeSceneColorDomain.DisplaySrgbOpaque, pose, complete);
        NativeSceneColorPolicy.ValidateMaterials(NativeSceneColorDomain.DisplaySrgbOpaque, pose,
            TestContext.Current.CancellationToken);
        Assert.Throws<NotSupportedException>(() => NativeSceneColorPolicy.ValidateCoverage(
            NativeSceneColorDomain.DisplaySrgbOpaque, pose, [complete[0]]));
        Assert.Same(document, pose.Document);
        Assert.Equal(Vector3.UnitX, document.Meshes[0].Primitives[0].Vertices[1].Position);
        Assert.Equal(.5f, document.Materials[2].TransmissionFactor);
    }

    /// <summary>Custom opaque, cutout and additive source declarations remain intact when every draw is application-owned.</summary>
    /// <param name="alphaMode">A source mode that does not request the stock split-blend pass.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque)]
    [InlineData(SceneAlphaMode.Mask)]
    [InlineData(SceneAlphaMode.Additive)]
    public void CompleteApplicationModesRemainUnchanged(SceneAlphaMode alphaMode)
    {
        var pose = Pose(Fixture(alphaMode));
        NativeSceneColorPolicy.ValidateMaterials(NativeSceneColorDomain.DisplaySrgbOpaque, pose,
            TestContext.Current.CancellationToken);
        Assert.Equal(alphaMode, pose.Document.Materials[0].AlphaMode);
    }

    /// <summary>Selected transmission and split blending refuse without stripping their source declaration.</summary>
    /// <param name="transmission">Whether the forbidden pass is transmission rather than split blending.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StockColorPassesAreRejected(bool transmission)
    {
        var pose = Pose(Fixture(transmission ? SceneAlphaMode.Opaque : SceneAlphaMode.Blend,
            transmission ? .5f : 0));
        Assert.Throws<NotSupportedException>(() => NativeSceneColorPolicy.ValidateMaterials(
            NativeSceneColorDomain.DisplaySrgbOpaque, pose, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation stops selected material traversal rather than completing a refused or admitted preparation.</summary>
    [Fact]
    public void DisplayMaterialAdmissionHonorsCancellation()
    {
        var pose = Pose(Fixture());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => NativeSceneColorPolicy.ValidateMaterials(
            NativeSceneColorDomain.DisplaySrgbOpaque, pose, cancellation.Token));
    }

    /// <summary>An explicit display input cannot enter ordinary CPU preparation without its application program.</summary>
    [Fact]
    public async Task DisplayInputRequiresProgramBeforeSampling()
    {
        await using var input = new NativeSceneInput(Fixture(), 0)
        {
            ColorDomain = NativeSceneColorDomain.DisplaySrgbOpaque
        };
        Assert.Throws<NotSupportedException>(() => input.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, TestContext.Current.CancellationToken));
    }

    /// <summary>The existing world path binds its exact composition lazily and retains ordinary default input behavior.</summary>
    [Fact]
    public async Task WorldBindingDefersProgramCreationAndPreservesExactComposition()
    {
        var document = Fixture();
        var calls = 0;
        var options = new NativeWorldScenePresenterOptions
        {
            ColorDomain = NativeSceneColorDomain.DisplaySrgbOpaque,
            DrawRouteFactory = actual =>
            {
                Assert.Same(document, actual);
                calls++;
                return new DeclarationOnlyRoute(actual);
            }
        };
        await using var input = options.CreateInput(document);
        Assert.Same(document, input.Document);
        Assert.True(input.UsesSourceCoordinates);
        Assert.Equal(options.ColorDomain, input.ColorDomain);
        Assert.Equal(0, calls);
        using var first = input.DrawRouteFactory!();
        using var second = input.DrawRouteFactory!();
        Assert.NotSame(first, second);
        Assert.Equal(2, calls);
        await using var ordinary = new NativeWorldScenePresenterOptions().CreateInput(document);
        Assert.Equal(NativeSceneColorDomain.LinearLightSrgb, ordinary.ColorDomain);
        Assert.Null(ordinary.DrawRouteFactory);
        Assert.True(ordinary.UsesSourceCoordinates);
        var missingProgram = new NativeWorldScenePresenterOptions { ColorDomain = options.ColorDomain };
        Assert.Throws<NotSupportedException>(() => missingProgram.CreateInput(document));
    }

    /// <summary>A reusable factory admits display space and each deferred input retains its scene and lens.</summary>
    [Fact]
    public async Task DisplaySpaceWorldCanUseTheSceneFactoryAlone()
    {
        var document = Fixture();
        var first = World(new TestLens());
        var second = World(new TestLens());
        var calls = new List<WorldSceneDocument>();
        var options = new NativeWorldScenePresenterOptions
        {
            ColorDomain = NativeSceneColorDomain.DisplaySrgbOpaque,
            SceneDrawRouteFactory = (actualScene, composed) =>
            {
                Assert.Same(document, composed);
                calls.Add(actualScene);
                return new DeclarationOnlyRoute(composed);
            }
        };
        options.ValidateForPresenter();
        Assert.True(options.HasApplicationRoute);
        await using var firstInput = options.CreateInput(document, first);
        await using var secondInput = options.CreateInput(document, second);
        Assert.Equal(NativeSceneColorDomain.DisplaySrgbOpaque, firstInput.ColorDomain);
        Assert.Empty(calls);
        using var secondRoute = secondInput.DrawRouteFactory!();
        using var firstRoute = firstInput.DrawRouteFactory!();
        Assert.Same(document, firstRoute.Document);
        Assert.Same(document, secondRoute.Document);
        Assert.Equal([second, first], calls);
        Assert.NotSame(calls[0].PaletteLightLens, calls[1].PaletteLightLens);
        Assert.Throws<ArgumentNullException>(() => options.CreateInput(document));

        static WorldSceneDocument World(TestLens control) =>
            new(new MapCoordinateSpace("world", null, "units"), Vector3.UnitY, SceneUnits.Unknown,
                new Bounds3(-Vector3.One, Vector3.One)) { PaletteLightLens = control };
    }

    /// <summary>Ambiguous factories refuse at presenter admission and name the two competing options.</summary>
    [Fact]
    public void WorldFactoryValidationNamesBothConflictingOptions()
    {
        var options = new NativeWorldScenePresenterOptions
        {
            DrawRouteFactory = model => new DeclarationOnlyRoute(model),
            SceneDrawRouteFactory = (_, model) => new DeclarationOnlyRoute(model)
        };
        var error = Assert.Throws<ArgumentException>(options.ValidateForPresenter);
        Assert.Contains(nameof(options.DrawRouteFactory), error.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(options.SceneDrawRouteFactory), error.Message, StringComparison.Ordinal);
        var missing = new NativeWorldScenePresenterOptions { ColorDomain = NativeSceneColorDomain.DisplaySrgbOpaque };
        Assert.Throws<NotSupportedException>(missing.ValidateForPresenter);
    }

    /// <summary>Each composition gets its own declared clear; missing declarations use the unchanged configured default.</summary>
    [Fact]
    public void WorldBackgroundUsesExactCompositionAndRejectsInvalidColors()
    {
        var first = Fixture();
        var next = Fixture();
        var fallback = new Vector3(.04f);
        var authored = new Vector3(.2f, .3f, .4f);
        var options = new NativeWorldScenePresenterOptions
        {
            Background = fallback,
            BackgroundFactory = document => ReferenceEquals(first, document) ? authored : null
        };
        Assert.Equal(authored, options.ResolveBackground(first));
        Assert.Equal(fallback, options.ResolveBackground(next));
        Assert.Equal(fallback, new NativeWorldScenePresenterOptions().ResolveBackground(first));
        foreach (var value in new[]
                 {
                     new Vector3(float.NaN), new Vector3(-.1f, 0, 0), new Vector3(0, 1.1f, 0),
                     new Vector3(0, 0, float.PositiveInfinity)
                 })
        {
            var invalid = new NativeWorldScenePresenterOptions { BackgroundFactory = _ => value };
            Assert.Throws<InvalidOperationException>(() => invalid.ResolveBackground(first));
        }
    }

    /// <summary>Identical source and opaque settings cannot reuse pixels produced by a different target arithmetic.</summary>
    [Fact]
    public void ColorDomainSeparatesPersistentCaptureIdentity()
    {
        var source = new ThumbnailCacheKey([1, 2, 3]);
        var token = TestContext.Current.CancellationToken;
        var linear =
            NativeSceneThumbnailIdentity.Create(source, Request(NativeSceneColorDomain.LinearLightSrgb), token);
        var display =
            NativeSceneThumbnailIdentity.Create(source, Request(NativeSceneColorDomain.DisplaySrgbOpaque), token);
        Assert.NotNull(linear);
        Assert.NotNull(display);
        Assert.NotEqual(linear, display);
        Assert.Equal(display, NativeSceneThumbnailIdentity.Create(source,
            Request(NativeSceneColorDomain.DisplaySrgbOpaque), token));
    }

    /// <summary>Creates a fixed camera recipe with independently requested output semantics.</summary>
    /// <param name="domain">Whole-scene target arithmetic.</param>
    /// <param name="opaque">Whether alpha is explicitly ignored in output.</param>
    /// <param name="alpha">Requested clear alpha.</param>
    /// <returns>A native-resource-free request.</returns>
    private static NativeSceneCaptureRequest Request(NativeSceneColorDomain domain, bool opaque = true, float alpha = 1)
    {
        var appearance = new NativeSceneAppearance(new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), Vector3.Zero, Vector3.UnitY, 1, Vector3.One);
        return new NativeSceneCaptureRequest(2, 1, appearance)
        {
            ColorDomain = domain,
            IgnoreOutputAlpha = opaque,
            BackgroundAlpha = alpha
        };
    }

    /// <summary>Creates the selected structurally validated source domain without native material lowering.</summary>
    /// <param name="document">Immutable fixture source.</param>
    /// <returns>The coherent rest-pose domain.</returns>
    private static ScenePoseWorkspace Pose(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = SceneSampleEvaluator.CreateRetainingSourceGeometry(document, false,
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(sample, token);
        return sample.Pose;
    }

    /// <summary>Creates two selected meshes, one duplicate instance and an unrelated transmission-only scene.</summary>
    /// <param name="alphaMode">First selected material's exact source mode.</param>
    /// <param name="transmission">First selected material's transmission amount.</param>
    /// <returns>Original source arrays with distinct scene membership and one hidden selected node.</returns>
    private static ModelDocument Fixture(SceneAlphaMode alphaMode = SceneAlphaMode.Opaque, float transmission = 0)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("domain fixture", "fixture",
            [new SceneDefinition("selected", [0, 1, 3]), new SceneDefinition("other", [2])],
            [
                new SceneNode("first", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("hidden", Matrix4x4.Identity, meshIndex: 1) { Visible = false },
                new SceneNode("other", Matrix4x4.Identity, meshIndex: 2),
                new SceneNode("duplicate", Matrix4x4.Identity, meshIndex: 0)
            ],
            [
                new SceneMesh("first", [new ScenePrimitive("first", vertices, [0, 1, 2], 0)]),
                new SceneMesh("hidden", [new ScenePrimitive("hidden", vertices, [0, 1, 2], 1)]),
                new SceneMesh("other", [new ScenePrimitive("other", vertices, [0, 1, 2], 2)])
            ],
            [
                new SceneMaterial("first", Vector4.One, alphaMode: alphaMode) { TransmissionFactor = transmission },
                new SceneMaterial("hidden", Vector4.One),
                new SceneMaterial("other", Vector4.One) { TransmissionFactor = .5f }
            ]);
    }

    private sealed class TestLens : IScenePaletteLightLensControl
    {
        public ScenePaletteLightLensState Evaluate(in ScenePaletteLightLensFrame frame) => default;
    }

    /// <summary>A resource-free declaration used only to observe the actual world input factory's identity and timing.</summary>
    /// <param name="document">The exact composed source passed by the presenter options.</param>
    private sealed class DeclarationOnlyRoute(ModelDocument document) : INativeSceneDrawRoute
    {
        /// <inheritdoc />
        public ModelDocument Document { get; } = document;

        /// <inheritdoc />
        public IReadOnlyList<NativeScenePrimitiveDrawRoute> Primitives { get; } = [new(0, 0, []), new(1, 0, [])];

        /// <inheritdoc />
        /// <summary>Does nothing because this route retains only declarations and owns no native resources.</summary>
        public void Dispose()
        {
        }
    }
}
