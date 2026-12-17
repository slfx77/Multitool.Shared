using System.Globalization;
using System.Numerics;
using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Checks native thumbnail recipe separation and exact immutable capture inputs without graphics or source
///     decoding.
/// </summary>
public sealed class NativeSceneThumbnailIdentityTests
{
    private const int MaximumLayers = (ThumbnailCacheKey.MaximumIdentityBytes - 640) / 12;

    /// <summary>An opted-in capture cannot read or store the scene's ordinary thumbnail.</summary>
    [Fact]
    public void CollisionOverlayUsesNoPersistentThumbnailKey()
    {
        var key = SourceKey("collision overlay");
        var appearance = Appearance();
        var token = TestContext.Current.CancellationToken;
        var ordinary = new NativeSceneCaptureRequest(96, 96, appearance);
        var disabled = new NativeSceneCaptureRequest(96, 96, appearance) { ShowCollisionOverlay = false };
        var enabled = new NativeSceneCaptureRequest(96, 96, appearance) { ShowCollisionOverlay = true };
        Assert.NotNull(NativeSceneThumbnailIdentity.Create(key, ordinary, token));
        Assert.Equal(NativeSceneThumbnailIdentity.Create(key, ordinary, token),
            NativeSceneThumbnailIdentity.Create(key, disabled, token));
        Assert.Null(NativeSceneThumbnailIdentity.Create(key, enabled, token));
    }

    /// <summary>Optional source framing is an exact-double policy identity while clearing it restores the legacy key.</summary>
    [Fact]
    public void PreferredAspectChangesOnlyOptedInIdentity()
    {
        var key = SourceKey("aspect recipe");
        var appearance = Appearance();
        var ordinary = Request(101, 60, appearance);
        var framed = Request(101, 60, appearance.WithPreferredAspectRatio(4d / 3));
        var adjacent = Request(101, 60,
            appearance.WithPreferredAspectRatio(Math.BitIncrement(4d / 3)));
        Assert.Equal(framed.AspectRatio, adjacent.AspectRatio);
        Assert.NotEqual(Create(key, ordinary), Create(key, framed));
        Assert.NotEqual(Create(key, framed), Create(key, adjacent));
        Assert.Equal(Create(key, ordinary), Create(key,
            Request(101, 60, framed.Appearance.WithPreferredAspectRatio(null))));
        var sameExtent = Request(101, 60, appearance.WithPreferredAspectRatio(101d / 60));
        Assert.Equal(ordinary.AspectRatio, sameExtent.AspectRatio);
        Assert.NotEqual(Create(key, ordinary), Create(key, sameExtent));
    }

