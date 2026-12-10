using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins capture request validation and the clip-local time policy.</summary>
public sealed class NativeSceneCaptureRequestTests
{
    /// <summary>Only opted-in requests use the source lines, and opting in requires the source to supply them.</summary>
    [Fact]
    public void CollisionOverlayRequiresOptInAndSourceLines()
    {
        var overlay = new NativeSceneCollisionOverlay([Vector3.Zero, Vector3.UnitX], Vector3.UnitY);
        var ordinary = new NativeSceneCaptureRequest(96, 96, Appearance());
        var enabled = new NativeSceneCaptureRequest(96, 96, Appearance()) { ShowCollisionOverlay = true };
        Assert.False(ordinary.ShowCollisionOverlay);
        Assert.Null(ordinary.ResolveCollisionOverlay(null));
        Assert.Null(ordinary.ResolveCollisionOverlay(overlay));
        Assert.Same(overlay, enabled.ResolveCollisionOverlay(overlay));
        var missing = Assert.Throws<ArgumentException>(() => enabled.ResolveCollisionOverlay(null));
        Assert.Contains("source supplied no collision lines", missing.Message, StringComparison.Ordinal);
    }

    /// <summary>Source framing uses actual fitted pixel dimensions without changing full output dimensions or the lens.</summary>
    /// <param name="aspect">The requested source ratio.</param>
    /// <param name="contentWidth">The literal fitted content width.</param>
    /// <param name="contentHeight">The literal fitted content height.</param>
    [Theory]
    [InlineData(4d / 3, 80, 60)]
    [InlineData(2d, 101, 50)]
    public void PreferredAspectKeepsFullOutputAndUsesFittedContent(double aspect, int contentWidth, int contentHeight)
    {
        var appearance = Appearance().WithPreferredAspectRatio(aspect);
        var request = new NativeSceneCaptureRequest(101, 60, appearance);
        Assert.Equal(101, request.Width);
        Assert.Equal(60, request.Height);
        Assert.Equal(contentWidth / (float)contentHeight, request.AspectRatio);
        var frame = appearance.CreateFrame((uint)request.Width, (uint)request.Height);
        Assert.Equal(new CameraFrame(appearance.Camera, appearance.Lens, request.AspectRatio).ViewProjection,
            frame.ViewProjection);
        Assert.Same(appearance.Lens, frame.Lens);
    }

    /// <summary>Portable saved framing reaches native appearance while keeping authored lens and explicit rest selection.</summary>
    [Fact]
    public void PortablePreferredAspectReachesNativeCapture()
    {
        var appearance = Appearance();
        var lens = CameraLens.AuthoredPerspective(1.123456789, .125, null, 1.7);
        var state = new SceneCaptureState(0, 101, 60, appearance.Camera, lens, appearance.Background,
            appearance.LightDirection, appearance.Ambient, appearance.LightIntensity, false, null, 0, 17,
            [], 2);
        var request = NativeSceneCaptureRequest.FromState(state);
        Assert.Equal(2d, request.Appearance.PreferredAspectRatio);
        Assert.Equal(101f / 50, request.AspectRatio);
        Assert.Same(lens, request.Appearance.Lens);
        Assert.NotNull(request.AnimationLayers);
        Assert.Empty(request.AnimationLayers);
        Assert.Equal(17d, request.TimeSeconds);
        Assert.Equal(new CameraFrame(state.Camera, state.Lens, 101f / 50).ViewProjection,
            request.Appearance.CreateFrame((uint)request.Width, (uint)request.Height).ViewProjection);
    }

