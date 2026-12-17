// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Exercises stock display-blend admission and capture identity without constructing native resources.</summary>
public sealed class NativeSceneDisplayBlendsTests
{
    /// <summary>Caller order and later mutation cannot change the copied ordinal policy or the original materials.</summary>
    [Fact]
    public void DeclarationCopiesOrdinalsWithoutChangingSourceMaterials()
    {
        var document = Document();
        int[] ordinals = [2, 0];
        var declaration = new NativeSceneDisplayBlends(document, 0, ordinals);
        var digest = declaration.Digest;
        ordinals[0] = 1;
        Assert.Equal([0, 2], declaration.MaterialIndices);
        Assert.Equal(digest, new NativeSceneDisplayBlends(document, 0, [0, 2]).Digest);
        Assert.NotEqual(digest, new NativeSceneDisplayBlends(document, 0, [0]).Digest);
        Assert.True(declaration.Contains(0));
        Assert.True(declaration.Contains(2));
        Assert.False(declaration.Contains(1));
        Assert.False(declaration.Contains(null));
        var exposed = Assert.IsAssignableFrom<IList<int>>(declaration.MaterialIndices);
        Assert.True(exposed.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => exposed[0] = 1);
        Assert.Equal(document.Materials[0].Name, document.Materials[2].Name);
        Assert.Equal(SceneAlphaMode.Blend, document.Materials[0].AlphaMode);
        Assert.Equal(SceneAlphaMode.Opaque, document.Materials[1].AlphaMode);
        Assert.Equal(new Vector4(1, .5f, .25f, .5f), document.Materials[2].BaseColor);
    }