    /// <summary>The optional framing payload consumes bounded identity space without truncating ordered layers.</summary>
    [Fact]
    public void PreferredAspectReservesItsOwnIdentityBytes()
    {
        var key = SourceKey("aspect layer budget");
        var layers = Enumerable.Repeat(new SceneAnimationLayer(0, 1, .5f), MaximumLayers).ToArray();
        Assert.NotNull(NativeSceneThumbnailIdentity.Create(key, Request(layers: layers),
            TestContext.Current.CancellationToken));
        Assert.Null(NativeSceneThumbnailIdentity.Create(key,
            Request(appearance: Appearance().WithPreferredAspectRatio(4d / 3), layers: layers),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Exact authored values distinguish cache recipes even when the legacy Float32 aliases coincide.</summary>
    [Fact]
    public void AuthoredLensDoublesAndProjectionPolicyInvalidateIdentity()
    {
        var key = SourceKey("authored-camera");
        var first = CameraLens.AuthoredPerspective(1, .1, 100, 2);
        var second = CameraLens.AuthoredPerspective(Math.BitIncrement(1d), .1, 100, 2);
        Assert.Equal(first.VerticalExtent, second.VerticalExtent);
        Assert.NotEqual(Create(key, Request(appearance: Appearance(lens: first))),
            Create(key, Request(appearance: Appearance(lens: second))));
        Assert.NotEqual(Create(key, Request(appearance: Appearance(lens: first))),
            Create(key, Request(appearance: Appearance(lens: CameraLens.Perspective(1, .1f, 100)))));
        Assert.NotEqual(Create(key, Request(appearance: Appearance(lens: first))),
            Create(key, Request(appearance: Appearance(lens: CameraLens.AuthoredPerspective(1, .1, null, 2)))));
    }

    /// <summary>
    ///     Equivalent independently constructed requests produce the same identity under different number-formatting
    ///     cultures.
    /// </summary>
    /// <param name="cultureName">The alternate current culture used during identity construction.</param>
    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("tr-TR")]
    [InlineData("ar-SA")]
    public void EquivalentRequestsAreStableAcrossCultures(string cultureName)
    {
        var key = SourceKey("source/occurrence/companions/recipe");
        var expected = Create(key, Request());
        var originalCulture = CultureInfo.CurrentCulture;
        var originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            var actual = Create(SourceKey("source/occurrence/companions/recipe"), Request());
            Assert.Equal(expected, actual);
            Assert.Equal(expected.Digest, actual.Digest);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    /// <summary>Each common pixel-producing capture setting invalidates the persisted native identity.</summary>
    /// <param name="changedField">The single request or appearance field changed from the baseline.</param>
    [Theory]
    [InlineData("width")]
    [InlineData("height")]
    [InlineData("camera position")]
    [InlineData("camera direction")]
    [InlineData("camera roll")]
    [InlineData("saved right basis")]
    [InlineData("projection")]
    [InlineData("extent")]
    [InlineData("near")]
    [InlineData("far")]
    [InlineData("background")]
    [InlineData("light direction")]
    [InlineData("light intensity")]
    [InlineData("ambient")]
    [InlineData("wireframe")]
    [InlineData("background alpha")]
    [InlineData("output alpha")]
    [InlineData("clip")]
    [InlineData("time")]
    [InlineData("time low bits")]
    [InlineData("loop")]
    [InlineData("frame callback")]
    [InlineData("bounds callback")]
    [InlineData("rest framing")]
    public void CaptureSettingsChangeIdentity(string changedField)
    {
        var original = Request();
        var changed = changedField switch
        {
            "width" => Request(97),
            "height" => Request(height: 129),
            "camera position" => Request(
                appearance: Appearance(new CameraPose(new Vector3(2, 2, 3), -Vector3.UnitZ, Vector3.UnitY))),
            "camera direction" => Request(
                appearance: Appearance(new CameraPose(new Vector3(1, 2, 3), -Vector3.UnitX, Vector3.UnitY))),
            "camera roll" => Request(
                appearance: Appearance(new CameraPose(new Vector3(1, 2, 3), -Vector3.UnitZ, Vector3.UnitX))),
            "saved right basis" => Request(appearance: Appearance(CameraPose.FromBasis(new Vector3(1, 2, 3),
                -Vector3.UnitZ, new Vector3(MathF.BitIncrement(1), 0, 0), Vector3.UnitY))),
            "projection" => Request(appearance: Appearance(lens: CameraLens.Orthographic(1.1f, 0.25f, 100))),
            "extent" => Request(appearance: Appearance(lens: CameraLens.Perspective(1.2f, 0.25f, 100))),
            "near" => Request(appearance: Appearance(lens: CameraLens.Perspective(1.1f, 0.5f, 100))),
            "far" => Request(appearance: Appearance(lens: CameraLens.Perspective(1.1f, 0.25f, 200))),
            "background" => Request(appearance: Appearance(background: new Vector3(0.2f, 0.3f, 0.4f))),
            "light direction" => Request(appearance: Appearance(lightDirection: Vector3.UnitX)),
            "light intensity" => Request(appearance: Appearance(lightIntensity: 0.875f)),
            "ambient" => Request(appearance: Appearance(ambient: new Vector3(0.4f, 0.2f, 0.3f))),
            "wireframe" => Request(appearance: Appearance(wireframe: true)),
            "background alpha" => Request(backgroundAlpha: 0.5f),
            "output alpha" => Request(ignoreOutputAlpha: true),
            "clip" => Request(clipIndex: 0),
            "time" => Request(time: 2.125),
            "time low bits" => Request(time: Math.BitIncrement(1.125)),
            "loop" => Request(loop: false),
            "frame callback" => Request(frameCamera: UnusedFrameCamera),
            "bounds callback" => Request(measureBounds: UnusedBounds),
            "rest framing" => Request(frameFromRest: true),
            _ => throw new ArgumentOutOfRangeException(nameof(changedField))
        };
        var key = SourceKey("same adapter identity");
        Assert.NotEqual(Create(key, original), Create(key, changed));
    }

    /// <summary>Explicit layers retain order, clip index, exact local time and weight, independently of the effect clock.</summary>
    /// <param name="changedField">The single layer field or ordering changed from the baseline.</param>
    [Theory]
    [InlineData("order")]
    [InlineData("clip")]
    [InlineData("time")]
    [InlineData("weight")]
    [InlineData("count")]
    public void OrderedLayerStateChangesIdentity(string changedField)
    {
        SceneAnimationLayer[] original = [new(0, 1.25f, 0.25f), new(1, 2.5f, 0.75f)];
        var changed = original.ToArray();
        switch (changedField)
        {
            case "order": Array.Reverse(changed); break;
            case "clip": changed[0] = changed[0] with { ClipIndex = 2 }; break;
            case "time": changed[0] = changed[0] with { TimeSeconds = MathF.BitIncrement(1.25f) }; break;
            case "weight": changed[0] = changed[0] with { Weight = MathF.BitIncrement(0.25f) }; break;
            case "count": changed = [original[0]]; break;
            default: throw new ArgumentOutOfRangeException(nameof(changedField));
        }

        var key = SourceKey("same source");
        Assert.NotEqual(Create(key, Request(layers: original)), Create(key, Request(layers: changed)));
    }

    /// <summary>Layer-mode identity and the request's copied layer values are retained without borrowing the caller's array.</summary>
    [Fact]
    public void LayerModesAndSnapshotOwnershipRemainDistinct()
    {
        var key = SourceKey("same source");
        Assert.NotEqual(Create(key, Request()), Create(key, Request(layers: [])));
        Assert.NotEqual(Create(key, Request(clipIndex: 0)),
            Create(key, Request(layers: [new SceneAnimationLayer(0, 1.125f)])));
        SceneAnimationLayer[] source = [new(0, 1, 0.25f), new(1, 2, 0.75f)];
        var request = Request(layers: source);
        var expected = Create(key, request);
        source[0] = new SceneAnimationLayer(9, 8, 0.5f);
        Assert.Equal(expected, Create(key, request));
    }

    /// <summary>
    ///     Adapter-owned source, occurrence, scene, companion and custom framing semantics remain part of the full
    ///     identity.
    /// </summary>
    [Fact]
    public void CallerIdentitySeparatesSourceAndCustomFramingSemantics()
    {
        var request = Request(frameCamera: UnusedFrameCamera, measureBounds: UnusedBounds);
        Assert.NotEqual(Create(SourceKey("source-a/scene-0/recipe-head"), request),
            Create(SourceKey("source-b/scene-0/recipe-head"), request));
        Assert.NotEqual(Create(SourceKey("source-a/scene-0/recipe-head"), request),
            Create(SourceKey("source-a/scene-1/recipe-body"), request));
        // Callbacks are never executed or identified by process-local delegate addresses.
        var equivalent = Request(frameCamera: static (_, _) => throw new NotSupportedException(),
            measureBounds: static (_, _) => throw new NotSupportedException());
        Assert.Equal(Create(SourceKey("same custom framing recipe"), request),
            Create(SourceKey("same custom framing recipe"), equivalent));
    }

    /// <summary>Allocation limits do not alter successful declared captures, which never select optional display mips.</summary>
    [Fact]
    public void BudgetOnlyChangesRetainIdentity()
    {
        var key = SourceKey("same source");
        Assert.Equal(Create(key, Request()), Create(key, Request(changeBudgets: true)));
    }

    /// <summary>Declared, trilinear and explicit anisotropic display policies identify different successful pixels.</summary>
    [Fact]
    public void DisplayFilteringPolicyChangesIdentityWithoutObjectIdentity()
    {
        var source = SourceKey("same display input");
        var policies = new[]
        {
            NativeSceneDisplayFiltering.Declared,
            NativeSceneDisplayFiltering.FilteredDistance(1),
            NativeSceneDisplayFiltering.FilteredDistance(2),
            NativeSceneDisplayFiltering.FilteredDistance(16)
        };
        Assert.Equal(policies.Length, policies.Select(policy => Create(source, Request(filtering: policy)))
            .Distinct().Count());
        Assert.Equal(Create(source, Request(filtering: NativeSceneDisplayFiltering.Recommended)),
            Create(source, Request(filtering: NativeSceneDisplayFiltering.FilteredDistance(1))));
    }

    /// <summary>Only filtered recipes include the two budgets that can leave successful optional mip levels unprepared.</summary>
    /// <param name="maximum">Trilinear or anisotropic display filtering.</param>
    /// <param name="pixelBudget">Whether only retained CPU pixels, rather than aligned GPU textures, differ.</param>
    [Theory]
    [InlineData(1, true)]
    [InlineData(1, false)]
    [InlineData(16, true)]
    [InlineData(16, false)]
    public void FilteredMipBudgetChangesIdentity(int maximum, bool pixelBudget)
    {
        var filtering = NativeSceneDisplayFiltering.FilteredDistance(maximum);
        var source = SourceKey("same filtered source");
        var changed = pixelBudget
            ? Request(filtering: filtering, pixelBytes: 256L * 1024 * 1024 - 1)
            : Request(filtering: filtering, textureBytes: 512UL * 1024 * 1024 - 1);
        Assert.NotEqual(Create(source, Request(filtering: filtering)), Create(source, changed));
    }

    /// <summary>Remaining CPU, geometry, target and readback limits only admit or refuse filtered captures.</summary>
    /// <param name="maximum">Trilinear or anisotropic display filtering.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(16)]
    public void FilteredAdmissionOnlyBudgetsRetainIdentity(int maximum)
    {
        var filtering = NativeSceneDisplayFiltering.FilteredDistance(maximum);
        var source = SourceKey("same filtered source");
        Assert.Equal(Create(source, Request(filtering: filtering)),
            Create(source, Request(filtering: filtering, changeBudgets: true,
                pixelBytes: 256L * 1024 * 1024, textureBytes: 512UL * 1024 * 1024)));
    }

    /// <summary>The exact normal conditioning policy can change successful lighting even without display mip filtering.</summary>
    [Fact]
    public void NormalConditioningThresholdChangesIdentity()
    {
        var source = SourceKey("same conditioned source");
        const double threshold = SceneNormalEvaluator.DefaultMinimumReciprocalCondition;
        Assert.Equal(Create(source, Request()), Create(source, Request(minimumReciprocalCondition: threshold)));
        Assert.NotEqual(Create(source, Request()),
            Create(source, Request(minimumReciprocalCondition: Math.BitIncrement(threshold))));
    }

    /// <summary>The largest admitted ordered layer list persists; adding a layer disables persistence without truncation.</summary>
    [Fact]
    public void OversizedLayerIdentityReturnsNoCacheKey()
    {
        var key = SourceKey("same source");
        var admitted = Enumerable.Repeat(new SceneAnimationLayer(0, 1, 0.5f), MaximumLayers).ToArray();
        var oversized = new SceneAnimationLayer[MaximumLayers + 1];
        admitted.CopyTo(oversized, 0);
        oversized[^1] = new SceneAnimationLayer(1, 2, 0.25f);
        Assert.NotNull(NativeSceneThumbnailIdentity.Create(key, Request(layers: admitted),
            TestContext.Current.CancellationToken));
        Assert.Null(NativeSceneThumbnailIdentity.Create(key, Request(layers: oversized),
            TestContext.Current.CancellationToken));
        oversized[^1] = new SceneAnimationLayer(2, 3, 0.75f);
        Assert.Null(NativeSceneThumbnailIdentity.Create(key, Request(layers: oversized),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation takes precedence over both normal identity work and the oversized-list persistence bypass.</summary>
    /// <param name="oversized">Whether the request cannot fit the bounded identity representation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CanceledIdentityPreparationThrows(bool oversized)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var request = oversized ? Request(layers: new SceneAnimationLayer[MaximumLayers + 1]) : Request();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            NativeSceneThumbnailIdentity.Create(SourceKey("source"), request, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
    }

    /// <summary>Actual persisted v1 and frozen v8 entries remain readable by their old keys and miss the revised recipe.</summary>
    /// <param name="revision">The historical key revision stored before current capture preparation.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public void LegacyNativeEntryDoesNotAliasRevisedCaptureIdentity(int revision)
    {
        var ownedRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "multitool-native-thumbnail-identity-tests"));
        var root = Path.Combine(ownedRoot, Guid.NewGuid().ToString("N"));
        if (!Path.GetFullPath(root).StartsWith(ownedRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The thumbnail cache fixture escaped its owned temporary root.");
        }

        try
        {
            var request = revision == 8 ? FrozenV8Request() : Request(1, 1);
            var source = SourceKey(revision == 8 ? "native-v8-frozen" : "source/occurrence/recipe");
            var oldKey = LegacyKey(source, request, revision);
            var current = Create(source, request);
            Assert.NotEqual(oldKey, current);
            Assert.NotEqual(source, current);
            var token = TestContext.Current.CancellationToken;
            var cache = new ThumbnailDiskCache(root, 1024 * 1024, 32, token);
            var image = new DecodedImage(1, 1, new byte[] { 10, 20, 30, 255 });
            Assert.True(cache.TryStore(oldKey, image, token));
            Assert.NotNull(cache.TryRead(oldKey, token));
            Assert.Null(cache.TryRead(current, token));
            Assert.True(cache.TryStore(current, image, token));
            var reopened = new ThumbnailDiskCache(root, 1024 * 1024, 32, token);
            Assert.Equal(image.Pixels.ToArray(), reopened.TryRead(current, token)!.Pixels.ToArray());
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    /// <summary>Builds a baseline immutable capture request with independently selectable common pixel inputs.</summary>
    /// <param name="width">Output width.</param>
    /// <param name="height">Output height.</param>
    /// <param name="appearance">Optional replacement camera and lighting.</param>
    /// <param name="backgroundAlpha">Straight output clear alpha.</param>
    /// <param name="ignoreOutputAlpha">Whether to force opaque displayed output.</param>
    /// <param name="clipIndex">Optional original single clip.</param>
    /// <param name="time">Independent effect time.</param>
    /// <param name="loop">Whether single clip time wraps.</param>
    /// <param name="layers">Optional ordered explicit layers.</param>
    /// <param name="frameCamera">Optional adapter-owned camera callback.</param>
    /// <param name="measureBounds">Optional adapter-owned bounds callback.</param>
    /// <param name="frameFromRest">Whether framing uses authored rest geometry.</param>
    /// <param name="changeBudgets">Whether allocation limits differ, independently of the two optional overrides.</param>
    /// <param name="filtering">Optional display filtering; null retains declared sampling.</param>
    /// <param name="pixelBytes">Optional retained-pixel limit, which can select filtered display mip levels.</param>
    /// <param name="textureBytes">Optional texture limit, which can select filtered display mip levels.</param>
    /// <param name="minimumReciprocalCondition">Exact normal conditioning policy, which can change successful lighting.</param>
    /// <returns>The validated request whose callbacks must not run during hashing.</returns>
    private static NativeSceneCaptureRequest Request(int width = 96, int height = 128,
        NativeSceneAppearance? appearance = null,
        float backgroundAlpha = 0.25f, bool ignoreOutputAlpha = false, int? clipIndex = null, double time = 1.125,
        bool loop = true, IReadOnlyList<SceneAnimationLayer>? layers = null,
        Func<Bounds3?, float, CameraFrame>? frameCamera = null,
        Func<ScenePoseWorkspace, CancellationToken, Bounds3?>? measureBounds = null,
        bool frameFromRest = false, bool changeBudgets = false,
        NativeSceneDisplayFiltering? filtering = null, long? pixelBytes = null, ulong? textureBytes = null,
        double minimumReciprocalCondition = SceneNormalEvaluator.DefaultMinimumReciprocalCondition)
    {
        return new NativeSceneCaptureRequest(width, height, appearance ?? Appearance())
        {
            BackgroundAlpha = backgroundAlpha, IgnoreOutputAlpha = ignoreOutputAlpha, ClipIndex = clipIndex,
            TimeSeconds = time, LoopClip = loop, AnimationLayers = layers, FrameCamera = frameCamera,
            MeasureBounds = measureBounds, FrameFromRestPose = frameFromRest,
            Preparation = new NativeScenePreparationOptions(
                changeBudgets ? 12345 : 256L * 1024 * 1024,
                changeBudgets ? 678 : 16 * 1024 * 1024,
                pixelBytes ?? (changeBudgets ? 90123 : 256L * 1024 * 1024), minimumReciprocalCondition)
            {
                DisplayFiltering = filtering ?? NativeSceneDisplayFiltering.Declared
            },
            Limits = new NativeSceneLimits(changeBudgets ? 1 : 256UL * 1024 * 1024,
                textureBytes ?? (changeBudgets ? 2 : 512UL * 1024 * 1024),
                changeBudgets ? 3 : 256UL * 1024 * 1024, changeBudgets ? 4 : 8UL * 1024 * 1024,
                changeBudgets ? 5 : 512L * 1024 * 1024, changeBudgets ? 6 : 256UL * 1024 * 1024,
                changeBudgets ? 7 : 320UL * 1024 * 1024),
            MaximumTargetBytes = changeBudgets ? 12345 : 256L * 1024 * 1024,
            MaximumReadbackBytes = changeBudgets ? 67890 : 512L * 1024 * 1024
        };
    }

    /// <summary>Builds a finite baseline camera and nontrivial lighting without introducing source-owned interpretation.</summary>
    /// <param name="camera">Optional pose.</param>
    /// <param name="lens">Optional lens.</param>
    /// <param name="background">Optional background RGB.</param>
    /// <param name="lightDirection">Optional light direction.</param>
    /// <param name="lightIntensity">Directional intensity.</param>
    /// <param name="ambient">Optional ambient RGB.</param>
    /// <param name="wireframe">Whether to draw triangle edges.</param>
    /// <returns>The immutable native appearance.</returns>
    private static NativeSceneAppearance Appearance(CameraPose? camera = null, CameraLens? lens = null,
        Vector3? background = null, Vector3? lightDirection = null, float lightIntensity = 0.75f,
        Vector3? ambient = null, bool wireframe = false)
    {
        return new NativeSceneAppearance(
            camera ?? new CameraPose(new Vector3(1, 2, 3), -Vector3.UnitZ, Vector3.UnitY),
            lens ?? CameraLens.Perspective(1.1f, 0.25f, 100), background ?? new Vector3(0.1f, 0.2f, 0.3f),
            lightDirection ?? Vector3.UnitZ, lightIntensity, ambient ?? new Vector3(0.1f, 0.2f, 0.3f), wireframe);
    }

    /// <summary>Provides a framing callback that proves identity generation never invokes application work.</summary>
    /// <param name="bounds">Unused borrowed framing bounds.</param>
    /// <param name="aspect">Unused output aspect.</param>
    /// <returns>No frame; executing this callback is a test failure.</returns>
    private static CameraFrame UnusedFrameCamera(Bounds3? bounds, float aspect)
    {
        throw new InvalidOperationException("Identity must not execute framing.");
    }

    /// <summary>Provides a bounds callback that proves identity generation never accesses source pose memory.</summary>
    /// <param name="pose">Unused borrowed pose.</param>
    /// <param name="token">Unused callback lifetime.</param>
    /// <returns>No bounds; executing this callback is a test failure.</returns>
    private static Bounds3? UnusedBounds(ScenePoseWorkspace pose, CancellationToken token)
    {
        throw new InvalidOperationException("Identity must not measure bounds.");
    }

    /// <summary>Hashes an adapter-owned canonical source and recipe marker.</summary>
    /// <param name="identity">Exact test adapter input.</param>
    /// <returns>The immutable caller key.</returns>
    private static ThumbnailCacheKey SourceKey(string identity)
    {
        return new ThumbnailCacheKey(Encoding.UTF8.GetBytes(identity));
    }

    /// <summary>Requires an admitted native identity for one bounded ordinary request.</summary>
    /// <param name="key">The caller source/recipe identity.</param>
    /// <param name="request">The immutable capture state.</param>
    /// <returns>The nonnull completed key.</returns>
    private static ThumbnailCacheKey Create(ThumbnailCacheKey key, NativeSceneCaptureRequest request)
    {
        return Assert.IsType<ThumbnailCacheKey>(
            NativeSceneThumbnailIdentity.Create(key, request, TestContext.Current.CancellationToken));
    }

    /// <summary>Defines the simple exact camera and lighting whose historical v8 byte vector is frozen below.</summary>
    /// <returns>A capture with positive-zero basis components and no authored projection or animation layers.</returns>
    private static NativeSceneCaptureRequest FrozenV8Request()
    {
        var camera = CameraPose.FromBasis(Vector3.Zero, new Vector3(0, 0, -1), Vector3.UnitX, Vector3.UnitY);
        var appearance = new NativeSceneAppearance(camera, CameraLens.Orthographic(2, .25f, 10),
            Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);
        return new NativeSceneCaptureRequest(1, 1, appearance);
    }

    /// <summary>Preserves historical key bytes so actual persisted entries exercise the renderer revision boundary.</summary>
    /// <param name="key">The caller digest.</param>
    /// <param name="request">The old width/height inputs.</param>
    /// <param name="revision">Version one framing or the independently encoded frozen version eight vector.</param>
    /// <returns>The previous producer key.</returns>
    private static ThumbnailCacheKey LegacyKey(ThumbnailCacheKey key, NativeSceneCaptureRequest request, int revision)
    {
        if (revision == 8)
        {
            // Frozen from v8 at bf94049b: BinaryWriter strings, exact float basis/lens/lighting, then capture scalars.
            // This constant is independent of the current encoder and deliberately contains none of its new fields.
            var frozen = Convert.FromHexString(
                "207368617265642D6E61746976652D7363656E652D7468756D626E61696C2D7638403164623734643433626264643630" +
                "666232373538326461646339393136663538386563633464633966306261303930393936313066646262626364623937" +
                "343201000000010000000000000000000000000000000000000000000000000080BF0000803F00000000000000000000" +
                "00000000803F0000000000000000400000803E0000204100000000000000000000000000000000000000000000803F00" +
                "00803F000000000000000000000000000000803F00FFFFFFFF000000000000000001000000FFFFFFFF");
            var result = new ThumbnailCacheKey(frozen);
            Assert.Equal("a23225bccf064ce89caef078fd8f7fd0416c6ceac5da2cf0d11b5de6df0aee31", result.Digest);
            return result;
        }

        using var identity = new MemoryStream();
        using (var writer = new BinaryWriter(identity, Encoding.UTF8, true))
        {
            writer.Write("shared-native-scene-thumbnail-v1");
            writer.Write(key.Digest);
            writer.Write(request.Width);
            writer.Write(request.Height);
        }

        return new ThumbnailCacheKey(identity.ToArray());
    }
}
