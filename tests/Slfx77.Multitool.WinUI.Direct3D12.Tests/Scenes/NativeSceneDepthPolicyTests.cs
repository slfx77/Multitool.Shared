// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Worlds;
using Vortice.DXGI;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Checks exact depth admission and cache separation without acquiring a graphics device.</summary>
public sealed class NativeSceneDepthPolicyTests
{
    /// <summary>Undefined formats cannot enter sampling, a world factory or a persistent capture identity.</summary>
    /// <param name="value">An undefined caller declaration.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public async Task UndefinedDepthRejectsBeforeFactoriesOrSampling(int value)
    {
        var depth = (NativeSceneDepthFormat)value;
        var document = Document();
        var called = false;
        var options = new NativeWorldScenePresenterOptions
        {
            DepthFormat = depth,
            DrawScheduleFactory = _ =>
            {
                called = true;
                throw new InvalidOperationException("Must not run.");
            }
        };
        Assert.Throws<ArgumentOutOfRangeException>(() => options.CreateInput(document));
        Assert.False(called);
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneThumbnailIdentity.Create(
            new ThumbnailCacheKey([1]), Request(depth), TestContext.Current.CancellationToken));
        await using var input = new NativeSceneInput(document, 0) { DepthFormat = depth };
        Assert.Throws<ArgumentOutOfRangeException>(() => input.CreateSampleEvaluator(
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, TestContext.Current.CancellationToken));
    }

    /// <summary>World composition retains its exact source and depth declaration without a shader override.</summary>
    /// <param name="depth">Requested immutable target representation.</param>
    /// <param name="expected">Required typed view and pipeline format.</param>
    [Theory]
    [InlineData(NativeSceneDepthFormat.D32Float, Format.D32_Float)]
    [InlineData(NativeSceneDepthFormat.D24UnormS8, Format.D24_UNorm_S8_UInt)]
    public async Task WorldInputRetainsExactDepth(NativeSceneDepthFormat depth, Format expected)
    {
        var document = Document();
        await using var input = new NativeWorldScenePresenterOptions { DepthFormat = depth }.CreateInput(document);
        Assert.Same(document, input.Document);
        Assert.True(input.UsesSourceCoordinates);
        Assert.Null(input.DrawRouteFactory);
        Assert.Equal(depth, input.DepthFormat);
        Assert.Equal(expected, NativeSceneDepthPolicy.TargetFormat(input.DepthFormat));
        Assert.Equal(NativeSceneDepthFormat.D32Float, new NativeWorldScenePresenterOptions().DepthFormat);
    }

    /// <summary>Neither valid representation can silently substitute for the source chosen by the adapter.</summary>
    /// <param name="source">Depth of the acquired scene.</param>
    /// <param name="requested">Conflicting capture depth.</param>
    [Theory]
    [InlineData(NativeSceneDepthFormat.D32Float, NativeSceneDepthFormat.D24UnormS8)]
    [InlineData(NativeSceneDepthFormat.D24UnormS8, NativeSceneDepthFormat.D32Float)]
    public void SourceAndRequestMustAgree(NativeSceneDepthFormat source, NativeSceneDepthFormat requested)
    {
        NativeSceneDepthPolicy.ValidateMatch(source, source);
        Assert.Throws<ArgumentException>(() => NativeSceneDepthPolicy.ValidateMatch(source, requested));
    }

    /// <summary>Changing depth changes bias and occlusion, so identical source keys must not reuse old pixels.</summary>
    [Fact]
    public void DepthSeparatesPersistentIdentity()
    {
        var key = new ThumbnailCacheKey([1, 2, 3]);
        var token = TestContext.Current.CancellationToken;
        var floating = NativeSceneThumbnailIdentity.Create(key, Request(NativeSceneDepthFormat.D32Float), token);
        var integer = NativeSceneThumbnailIdentity.Create(key, Request(NativeSceneDepthFormat.D24UnormS8), token);
        Assert.NotNull(floating);
        Assert.NotNull(integer);
        Assert.NotEqual(floating, integer);
        Assert.Equal(integer,
            NativeSceneThumbnailIdentity.Create(key, Request(NativeSceneDepthFormat.D24UnormS8), token));
    }

    /// <summary>A rejected factory declaration leaves its supplied source owner with the caller.</summary>
    [Fact]
    public async Task RejectedDepthDoesNotAdoptSourceOwner()
    {
        await using var owner = new SourceOwner();
        Assert.Throws<ArgumentOutOfRangeException>(() => NativeSceneInput.CreateInSourceCoordinates(
            Document(), 0, owner, (NativeSceneDepthFormat)(-1)));
        Assert.False(owner.Disposed);
    }

    /// <summary>Creates a tiny immutable source domain.</summary>
    /// <returns>A scene with no renderable geometry.</returns>
    private static ModelDocument Document()
    {
        return new ModelDocument("depth", "test", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity)], [], [], [], []);
    }

    /// <summary>Creates an otherwise identical bounded capture recipe.</summary>
    /// <param name="depth">The requested representation.</param>
    /// <returns>A request with no custom callbacks.</returns>
    private static NativeSceneCaptureRequest Request(NativeSceneDepthFormat depth)
    {
        return new NativeSceneCaptureRequest(2, 2,
                new NativeSceneAppearance(new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
                    CameraLens.Perspective(1, .1f, 100), Vector3.Zero, Vector3.UnitY, 1, Vector3.One))
            { DepthFormat = depth };
    }

    /// <summary>Observes ownership without acquiring an external resource.</summary>
    private sealed class SourceOwner : IAsyncDisposable
    {
        /// <summary>Gets whether the owner has been released.</summary>
        internal bool Disposed { get; private set; }

        /// <summary>Records caller-driven release.</summary>
        /// <returns>Completed synchronous disposal.</returns>
        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
