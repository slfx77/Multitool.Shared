using Slfx77.Multitool.WinUI.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

public sealed class ThumbnailScaleStateTests
{
    [Fact]
    public void ReadingAttachedScaleBeforeMountDoesNotConsumeNotification()
    {
        var state = new ThumbnailScaleState();
        Assert.Equal(1, state.Read(null));
        Assert.Equal(2, state.Read(2));
        Assert.True(state.Observe(2));
        Assert.False(state.Observe(2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EarlyReadThenReturnToInitialScaleStillNotifies(bool readReturnedScale)
    {
        var state = new ThumbnailScaleState();
        Assert.Equal(2, state.Read(2));
        if (readReturnedScale)
        {
            Assert.Equal(1, state.Read(1));
        }

        Assert.True(state.Observe(1));
        Assert.False(state.Observe(1));
    }

    [Fact]
    public void MissingRootAfterAnEarlyReadDoesNotInventNotification()
    {
        var state = new ThumbnailScaleState();
        Assert.Equal(2, state.Read(2));
        Assert.False(state.Observe(null));
        Assert.False(state.Observe(double.NaN));
        Assert.True(state.Observe(2));
    }

    [Fact]
    public void UnmountRetainsScaleAndChangedRemountNotifiesOnce()
    {
        var state = new ThumbnailScaleState();
        Assert.True(state.Observe(1.5));
        Assert.Equal(1.5, state.Read(null));
        Assert.False(state.Observe(null));
        Assert.False(state.Observe(1.5));
        Assert.True(state.Observe(2));
        Assert.False(state.Observe(2));
        Assert.True(state.Observe(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidNativeValueCannotReplaceValidScaleOrNotify(double invalid)
    {
        var state = new ThumbnailScaleState();
        Assert.Equal(1, state.Read(invalid));
        Assert.False(state.Observe(invalid));
        Assert.True(state.Observe(2));
        Assert.Equal(2, state.Read(invalid));
        Assert.False(state.Observe(invalid));
    }

    [Fact]
    public void RepeatedLayoutNotificationsDoNotRestartConsumers()
    {
        var state = new ThumbnailScaleState();
        Assert.False(state.Observe(1));
        Assert.True(state.Observe(1.25));
        for (var index = 0; index < 20; index++)
        {
            Assert.False(state.Observe(1.25));
        }
    }
}
