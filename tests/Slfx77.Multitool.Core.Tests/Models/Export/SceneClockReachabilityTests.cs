// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks actual reached source hulls independently from the clocks' declared source intervals.</summary>
public sealed class SceneClockReachabilityTests
{
    /// <summary>A short signed traversal does not require converting unrelated clock-domain endpoints.</summary>
    [Fact]
    public void ShortTraversalRetainsSignedReachedRange()
    {
        var clock = new SceneAnimationClock(.25f, -8, -1000, 1000, SceneAnimationCycle.Clamp);
        Assert.Equal((-8f, -7f),
            SceneClockSampling.ReachedRange(clock, null, 4, 32, TestContext.Current.CancellationToken));
    }

    /// <summary>Equal mapped endpoints do not erase an interior cycle or include its excluded loop endpoint.</summary>
    [Fact]
    public void FullLoopIncludesInteriorExtrema()
    {
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        Assert.Equal((0f, MathF.BitDecrement(1)),
            SceneClockSampling.ReachedRange(clock, null, 2, 32, TestContext.Current.CancellationToken));
    }

    /// <summary>Nested range discovery observes the intermediate Float32 map and exact terminal output.</summary>
    [Fact]
    public void NestedRoundingAndTerminalAreRetained()
    {
        var outer = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, -16777216, -100, 100, SceneAnimationCycle.Clamp);
        Assert.Equal((0f, 4f),
            SceneClockSampling.ReachedRange(outer, inner, 4, 32, TestContext.Current.CancellationToken));
    }

    /// <summary>Zero frequency has one source instant; cancellation and cycle bounds still take precedence.</summary>
    [Fact]
    public void HoldsAndBoundedWorkRemainExplicit()
    {
        var held = new SceneAnimationClock(0, -.75f, -1, 1, SceneAnimationCycle.Reverse);
        Assert.Equal((-.75f, -.75f),
            SceneClockSampling.ReachedRange(held, null, 100, 1, TestContext.Current.CancellationToken));
        var repeated = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        Assert.Throws<NotSupportedException>(() =>
            SceneClockSampling.ReachedRange(repeated, null, 100, 1, TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneClockSampling.ReachedRange(held, null, 0, 1, cancellation.Token));
    }
}
