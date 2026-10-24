// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Concurrency;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Concurrency;

/// <summary>Checks explicit memory-capacity policies and exact admission thresholds without allocating large buffers.</summary>
public sealed class SystemMemoryCapacityTests
{
    private const long GiB = 1024L * 1024 * 1024;

    /// <summary>Pageable Windows admission retains the complete commit requirement regardless of resident availability.</summary>
    /// <param name="physical">Measured immediately reusable physical bytes, including zero.</param>
    /// <param name="required">The unchanged operation capacity requirement.</param>
    [Theory]
    [InlineData(0L, 1L)]
    [InlineData(0L, 8 * GiB)]
    [InlineData(767180800L, 4 * GiB)]
    [InlineData(GiB, 1L)]
    [InlineData(GiB, 8 * GiB)]
    public void WindowsAdmissionRequiresCurrentCommitWithoutAResidentVeto(long physical, long required)
    {
        var exact = new SystemMemoryCapacity(physical, 3 * GiB, 3 * GiB + required);
        var commitShortage = new SystemMemoryCapacity(physical, 3 * GiB, 3 * GiB + required - 1);

        Assert.Equal(0L, SystemMemoryCapacity.WindowsMinimumPhysicalBytes);
        Assert.True(exact.UsesCommitHeadroom);
        Assert.Equal("windows-current-commit", exact.PolicyId);
        Assert.Equal(0L, exact.GetRequiredPhysicalBytes(required));
        Assert.Equal(physical, exact.AvailablePhysicalBytes);
        Assert.Equal(required, exact.AvailableCommitBytes);
        Assert.True(exact.MeetsRequirement(required));
        Assert.False(commitShortage.MeetsRequirement(required));
    }

    /// <summary>An explicitly physical-only observation retains the full original requirement and no inferred commit counters.</summary>
    [Fact]
    public void PhysicalOnlyAdmissionRetainsItsOriginalThreshold()
    {
        const long required = 8 * GiB;
        var exact = new SystemMemoryCapacity(required);
        var shortage = new SystemMemoryCapacity(required - 1);

        Assert.False(exact.UsesCommitHeadroom);
        Assert.Equal("physical", exact.PolicyId);
        Assert.Null(exact.CommittedBytes);
        Assert.Null(exact.CommitLimitBytes);
        Assert.Null(exact.AvailableCommitBytes);
        Assert.Equal(required, exact.GetRequiredPhysicalBytes(required));
        Assert.True(exact.MeetsRequirement(required));
        Assert.False(shortage.MeetsRequirement(required));
        Assert.False(new SystemMemoryCapacity(GiB).MeetsRequirement(required));
    }

    /// <summary>Zero commit or physical-only capacity remains exhaustion; zero Windows resident availability stays telemetry.</summary>
    [Fact]
    public void KnownZeroCapacityRetainsItsMeasuredPolicy()
    {
        var exhaustedCommit = new SystemMemoryCapacity(GiB, 8 * GiB, 8 * GiB);
        var physicalOnly = new SystemMemoryCapacity(GiB);
        var exhaustedPhysical = new SystemMemoryCapacity(0);

        Assert.True(exhaustedCommit.UsesCommitHeadroom);
        Assert.Equal(0L, exhaustedCommit.AvailableCommitBytes);
        Assert.False(exhaustedCommit.MeetsRequirement(1));
        Assert.Null(physicalOnly.AvailableCommitBytes);
        Assert.True(physicalOnly.MeetsRequirement(1));
        Assert.Equal(0L, exhaustedPhysical.AvailablePhysicalBytes);
        Assert.False(exhaustedPhysical.MeetsRequirement(1));
        var pageable = new SystemMemoryCapacity(0, 0, long.MaxValue);
        Assert.Equal(0L, pageable.AvailablePhysicalBytes);
        Assert.True(pageable.MeetsRequirement(1));
    }

    /// <summary>Missing or inconsistent Windows byte counters cannot create a usable observation.</summary>
    /// <param name="physical">Observed available physical bytes.</param><param name="committed">Observed system commitment.</param>
    /// <param name="limit">Observed current system commit limit.</param>
    [Theory]
    [InlineData(-1L, 0L, 1L)]
    [InlineData(0L, -1L, 1L)]
    [InlineData(0L, 0L, 0L)]
    [InlineData(0L, 0L, -1L)]
    [InlineData(0L, 2L, 1L)]
    public void InvalidWindowsCountersAreRejected(long physical, long committed, long limit)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SystemMemoryCapacity(physical, committed, limit));
    }

    /// <summary>Both policies reject nonpositive operation requirements even when the observed capacity is already exhausted.</summary>
    [Fact]
    public void InvalidPhysicalObservationsAndRequirementsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SystemMemoryCapacity(-1));
        foreach (var capacity in new[] { new SystemMemoryCapacity(0), new SystemMemoryCapacity(0, 1, 1) })
            foreach (var required in new[] { 0L, -1L })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => capacity.MeetsRequirement(required));
                Assert.Throws<ArgumentOutOfRangeException>(() => capacity.GetRequiredPhysicalBytes(required));
            }
    }

    /// <summary>Extreme valid counters subtract safely without adding physical availability to commit headroom.</summary>
    [Fact]
    public void LargestByteCountersRetainExactHeadroomWithoutOverflow()
    {
        var maximum = new SystemMemoryCapacity(long.MaxValue, 0, long.MaxValue);
        var lastByte = new SystemMemoryCapacity(GiB, long.MaxValue - 1, long.MaxValue);

        Assert.Equal(long.MaxValue, maximum.AvailableCommitBytes);
        Assert.True(maximum.MeetsRequirement(long.MaxValue));
        Assert.Equal(1L, lastByte.AvailableCommitBytes);
        Assert.True(lastByte.MeetsRequirement(1));
        Assert.False(lastByte.MeetsRequirement(2));
        Assert.True(new SystemMemoryCapacity(long.MaxValue).MeetsRequirement(long.MaxValue));
    }
}
