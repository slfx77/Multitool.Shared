// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks that a cubic span too narrow for a native Float32 handle is packaged LINEAR instead of refusing.</summary>
public sealed class BlendCubicBridgeTests
{
    /// <summary>
    ///     The collapse test is the validator's handle arithmetic: a span one Float32 step wide at frame 32 collapses its
    ///     handles (on either side of 1 s); a span two steps wide above 1 s keeps both handles one representable step inside
    ///     it, and an ordinary span keeps them too.
    /// </summary>
    [Fact]
    public void CollapseMatchesTheValidatorsHandleArithmetic()
    {
        Assert.True(BlendAnimationCubicBridges.Collapses(MathF.BitDecrement(1f), 1f));
        Assert.True(BlendAnimationCubicBridges.Collapses(1f, MathF.BitIncrement(1f)));
        Assert.False(BlendAnimationCubicBridges.Collapses(1f, MathF.BitIncrement(MathF.BitIncrement(1f))));
        Assert.False(BlendAnimationCubicBridges.Collapses(.5f, 1f));
        Assert.False(BlendAnimationCubicBridges.Collapses(0f, .01f));
    }

    /// <summary>
    ///     A looping Hermite translation retimed over two cycles keeps both sides of its wrap as keys one Float32 step
    ///     apart: that span is packaged LINEAR and every other span stays cubic, where the validator used to refuse the
    ///     whole document ('A source cubic handle cannot retain its nonzero displacement'). Control: the same track under a
    ///     Clamp clock has no wrap, so no span is LINEAR.
    /// </summary>
    [Fact]
    public async Task LoopWrapSpansPackageLinearInsideTheCubicBuffer()
    {
        var looped = await Segments(new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop));
        Assert.NotNull(looped.Segments);
        var linear = Enumerable.Range(0, looped.Segments!.Length).Where(i => looped.Segments[i] == "Linear").ToArray();
        Assert.NotEmpty(linear);
        foreach (var span in linear)
        {
            Assert.True(BlendAnimationCubicBridges.Collapses(looped.Times[span], looped.Times[span + 1]),
                $"span {span} ({looped.Times[span]:R}, {looped.Times[span + 1]:R}) is LINEAR without collapsing");
        }

        Assert.All(looped.Segments.Where((_, i) => !linear.Contains(i)), mode => Assert.Equal("CubicSpline", mode));

        var clamped = await Segments(new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));
        Assert.True(clamped.Segments is null || clamped.Segments.All(static mode => mode == "CubicSpline"));
    }

    /// <summary>
    ///     Packages one clocked Hermite translation clip over two seconds and returns its channel's times and segment
    ///     policies.
    /// </summary>
    private static async Task<(float[] Times, string[]? Segments)> Segments(SceneAnimationClock clock)
    {
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1],
            [0, 0, 0, 0, 0, 0, .5f, 0, 0, -.25f, 0, 0, 1, 2, 3, 0, 0, 0], SceneInterpolation.Hermite, clock);
        var clip = new SceneAnimation("wrap", [], transformTracks: [translation], durationSeconds: 2);
        var source = BlendTestDocuments.Single(animations: [clip],
            nodes: [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal("CubicSpline", channel.GetProperty("interpolation").GetString());
        var times = package.Floats(channel.GetProperty("times").GetProperty("path").GetString()!);
        var segments = channel.TryGetProperty("segmentInterpolations", out var raw) &&
                       raw.ValueKind == JsonValueKind.Array
            ? raw.EnumerateArray().Select(static mode => mode.GetString()!).ToArray()
            : null;
        return (times, segments);
    }
}
