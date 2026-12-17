// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Exercises per-pose surface sampling without requiring a graphics device.</summary>
public sealed class NativeSceneSurfaceAnimationTests
{
    /// <summary>Sampling one surface keeps the source geometry, transparency and original data intact.</summary>
    [Fact]
    public async Task InputRetainsSamplerAndFramesKeepIndependentSettings()
    {
        bool enabled = true;
        int samples = 0;
        NativeSceneSurfaceFrame Sample(double seconds)
        {
            samples++;
            float scale = enabled ? (float)seconds : 0;
            NativeSceneSurfaceVertex[] values = [new(new Vector3(scale), new Vector2(-scale, scale))];
            return (mesh, primitive) => mesh == 1 && primitive == 0 ? values : ReadOnlyMemory<NativeSceneSurfaceVertex>.Empty;
        }

        await using var input = await NativeSceneInput.AcquireAsync(ScenePs1CornerTestScenes.TwoQuads(), 0, null,
            new RetainedAsyncDisposal(), null, TestContext.Current.CancellationToken, surfaceAnimation: Sample);
        Assert.Equal(0, samples);
        var frame = input.SurfaceAnimation!(.5)!;
        enabled = false;
        var next = input.SurfaceAnimation(1)!;
        Assert.Equal(2, samples);
        Assert.True(frame(0, 1).IsEmpty);
        var source = new SceneVertex(Vector3.UnitX, Vector3.UnitY, new Vector4(1, 1, 1, .25f), Vector2.One);
        var vertex = frame(1, 0).Span[0].Apply(source);
        Assert.Equal(source.Position, vertex.Position);
        Assert.Equal(source.Normal, vertex.Normal);
        Assert.Equal(new Vector4(.5f, .5f, .5f, .25f), vertex.Color);
        Assert.Equal(new Vector2(-.5f, .5f), vertex.TexCoord);
        Assert.Equal(Vector2.One, source.TexCoord);
        Assert.Equal(Vector2.Zero, next(1, 0).Span[0].TexCoord);
        Assert.Equal(vertex, frame(1, 0).Span[0].Apply(source));
    }

    /// <summary>A nonfinite sampled value must fail before it reaches a vertex buffer.</summary>
    [Fact]
    public void InvalidSamplesAreRejected()
    {
        var color = new NativeSceneSurfaceVertex(new Vector3(1, float.NaN, 0), Vector2.Zero);
        var uv = new NativeSceneSurfaceVertex(Vector3.One, new Vector2(0, float.PositiveInfinity));
        Assert.Throws<ArgumentException>(() => color.Apply(default));
        Assert.Throws<ArgumentException>(() => uv.Apply(default));
    }
}