    /// <summary>Creates a finite perspective appearance looking toward the origin for capture-request validation.</summary>
    private static NativeSceneAppearance Appearance()
    {
        return new NativeSceneAppearance(
            new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, 0.1f, 100), new Vector3(0.1f), Vector3.UnitY, 1, Vector3.One);
    }

    /// <summary>
    ///     Saved view state preserves exact parameter inputs while keeping clip time separate from the absolute effect
    ///     clock.
    /// </summary>
    [Fact]
    public void PortableStateKeepsOriginalCameraLightingAndIndependentTimes()
    {
        var appearance = new NativeSceneAppearance(
            new CameraPose(new Vector3(3.123f, -7.234f, 5.987f), new Vector3(.31234f, -.73456f, .91357f),
                new Vector3(.7123f, .6123f, -.1123f)),
            CameraLens.Orthographic(17.125f, .03125f, 5432.1f), new Vector3(.1f, .2f, .3f),
            new Vector3(.123f, .456f, .789f), .75f, new Vector3(.1f, .15f, .2f), true);
        var captured = new SceneCaptureState(2, 800, 600, appearance.Camera, appearance.Lens, appearance.Background,
            appearance.LightDirection, appearance.Ambient, appearance.LightIntensity, true, 3, .125f, 1234.56789);
        var state = SceneCaptureStateJson.FromJson(SceneCaptureStateJson.ToJson(captured));
        var request = NativeSceneCaptureRequest.FromState(state);
        Assert.Equal(800, request.Width);
        Assert.Equal(600, request.Height);
        Assert.Same(state.Camera, request.Appearance.Camera);
        Assert.Same(state.Lens, request.Appearance.Lens);
        Assert.Equal(appearance.LightDirection, request.Appearance.LightDirection);
        Assert.True(request.Appearance.Wireframe);
        Assert.Equal(new SceneAnimationLayer(3, .125f), Assert.Single(request.AnimationLayers!));
        Assert.Equal(1234.56789, request.TimeSeconds);
        Assert.False(request.LoopClip);
        Assert.True(request.IgnoreOutputAlpha);
        Assert.Null(request.ClipIndex);
        Assert.Null(request.FrameCamera);
        Assert.Null(request.MeasureBounds);
        var original = appearance.CreateParameters(appearance.CreateFrame(request.AspectRatio));
        var recreated = request.Appearance.CreateParameters(request.Appearance.CreateFrame(request.AspectRatio));
        Assert.Equal(original.ViewProjection, recreated.ViewProjection);
        Assert.Equal(original.LightDirectionAndIntensity, recreated.LightDirectionAndIntensity);
        Assert.Equal(original.Ambient, recreated.Ambient);
        Assert.Equal(original.Background, recreated.Background);
    }

    /// <summary>Authored rest still samples the independent scene clock through an explicit empty layer list.</summary>
    [Fact]
    public void PortableRestStateKeepsEffectClockWithoutInventingAClip()
    {
        var appearance = Appearance();
        var state = new SceneCaptureState(0, 320, 200, appearance.Camera, appearance.Lens, appearance.Background,
            appearance.LightDirection, appearance.Ambient, appearance.LightIntensity, false, null, 0, 17.25);
        var request = NativeSceneCaptureRequest.FromState(state);
        Assert.NotNull(request.AnimationLayers);
        Assert.Empty(request.AnimationLayers);
        Assert.Null(request.ClipIndex);
        Assert.Equal(17.25, request.TimeSeconds);
        Assert.Equal(1, request.BackgroundAlpha);
        Assert.True(request.IgnoreOutputAlpha);
        Assert.False(request.FrameFromRestPose);
        Assert.Throws<ArgumentNullException>(() => NativeSceneCaptureRequest.FromState(null!));
    }

    /// <summary>Portable layered captures preserve exact independent local times and weights instead of reverting to rest.</summary>
    [Fact]
    public void PortableLayeredStateKeepsEverySampleAndIndependentEffectClock()
    {
        var appearance = Appearance();
        SceneAnimationLayer[] layers = [new(3, .25f, .5f), new(3, 1.75f, .25f), new(1, 9, 0)];
        var expected = layers.ToArray();
        var captured = new SceneCaptureState(0, 320, 200, appearance.Camera, appearance.Lens, appearance.Background,
            appearance.LightDirection, appearance.Ambient, appearance.LightIntensity, false, null, 0, 17.25,
            layers);
        var state = SceneCaptureStateJson.FromJson(SceneCaptureStateJson.ToJson(captured));
        var request = NativeSceneCaptureRequest.FromState(state);
        Array.Fill(layers, new SceneAnimationLayer(99, 99));
        Assert.Equal(expected, request.AnimationLayers);
        Assert.NotSame(state.AnimationLayers, request.AnimationLayers);
        Assert.Null(request.ClipIndex);
        Assert.Equal(17.25, request.TimeSeconds);
        Assert.False(request.LoopClip);
        Assert.True(request.IgnoreOutputAlpha);
        Assert.Same(state.Camera, request.Appearance.Camera);
    }

    /// <summary>Defaults select opaque rest capture and provide target and depth capacity for AWE's largest fixture size.</summary>
    [Fact]
    public void DefaultsAreOpaqueRestPoseWithBoundedBudgets()
    {
        var request = new NativeSceneCaptureRequest(1280, 800, Appearance());

        Assert.Equal(1, request.BackgroundAlpha);
        Assert.False(request.IgnoreOutputAlpha);
        Assert.Null(request.ClipIndex);
        Assert.Equal(0, request.TimeSeconds);
        Assert.True(request.LoopClip);
        Assert.Null(request.FrameCamera);
        Assert.Equal(1.6f, request.AspectRatio);
        // AWE's largest capture is 33,554,432 pixels; its D32 depth buffer must fit the default.
        Assert.True(request.Limits.DepthBytes >= 33_554_432UL * 4);
        Assert.True(request.MaximumTargetBytes >= 33_554_432L * 4);
    }

    /// <summary>Invalid texture dimensions are rejected at request construction.</summary>
    /// <param name="width">Requested physical pixel width.</param>
    /// <param name="height">Requested physical pixel height.</param>
    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    [InlineData(NativeSceneCaptureRequest.MaximumDimension + 1, 10)]
    public void DimensionsOutsideTheTextureLimitAreRejected(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(width, height, Appearance()));
    }

    /// <summary>Capture construction rejects a missing camera and lighting appearance.</summary>
    [Fact]
    public void AppearanceIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new NativeSceneCaptureRequest(10, 10, null!));
    }

    /// <summary>An out-of-range or NaN background alpha is rejected.</summary>
    /// <param name="alpha">The invalid clear alpha.</param>
    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    public void BackgroundAlphaOutsideTheUnitIntervalIsRejected(float alpha)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NativeSceneCaptureRequest(10, 10, Appearance()) { BackgroundAlpha = alpha });
    }

    /// <summary>Negative, nonfinite or Float32-overflowing capture times are rejected.</summary>
    /// <param name="seconds">The invalid requested time in seconds.</param>
    [Theory]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e39)]
    public void TimeMustBeFiniteNonnegativeFloat32(double seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NativeSceneCaptureRequest(10, 10, Appearance()) { TimeSeconds = seconds });
    }

    /// <summary>Invalid clip selection, absent limit owners and nonpositive target or readback budgets are rejected.</summary>
    [Fact]
    public void NegativeClipAndMissingBudgetsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(10, 10, Appearance())
            { ClipIndex = -1 });
        Assert.Throws<ArgumentNullException>(() => new NativeSceneCaptureRequest(10, 10, Appearance())
            { Limits = null! });
        Assert.Throws<ArgumentNullException>(() => new NativeSceneCaptureRequest(10, 10, Appearance())
            { Preparation = null! });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(10, 10, Appearance())
            { MaximumTargetBytes = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(10, 10, Appearance())
            { MaximumReadbackBytes = -1 });
    }

    /// <summary>Clip time wraps only when looping is enabled and a positive authored duration is available.</summary>
    [Fact]
    public void LoopingClipsWrapAtTheirAuthoredDurationWhileOthersKeepAbsoluteTime()
    {
        var looping = new NativeSceneCaptureRequest(10, 10, Appearance()) { ClipIndex = 0, TimeSeconds = 2.5 };
        Assert.Equal(0.5f, looping.ClipSeconds(2f), 5);
        // No positive authored duration: nothing to wrap against.
        Assert.Equal(2.5f, looping.ClipSeconds(null));
        Assert.Equal(2.5f, looping.ClipSeconds(0f));

        var absolute = new NativeSceneCaptureRequest(10, 10, looping.Appearance)
            { ClipIndex = 0, TimeSeconds = 2.5, LoopClip = false };
        Assert.Equal(2.5f, absolute.ClipSeconds(2f));
    }

    /// <summary>Queued captures own their requested layer times and reject conflicting selection styles.</summary>
    [Fact]
    public void LayerSelectionIsCopiedAndExclusiveWithSingleClip()
    {
        var layers = new[] { new SceneAnimationLayer(0, 0.5f), new SceneAnimationLayer(1, 1.5f, 0.25f) };
        var request = new NativeSceneCaptureRequest(10, 10, Appearance()) { AnimationLayers = layers };
        layers[0] = new SceneAnimationLayer(3, 7);
        Assert.Equal(new SceneAnimationLayer(0, 0.5f), request.AnimationLayers![0]);
        Assert.Equal(new SceneAnimationLayer(1, 1.5f, 0.25f), request.AnimationLayers[1]);
        Assert.Throws<ArgumentException>(() => new NativeSceneCaptureRequest(10, 10, Appearance())
            { ClipIndex = 0, AnimationLayers = layers });
        Assert.Throws<ArgumentException>(() => new NativeSceneCaptureRequest(10, 10, Appearance())
            { AnimationLayers = layers, ClipIndex = 0 });
    }

    /// <summary>
    ///     A capture names its screen background frame explicitly or takes the source's first frame (null); a negative
    ///     frame is refused, and the whole 64-bit range above zero is admitted.
    /// </summary>
    [Fact]
    public void BackgroundFrameIsExplicitOrTheSourcesFirstFrame()
    {
        Assert.Null(new NativeSceneCaptureRequest(10, 10, Appearance()).BackgroundFrame);
        Assert.Equal(0L, new NativeSceneCaptureRequest(10, 10, Appearance()) { BackgroundFrame = 0 }.BackgroundFrame);
        Assert.Equal(long.MaxValue,
            new NativeSceneCaptureRequest(10, 10, Appearance()) { BackgroundFrame = long.MaxValue }.BackgroundFrame);
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(10, 10, Appearance())
            { BackgroundFrame = -1 });
    }

    /// <summary>A screen background draws every pixel opaque, so a capture with one refuses a translucent clear.</summary>
    /// <remarks>Controls: the source with an opaque clear, and the same translucent clear without a source, are accepted.</remarks>
    [Fact]
    public void TranslucentCaptureWithAScreenBackgroundIsRefused()
    {
        var named = Appearance().WithScreenBackground(new ScreenBackgroundTestSource());
        Assert.Throws<ArgumentException>(() => new NativeSceneCaptureRequest(10, 10, named) { BackgroundAlpha = 0.5f });
        Assert.Throws<ArgumentException>(() => new NativeSceneCaptureRequest(10, 10, named) { BackgroundAlpha = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(10, 10, named)
            { BackgroundAlpha = float.NaN });
        Assert.Equal(1, new NativeSceneCaptureRequest(10, 10, named) { BackgroundAlpha = 1 }.BackgroundAlpha);
        Assert.Equal(0.5f,
            new NativeSceneCaptureRequest(10, 10, Appearance()) { BackgroundAlpha = 0.5f }.BackgroundAlpha);
    }

    /// <summary>A request reproduced from portable state has no screen background and no explicit frame.</summary>
    [Fact]
    public void PortableStateCarriesNoScreenBackground()
    {
        var appearance = Appearance();
        var state = new SceneCaptureState(0, 320, 200, appearance.Camera, appearance.Lens, appearance.Background,
            appearance.LightDirection, appearance.Ambient, appearance.LightIntensity, false, null, 0, 0);
        var request = NativeSceneCaptureRequest.FromState(state);
        Assert.Null(request.Appearance.ScreenBackground);
        Assert.Null(request.BackgroundFrame);
    }
}
