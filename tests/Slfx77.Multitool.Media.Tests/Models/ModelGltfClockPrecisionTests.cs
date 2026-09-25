// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks that composed clock lowering preserves the rounding observable in the source evaluator.</summary>
public sealed class ModelGltfClockPrecisionTests
{
    /// <summary>A large clip-time origin must not hide the Float32 rounding before a track removes that origin.</summary>
    /// <param name="seconds">An output instant away from key and cycle boundaries.</param>
    [Theory]
    [InlineData(0.5f)]
    [InlineData(1.5f)]
    public void ComposedClockPreservesIntermediateRounding(float seconds)
    {
        var outer = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        var lowered = ModelGltfClockLowering.RetimeKeys([0, 4], [0, 4], 1, SceneInterpolation.Linear,
            false, outer, inner, (4, false, true), TestContext.Current.CancellationToken);
        var playback = new ModelGltfLoweredCurve(lowered.Times, lowered.Values, 1, lowered.Interpolation, false);
        Span<double> actual = stackalloc double[1];
        playback.Value(seconds, false, actual);

        // This source curve is x=t. Nested Map calls are exactly how the pose evaluator composes clocks.
        var expected = inner.Map(outer.Map(seconds));
        Assert.Equal((double)expected, actual[0], 6);
    }
}
