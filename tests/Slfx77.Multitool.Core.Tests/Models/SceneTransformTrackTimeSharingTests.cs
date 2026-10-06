// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models;

/// <summary>Checks that shared channel times retain defensive ownership without sharing values or source policy.</summary>
public sealed class SceneTransformTrackTimeSharingTests
{
    /// <summary>Caller mutation cannot alter either channel, while only the explicitly shared time owner has identity reuse.</summary>
    [Fact]
    public void FactorySharesOwnedTimesAndCopiesIndependentValues()
    {
        float[] times = [0, 1];
        float[] values = [1, 2, 3, 4, 5, 6];
        float[] newValues = [7, 8, 9, 10, 11, 12];
        var owner = new SceneTransformTrack(0, SceneTransformProperty.Translation, times, values);
        var copied = new SceneTransformTrack(0, SceneTransformProperty.Translation, times, values);
        var shared = SceneTransformTrack.CreateKeyedWithSharedTimes(owner, 2, SceneTransformProperty.Scale,
            newValues, SceneInterpolation.Step);

        times[1] = float.NaN;
        values[0] = float.NaN;
        newValues[0] = float.NaN;

        Assert.NotSame(owner.Times, copied.Times);
        Assert.NotSame(times, owner.Times);
        Assert.Same(owner.Times, shared.Times);
        Assert.NotSame(owner.Values, shared.Values);
        Assert.NotSame(newValues, shared.Values);
        Assert.Equal(1, shared.Times[1]);
        Assert.Equal(1, owner.Values[0]);
        Assert.Equal(7, shared.Values[0]);
        Assert.Equal(2, shared.NodeIndex);
        Assert.Equal(SceneTransformProperty.Scale, shared.Property);
        Assert.Equal(SceneInterpolation.Step, shared.Interpolation);
        Assert.Equal(SceneTransformProperty.Translation, owner.Property);
        Assert.Equal(SceneInterpolation.Linear, owner.Interpolation);
        Assert.Throws<NotSupportedException>(() => ((IList<float>)shared.Times)[0] = 9);
        Assert.Throws<NotSupportedException>(() => ((IList<float>)shared.Values)[0] = 9);
    }

    /// <summary>A new ordinary channel does not inherit controller clocks, fallbacks or source priority evidence.</summary>
    [Fact]
    public void FactoryDoesNotInheritSourceSemantics()
    {
        var owner = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [1, 2, 3, 4, 5, 6],
            clock: new SceneAnimationClock(2, 0, 0, 1, SceneAnimationCycle.Clamp),
            staticValue: [10, 20, 30], sourcePolicy: new SceneAnimationTrackSourcePolicy(17, evidence: "fixture"));
        var shared = SceneTransformTrack.CreateKeyedWithSharedTimes(owner, 1, SceneTransformProperty.Rotation,
            [0, 0, 0, 1, 0, 0, 1, 0], SceneInterpolation.Linear);

        Assert.Same(owner.Times, shared.Times);
        Assert.Equal(SceneAnimationChannelState.Keyed, shared.State);
        Assert.Null(shared.Clock);
        Assert.Null(shared.StaticValue);
        Assert.Null(shared.SourcePolicy);
        Assert.Null(shared.Spline);
        Assert.Null(shared.TbcParameters);
        Assert.Null(shared.TbcEndpoints);
        Assert.Null(shared.GamebryoSquadPolicy);
        Assert.Null(shared.GrannyCurve);
        Assert.NotNull(owner.Clock);
        Assert.NotNull(owner.StaticValue);
        Assert.NotNull(owner.SourcePolicy);
        Assert.Throws<ArgumentNullException>(() => SceneTransformTrack.CreateKeyedWithSharedTimes(null!, 0,
            SceneTransformProperty.Translation, [], SceneInterpolation.Linear));
        Assert.Throws<ArgumentNullException>(() => SceneTransformTrack.CreateKeyedWithSharedTimes(owner, 0,
            SceneTransformProperty.Translation, null!, SceneInterpolation.Linear));
    }
}
