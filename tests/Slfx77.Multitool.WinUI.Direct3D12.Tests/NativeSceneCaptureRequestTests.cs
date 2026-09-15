using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins capture request validation and the clip-local time policy.</summary>
public sealed class NativeSceneCaptureRequestTests
{
    private static NativeSceneAppearance Appearance() => new(
        new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
        CameraLens.Perspective(1, 0.1f, 100), new Vector3(0.1f), Vector3.UnitY, 1, Vector3.One);

    [Fact]
    public void DefaultsAreOpaqueRestPoseWithBoundedBudgets()
    {
        var request = new NativeSceneCaptureRequest(1280, 800, Appearance());

        Assert.Equal(1, request.BackgroundAlpha);
        Assert.Null(request.ClipIndex);
        Assert.Equal(0, request.TimeSeconds);
        Assert.True(request.LoopClip);
        Assert.Null(request.FrameCamera);
        Assert.Equal(1.6f, request.AspectRatio);
        // AWE's largest capture is 33,554,432 pixels; its D32 depth buffer must fit the default.
        Assert.True(request.Limits.DepthBytes >= 33_554_432UL * 4);
        Assert.True(request.MaximumTargetBytes >= 33_554_432L * 4);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    [InlineData(NativeSceneCaptureRequest.MaximumDimension + 1, 10)]
    public void DimensionsOutsideTheTextureLimitAreRejected(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(width, height, Appearance()));
    }

    [Fact]
    public void AppearanceIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new NativeSceneCaptureRequest(10, 10, null!));
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    public void BackgroundAlphaOutsideTheUnitIntervalIsRejected(float alpha)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NativeSceneCaptureRequest(10, 10, Appearance()) { BackgroundAlpha = alpha });
    }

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

    [Fact]
    public void NegativeClipAndMissingBudgetsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(10, 10, Appearance()) { ClipIndex = -1 });
        Assert.Throws<ArgumentNullException>(() => new NativeSceneCaptureRequest(10, 10, Appearance()) { Limits = null! });
        Assert.Throws<ArgumentNullException>(() => new NativeSceneCaptureRequest(10, 10, Appearance()) { Preparation = null! });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(10, 10, Appearance()) { MaximumTargetBytes = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneCaptureRequest(10, 10, Appearance()) { MaximumReadbackBytes = -1 });
    }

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
}
