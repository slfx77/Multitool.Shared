// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>Pins what a screen background request carries and how a source's clock declaration is checked.</summary>
public sealed class ScreenBackgroundRequestTests
{
    /// <summary>A request keeps the target size, the exact camera frame instance and the frame counter.</summary>
    [Fact]
    public void RequestKeepsSizeCameraAndFrame()
    {
        var camera = Camera();
        var request = new ScreenBackgroundRequest(1920, 1080, camera, long.MaxValue);
        Assert.Equal(1920, request.ViewportWidth);
        Assert.Equal(1080, request.ViewportHeight);
        Assert.Same(camera, request.Camera);
        Assert.Equal(long.MaxValue, request.Frame);
        Assert.Equal(16384, ScreenBackgroundRequest.MaximumViewportDimension);
        Assert.Equal(new ScreenBackgroundRequest(16384, 1, camera, 0),
            new ScreenBackgroundRequest(16384, 1, camera, 0));
    }

    /// <summary>Requests naming different camera frame instances differ even when their poses agree.</summary>
    [Fact]
    public void RequestsCompareCameraFramesByIdentity()
    {
        Assert.NotEqual(new ScreenBackgroundRequest(4, 4, Camera(), 1), new ScreenBackgroundRequest(4, 4, Camera(), 1));
    }

    /// <summary>Sizes outside 1 to 16,384, a negative frame and a missing camera are refused.</summary>
    [Fact]
    public void InvalidRequestsAreRefused()
    {
        var camera = Camera();
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundRequest(0, 1, camera, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundRequest(1, 0, camera, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundRequest(16385, 1, camera, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundRequest(1, 16385, camera, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScreenBackgroundRequest(1, 1, camera, -1));
        Assert.Throws<ArgumentNullException>(() => new ScreenBackgroundRequest(1, 1, null!, 0));
    }

    /// <summary>Rates from 0 to 1,000 frames a second and nonnegative first frames are valid declarations.</summary>
    /// <param name="rate">The declared rate.</param>
    /// <param name="first">The declared first frame.</param>
    [Theory]
    [InlineData(0d, 0L)]
    [InlineData(12d, 1L)]
    [InlineData(18.2, 0L)]
    [InlineData(1000d, long.MaxValue)]
    public void ValidClocksAreAdmitted(double rate, long first)
    {
        ScreenBackgroundClock.Validate(new ScreenBackgroundTestSource(rate, first));
    }

    /// <summary>A rate that is negative, above 1,000 or not finite, or a negative first frame, is refused.</summary>
    /// <param name="rate">The declared rate.</param>
    /// <param name="first">The declared first frame.</param>
    [Theory]
    [InlineData(-0.5, 0L)]
    [InlineData(1000.5, 0L)]
    [InlineData(double.NaN, 0L)]
    [InlineData(double.PositiveInfinity, 0L)]
    [InlineData(12d, -1L)]
    public void InvalidClocksAreRefused(double rate, long first)
    {
        Assert.Throws<ArgumentException>(() =>
            ScreenBackgroundClock.Validate(new ScreenBackgroundTestSource(rate, first)));
    }

    /// <summary>The tick interval is one over the rate; a source that does not advance with time has none.</summary>
    [Fact]
    public void IntervalIsOneOverTheRate()
    {
        Assert.Equal(TimeSpan.FromSeconds(1 / 12d), ScreenBackgroundClock.Interval(new ScreenBackgroundTestSource(12)));
        Assert.Equal(TimeSpan.FromMilliseconds(1),
            ScreenBackgroundClock.Interval(new ScreenBackgroundTestSource(1000)));
        Assert.Throws<ArgumentException>(() => ScreenBackgroundClock.Interval(new ScreenBackgroundTestSource()));
        Assert.Throws<ArgumentNullException>(() => ScreenBackgroundClock.Validate(null!));
    }

    /// <summary>Creates a camera frame looking down -Z.</summary>
    /// <returns>A new camera frame instance.</returns>
    private static CameraFrame Camera()
    {
        return new CameraFrame(new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), 16f / 9);
    }
}
