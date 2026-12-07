// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Pins how one scene adoption's timestamps become consecutive phases from request to first present.</summary>
/// <remarks>
///     Marks are ticks of one millisecond unless a test says otherwise; every expected phase is worked by hand. Near
///     miss: a mark that a path never reached, left at zero, would otherwise produce a negative phase and a total that
///     no longer equals present minus request.
/// </remarks>
public sealed class NativeSceneAdoptionMarksTests
{
    /// <summary>A presenter's adoption splits into seven phases that follow one another and add up to the total.</summary>
    [Fact]
    public void PresenterPhasesFollowEachOtherAndAddUpToTheTotal()
    {
        var marks = new NativeSceneAdoptionMarks(100, 110)
        {
            PreparationStarted = 130,
            Prepared = 200,
            CommitStarted = 260,
            Mounted = 300
        };

        var timing = marks.ToTiming(7, 2, 340, 500, 520, 1);
        Assert.Equal(7, timing.RequestIdentity);
        Assert.Equal(2, timing.Ordinal);
        Assert.Equal(100, timing.RequestedTimestamp);
        Assert.Equal(520, timing.PresentedTimestamp);
        Assert.Equal(10, timing.AdmissionMilliseconds);
        Assert.Equal(60, timing.RetirementMilliseconds);
        Assert.Equal(70, timing.PreparationMilliseconds);
        Assert.Equal(60, timing.FramingMilliseconds);
        Assert.Equal(40, timing.LoadMilliseconds);
        Assert.Equal(160, timing.DeviceResourcesMilliseconds);
        Assert.Equal(20, timing.FirstFrameMilliseconds);
        Assert.Equal(420, timing.TotalMilliseconds);
    }

    /// <summary>
    ///     A host that calls the view directly has no admission or framing; retiring the old scene before preparation
    ///     and mounting right after it both count as retirement.
    /// </summary>
    [Fact]
    public void DirectReplacementHasNoAdmissionOrFraming()
    {
        var marks = new NativeSceneAdoptionMarks(100, 100)
        {
            PreparationStarted = 150,
            Prepared = 220,
            Mounted = 221
        };

        var timing = marks.ToTiming(1, 1, 260, 400, 416, 1);
        Assert.Equal(0, timing.AdmissionMilliseconds);
        Assert.Equal(51, timing.RetirementMilliseconds);
        Assert.Equal(70, timing.PreparationMilliseconds);
        Assert.Equal(0, timing.FramingMilliseconds);
        Assert.Equal(39, timing.LoadMilliseconds);
        Assert.Equal(140, timing.DeviceResourcesMilliseconds);
        Assert.Equal(16, timing.FirstFrameMilliseconds);
        Assert.Equal(316, timing.TotalMilliseconds);
    }

    /// <summary>
    ///     Unreached marks and renderer timestamps older than the mount give empty phases, never negative ones, and the
    ///     total still equals the present minus the request.
    /// </summary>
    [Fact]
    public void MissingOrEarlierMarksGiveEmptyPhases()
    {
        var marks = new NativeSceneAdoptionMarks(100, 100)
        {
            Prepared = 180,
            Mounted = 200
        };

        var timing = marks.ToTiming(1, 1, 0, 50, 230, 1);
        Assert.Equal(0, timing.AdmissionMilliseconds);
        Assert.Equal(20, timing.RetirementMilliseconds);
        Assert.Equal(80, timing.PreparationMilliseconds);
        Assert.Equal(0, timing.FramingMilliseconds);
        Assert.Equal(0, timing.LoadMilliseconds);
        Assert.Equal(0, timing.DeviceResourcesMilliseconds);
        Assert.Equal(30, timing.FirstFrameMilliseconds);
        Assert.Equal(130, timing.TotalMilliseconds);
    }

    /// <summary>Phases are converted with the supplied tick length.</summary>
    [Fact]
    public void TicksAreConvertedWithTheTickLength()
    {
        var marks = new NativeSceneAdoptionMarks(1000, 1000)
        {
            PreparationStarted = 1000,
            Prepared = 1400,
            CommitStarted = 1400,
            Mounted = 1400
        };

        var timing = marks.ToTiming(1, 1, 1400, 2200, 2400, 0.25);
        Assert.Equal(100, timing.PreparationMilliseconds);
        Assert.Equal(200, timing.DeviceResourcesMilliseconds);
        Assert.Equal(50, timing.FirstFrameMilliseconds);
        Assert.Equal(350, timing.TotalMilliseconds);
    }
}
