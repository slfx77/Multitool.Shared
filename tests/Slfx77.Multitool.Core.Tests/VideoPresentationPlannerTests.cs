using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Pins the presentation decisions the native video host makes from the viewport, display scaling and the filtering toggle.</summary>
public sealed class VideoPresentationPlannerTests
{
    private static readonly DecodedVideoFormat Canvas = new(320, 200, 320, 200);
    private static readonly VideoPresentationOptions Defaults = new();

    /// <summary>The defaults the hosts rely on: two samples, a 16 MiB frame ceiling and no looping.</summary>
    [Fact]
    public void DefaultsMatchTheHostContract()
    {
        Assert.Equal(2, Defaults.MaximumBufferedSamples);
        Assert.Equal(16L * 1024 * 1024, Defaults.MaximumScaledFrameBytes);
        Assert.Equal(VideoPresentationOptions.DefaultMaximumScaledFrameBytes, Defaults.MaximumScaledFrameBytes);
        Assert.False(Defaults.Loop);
        Defaults.Validate();
    }

    /// <summary>With filtering on the compositor resamples, so the bridge presents the stored frame and no box is applied.</summary>
    [Fact]
    public void FilteringOnPlansScaleOneWithoutPresenterBox()
    {
        var plan = VideoPresentationPlanner.Plan(Canvas, 700, 500, 1.0, filteringEnabled: true, Defaults);
        Assert.Equal(new VideoPresentationPlan(1, false, null, null, 1_024_000L), plan);
    }

    /// <summary>With filtering off the largest whole scale that fits is boxed pixel-perfect and budgeted with no slack.</summary>
    [Fact]
    public void FilteringOffPlansIntegerFitWithBoxAndZeroSlackBudget()
    {
        var plan = VideoPresentationPlanner.Plan(Canvas, 700, 500, 1.0, filteringEnabled: false, Defaults);
        Assert.Equal(2, plan.Scale);
        Assert.True(plan.PixelPerfect);
        Assert.Equal(640.0, plan.PresenterWidthDips);
        Assert.Equal(400.0, plan.PresenterHeightDips);
        Assert.Equal(Defaults.MaximumBufferedSamples * VideoPresentationFit.SampleBytes(320, 200, 2), plan.MaximumBufferedBytes);
        Assert.Equal(2_560_000L, plan.MaximumBufferedBytes);

        // The same DIP viewport on a 150% display holds one more whole scale; the box stays the same DIP size.
        var scaled = VideoPresentationPlanner.Plan(Canvas, 700, 500, 1.5, filteringEnabled: false, Defaults);
        Assert.Equal(new VideoPresentationPlan(3, true, 640.0, 400.0, 5_120_000L), scaled);
    }

    /// <summary>A movie larger than the pane shrinks smoothly at scale one instead of overflowing.</summary>
    [Fact]
    public void OversizedMovieFallsBackToSmoothScaleOne()
    {
        var plan = VideoPresentationPlanner.Plan(Canvas, 300, 150, 1.0, filteringEnabled: false, Defaults);
        Assert.Equal(new VideoPresentationPlan(1, false, null, null, 1_024_000L), plan);
    }

    /// <summary>Equivalent display rectangles preserve pixel-perfect fitting regardless of their common scale.</summary>
    [Theory]
    [InlineData(4, 3)]
    [InlineData(128, 96)]
    public void EquivalentDisplayAspectRetainsIntegerFit(int displayWidth, int displayHeight)
    {
        var format = new DecodedVideoFormat(64, 48, displayWidth, displayHeight, (1, 1));
        var plan = VideoPresentationPlanner.Plan(format, 256, 192, 1.0, filteringEnabled: false, Defaults);
        Assert.Equal(4, plan.Scale);
        Assert.True(plan.PixelPerfect);
        Assert.Equal(256.0, plan.PresenterWidthDips);
        Assert.Equal(192.0, plan.PresenterHeightDips);
    }

    /// <summary>A source whose display aspect differs from its stored canvas must be resampled on one axis, so it is never boxed.</summary>
    [Fact]
    public void AnamorphicSourceNeverPlansPixelPerfect()
    {
        var anamorphic = new DecodedVideoFormat(320, 200, 320, 240);
        var plan = VideoPresentationPlanner.Plan(anamorphic, 1600, 1200, 1.0, filteringEnabled: false, Defaults);
        Assert.Equal(new VideoPresentationPlan(1, false, null, null, 1_024_000L), plan);
    }

    /// <summary>The frame ceiling lowers the scale below what the viewport would fit, and the box and budget follow the lowered scale.</summary>
    [Fact]
    public void BudgetCapLowersTheScaleBelowTheFit()
    {
        Assert.Equal(10, VideoPresentationFit.ComputeIntegerScale(320, 200, 3200, 2000, 1.0));
        Assert.Equal(8, VideoPresentationPlanner.Plan(Canvas, 3200, 2000, 1.0, filteringEnabled: false, Defaults).Scale);

        var capped = new VideoPresentationOptions(MaximumScaledFrameBytes: 4L * 1024 * 1024);
        var plan = VideoPresentationPlanner.Plan(Canvas, 3200, 2000, 1.0, filteringEnabled: false, capped);
        Assert.Equal(new VideoPresentationPlan(4, true, 1280.0, 800.0, 8_704_000L), plan);
    }

    /// <summary>Options that could never admit a sample or fit a frame are refused by Validate and by the planner.</summary>
    [Fact]
    public void InvalidOptionsThrow()
    {
        var noSamples = new VideoPresentationOptions(MaximumBufferedSamples: 0);
        var noFrame = new VideoPresentationOptions(MaximumScaledFrameBytes: 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => noSamples.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => noFrame.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoPresentationPlanner.Plan(Canvas, 700, 500, 1.0, true, noSamples));
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoPresentationPlanner.Plan(Canvas, 700, 500, 1.0, false, noFrame));
        Assert.Throws<ArgumentNullException>(() => VideoPresentationPlanner.Plan(Canvas, 700, 500, 1.0, false, null!));
    }
}
