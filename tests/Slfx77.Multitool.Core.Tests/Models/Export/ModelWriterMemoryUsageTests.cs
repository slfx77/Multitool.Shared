using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks that external writer observations preserve distinct measured and unavailable counters.</summary>
public sealed class ModelWriterMemoryUsageTests
{
    /// <summary>No missing process measurement is replaced by an unrelated job measurement.</summary>
    [Fact]
    public void UnknownProcessMeasurementsRemainUnknown()
    {
        var usage = new ModelWriterMemoryUsage(null, 2048, null, 4096);
        Assert.Null(usage.PeakPrivateBytes);
        Assert.Equal(2048, usage.PeakWorkingSetBytes);
        Assert.Null(usage.MinimumAvailableBytes);
        Assert.Equal(4096, usage.PeakJobBytes);
        Assert.Null(usage.PolicyId);
        Assert.Null(usage.LastCapacity);
        Assert.Null(usage.RequiredPhysicalBytes);
        Assert.Null(usage.RequiredCommitBytes);
        Assert.Null(usage.MinimumAvailableCommitBytes);
    }

    /// <summary>Current-commit evidence keeps original physical fields and uses the actual admission fallback.</summary>
    [Fact]
    public void WindowsEvidenceRetainsDistinctCapacityAndRequirementCounters()
    {
        const long gib = 1024L * 1024 * 1024;
        var admission = new SystemMemoryCapacity(gib, 8 * gib, 12 * gib);
        var usage = new ModelWriterMemoryUsage(100, 200, gib, 300)
        {
            AdmissionCapacity = admission,
            MinimumAvailableCommitBytes = 4 * gib,
            RequiredAvailableCapacityBytes = 4 * gib
        };
        Assert.Equal(gib, usage.MinimumAvailableBytes);
        Assert.Equal(4 * gib, usage.MinimumAvailableCommitBytes);
        Assert.Equal("windows-current-commit", usage.PolicyId);
        Assert.Equal(gib, usage.RequiredPhysicalBytes);
        Assert.Equal(4 * gib, usage.RequiredCommitBytes);
        Assert.Same(admission, usage.AdmissionCapacity);
        Assert.Null(usage.LastCapacity);
    }

    /// <summary>A physical-only writer retains the full requirement and has no invented commit requirement.</summary>
    [Fact]
    public void PhysicalWriterRequirementRetainsOriginalMeaning()
    {
        const long gib = 1024L * 1024 * 1024;
        var usage = new ModelWriterMemoryUsage(null, null, 6 * gib, null)
        {
            LastCapacity = new SystemMemoryCapacity(6 * gib),
            RequiredAvailableCapacityBytes = 4 * gib,
            MinimumAvailableCommitBytes = null
        };
        Assert.Equal("physical", usage.PolicyId);
        Assert.Equal(4 * gib, usage.RequiredPhysicalBytes);
        Assert.Null(usage.RequiredCommitBytes);
        Assert.NotNull(usage.LastCapacity);
        Assert.Null(usage.LastCapacity.AvailableCommitBytes);
    }

    /// <summary>Requirements must be positive while a measured zero headroom remains valid evidence.</summary>
    /// <param name="requirement">An invalid explicit requirement.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void InvalidRequirementCannotFailLaterDuringReporting(long requirement)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelWriterMemoryUsage(null, null, null, null)
        {
            RequiredAvailableCapacityBytes = requirement
        });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelWriterMemoryUsage(null, null, null, null)
        {
            MinimumAvailableCommitBytes = -1
        });
        Assert.Equal(0, new ModelWriterMemoryUsage(null, null, null, null)
        {
            MinimumAvailableCommitBytes = 0
        }.MinimumAvailableCommitBytes);
    }

    /// <summary>Invalid observations fail before a writer publishes a result.</summary>
    /// <param name="counter">The observation to make negative.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void NegativeMeasurementIsRejected(int counter)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelWriterMemoryUsage(
            counter == 0 ? -1 : null, counter == 1 ? -1 : null,
            counter == 2 ? -1 : null, counter == 3 ? -1 : null));
    }
}