    /// <summary>Scene indices are checked against the exact document before retaining a declaration.</summary>
    /// <param name="sceneIndex">An invalid selected-scene ordinal.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void InvalidSceneRefuses(int sceneIndex)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneDisplayBlends(Document(), sceneIndex, [0]));
    }

    /// <summary>Empty, out-of-range and duplicate ordinals cannot become an ambiguous policy.</summary>
    /// <param name="kind">The independently invalid declaration.</param>
    [Theory]
    [InlineData("empty")]
    [InlineData("too many")]
    [InlineData("negative")]
    [InlineData("outside")]
    [InlineData("duplicate")]
    public void InvalidMaterialOrdinalsRefuse(string kind)
    {
        int[] ordinals = kind switch
        {
            "empty" => [],
            "too many" => [0, 1, 2, 3],
            "negative" => [-1],
            "outside" => [3],
            "duplicate" => [0, 0],
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        if (kind == "duplicate")
        {
            Assert.Throws<ArgumentException>(() => new NativeSceneDisplayBlends(Document(), 0, ordinals));
        }
        else
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneDisplayBlends(Document(), 0, ordinals));
        }
    }

    /// <summary>Unsupported authored material behavior is refused instead of being converted into stock alpha blending.</summary>
    /// <param name="kind">An independent unsupported material property.</param>
    [Theory]
    [InlineData("opaque")]
    [InlineData("mask")]
    [InlineData("unknown mode")]
    [InlineData("transmission factor")]
    [InlineData("transmission texture")]
    [InlineData("view depth")]
    public void UnsupportedMaterialSemanticsRefuse(string kind)
    {
        var alpha = kind switch
        {
            "opaque" => SceneAlphaMode.Opaque,
            "mask" => SceneAlphaMode.Mask,
            "unknown mode" => (SceneAlphaMode)99,
            _ => SceneAlphaMode.Blend
        };
        var material = Material(alpha, kind);
        var document = Document(material);
        Assert.Throws<NotSupportedException>(() => new NativeSceneDisplayBlends(document, 0, [0]));
        Assert.Same(material, document.Materials[0]);
    }

    /// <summary>Stock additive and subtractive surfaces join the declaration under the unchanged policy digest.</summary>
    /// <param name="alpha">The admitted non-Blend stock policy of the first material.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Additive)]
    [InlineData(SceneAlphaMode.Subtractive)]
    public void AdditiveAndSubtractiveMaterialsAreAdmitted(SceneAlphaMode alpha)
    {
        var material = Material(alpha, "plain");
        var document = Document(material);
        var declaration = new NativeSceneDisplayBlends(document, 0, [0, 2]);
        Assert.True(declaration.Contains(0));
        Assert.True(declaration.Contains(2));
        Assert.False(declaration.Contains(1));
        Assert.Equal(new NativeSceneDisplayBlends(Document(), 0, [0, 2]).Digest, declaration.Digest);
        declaration.ValidatePose(Pose(document), NativeSceneColorDomain.LinearLightSrgb, null,
            TestContext.Current.CancellationToken);
        Assert.Same(material, document.Materials[0]);
        Assert.Equal(alpha, document.Materials[0].AlphaMode);
    }

    /// <summary>Additive and subtractive surfaces keep every refusal that applies to a Blend surface.</summary>
    /// <param name="alpha">The admitted non-Blend stock policy of the first material.</param>
    /// <param name="kind">An independent unsupported material property.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Additive, "transmission factor")]
    [InlineData(SceneAlphaMode.Additive, "transmission texture")]
    [InlineData(SceneAlphaMode.Additive, "view depth")]
    [InlineData(SceneAlphaMode.Subtractive, "transmission factor")]
    [InlineData(SceneAlphaMode.Subtractive, "transmission texture")]
    [InlineData(SceneAlphaMode.Subtractive, "view depth")]
    public void AdditiveAndSubtractiveKeepUnsupportedSemanticsRefused(SceneAlphaMode alpha, string kind)
    {
        var material = Material(alpha, kind);
        var document = Document(material);
        Assert.Throws<NotSupportedException>(() => new NativeSceneDisplayBlends(document, 0, [0]));
        Assert.Same(material, document.Materials[0]);
    }

    /// <summary>Equal labels and policy digests never authorize another document or another selected scene.</summary>
    [Fact]
    public void BindingUsesExactDocumentAndSceneWhileDigestDescribesPolicy()
    {
        var document = Document();
        var replacement = Document();
        var declaration = new NativeSceneDisplayBlends(document, 0, [0]);
        var samePolicy = new NativeSceneDisplayBlends(replacement, 0, [0]);
        Assert.Equal(declaration.Digest, samePolicy.Digest);
        declaration.ValidateBinding(document, 0);
        Assert.Throws<ArgumentException>(() => declaration.ValidateBinding(replacement, 0));
        Assert.Throws<ArgumentException>(() => declaration.ValidateBinding(document, 1));
        Assert.NotEqual(declaration.Digest, new NativeSceneDisplayBlends(document, 1, [0]).Digest);
    }

    /// <summary>Reachability comes from the evaluated selected scene, not the document-wide material list.</summary>
    [Fact]
    public void EveryDeclaredMaterialMustOccurInTheSelectedScene()
    {
        var document = Document();
        var token = TestContext.Current.CancellationToken;
        new NativeSceneDisplayBlends(document, 0, [0, 2]).ValidatePose(Pose(document),
            NativeSceneColorDomain.LinearLightSrgb, null, token);
        var otherScene = Pose(document, 1);
        new NativeSceneDisplayBlends(document, 1, [0]).ValidatePose(otherScene,
            NativeSceneColorDomain.LinearLightSrgb, null, token);
        Assert.Throws<ArgumentException>(() => new NativeSceneDisplayBlends(document, 1, [0, 2])
            .ValidatePose(otherScene, NativeSceneColorDomain.LinearLightSrgb, null, token));
        Assert.Throws<ArgumentException>(() => new NativeSceneDisplayBlends(document, 0, [0])
            .ValidatePose(otherScene, NativeSceneColorDomain.LinearLightSrgb, null, token));
    }

    /// <summary>Stock encoded blending cannot take over an application schedule or a display-domain scene.</summary>
    /// <param name="scheduled">Whether the conflicting authority is a schedule rather than the scene domain.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompetingScenePolicyRefuses(bool scheduled)
    {
        var pose = Pose(Document());
        var schedule = new NativeSceneDrawSchedule(pose.Document, 0,
            [new(0, pose.Instances[0], Vector3.Zero, 0, 0), new(2, pose.Instances[2], Vector3.Zero, 0, 1)]);
        var declaration = new NativeSceneDisplayBlends(pose.Document, 0, [0]);
        Assert.Throws<NotSupportedException>(() => declaration.ValidatePose(pose,
            scheduled ? NativeSceneColorDomain.LinearLightSrgb : NativeSceneColorDomain.DisplaySrgbOpaque,
            scheduled ? schedule : null, TestContext.Current.CancellationToken));
    }

    /// <summary>Custom routes may use other primitives, including no-material draws, but cannot replace opted-in stock draws.</summary>
    [Fact]
    public void CustomRouteOverlapRefusesWithoutBanningUnrelatedDraws()
    {
        var declaration = new NativeSceneDisplayBlends(Document(), 0, [0]);
        declaration.ValidateRoutes([new(0, 1, []), new(0, 2, []), new(0, 3, [])]);
        Assert.Throws<NotSupportedException>(() => declaration.ValidateRoutes([new(0, 0, [])]));
        // The second mesh uses the same material; matching labels or a different primitive do not isolate it.
        Assert.Throws<NotSupportedException>(() => declaration.ValidateRoutes([new(1, 0, [])]));
        Assert.Throws<ArgumentException>(() => declaration.ValidateRoutes([new(2, 0, [])]));
        Assert.Throws<ArgumentException>(() => declaration.ValidateRoutes([new(0, 4, [])]));
    }

    /// <summary>Real pose traversal retains cancellation identity and leaves the declaration reusable.</summary>
    [Fact]
    public async Task PoseCancellationDoesNotChangeDeclaration()
    {
        var pose = Pose(Document());
        var declaration = new NativeSceneDisplayBlends(pose.Document, 0, [0, 2]);
        var digest = declaration.Digest;
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var error = Assert.Throws<OperationCanceledException>(() => declaration.ValidatePose(pose,
            NativeSceneColorDomain.LinearLightSrgb, null, canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        declaration.ValidatePose(pose, NativeSceneColorDomain.LinearLightSrgb, null,
            TestContext.Current.CancellationToken);
        Assert.Equal(digest, declaration.Digest);
    }

    /// <summary>Presentation requires opaque backing independently of eventual readback alpha.</summary>
    /// <param name="alpha">Clear alpha.</param>
    /// <param name="screenBackground">Whether a separate background source would replace the clear.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(.5f, false)]
    [InlineData(1, true)]
    public void UnsupportedBackingRefuses(float alpha, bool screenBackground)
    {
        NativeSceneDisplayBlends.ValidateBackground(1, false);
        Assert.Throws<NotSupportedException>(() =>
            NativeSceneDisplayBlends.ValidateBackground(alpha, screenBackground));
    }

    /// <summary>Invalid mixed-domain capture settings fail through the same admission used before cache lookup.</summary>
    /// <param name="kind">The independent capture conflict.</param>
    [Theory]
    [InlineData("domain")]
    [InlineData("output alpha")]
    [InlineData("clear alpha")]
    [InlineData("screen background")]
    [InlineData("schedule")]
    public void UnsupportedCaptureCannotProduceThumbnailIdentity(string kind)
    {
        var digest = new NativeSceneDisplayBlends(Document(), 0, [0]).Digest;
        var request = Request(digest,
            domain: kind == "domain"
                ? NativeSceneColorDomain.DisplaySrgbOpaque
                : NativeSceneColorDomain.LinearLightSrgb,
            ignoreOutputAlpha: kind != "output alpha", backgroundAlpha: kind == "clear alpha" ? 0 : 1,
            screenBackground: kind == "screen background", scheduleDigest: kind == "schedule" ? digest : null);
        Assert.Throws<NotSupportedException>(() => NativeSceneColorPolicy.ValidateCapture(request));
        Assert.Throws<NotSupportedException>(() => NativeSceneThumbnailIdentity.Create(
            new ThumbnailCacheKey([1]), request, TestContext.Current.CancellationToken));
    }

    /// <summary>Absent policy preserves ordinary transparent capture; a valid declaration explicitly requires opaque output.</summary>
    [Fact]
    public void DefaultAndOptedInCaptureRemainDistinct()
    {
        var source = new ThumbnailCacheKey([1, 2, 3]);
        var token = TestContext.Current.CancellationToken;
        var ordinary = Request(null, ignoreOutputAlpha: false, backgroundAlpha: 0);
        NativeSceneColorPolicy.ValidateCapture(ordinary);
        Assert.NotNull(NativeSceneThumbnailIdentity.Create(source, ordinary, token));
        var digest = new NativeSceneDisplayBlends(Document(), 0, [0]).Digest;
        var optedIn = Request(digest.ToLowerInvariant());
        Assert.Equal(digest, optedIn.DisplayBlendsDigest);
        NativeSceneColorPolicy.ValidateCapture(optedIn);
        Assert.NotEqual(NativeSceneThumbnailIdentity.Create(source, Request(null), token),
            NativeSceneThumbnailIdentity.Create(source, optedIn, token));
        Assert.Equal(NativeSceneThumbnailIdentity.Create(source, optedIn, token),
            NativeSceneThumbnailIdentity.Create(source, Request(digest), token));
        Assert.Throws<ArgumentException>(() => Request("not-a-digest"));
    }

    /// <summary>Expected capture policy must match acquired input in both directions; different ordinal sets remain distinct.</summary>
    [Fact]
    public void CaptureMatchAndThumbnailKeyRetainPolicyAndSourceDistinctions()
    {
        var document = Document();
        var declaration = new NativeSceneDisplayBlends(document, 0, [0]);
        var other = new NativeSceneDisplayBlends(document, 0, [2]);
        NativeSceneDisplayBlends.ValidateMatch(null, null);
        NativeSceneDisplayBlends.ValidateMatch(declaration, declaration.Digest.ToLowerInvariant());
        Assert.Throws<ArgumentException>(() => NativeSceneDisplayBlends.ValidateMatch(declaration, null));
        Assert.Throws<ArgumentException>(() => NativeSceneDisplayBlends.ValidateMatch(null, declaration.Digest));
        Assert.Throws<ArgumentException>(() => NativeSceneDisplayBlends.ValidateMatch(other, declaration.Digest));
        var source = new ThumbnailCacheKey([1]);
        var token = TestContext.Current.CancellationToken;
        var first = NativeSceneThumbnailIdentity.Create(source, Request(declaration.Digest), token);
        Assert.NotNull(first);
        Assert.NotEqual(first, NativeSceneThumbnailIdentity.Create(source, Request(other.Digest), token));
        Assert.NotEqual(first, NativeSceneThumbnailIdentity.Create(source,
            Request(new NativeSceneDisplayBlends(document, 1, [0]).Digest), token));
        Assert.NotEqual(first, NativeSceneThumbnailIdentity.Create(new ThumbnailCacheKey([2]),
            Request(declaration.Digest), token));
    }

    /// <summary>Portable view state requires the caller's explicit blend policy and retains its independent camera and clock.</summary>
    [Fact]
    public void PortableStateForwardsOnlyTheExplicitNativeBlendPolicy()
    {
        var appearance = Request(null).Appearance;
        var state = new SceneCaptureState(1, 64, 48, appearance.Camera, appearance.Lens, appearance.Background,
            appearance.LightDirection, appearance.Ambient, appearance.LightIntensity, false, null, 0, 17, []);
        var digest = new NativeSceneDisplayBlends(Document(), 1, [0]).Digest;
        var ordinary = NativeSceneCaptureRequest.FromState(state);
        var optedIn = NativeSceneCaptureRequest.FromState(state, digest.ToLowerInvariant());
        Assert.Null(ordinary.DisplayBlendsDigest);
        Assert.Equal(digest, optedIn.DisplayBlendsDigest);
        Assert.Same(state.Camera, optedIn.Appearance.Camera);
        Assert.Same(state.Lens, optedIn.Appearance.Lens);
        Assert.Equal(64, optedIn.Width);
        Assert.Equal(48, optedIn.Height);
        Assert.Equal(17d, optedIn.TimeSeconds);
        Assert.NotNull(optedIn.AnimationLayers);
        Assert.Empty(optedIn.AnimationLayers);
        Assert.True(optedIn.IgnoreOutputAlpha);
        Assert.False(optedIn.LoopClip);
        NativeSceneColorPolicy.ValidateCapture(optedIn);
        var source = new ThumbnailCacheKey([1]);
        var token = TestContext.Current.CancellationToken;
        Assert.NotEqual(NativeSceneThumbnailIdentity.Create(source, ordinary, token),
            NativeSceneThumbnailIdentity.Create(source, optedIn, token));
        Assert.Throws<ArgumentException>(() => NativeSceneCaptureRequest.FromState(state, "not-a-digest"));
    }

    /// <summary>Both input creation paths retain declaration identity while real CPU evaluation preserves the source.</summary>
    /// <param name="acquired">Whether to use the existing asynchronous acquisition seam.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [SuppressMessage("Reliability", "CA2000",
        Justification =
            "Both acquisition branches transfer the returned input to the await-using owner, which releases it after evaluation.")]
    public async Task InputPreparationRetainsDeclarationWithoutRewritingMaterials(bool acquired)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document();
        var declaration = new NativeSceneDisplayBlends(document, 0, [0, 2]);
        var cleanup = new RetainedAsyncDisposal();
        await using var input = acquired
            ? await NativeSceneInput.AcquireAsync(document, 0, null, cleanup, null, token, displayBlends: declaration)
            : NativeSceneInput.CreateInSourceCoordinates(document, 0, displayBlends: declaration);
        Assert.Same(declaration, input.DisplayBlends);
        var evaluator =
            input.CreateSampleEvaluator(SceneNormalEvaluator.DefaultMinimumReciprocalCondition, true, token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(sample, token);
        declaration.ValidatePose(sample.Pose, input.ColorDomain, input.DrawSchedule, token);
        Assert.Same(document, sample.Document);
        Assert.Same(document.Materials[0], sample.Document.Materials[0]);
        Assert.Equal(Vector3.UnitX, sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.False(cleanup.HasPending);
    }

    /// <summary>Replacing a document cannot reuse its old declaration or retire the still-accepted input's owner.</summary>
    [Fact]
    [SuppressMessage("Reliability", "CA2000",
        Justification =
            "The retry owner transfers to the await-using accepted input; the test verifies its exact-once retirement.")]
    public async Task RejectedReplacementPreservesAcceptedInputAndItsOwner()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document();
        var declaration = new NativeSceneDisplayBlends(document, 0, [0]);
        var releases = new List<string>();
        var owner = new NativeSceneInputRetryOwner("accepted", releases);
        await using var accepted = NativeSceneInput.CreateInSourceCoordinates(document, 0, owner,
            displayBlends: declaration);
        await using var replacement = new NativeSceneInput(Document(), 0) { DisplayBlends = declaration };
        Assert.Throws<ArgumentException>(() => replacement.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, true, token));
        var evaluator =
            accepted.CreateSampleEvaluator(SceneNormalEvaluator.DefaultMinimumReciprocalCondition, true, token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(sample, token);
        Assert.Same(declaration, accepted.DisplayBlends);
        Assert.Equal(0, owner.Calls);
        Assert.Equal(Vector3.UnitX, sample.Pose.GetWorldPositions(0).Span[1]);
        await accepted.DisposeAsync();
        Assert.Equal(1, owner.Calls);
        Assert.Equal(["accepted"], releases);
    }

    /// <summary>
    ///     World input creation invokes the declaration factory for each actual composition and defers native route
    ///     creation.
    /// </summary>
    /// <param name="customRoute">Whether an unrelated application route factory is retained alongside the stock declaration.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorldFactoryBindsEachReplacementComposition(bool customRoute)
    {
        var seen = new List<ModelDocument>();
        var routeCalls = 0;
        var options = new NativeWorldScenePresenterOptions
        {
            DisplayBlendsFactory = document =>
            {
                seen.Add(document);
                return new NativeSceneDisplayBlends(document, document.DefaultSceneIndex, [0]);
            },
            DrawRouteFactory = customRoute
                ? _ =>
                {
                    routeCalls++;
                    throw new InvalidOperationException("CPU input creation must not construct a native route.");
                }
                : null
        };
        var first = Document(defaultSceneIndex: 1);
        var second = Document(defaultSceneIndex: 1);
        await using var accepted = options.CreateInput(first);
        await using var replacement = options.CreateInput(second);
        Assert.Equal([first, second], seen);
        Assert.Same(first, accepted.Document);
        Assert.Same(second, replacement.Document);
        Assert.Equal(1, accepted.SceneIndex);
        Assert.Equal(1, replacement.SceneIndex);
        Assert.NotNull(accepted.DisplayBlends);
        Assert.NotNull(replacement.DisplayBlends);
        Assert.NotSame(accepted.DisplayBlends, replacement.DisplayBlends);
        accepted.DisplayBlends.ValidateBinding(first, 1);
        replacement.DisplayBlends.ValidateBinding(second, 1);
        Assert.Throws<ArgumentException>(() => accepted.DisplayBlends.ValidateBinding(second, 1));
        Assert.Equal(0, routeCalls);
    }

    /// <summary>Creates the first material with one policy and at most one independently unsupported property.</summary>
    /// <param name="alpha">The material alpha policy.</param>
    /// <param name="kind">"transmission factor", "transmission texture" or "view depth"; any other text adds none.</param>
    /// <returns>An immutable material sharing the label of the document's other blend material.</returns>
    private static SceneMaterial Material(SceneAlphaMode alpha, string kind)
    {
        return new SceneMaterial("same label", Vector4.One, alphaMode: alpha)
        {
            TransmissionFactor = kind == "transmission factor" ? .5f : 0,
            TransmissionTexture = kind == "transmission texture" ? new SceneTextureBinding(0, 0) : null,
            RenderState = kind == "view depth"
                ? new SceneRenderState(viewDepthOffset: new SceneViewDepthOffset(1, 0, 0))
                : null
        };
    }

    /// <summary>
    ///     Creates duplicate-named blend materials, an ordinary opaque draw and a no-material draw in two distinct
    ///     scenes.
    /// </summary>
    /// <param name="firstMaterial">An optional independently unsupported material for constructor admission.</param>
    /// <param name="defaultSceneIndex">The scene selected by world input factories.</param>
    /// <returns>An immutable four-primitive main scene and a one-primitive alternate scene.</returns>
    private static ModelDocument Document(SceneMaterial? firstMaterial = null, int defaultSceneIndex = 0)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("display-blends", "same source label",
            [new SceneDefinition("same scene label", [0]), new SceneDefinition("same scene label", [1])],
            [
                new SceneNode("main", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("alternate", Matrix4x4.Identity, meshIndex: 1)
            ],
            [
                new SceneMesh("main", [
                    new ScenePrimitive("blend", vertices, [0, 1, 2], 0),
                    new ScenePrimitive("opaque", vertices, [0, 1, 2], 1),
                    new ScenePrimitive("other blend", vertices, [0, 1, 2], 2),
                    new ScenePrimitive("no material", vertices, [0, 1, 2])
                ]),
                new SceneMesh("alternate", [new ScenePrimitive("same blend", vertices, [0, 1, 2], 0)])
            ],
            [
                firstMaterial ?? new SceneMaterial("same label", Vector4.One, alphaMode: SceneAlphaMode.Blend),
                new SceneMaterial("ordinary", Vector4.One),
                new SceneMaterial("same label", new Vector4(1, .5f, .25f, .5f), alphaMode: SceneAlphaMode.Blend)
            ],
            defaultSceneIndex: defaultSceneIndex);
    }

    /// <summary>Publishes actual rest-pose instances for the requested original scene.</summary>
    /// <param name="document">The exact source document.</param>
    /// <param name="sceneIndex">The selected original scene.</param>
    /// <returns>The evaluated pose, without a renderer or presentation rewrite.</returns>
    private static ScenePoseWorkspace Pose(ModelDocument document, int sceneIndex = 0)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(sceneIndex, token);
        evaluator.EvaluateRest(pose, token);
        return pose;
    }

    /// <summary>Constructs one fixed-camera request with independent policy conflicts for admission tests.</summary>
    /// <param name="digest">Expected display-blend declaration, or the ordinary undeclared path.</param>
    /// <param name="domain">The complete scene's color domain.</param>
    /// <param name="ignoreOutputAlpha">Whether capture explicitly requests opaque pixels.</param>
    /// <param name="backgroundAlpha">The clear alpha.</param>
    /// <param name="screenBackground">Whether to install an independently owned background source.</param>
    /// <param name="scheduleDigest">An optional competing application schedule.</param>
    /// <returns>A request that has not acquired a source or created a cache entry.</returns>
    private static NativeSceneCaptureRequest Request(string? digest,
        NativeSceneColorDomain domain = NativeSceneColorDomain.LinearLightSrgb,
        bool ignoreOutputAlpha = true, float backgroundAlpha = 1, bool screenBackground = false,
        string? scheduleDigest = null)
    {
        var appearance = new NativeSceneAppearance(
            new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), Vector3.Zero, Vector3.UnitY, 1, Vector3.One);
        if (screenBackground)
        {
            appearance = appearance.WithScreenBackground(new ScreenBackgroundTestSource());
        }

        return new NativeSceneCaptureRequest(96, 96, appearance)
        {
            DisplayBlendsDigest = digest,
            ColorDomain = domain,
            IgnoreOutputAlpha = ignoreOutputAlpha,
            BackgroundAlpha = backgroundAlpha,
            DrawScheduleDigest = scheduleDigest
        };
    }
}
