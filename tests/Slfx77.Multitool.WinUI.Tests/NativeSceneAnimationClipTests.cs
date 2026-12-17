using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Checks explicit source-index metadata and exact endpoint conversion using the production interval
///     implementation.
/// </summary>
public sealed class NativeSceneAnimationClipTests
{
    /// <summary>Missing and zero durations remain metadata, but are never converted into invented playable intervals.</summary>
    /// <param name="seconds">An absent or zero source interval.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(0f)]
    public void UnavailableIntervalCannotCreateTransportDuration(float? seconds)
    {
        var clip = new NativeSceneAnimationClip(2, seconds);
        Assert.Equal(seconds, clip.IntervalEndSeconds);
        Assert.Throws<ArgumentException>(() => clip.GetDuration());
    }

    /// <summary>Invalid source indices and nonfinite/negative interval metadata are rejected at construction.</summary>
    [Fact]
    public void InvalidMetadataIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneAnimationClip(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneAnimationClip(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneAnimationClip(0, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneAnimationClip(0, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeSceneAnimationClip(0, float.NegativeInfinity));
    }

    /// <summary>Durations must fit nonzero TimeSpan ticks, without changing valid larger source metadata.</summary>
    [Fact]
    public void TickUnderflowAndOverflowAreExplicit()
    {
        var tiny = new NativeSceneAnimationClip(0, float.Epsilon);
        var large = new NativeSceneAnimationClip(0, float.MaxValue);
        Assert.Throws<ArgumentException>(() => tiny.GetDuration());
        Assert.Throws<ArgumentException>(() => large.GetDuration());
        Assert.Equal(float.MaxValue, large.IntervalEndSeconds);
        Assert.Equal(TimeSpan.FromTicks(1), new NativeSceneAnimationClip(0, .0000001f).GetDuration());
        var above = (float)(long.MaxValue / (double)TimeSpan.TicksPerSecond);
        while ((double)above * TimeSpan.TicksPerSecond < 9223372036854775808d)
        {
            above = MathF.BitIncrement(above);
        }

        Assert.Throws<ArgumentException>(() => new NativeSceneAnimationClip(0, above).GetDuration());
        var below = new NativeSceneAnimationClip(0, MathF.BitDecrement(above));
        Assert.InRange(below.GetDuration().Ticks, 1, long.MaxValue);
    }

    /// <summary>Exact transport endpoints return the original Float32 source time, while out-of-range seeks clamp safely.</summary>
    /// <param name="seconds">An explicit source interval with ordinary, subsecond or large scale.</param>
    [Theory]
    [InlineData(.1f)]
    [InlineData(1.2f)]
    [InlineData(1234567f)]
    public void EndpointRoundTripAndClampingUseSourceTime(float seconds)
    {
        var clip = new NativeSceneAnimationClip(3, seconds);
        var duration = clip.GetDuration();
        Assert.Equal(seconds, clip.ToSeconds(duration, duration));
        Assert.Equal(seconds, clip.ToSeconds(TimeSpan.MaxValue, duration));
        Assert.Equal(0, clip.ToSeconds(TimeSpan.MinValue, duration));
        Assert.Equal(duration, clip.ToPosition(seconds, duration));
        var middle = TimeSpan.FromTicks(duration.Ticks / 2);
        Assert.InRange(clip.ToSeconds(middle, duration), 0, seconds);
        Assert.InRange(Math.Abs(clip.ToSeconds(middle, duration) - seconds / 2), 0,
            MathF.BitIncrement(seconds) - seconds);
    }
}
